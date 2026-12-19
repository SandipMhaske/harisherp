import { HttpClient } from '@angular/common/http';
import { Injectable } from '@angular/core';

@Injectable({ providedIn: 'root' })
export class PurchaseOrdersService {
  constructor(private http: HttpClient) {}
  list(page = 1, pageSize = 50) { return this.http.get<any>(`/api/purchase-orders?page=${page}&pageSize=${pageSize}`); }
  create(payload: any) { return this.http.post<any>('/api/purchase-orders', payload); }
  update(id: string, payload: any) { return this.http.put<any>(`/api/purchase-orders/${id}`, payload); }
  remove(id: string) { return this.http.delete(`/api/purchase-orders/${id}`); }
  receive(id: string) { return this.http.post<any>(`/api/purchase-orders/${id}/receive`, {}); }
  receiveWithSerials(id: string, payload: any) { return this.http.post<any>(`/api/purchase-orders/${id}/receive-serials`, payload); }
  convert(id: string) { return this.http.post<any>(`/api/purchase-orders/${id}/convert`, {}); }
}
