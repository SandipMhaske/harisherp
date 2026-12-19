import { Subject } from 'rxjs';
import { InvoiceCreateComponent } from './invoice-create.component';

describe('InvoiceCreateComponent field validation', () => {
  function setup() {
    const svc = {
      reserveNumber: jasmine.createSpy('reserveNumber'),
      create: jasmine.createSpy('create')
    } as any;
    const component = new InvoiceCreateComponent(svc, {} as any, {} as any, {} as any, {} as any, {} as any);
    return { component, svc };
  }

  it('reports a missing client as a field error without calling the API', () => {
    const { component, svc } = setup();
    component.submit();

    expect(component.errors['clientName']).toBe('Client name is required.');
    expect(component.error).toContain('highlighted');
    expect(svc.reserveNumber).not.toHaveBeenCalled();
    expect(svc.create).not.toHaveBeenCalled();
  });

  it('requires an original invoice reference on credit notes and validates line values', () => {
    const { component, svc } = setup();
    component.clientName = 'Acme';
    component.invoiceType = 'credit-note';
    component.items[0] = { productId: 'p1', quantity: 0, rate: -1, taxPercent: 150 };
    component.submit();

    expect(component.errors['originalInvoiceRef']).toBeTruthy();
    expect(component.errors['item-0-quantity']).toBeTruthy();
    expect(component.errors['item-0-rate']).toBeTruthy();
    expect(component.errors['item-0-taxPercent']).toBeTruthy();
    expect(svc.reserveNumber).not.toHaveBeenCalled();
  });

  it('blocks duplicate submit while a save is in flight', () => {
    spyOnProperty(navigator, 'onLine', 'get').and.returnValue(true);
    const pending = new Subject<any>();
    const { component, svc } = setup();
    svc.reserveNumber.and.returnValue(pending);
    component.clientName = 'Acme';
    component.items[0] = { productId: 'p1', quantity: 1, rate: 100, taxPercent: 18 };
    component.submit();
    component.submit();

    expect(svc.reserveNumber).toHaveBeenCalledTimes(1);
    expect(component.saving).toBeTrue();
  });
});
