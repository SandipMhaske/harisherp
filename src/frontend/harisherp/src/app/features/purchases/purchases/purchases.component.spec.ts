import { Subject, of } from 'rxjs';
import { PurchasesComponent } from './purchases.component';

describe('PurchasesComponent field validation', () => {
  function setup() {
    const svc = {
      create: jasmine.createSpy('create'),
      addPayment: jasmine.createSpy('addPayment'),
      list: jasmine.createSpy('list').and.returnValue(of({ items: [], totalCount: 0, pageSize: 50 }))
    } as any;
    return { component: new PurchasesComponent(svc), svc };
  }

  it('reports supplier and item errors before saving a purchase', () => {
    const { component, svc } = setup();
    component.create();

    expect(component.errors['supplierName']).toBeTruthy();
    expect(component.errors['item-0-name']).toBeTruthy();
    expect(component.error).toContain('highlighted');
    expect(svc.create).not.toHaveBeenCalled();
  });

  it('flags a missing payment amount as a field error', () => {
    const { component, svc } = setup();
    component.selectedId = 'p1';
    component.amount = 0;
    component.save();

    expect(component.errors['amount']).toBeTruthy();
    expect(svc.addPayment).not.toHaveBeenCalled();
  });

  it('blocks duplicate payment saves while saving', () => {
    const { component, svc } = setup();
    const pending = new Subject<any>();
    svc.addPayment.and.returnValue(pending);
    component.selectedId = 'p1';
    component.amount = 100;
    component.save();
    component.save();

    expect(svc.addPayment).toHaveBeenCalledTimes(1);
    expect(component.saving).toBeTrue();
    pending.next({});
    pending.complete();
    expect(component.saving).toBeFalse();
  });
});
