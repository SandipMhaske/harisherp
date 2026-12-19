import { HttpClient } from '@angular/common/http';
import { Injectable } from '@angular/core';

@Injectable({ providedIn: 'root' })
export class OrdersService {
  constructor(private http: HttpClient) {}
  list(page = 1, pageSize = 50, status = '', q = '') {
    const params = new URLSearchParams({ page: String(page), pageSize: String(pageSize) });
    if (status) params.set('status', status);
    if (q.trim()) params.set('q', q.trim());
    return this.http.get<any>(`/api/orders?${params.toString()}`);
  }
  summary() { return this.http.get<any>('/api/orders/summary'); }
  create(payload: any) { return this.http.post<any>('/api/orders', payload); }
  update(id: string, payload: any) { return this.http.put<any>(`/api/orders/${id}`, payload); }
  remove(id: string) { return this.http.delete(`/api/orders/${id}`); }
  convert(id: string) { return this.http.post<any>(`/api/orders/${id}/convert`, {}); }
}
