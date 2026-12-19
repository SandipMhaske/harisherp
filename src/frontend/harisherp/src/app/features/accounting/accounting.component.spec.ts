import { Subject } from 'rxjs';
import { AccountingComponent } from './accounting.component';

describe('AccountingComponent busy guards', () => {
  function setup() {
    const svc = {
      openingBalance: jasmine.createSpy('openingBalance'),
      invoicePayment: jasmine.createSpy('invoicePayment'),
      reverse: jasmine.createSpy('reverse'),
      remove: jasmine.createSpy('remove'),
      yearEndClose: jasmine.createSpy('yearEndClose'),
      create: jasmine.createSpy('create'),
      list: jasmine.createSpy('list')
    } as any;
    return { component: new AccountingComponent(svc), svc };
  }

  it('blocks duplicate opening balance posts while in flight', () => {
    const { component, svc } = setup();
    const pending = new Subject<any>();
    svc.openingBalance.and.returnValue(pending);
    component.opening.lines = [
      { account: '1000', debit: 100, credit: 0 },
      { account: '3000', debit: 0, credit: 100 }
    ];
    component.postOpening();
    component.postOpening();

    expect(svc.openingBalance).toHaveBeenCalledTimes(1);
    expect(component.busy).toBeTrue();
    pending.error({ error: { error: 'Failed' } });
    expect(component.busy).toBeFalse();
  });

  it('blocks duplicate year-end closes while in flight', () => {
    spyOn(window, 'confirm').and.returnValue(true);
    const { component, svc } = setup();
    const pending = new Subject<any>();
    svc.yearEndClose.and.returnValue(pending);
    component.yearEndClose();
    component.yearEndClose();

    expect(svc.yearEndClose).toHaveBeenCalledTimes(1);
    expect(component.busy).toBeTrue();
    pending.error({ error: { error: 'Failed' } });
    expect(component.busy).toBeFalse();
  });
});
