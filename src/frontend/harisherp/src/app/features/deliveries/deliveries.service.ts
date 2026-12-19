import { HttpClient } from '@angular/common/http';
import { Injectable } from '@angular/core';
import { Observable, from, map } from 'rxjs';
import { OfflineStorageService } from '../../core/offline/offline-storage.service';

@Injectable({ providedIn: 'root' })
export class DeliveriesService {
  constructor(private http: HttpClient, private offline: OfflineStorageService) {}
  list() { return this.http.get<any[]>('/api/deliveries'); }
  summary() { return this.http.get<any>('/api/deliveries/summary'); }
  create(payload: any): Observable<any> {
    if (!navigator.onLine) {
      return from(this.offline.enqueue({ type: 'CREATE_DELIVERY', payload })).pipe(map(() => ({ offline: true })));
    }
    return this.http.post<any>('/api/deliveries', payload);
  }
  setStatus(id: string, status: string): Observable<any> {
    if (!navigator.onLine) {
      return from(this.offline.enqueue({ type: 'UPDATE_DELIVERY_STATUS', payload: { id, status } })).pipe(map(() => ({ offline: true })));
    }
    return this.http.put<any>(`/api/deliveries/${encodeURIComponent(id)}`, { status });
  }
  update(id: string, payload: any) { return this.http.put<any>(`/api/deliveries/${id}`, payload); }
  remove(id: string) { return this.http.delete(`/api/deliveries/${id}`); }
  deliveryPersons() { return this.http.get<any[]>('/api/delivery-persons'); }
  activeLocations() { return this.http.get<any[]>('/api/deliveries/active-locations'); }
}
