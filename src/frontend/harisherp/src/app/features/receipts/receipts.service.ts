import { HttpClient } from '@angular/common/http';
import { Injectable } from '@angular/core';
import { Observable, from, map } from 'rxjs';
import { OfflineStorageService } from '../../core/offline/offline-storage.service';
import { CreateReceiptRequest, CreateReceiptResult, PagedResult, ReceiptDto } from './receipts.models';

@Injectable({ providedIn: 'root' })
export class ReceiptsService {
  constructor(private http: HttpClient, private offline: OfflineStorageService) {}

  list(page = 1, pageSize = 50): Observable<PagedResult<ReceiptDto>> {
    return this.http.get<PagedResult<ReceiptDto>>(`/api/receipts?page=${page}&pageSize=${pageSize}`);
  }

  create(payload: CreateReceiptRequest): Observable<CreateReceiptResult> {
    const headers = { 'Idempotency-Key': crypto.randomUUID() };
    if (!navigator.onLine) {
      return from(this.offline.enqueue({ type: 'CREATE_RECEIPT', payload, headers })).pipe(map(() => ({ offline: true } as CreateReceiptResult)));
    }
    return this.http.post<ReceiptDto>('/api/receipts', payload, { headers });
  }
}
