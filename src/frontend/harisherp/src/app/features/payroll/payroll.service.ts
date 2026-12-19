import { HttpClient, HttpHeaders } from '@angular/common/http';
import { Injectable } from '@angular/core';

@Injectable({ providedIn: 'root' })
export class PayrollService {
  constructor(private http: HttpClient) {}

  private idem(): { headers: HttpHeaders } {
    return { headers: new HttpHeaders({ 'Idempotency-Key': crypto.randomUUID() }) };
  }

  periods() { return this.http.get<any[]>('/api/payroll-periods'); }
  createPeriod(payload: any) { return this.http.post<any>('/api/payroll-periods', payload); }
  updatePeriod(id: string, payload: any) { return this.http.put<any>(`/api/payroll-periods/${id}`, payload); }
  deletePeriod(id: string) { return this.http.delete(`/api/payroll-periods/${id}`); }

  runs(periodId?: string) { return this.http.get<any[]>(`/api/payroll-runs${periodId ? '?periodId=' + periodId : ''}`); }
  createRun(payload: any) { return this.http.post<any>('/api/payroll-runs', payload, this.idem()); }
  submitRun(id: string) { return this.http.post<any>(`/api/payroll-runs/${id}/submit`, {}, this.idem()); }
  approveRun(id: string) { return this.http.post<any>(`/api/payroll-runs/${id}/approve`, {}, this.idem()); }
  rejectRun(id: string) { return this.http.post<any>(`/api/payroll-runs/${id}/reject`, {}, this.idem()); }
  finalizeRun(id: string) { return this.http.post<any>(`/api/payroll-runs/${id}/finalize`, {}, this.idem()); }
  deleteRun(id: string) { return this.http.delete(`/api/payroll-runs/${id}`); }

  payslips(runId?: string) { return this.http.get<any[]>(`/api/payslips${runId ? '?runId=' + runId : ''}`); }
  generatePayslips(runId: string) { return this.http.post<any[]>(`/api/payslips/generate/${runId}`, {}, this.idem()); }

  salaryPayments() { return this.http.get<any[]>('/api/salary-payments'); }
  createSalaryPayment(payload: any) { return this.http.post<any>('/api/salary-payments', payload, this.idem()); }
  updateSalaryPayment(id: string, status: string) { return this.http.put<any>(`/api/salary-payments/${id}`, { status }, this.idem()); }
  deleteSalaryPayment(id: string) { return this.http.delete(`/api/salary-payments/${id}`); }

  settlements() { return this.http.get<any[]>('/api/payroll-settlements'); }
  createSettlement(payload: any) { return this.http.post<any>('/api/payroll-settlements', payload, this.idem()); }
  updateSettlement(id: string, payload: any) { return this.http.put<any>(`/api/payroll-settlements/${id}`, payload, this.idem()); }
  deleteSettlement(id: string) { return this.http.delete(`/api/payroll-settlements/${id}`); }

  salaryComponents() { return this.http.get<any[]>('/api/salary-components'); }
  createSalaryComponent(payload: any) { return this.http.post<any>('/api/salary-components', payload); }
  updateSalaryComponent(id: string, payload: any) { return this.http.put<any>(`/api/salary-components/${id}`, payload); }
  deleteSalaryComponent(id: string) { return this.http.delete(`/api/salary-components/${id}`); }

  salaryStructures() { return this.http.get<any[]>('/api/salary-structures'); }
  createSalaryStructure(payload: any) { return this.http.post<any>('/api/salary-structures', payload); }
  updateSalaryStructure(id: string, payload: any) { return this.http.put<any>(`/api/salary-structures/${id}`, payload); }
  deleteSalaryStructure(id: string) { return this.http.delete(`/api/salary-structures/${id}`); }

  statutoryRules() { return this.http.get<any[]>('/api/statutory-rules'); }
  createStatutoryRule(payload: any) { return this.http.post<any>('/api/statutory-rules', payload); }
  updateStatutoryRule(id: string, payload: any) { return this.http.put<any>(`/api/statutory-rules/${id}`, payload); }
  deleteStatutoryRule(id: string) { return this.http.delete(`/api/statutory-rules/${id}`); }
}
