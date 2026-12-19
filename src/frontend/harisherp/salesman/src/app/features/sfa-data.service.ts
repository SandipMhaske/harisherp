import { Injectable } from '@angular/core';
import { forkJoin, of } from 'rxjs';
import { catchError } from 'rxjs/operators';
import { SfaService } from './salesman/sfa.service';
import { SfaDeviceService } from '../core/sfa-device.service';
import { SfaSyncService } from './sfa-sync.service';

@Injectable({ providedIn: 'root' })
export class SfaDataService {
  profile: any = null;
  dashboard: any = null;
  error = '';
  loaded = false;
  syncing = false;
  constructor(private api: SfaService, private device: SfaDeviceService, private sync: SfaSyncService) {}

  bootstrap() { if (!this.loaded) this.refresh(); }
  refresh() {
    this.error = '';
    forkJoin({
      profile: this.api.myProfile().pipe(catchError(() => of(null))),
      dashboard: this.api.myDashboard().pipe(catchError(() => of(null))),
      device: this.api.registerDevice(this.device.id, this.device.name).pipe(catchError(() => of(null)))
    }).subscribe(r => { this.profile = r.profile; this.dashboard = r.dashboard; this.loaded = true; this.error = this.profile ? '' : 'No active salesman assignment found for this login.'; this.tryAutoSync(); });
  }
  loadDashboard() { this.api.myDashboard().subscribe({ next: d => this.dashboard = d, error: () => { this.error = 'Could not load dashboard.'; } }); }
  tryAutoSync() {
    if (this.syncing || !navigator.onLine) return;
    const ops = this.sync.list().filter((x: any) => x.status !== 'failed');
    if (!ops.length) return;
    this.syncing = true;
    this.api.syncPush(this.device.id, ops.map((o: any) => ({ operationId: o.id, deviceId: this.device.id, entityType: o.entityType, entityId: o.entityId, operationType: o.operationType, clientTimestamp: o.clientTimestamp, payload: o.payload }))).subscribe({
      next: (r: any[]) => { this.sync.mark(r || []); this.syncing = false; this.loadDashboard(); },
      error: (e: any) => { this.error = e?.error?.error || e?.message || 'Sync failed.'; this.syncing = false; }
    });
  }
}
