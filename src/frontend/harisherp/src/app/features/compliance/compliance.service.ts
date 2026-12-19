import { HttpClient } from '@angular/common/http';
import { Injectable } from '@angular/core';

@Injectable({ providedIn: 'root' })
export class ComplianceService {
  constructor(private http: HttpClient) {}

  matchGstr2b(payload: any) {
    return this.http.post<any>('/api/reports/gstr2b/match', payload);
  }

  gstr1Json(from?: string, to?: string) {
    return this.http.get<any>(`/api/reports/gstr1/json${this.range(from, to)}`);
  }

  gstr1Hsn(from?: string, to?: string) {
    return this.http.get<any>(`/api/reports/gstr1/hsn${this.range(from, to)}`);
  }

  gstr3b(from?: string, to?: string) {
    return this.http.get<any>(`/api/reports/gstr3b${this.range(from, to)}`);
  }

  gstr9(fy?: string) {
    return this.http.get<any>(`/api/reports/gstr9${fy ? `?fy=${encodeURIComponent(fy)}` : ''}`);
  }

  private range(from?: string, to?: string): string {
    const params = [from && `from=${from}`, to && `to=${to}`].filter(Boolean);
    return params.length ? `?${params.join('&')}` : '';
  }

  itr4(payload: any) {
    return this.http.post<any>('/api/tax/income/itr4-field-map', payload);
  }

  parseBankStatement(csv: string) {
    return this.http.post<any>('/api/tax/income/bank-statement', { csv });
  }
}
