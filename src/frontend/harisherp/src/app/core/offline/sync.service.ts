import { HttpClient } from '@angular/common/http';
import { Injectable } from '@angular/core';
import { OfflineStorageService } from './offline-storage.service';

@Injectable({ providedIn: 'root' })
export class SyncService {
  private running = false;

  constructor(private http: HttpClient, private offline: OfflineStorageService) {}

  // Ops queued before idempotency keys were introduced have no saved header.
  private keyHeaders(op: any): Record<string, string> {
    const headers = { ...(op.headers ?? {}) };
    if (!headers['Idempotency-Key']) headers['Idempotency-Key'] = crypto.randomUUID();
    return headers;
  }

  // Financial writes always carry a key; other queued ops do so only when one was saved.
  private opts(op: any, keyed = false): [] | [{ headers: Record<string, string> }] {
    return keyed || op.headers ? [{ headers: this.keyHeaders(op) }] : [];
  }

  async pendingCount(): Promise<number> {
    return (await this.offline.getAll<any>('syncQueue')).length;
  }

  async sync(): Promise<number> {
    if (this.running || !navigator.onLine) return 0;
    this.running = true;
    try {
      const queue = await this.offline.getAll<any>('syncQueue');
      let processed = 0;
      for (const op of queue) {
        try {
          switch (op.type) {
            case 'CREATE_CLIENT': await this.http.post('/api/clients', op.payload, ...this.opts(op)).toPromise(); break;
            case 'CREATE_PRODUCT': await this.http.post('/api/products', op.payload, ...this.opts(op)).toPromise(); break;
            case 'CREATE_INVOICE': await this.http.post('/api/bills', op.payload, ...this.opts(op, true)).toPromise(); break;
            case 'CREATE_RECEIPT': await this.http.post('/api/receipts', op.payload, ...this.opts(op, true)).toPromise(); break;
            case 'CREATE_EXPENSE': await this.http.post('/api/expenses', op.payload, ...this.opts(op, true)).toPromise(); break;
            case 'CREATE_PURCHASE': await this.http.post('/api/purchases', op.payload, ...this.opts(op, true)).toPromise(); break;
            case 'CREATE_DELIVERY': await this.http.post('/api/deliveries', op.payload, ...this.opts(op)).toPromise(); break;
            case 'CREATE_RECURRING': await this.http.post('/api/recurring', op.payload, ...this.opts(op)).toPromise(); break;
            case 'UPDATE_DELIVERY_STATUS':
              await this.http.put(`/api/deliveries/${encodeURIComponent(op.payload.id)}`, { status: op.payload.status }, ...this.opts(op)).toPromise();
              break;
            default: continue; // leave unknown ops queued rather than silently dropping data
          }
        } catch (e: any) {
          if (e?.status === 409) {
            // A saved key means the server may have accepted the write already: replay it instead of dropping it.
            if (op.headers?.['Idempotency-Key']) break;
            // Server already has this record: resolve the conflict by dropping the local op.
            await this.offline.remove('syncQueue', op.id);
            processed++;
            continue;
          }
          break; // offline or server error: stop, retry the rest on the next run
        }
        await this.offline.remove('syncQueue', op.id);
        processed++;
      }
      return processed;
    } finally {
      this.running = false;
    }
  }
}
