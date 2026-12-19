import { HttpClient } from '@angular/common/http';
import { Injectable } from '@angular/core';

/** One file per invoice/expense; the API replaces an existing file on upload. */
@Injectable({ providedIn: 'root' })
export class AttachmentsService {
  constructor(private http: HttpClient) {}

  get(ownerType: string, ownerId: string) {
    return this.http.get<any>(`/api/attachments?ownerType=${ownerType}&ownerId=${ownerId}`);
  }

  upload(ownerType: string, ownerId: string, file: File) {
    const body = new FormData();
    body.append('file', file);
    return this.http.post<any>(`/api/attachments?ownerType=${ownerType}&ownerId=${ownerId}`, body);
  }

  remove(id: string) {
    return this.http.delete(`/api/attachments/${id}`);
  }

  download(id: string) {
    return this.http.get(`/api/attachments/${id}/file`, { responseType: 'blob' as const });
  }
}
