import { HttpClient } from '@angular/common/http';
import { Injectable } from '@angular/core';
import { Observable, from, map } from 'rxjs';
import { OfflineStorageService } from '../../core/offline/offline-storage.service';

@Injectable({ providedIn: 'root' })
export class PurchasesService {
  constructor(private http: HttpClient, private offline: OfflineStorageService) {}
  list(page = 1, pageSize = 50) { return this.http.get<any>(`/api/purchases?page=${page}&pageSize=${pageSize}`); }
  create(payload: any): Observable<any> {
    const headers = { 'Idempotency-Key': crypto.randomUUID() };
    if (!navigator.onLine) {
      return from(this.offline.enqueue({ type: 'CREATE_PURCHASE', payload, headers })).pipe(map(() => ({ offline: true })));
    }
    return this.http.post<any>('/api/purchases', payload, { headers });
  }
  addPayment(purchaseId: string, payment: { amount: number; mode?: string; date?: string }) {
    return this.http.post<any>(`/api/purchases/${encodeURIComponent(purchaseId)}/payments`, payment);
  }
}
