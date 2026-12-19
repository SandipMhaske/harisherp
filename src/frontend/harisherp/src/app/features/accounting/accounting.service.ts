import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable } from '@angular/core';

@Injectable({ providedIn: 'root' })
export class AccountingService {
  constructor(private http: HttpClient) {}

  list(page = 1, pageSize = 50, filters: { refType?: string; from?: string; to?: string } = {}) {
    let params = new HttpParams().set('page', page).set('pageSize', pageSize);
    if (filters.refType) params = params.set('refType', filters.refType);
    if (filters.from) params = params.set('from', filters.from);
    if (filters.to) params = params.set('to', filters.to);
    return this.http.get<any>('/api/journal', { params });
  }

  get(id: string) { return this.http.get<any>(`/api/journal/${id}`); }
  create(payload: any) { return this.http.post<any>('/api/journal', payload); }
  reverse(id: string, payload: any) { return this.http.post<any>(`/api/journal/${id}/reverse`, payload); }
  remove(id: string) { return this.http.delete(`/api/journal/${id}`); }
  yearEndClose(date: string) { return this.http.post<any>('/api/journal/year-end-close', { date }); }
  openingBalance(payload: any) { return this.http.post<any>('/api/journal/opening-balance', payload); }
  invoicePayment(payload: any) { return this.http.post<any>('/api/journal/invoice-payment', payload); }

  trialBalance(from?: string, to?: string) { return this.http.get<any>('/api/reports/trial-balance', { params: this.range(from, to) }); }
  profitLoss(from?: string, to?: string) { return this.http.get<any>('/api/reports/profit-loss', { params: this.range(from, to) }); }
  balanceSheet(from?: string, to?: string) { return this.http.get<any>('/api/reports/balance-sheet', { params: this.range(from, to) }); }
  ledger(account: string, from?: string, to?: string) {
    let params = this.range(from, to).set('account', account);
    return this.http.get<any[]>('/api/reports/ledger', { params });
  }

  private range(from?: string, to?: string): HttpParams {
    let params = new HttpParams();
    if (from) params = params.set('from', from);
    if (to) params = params.set('to', to);
    return params;
  }
}
