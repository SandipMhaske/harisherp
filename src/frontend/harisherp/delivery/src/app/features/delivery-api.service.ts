import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';

@Injectable({ providedIn: 'root' })
export class DeliveryApiService {
  constructor(private http: HttpClient) {}
  myDeliveries(): Observable<any[]> { return this.http.get<any[]>('/api/deliveries/my'); }
  myDashboard(): Observable<any> { return this.http.get<any>('/api/deliveries/my/dashboard'); }
  getDelivery(id: string): Observable<any> { return this.http.get<any>(`/api/deliveries/${id}`); }
  updateDelivery(id: string, body: any): Observable<any> { return this.http.put<any>(`/api/deliveries/${id}`, body); }
  generateOtp(id: string): Observable<any> { return this.http.post<any>(`/api/deliveries/${id}/otp/generate`, {}); }
  verifyOtp(id: string, code: string): Observable<any> { return this.http.post<any>(`/api/deliveries/${id}/otp/verify`, { code }); }
  getProof(id: string): Observable<any> { return this.http.get<any>(`/api/attachments?ownerType=delivery&ownerId=${id}`); }
  uploadProof(id: string, file: File): Observable<any> {
    const body = new FormData();
    body.append('file', file);
    return this.http.post<any>(`/api/attachments?ownerType=delivery&ownerId=${id}`, body);
  }
  getSignature(id: string): Observable<any> { return this.http.get<any>(`/api/attachments?ownerType=signature&ownerId=${id}`); }
  uploadSignature(id: string, file: File): Observable<any> {
    const body = new FormData();
    body.append('file', file);
    return this.http.post<any>(`/api/attachments?ownerType=signature&ownerId=${id}`, body);
  }
  proofFile(attachmentId: string): Observable<Blob> {
    return this.http.get(`/api/attachments/${attachmentId}/file`, { responseType: 'blob' as const });
  }
  reportLocation(id: string, lat: number, lng: number): Observable<any> {
    return this.http.post<any>(`/api/deliveries/${id}/location`, { lat, lng });
  }
}
