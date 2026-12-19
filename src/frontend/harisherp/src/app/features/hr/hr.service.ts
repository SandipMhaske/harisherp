import { HttpClient } from '@angular/common/http';
import { Injectable } from '@angular/core';

@Injectable({ providedIn: 'root' })
export class HrService {
  constructor(private http: HttpClient) {}

  employees() { return this.http.get<any[]>('/api/employees'); }
  createEmployee(payload: any) { return this.http.post<any>('/api/employees', payload); }
  deleteEmployee(id: string) { return this.http.delete(`/api/employees/${id}`); }

  departments() { return this.http.get<any[]>('/api/departments'); }
  createDepartment(payload: any) { return this.http.post<any>('/api/departments', payload); }
  deleteDepartment(id: string) { return this.http.delete(`/api/departments/${id}`); }

  designations() { return this.http.get<any[]>('/api/designations'); }
  createDesignation(payload: any) { return this.http.post<any>('/api/designations', payload); }
  deleteDesignation(id: string) { return this.http.delete(`/api/designations/${id}`); }

  shifts() { return this.http.get<any[]>('/api/shifts'); }
  holidays() { return this.http.get<any[]>('/api/holidays'); }

  attendance(employeeId?: string, from?: string, to?: string) {
    const q: string[] = [];
    if (employeeId) q.push(`employeeId=${employeeId}`);
    if (from) q.push(`from=${from}`);
    if (to) q.push(`to=${to}`);
    return this.http.get<any[]>(`/api/attendance${q.length ? '?' + q.join('&') : ''}`);
  }
  markAttendance(payload: any) { return this.http.post<any>('/api/attendance', payload); }
  bulkAttendance(rows: any[]) { return this.http.post<any>('/api/attendance/bulk', rows); }

  leaveRequests() { return this.http.get<any[]>('/api/leave-requests'); }
  createLeaveRequest(payload: any) { return this.http.post<any>('/api/leave-requests', payload); }
  updateLeaveRequest(id: string, payload: any) { return this.http.put<any>(`/api/leave-requests/${id}`, payload); }
  deleteLeaveRequest(id: string) { return this.http.delete(`/api/leave-requests/${id}`); }

  leaveTypes() { return this.http.get<any[]>('/api/leave-types'); }
  createLeaveType(payload: any) { return this.http.post<any>('/api/leave-types', payload); }
  deleteLeaveType(id: string) { return this.http.delete(`/api/leave-types/${id}`); }

  leaveBalances(year?: number) { return this.http.get<any[]>(`/api/leave-balances${year ? '?year=' + year : ''}`); }
  createLeaveBalance(payload: any) { return this.http.post<any>('/api/leave-balances', payload); }
  updateLeaveBalance(id: string, payload: any) { return this.http.put<any>(`/api/leave-balances/${id}`, payload); }
  deleteLeaveBalance(id: string) { return this.http.delete(`/api/leave-balances/${id}`); }

  advances() { return this.http.get<any[]>('/api/advances'); }
  createAdvance(payload: any) { return this.http.post<any>('/api/advances', payload); }
  updateAdvance(id: string, payload: any) { return this.http.put<any>(`/api/advances/${id}`, payload); }
  repayAdvance(id: string, payload: any) { return this.http.post<any>(`/api/advances/${id}/repayments`, payload); }
  deleteAdvance(id: string) { return this.http.delete(`/api/advances/${id}`); }

  attendanceLocks() { return this.http.get<any[]>('/api/attendance-locks'); }
  createAttendanceLock(payload: any) { return this.http.post<any>('/api/attendance-locks', payload); }
  deleteAttendanceLock(id: string) { return this.http.delete(`/api/attendance-locks/${id}`); }

  salaryPayments() { return this.http.get<any[]>('/api/salary-payments'); }
}
