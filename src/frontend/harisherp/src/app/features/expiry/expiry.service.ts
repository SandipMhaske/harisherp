import { HttpClient } from '@angular/common/http';
import { Injectable } from '@angular/core';
import { Observable, catchError, map, of } from 'rxjs';

export interface ExpirySettings {
  enabled: boolean;
  warningDays: number;
  minSaleableDays: number;
  blockExpiredSales: boolean;
  fefoEnabled: boolean;
}

export const DEFAULT_EXPIRY_SETTINGS: ExpirySettings = {
  enabled: true, warningDays: 30, minSaleableDays: 0, blockExpiredSales: true, fefoEnabled: true
};

function parseSettings(value: unknown): Partial<ExpirySettings> {
  if (!value) return {};
  try {
    const parsed = typeof value === 'string' ? JSON.parse(value) : value;
    return parsed && typeof parsed === 'object' ? parsed as Partial<ExpirySettings> : {};
  } catch { return {}; }
}

@Injectable({ providedIn: 'root' })
export class ExpiryService {
  constructor(private http: HttpClient) {}

  listBatches(): Observable<any[]> { return this.http.get<any[]>('/api/batches'); }
  updateBatch(id: string, payload: any): Observable<any> {
    return this.http.put<any>(`/api/batches/${encodeURIComponent(id)}`, payload);
  }
  deleteBatch(id: string): Observable<any> {
    return this.http.delete<any>(`/api/batches/${encodeURIComponent(id)}`);
  }
  batchAction(id: string, action: string, qty = 0, reason = ''): Observable<any> {
    return this.http.post<any>(`/api/batches/${encodeURIComponent(id)}/action`, { action, qty, reason });
  }
  alerts(warningDays?: number): Observable<any> {
    const query = warningDays === undefined ? '' : `?warningDays=${encodeURIComponent(warningDays)}`;
    return this.http.get<any>(`/api/expiry/alerts${query}`);
  }
  getSettings(): Observable<ExpirySettings> {
    return this.http.get<{ value?: string }>('/api/meta/expirySettings').pipe(
      map(r => ({ ...DEFAULT_EXPIRY_SETTINGS, ...parseSettings(r?.value) })),
      catchError(() => of({ ...DEFAULT_EXPIRY_SETTINGS }))
    );
  }
  saveSettings(settings: ExpirySettings): Observable<any> {
    return this.http.post<any>('/api/meta/expirySettings', { value: JSON.stringify(settings) });
  }
}
