import { HttpClient } from '@angular/common/http';
import { Injectable } from '@angular/core';

@Injectable({ providedIn: 'root' })
export class BranchService {
  constructor(private http: HttpClient) {}
  list(activeOnly = false) { return this.http.get<any[]>(`/api/branches?activeOnly=${activeOnly}`); }
  get(id: string) { return this.http.get<any>(`/api/branches/${id}`); }
  create(payload: any) { return this.http.post<any>('/api/branches', payload); }
  update(id: string, payload: any) { return this.http.put<any>(`/api/branches/${id}`, payload); }
  remove(id: string) { return this.http.delete(`/api/branches/${id}`); }
}
