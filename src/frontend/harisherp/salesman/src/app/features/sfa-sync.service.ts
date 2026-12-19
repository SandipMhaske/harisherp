import { Injectable } from '@angular/core';

export type PendingOp = { id: string; entityType: string; entityId: string; operationType: string; payload: any; clientTimestamp: string; status?: string; error?: string; serverEntityId?: string };

@Injectable({ providedIn: 'root' })
export class SfaSyncService {
  private key = 'sfa_pending_ops';
  list(): PendingOp[] { try { return JSON.parse(localStorage.getItem(this.key) || '[]'); } catch { return []; } }
  private save(items: PendingOp[]) { localStorage.setItem(this.key, JSON.stringify(items)); }
  enqueue(op: Omit<PendingOp, 'id' | 'clientTimestamp' | 'status'>) {
    const items = this.list();
    const id = (crypto.randomUUID ? crypto.randomUUID() : 'op-' + Date.now() + '-' + Math.random().toString(36).slice(2));
    items.push({ ...op, id, clientTimestamp: new Date().toISOString(), status: 'pending' });
    this.save(items); return id;
  }
  mark(results: any[]) {
    const items = this.list();
    for (const r of results || []) {
      const it = items.find(x => x.id === r.operationId);
      if (!it) continue;
      if (r.status === 'applied' || r.status === 'duplicate') { items.splice(items.indexOf(it), 1); }
      else { it.status = r.status || 'failed'; it.error = r.error || ''; it.serverEntityId = r.serverEntityId; }
    }
    this.save(items);
  }
  remove(id: string) { this.save(this.list().filter(x => x.id !== id)); }
  retry(id: string) { const items = this.list(); const it = items.find(x => x.id === id); if (it) { it.status = 'pending'; it.error = ''; this.save(items); } }
  clear() { this.save([]); }
  clearFailed() { this.save(this.list().filter(x => x.status !== 'failed')); }
  pendingCount() { return this.list().filter(x => x.status !== 'failed').length; }
  failedCount() { return this.list().filter(x => x.status === 'failed').length; }
}
