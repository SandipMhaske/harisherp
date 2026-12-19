import { OfflineStorageService } from './offline-storage.service';

describe('OfflineStorageService', () => {
  let tenant = 'tenant-a';
  let svc: OfflineStorageService;
  const auth: any = { get tenantKey() { return tenant; } };

  function openDb(): Promise<IDBDatabase> {
    return new Promise((resolve, reject) => {
      const req = indexedDB.open('harisherp', 1);
      req.onupgradeneeded = () => {
        const db = req.result;
        for (const store of ['clients', 'products', 'syncQueue']) {
          if (!db.objectStoreNames.contains(store)) db.createObjectStore(store, { keyPath: 'id', autoIncrement: store === 'syncQueue' });
        }
      };
      req.onsuccess = () => resolve(req.result);
      req.onerror = () => reject(req.error);
    });
  }

  async function clear(): Promise<void> {
    const db = await openDb();
    await new Promise<void>((resolve, reject) => {
      const tx = db.transaction(['clients', 'products', 'syncQueue'], 'readwrite');
      for (const store of ['clients', 'products', 'syncQueue']) tx.objectStore(store).clear();
      tx.oncomplete = () => resolve();
      tx.onerror = () => reject(tx.error);
    });
    db.close();
  }

  beforeEach(async () => {
    tenant = 'tenant-a';
    await clear();
    svc = new OfflineStorageService(auth);
  });

  it('scopes cached records and queued operations by tenant', async () => {
    await svc.cache('clients', [{ id: '1', name: 'A' }]);
    await svc.enqueue({ type: 'CREATE_CLIENT', payload: { name: 'A' } });

    tenant = 'tenant-b';
    expect(await svc.getAll('clients')).toEqual([]);
    expect(await svc.getAll('syncQueue')).toEqual([]);

    tenant = 'tenant-a';
    expect(await svc.getAll('clients')).toEqual([{ id: '1', name: 'A' }]);
    const ops = await svc.getAll<any>('syncQueue');
    expect(ops.length).toBe(1);
    expect(ops[0].payload).toEqual({ name: 'A' });
    await svc.remove('syncQueue', ops[0].id);
    expect(await svc.getAll('syncQueue')).toEqual([]);
  });

  it('does not wipe another tenant cache when caching', async () => {
    await svc.cache('clients', [{ id: '1', name: 'A' }]);
    tenant = 'tenant-b';
    await svc.cache('clients', [{ id: '2', name: 'B' }]);
    expect(await svc.getAll('clients')).toEqual([{ id: '2', name: 'B' }]);

    tenant = 'tenant-a';
    expect(await svc.getAll('clients')).toEqual([{ id: '1', name: 'A' }]);
  });

  it('does not replay unscoped legacy rows into a named tenant', async () => {
    const db = await openDb();
    await new Promise<void>((resolve, reject) => {
      const tx = db.transaction('syncQueue', 'readwrite');
      tx.objectStore('syncQueue').add({ id: 99, type: 'CREATE_CLIENT', payload: { name: 'legacy' } });
      tx.oncomplete = () => resolve();
      tx.onerror = () => reject(tx.error);
    });
    db.close();

    tenant = 'tenant-a';
    expect(await svc.getAll('syncQueue')).toEqual([]);
    tenant = '';
    expect((await svc.getAll<any>('syncQueue')).length).toBe(1);
  });
});
