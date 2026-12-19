import { HttpClient } from '@angular/common/http';
import { Injectable } from '@angular/core';
import { Observable, from, map } from 'rxjs';
import { OfflineStorageService } from '../../core/offline/offline-storage.service';

@Injectable({ providedIn: 'root' })
export class ProductsService {
  constructor(private http: HttpClient, private offline: OfflineStorageService) {}
  list(page = 1, pageSize = 50, search?: string) {
    let url = `/api/products?page=${page}&pageSize=${pageSize}`;
    if (search) url += `&search=${encodeURIComponent(search)}`;
    return this.http.get<any>(url);
  }
  get(id: string) { return this.http.get<any>(`/api/products/${id}`); }
  create(payload: any): Observable<any> {
    if (!navigator.onLine) {
      return from(this.offline.enqueue({ type: 'CREATE_PRODUCT', payload })).pipe(map(() => ({ offline: true })));
    }
    return this.http.post<any>('/api/products', payload);
  }
  update(id: string, payload: any) { return this.http.put<any>(`/api/products/${id}`, payload); }
  remove(id: string) { return this.http.delete(`/api/products/${id}`); }
  hsnRate(code: string) { return this.http.get<any>(`/api/products/hsn-rate?code=${encodeURIComponent(code)}`); }
}
