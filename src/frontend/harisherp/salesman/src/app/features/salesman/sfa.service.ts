import { HttpClient } from '@angular/common/http';
import { Injectable } from '@angular/core';

@Injectable({ providedIn: 'root' })
export class SfaService {
  constructor(private http: HttpClient) {}
  config() { return this.http.get<any>('/api/v1/tenant/sfa/config'); }
  saveConfig(body: any) { return this.http.put<any>('/api/v1/tenant/sfa/config', body); }
  assignments() { return this.http.get<any[]>('/api/v1/sfa/assignments'); }
  saveAssignment(body: any) { return this.http.post<any>('/api/v1/sfa/assignments', body); }
  territories() { return this.http.get<any[]>('/api/v1/sfa/territories'); }
  saveTerritory(body: any) { return this.http.post<any>('/api/v1/sfa/territories', body); }
  routes() { return this.http.get<any[]>('/api/v1/sfa/routes'); }
  saveRoute(body: any) { return this.http.post<any>('/api/v1/sfa/routes', body); }
  assignCustomer(body: any) { return this.http.post<any>('/api/v1/sfa/customer-assignments', body); }
  myProfile() { return this.http.get<any>('/api/v1/sfa/my/profile'); }
  myDashboard() { return this.http.get<any>('/api/v1/sfa/my/dashboard'); }
  myCustomers(q = '') { return this.http.get<any[]>('/api/v1/sfa/my/customers' + (q ? '?q=' + encodeURIComponent(q) : '')); }
  myOrders() { return this.http.get<any[]>('/api/v1/sfa/my/orders'); }
  myOutstanding() { return this.http.get<any[]>('/api/v1/sfa/my/outstanding'); }
  myProducts(q = '') { return this.http.get<any[]>('/api/v1/sfa/my/products' + (q ? '?q=' + encodeURIComponent(q) : '')); }
  createOrder(body: any) { return this.http.post<any>('/api/v1/sfa/orders', body); }
  myVisits(from?: string, to?: string) {
    const p = new URLSearchParams();
    if (from) p.set('from', from);
    if (to) p.set('to', to);
    const s = p.toString();
    return this.http.get<any[]>('/api/v1/sfa/my/visits' + (s ? '?' + s : ''));
  }
  planVisit(body: any) { return this.http.post<any>('/api/v1/sfa/visits/plan', body); }
  checkIn(visitId: string, lat?: string, lng?: string) { return this.http.post<any>('/api/v1/sfa/visits/check-in', { visitId, lat, lng }); }
  checkOut(visitId: string, body: any) { return this.http.post<any>('/api/v1/sfa/visits/check-out', { visitId, ...body }); }
  createLead(body: any) { return this.http.post<any>('/api/v1/sfa/leads', body); }
  leads(status = '') { return this.http.get<any[]>('/api/v1/sfa/leads' + (status ? '?status=' + encodeURIComponent(status) : '')); }
  approveLead(id: string) { return this.http.post<any>('/api/v1/sfa/leads/' + id + '/approve', {}); }
  rejectLead(id: string, reason = '') { return this.http.post<any>('/api/v1/sfa/leads/' + id + '/reject', { reason }); }
  registerDevice(deviceId: string, deviceName: string) { return this.http.post<any>('/api/v1/sfa/devices/register', { deviceId, deviceName }); }
  devices() { return this.http.get<any[]>('/api/v1/sfa/devices'); }
  revokeDevice(id: string) { return this.http.post<any>('/api/v1/sfa/devices/' + id + '/revoke', {}); }
  managerDashboard() { return this.http.get<any[]>('/api/v1/sfa/manager/dashboard'); }
  approveOrder(id: string) { return this.http.post<any>('/api/v1/sfa/orders/' + id + '/approve', {}); }
  rejectOrder(id: string, reason='') { return this.http.post<any>('/api/v1/sfa/orders/' + id + '/reject', { reason }); }
  myExpenses() { return this.http.get<any[]>('/api/v1/sfa/my/expenses'); }
  createExpense(body: any) { return this.http.post<any>('/api/v1/sfa/expenses', body); }
  myReturns() { return this.http.get<any[]>('/api/v1/sfa/my/returns'); }
  createReturn(body: any) { return this.http.post<any>('/api/v1/sfa/returns', body); }
  attendanceToday() { return this.http.get<any>('/api/v1/sfa/attendance/today'); }
  attendanceStart(body: any) { return this.http.post<any>('/api/v1/sfa/attendance/start', body); }
  attendanceEnd(body: any) { return this.http.post<any>('/api/v1/sfa/attendance/end', body); }
  myTargets() { return this.http.get<any[]>('/api/v1/sfa/my/targets'); }
  saveTarget(body: any) { return this.http.post<any>('/api/v1/sfa/targets', body); }
  saveCustomerGeo(id: string, body: any) { return this.http.post<any>('/api/v1/sfa/customers/' + id + '/geo', body); }
  myIssues() { return this.http.get<any[]>('/api/v1/sfa/my/issues'); }
  createIssue(body: any) { return this.http.post<any>('/api/v1/sfa/issues', body); }
  syncPush(deviceId: string, operations: any[]) { return this.http.post<any[]>('/api/v1/sfa/sync/push', { deviceId, operations }); }
}
