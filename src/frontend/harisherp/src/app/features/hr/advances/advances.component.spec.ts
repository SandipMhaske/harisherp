import { of, Subject } from 'rxjs';
import { AdvancesComponent } from './advances.component';

describe('AdvancesComponent saving guards', () => {
  function setup() {
    const svc = {
      advances: jasmine.createSpy('advances').and.returnValue(of([])),
      employees: jasmine.createSpy('employees').and.returnValue(of([])),
      createAdvance: jasmine.createSpy('createAdvance'),
      updateAdvance: jasmine.createSpy('updateAdvance'),
      repayAdvance: jasmine.createSpy('repayAdvance'),
      deleteAdvance: jasmine.createSpy('deleteAdvance')
    } as any;
    return { component: new AdvancesComponent(svc), svc };
  }

  it('blocks duplicate advances while saving', () => {
    const { component, svc } = setup();
    const pending = new Subject<any>();
    svc.createAdvance.and.returnValue(pending);
    component.form = { employeeId: 'emp-1', amount: 500, date: '2026-12-17', status: 'pending' };
    component.create();
    component.create();

    expect(svc.createAdvance).toHaveBeenCalledTimes(1);
    expect(component.saving).toBeTrue();
    pending.error({ error: { error: 'Failed' } });
    expect(component.saving).toBeFalse();
  });

  it('rejects repayment above outstanding and blocks duplicate submissions', () => {
    const { component, svc } = setup();
    const pending = new Subject<any>();
    svc.repayAdvance.and.returnValue(pending);
    const advance = { id: 'adv-1', employeeId: 'emp-1', amount: 500, repaidAmount: 100 };
    component.startRepay(advance);
    component.repayment.amount = 600;
    component.saveRepayment();
    expect(svc.repayAdvance).not.toHaveBeenCalled();

    component.repayment.amount = 200;
    component.saveRepayment();
    component.saveRepayment();
    expect(svc.repayAdvance).toHaveBeenCalledTimes(1);
    expect(component.saving).toBeTrue();
    pending.next({ outstanding: 200 });
    expect(component.saving).toBeFalse();
  });
});
