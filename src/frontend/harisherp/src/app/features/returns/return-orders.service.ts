import { HttpClient } from '@angular/common/http';
import { Injectable } from '@angular/core';

@Injectable({ providedIn: 'root' })
export class ReturnOrdersService {
  constructor(private http: HttpClient) {}

  list(page = 1, pageSize = 50) { return this.http.get<any>(`/api/return-orders?page=${page}&pageSize=${pageSize}`); }
  create(payload: any) { return this.http.post<any>('/api/return-orders', payload); }
  update(id: string, payload: any) { return this.http.put<any>(`/api/return-orders/${id}`, payload); }
  remove(id: string) { return this.http.delete(`/api/return-orders/${id}`); }
}
