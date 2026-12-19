import { HttpClient } from '@angular/common/http';
import { Injectable } from '@angular/core';
import { Observable, from, map } from 'rxjs';
import { OfflineStorageService } from '../../core/offline/offline-storage.service';

@Injectable({ providedIn: 'root' })
export class ClientsService {
  constructor(private http: HttpClient, private offline: OfflineStorageService) {}
  async list(page = 1, pageSize = 50, search?: string): Promise<any> {
    let url = `/api/clients?page=${page}&pageSize=${pageSize}`;
    if (search) url += `&search=${encodeURIComponent(search)}`;
    try {
      const res: any = await this.http.get(url).toPromise();
      if (res?.items) await this.offline.cache('clients', res.items);
      return res;
    } catch {
      const cached = await this.offline.getAll<any>('clients');
      return { items: cached, totalCount: cached.length, page, pageSize, totalPages: 1 };
    }
  }
  get(id: string) { return this.http.get<any>(`/api/clients/${id}`); }
  create(payload: any): Observable<any> {
    if (!navigator.onLine) {
      return from(this.offline.enqueue({ type: 'CREATE_CLIENT', payload })).pipe(map(() => ({ offline: true })));
    }
    return this.http.post<any>('/api/clients', payload);
  }
  update(id: string, payload: any) { return this.http.put<any>(`/api/clients/${id}`, payload); }
  remove(id: string) { return this.http.delete(`/api/clients/${id}`); }
}
