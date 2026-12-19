import { Subject, of } from 'rxjs';
import { ReturnOrdersComponent } from './return-orders.component';

describe('ReturnOrdersComponent field validation', () => {
  function setup() {
    const svc = {
      create: jasmine.createSpy('create').and.returnValue(of({ id: 'r1' })),
      update: jasmine.createSpy('update'),
      list: () => of({ items: [] })
    } as any;
    const http = { get: () => of({ items: [] }) } as any;
    return { component: new ReturnOrdersComponent(svc, http), svc };
  }

  it('reports client and item errors before saving a return', () => {
    const { component, svc } = setup();
    component.form.returnDate = '';
    component.save();

    expect(component.errors['clientName']).toBeTruthy();
    expect(component.errors['returnDate']).toBeTruthy();
    expect(component.errors['item-0-productName']).toBeTruthy();
    expect(component.error).toContain('highlighted');
    expect(svc.create).not.toHaveBeenCalled();
  });

  it('flags invalid line values', () => {
    const { component, svc } = setup();
    component.form.clientName = 'Acme';
    component.form.items[0] = { productId: 'p1', productName: 'Widget', quantity: 0, rate: -1, taxPercent: 150 };
    component.save();

    expect(component.errors['item-0-quantity']).toBeTruthy();
    expect(component.errors['item-0-rate']).toBeTruthy();
    expect(component.errors['item-0-taxPercent']).toBeTruthy();
    expect(svc.create).not.toHaveBeenCalled();
  });

  it('saves a valid return order', () => {
    const { component, svc } = setup();
    component.form.clientName = 'Acme';
    component.form.items[0] = { productId: 'p1', productName: 'Widget', quantity: 2, rate: 100, taxPercent: 18 };
    component.save();

    expect(svc.create).toHaveBeenCalled();
  });

  it('blocks duplicate saves while saving', () => {
    const { component, svc } = setup();
    const pending = new Subject<any>();
    svc.create.and.returnValue(pending);
    component.form.clientName = 'Acme';
    component.form.items[0] = { productId: 'p1', productName: 'Widget', quantity: 2, rate: 100, taxPercent: 18 };
    component.save();
    component.save();

    expect(svc.create).toHaveBeenCalledTimes(1);
    expect(component.saving).toBeTrue();
    pending.next({ id: 'r1' });
    pending.complete();
    expect(component.saving).toBeFalse();
  });
});
