import { HttpClient } from '@angular/common/http';
import { Injectable } from '@angular/core';

@Injectable({ providedIn: 'root' })
export class MastersService {
  constructor(private http: HttpClient) {}

  list(resource: string) { return this.http.get<any[]>(`/api/${resource}`); }
  create(resource: string, payload: any) { return this.http.post<any>(`/api/${resource}`, payload); }
  update(resource: string, id: string, payload: any) { return this.http.put<any>(`/api/${resource}/${id}`, payload); }
  remove(resource: string, id: string) { return this.http.delete(`/api/${resource}/${id}`); }
}
