import { HttpClient } from '@angular/common/http';
import { Injectable } from '@angular/core';
import { Observable, from, map } from 'rxjs';
import { OfflineStorageService } from '../../core/offline/offline-storage.service';
@Injectable({ providedIn: 'root' })
export class ExpensesService {
  constructor(private http: HttpClient, private offline: OfflineStorageService) {}
  list(page = 1, pageSize = 50) { return this.http.get<any>(`/api/expenses?page=${page}&pageSize=${pageSize}`); }
  remove(id: string) { return this.http.delete(`/api/expenses/${id}`); }
  create(payload: any): Observable<any> {
    const headers = { 'Idempotency-Key': crypto.randomUUID() };
    if (!navigator.onLine) {
      return from(this.offline.enqueue({ type: 'CREATE_EXPENSE', payload, headers })).pipe(map(() => ({ offline: true })));
    }
    return this.http.post<any>('/api/expenses', payload, { headers });
  }
}
