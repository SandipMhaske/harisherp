import { HttpClient } from '@angular/common/http';
import { Injectable } from '@angular/core';
@Injectable({ providedIn: 'root' })
export class ReportsService {
  constructor(private http: HttpClient) {}
  dashboard() { return this.http.get<any>('/api/reports/dashboard'); }
  gstr1(from?: string, to?: string) { return this.http.get<any>(`/api/reports/gstr1${from||to?`?from=${from}&to=${to}`:''}`); }
  payrollRegister(from?: string, to?: string) { return this.http.get<any>(`/api/payroll-reports/register${from||to?`?from=${from}&to=${to}`:''}`); }
  payrollDepartments(from?: string, to?: string) { return this.http.get<any>(`/api/payroll-reports/departments${from||to?`?from=${from}&to=${to}`:''}`); }
  payrollSummary(year?: number) { return this.http.get<any>(`/api/payroll-reports/summary${year?'?year='+year:''}`); }
  payrollPayments(month?: string) { return this.http.get<any>(`/api/payroll-reports/payments${month?'?month='+month:''}`); }
  payrollAudit(from?: string, to?: string, resource?: string) {
    const params = [from && `from=${from}`, to && `to=${to}`, resource && `resource=${encodeURIComponent(resource)}`].filter(Boolean);
    return this.http.get<any>(`/api/payroll-reports/audit${params.length?'?'+params.join('&'):''}`);
  }
}
