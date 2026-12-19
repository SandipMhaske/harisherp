import { HttpClient } from '@angular/common/http';
import { Injectable } from '@angular/core';
import { Observable, from, map } from 'rxjs';
import { OfflineStorageService } from '../../core/offline/offline-storage.service';

@Injectable({ providedIn: 'root' })
export class RecurringService {
  constructor(private http: HttpClient, private offline: OfflineStorageService) {}
  list() { return this.http.get<any[]>('/api/recurring'); }
  create(payload: any): Observable<any> {
    if (!navigator.onLine) {
      return from(this.offline.enqueue({ type: 'CREATE_RECURRING', payload })).pipe(map(() => ({ offline: true })));
    }
    return this.http.post<any>('/api/recurring', payload);
  }
  update(id: string, payload: any) { return this.http.put<any>(`/api/recurring/${id}`, payload); }
  delete(id: string) { return this.http.delete<any>(`/api/recurring/${id}`); }
  generateNow(id: string) { return this.http.post<any>(`/api/recurring/${id}/generate`, {}); }
}
