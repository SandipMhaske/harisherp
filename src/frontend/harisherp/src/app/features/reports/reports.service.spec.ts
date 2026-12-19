import { of } from 'rxjs';
import { ReportsService } from './reports.service';

describe('ReportsService payroll endpoints', () => {
  function setup() {
    const get = jasmine.createSpy('get').and.returnValue(of({ rows: [] }));
    return { svc: new ReportsService({ get } as any), get };
  }

  it('loads register and department reports by month range', () => {
    const { svc, get } = setup();
    svc.payrollRegister('2026-09', '2026-10').subscribe();
    svc.payrollDepartments('2026-09', '2026-10').subscribe();
    expect(get).toHaveBeenCalledWith('/api/payroll-reports/register?from=2026-09&to=2026-10');
    expect(get).toHaveBeenCalledWith('/api/payroll-reports/departments?from=2026-09&to=2026-10');
  });

  it('loads summary, payments and filtered audit', () => {
    const { svc, get } = setup();
    svc.payrollSummary(2026).subscribe();
    svc.payrollPayments('2026-10').subscribe();
    svc.payrollAudit('2026-10-01', '2026-10-31', 'payroll-runs').subscribe();
    expect(get).toHaveBeenCalledWith('/api/payroll-reports/summary?year=2026');
    expect(get).toHaveBeenCalledWith('/api/payroll-reports/payments?month=2026-10');
    expect(get).toHaveBeenCalledWith('/api/payroll-reports/audit?from=2026-10-01&to=2026-10-31&resource=payroll-runs');
  });
});
