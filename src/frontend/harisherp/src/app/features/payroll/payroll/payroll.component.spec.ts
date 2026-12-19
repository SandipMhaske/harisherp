import { PayrollComponent } from './payroll.component';

describe('PayrollComponent field validation', () => {
  function setup() {
    const payroll = {
      createPeriod: jasmine.createSpy('createPeriod'),
      createRun: jasmine.createSpy('createRun'),
      createSalaryPayment: jasmine.createSpy('createSalaryPayment'),
      createSettlement: jasmine.createSpy('createSettlement')
    } as any;
    return { component: new PayrollComponent(payroll, {} as any), payroll };
  }

  it('reports invalid year and month before creating a period', () => {
    const { component, payroll } = setup();
    component.periodForm.year = 1999;
    component.periodForm.month = 13;
    component.createPeriod();

    expect(component.errors['year']).toBeTruthy();
    expect(component.errors['month']).toBeTruthy();
    expect(component.error).toContain('highlighted');
    expect(payroll.createPeriod).not.toHaveBeenCalled();
  });

  it('reports employee, amount and date errors before recording a payment', () => {
    const { component, payroll } = setup();
    component.paymentForm.amount = 0;
    component.paymentForm.date = '';
    component.createPayment();

    expect(component.errors['paymentEmployeeId']).toBeTruthy();
    expect(component.errors['paymentAmount']).toBeTruthy();
    expect(component.errors['paymentDate']).toBeTruthy();
    expect(payroll.createSalaryPayment).not.toHaveBeenCalled();
  });

  it('reports settlement errors before saving', () => {
    const { component, payroll } = setup();
    component.settlementForm.amount = -1;
    component.settlementForm.separationDate = '';
    component.createSettlement();

    expect(component.errors['settlementEmployeeId']).toBeTruthy();
    expect(component.errors['settlementAmount']).toBeTruthy();
    expect(component.errors['separationDate']).toBeTruthy();
    expect(payroll.createSettlement).not.toHaveBeenCalled();
  });
});
