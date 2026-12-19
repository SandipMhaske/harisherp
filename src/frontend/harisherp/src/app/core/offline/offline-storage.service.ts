import { Injectable } from '@angular/core';
import { AuthService } from '../auth/auth.service';

@Injectable({ providedIn: 'root' })
export class OfflineStorageService {
  private dbPromise: Promise<IDBDatabase> | null = null;

  constructor(private auth: AuthService) {}

  // Server-issued claims from the signed token; used only to partition local storage.
  private get tenant(): string { return this.auth.tenantKey; }
  private get branch(): string { return this.auth.branchKey; }
  private get partition(): string { return `${this.tenant}:${this.branch}`; }

  private open(): Promise<IDBDatabase> {
    if (this.dbPromise) return this.dbPromise;
    this.dbPromise = new Promise((resolve, reject) => {
      const req = indexedDB.open('harisherp', 1);
      req.onupgradeneeded = () => {
        const db = req.result;
        if (!db.objectStoreNames.contains('clients')) db.createObjectStore('clients', { keyPath: 'id' });
        if (!db.objectStoreNames.contains('products')) db.createObjectStore('products', { keyPath: 'id' });
        if (!db.objectStoreNames.contains('syncQueue')) db.createObjectStore('syncQueue', { keyPath: 'id', autoIncrement: true });
      };
      req.onsuccess = () => resolve(req.result);
      req.onerror = () => reject(req.error);
    });
    return this.dbPromise;
  }

  async cache(store: string, items: any[]): Promise<void> {
    const db = await this.open();
    const scope = this.partition;
    const tenant = this.tenant;
    const branch = this.branch;
    return new Promise((res, rej) => {
      const tx = db.transaction(store, 'readwrite');
      const os = tx.objectStore(store);
      const cursorReq = os.openCursor();
      cursorReq.onsuccess = () => {
        const cursor = cursorReq.result;
        if (cursor) {
          const row: any = cursor.value;
          const mine = row?.scopeKey ? row.scopeKey === scope : (row?.tenantKey ?? '') === tenant;
          if (mine) cursor.delete();
          cursor.continue();
          return;
        }
        items.forEach(i => os.put({ ...i, id: `${scope}:${i.id}`, tenantKey: tenant, branchKey: branch, scopeKey: scope, value: i }));
      };
      tx.oncomplete = () => res();
      tx.onerror = () => rej(tx.error);
    });
  }

  async getAll<T>(store: string): Promise<T[]> {
    const db = await this.open();
    const scope = this.partition;
    return new Promise((res, rej) => {
      const tx = db.transaction(store, 'readonly');
      const req = tx.objectStore(store).getAll();
      req.onsuccess = () => {
        const rows = req.result as any[];
        const mine = rows.filter(r => r.scopeKey ? r.scopeKey === scope : (r.tenantKey ?? '') === this.tenant);
        res((store === 'syncQueue' ? mine : mine.map(r => r.value ?? r)) as T[]);
      };
      req.onerror = () => rej(req.error);
    });
  }

  async enqueue(op: any): Promise<void> {
    const db = await this.open();
    return new Promise((res, rej) => {
      const tx = db.transaction('syncQueue', 'readwrite');
      tx.objectStore('syncQueue').add({ ...op, tenantKey: this.tenant, branchKey: this.branch, scopeKey: this.partition, createdAt: Date.now() });
      tx.oncomplete = () => res();
      tx.onerror = () => rej(tx.error);
    });
  }

  async remove(store: string, id: number | string): Promise<void> {
    const db = await this.open();
    return new Promise((res, rej) => {
      const tx = db.transaction(store, 'readwrite');
      const os = tx.objectStore(store);
      const req = os.get(id);
      const scope = this.partition;
      req.onsuccess = () => {
        const row = req.result;
        if (row && (row.scopeKey ? row.scopeKey === scope : (row.tenantKey ?? '') === this.tenant && (row.branchKey ?? '') === this.branch)) os.delete(id);
      };
      tx.oncomplete = () => res();
      tx.onerror = () => rej(tx.error);
    });
  }
}
