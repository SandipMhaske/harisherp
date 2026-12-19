import { HttpClient } from '@angular/common/http';
import { Injectable } from '@angular/core';
@Injectable({ providedIn: 'root' })
export class SettingsService {
  constructor(private http: HttpClient) {}
  getProfile() { return this.http.get<any>('/api/profile'); }
  saveProfile(p: any) { return this.http.post<any>('/api/profile', p); }
  getMeta(key: string) { return this.http.get<any>(`/api/meta/${key}`); }
  setMeta(key: string, value: string) { return this.http.post<any>(`/api/meta/${key}`, { value }); }
  getSalesmanConfig() { return this.http.get<any>('/api/salesman-config'); }
  saveSalesmanConfig(cfg: any) { return this.http.post<any>('/api/salesman-config', cfg); }
  getTrash() { return this.http.get<any[]>('/api/trash'); }
  restoreTrashedBill(id: string) { return this.http.post<any>(`/api/trash/${encodeURIComponent(id)}/restore`, {}); }
  purgeTrashedBill(id: string) { return this.http.delete<any>(`/api/trash/${encodeURIComponent(id)}`); }
}
