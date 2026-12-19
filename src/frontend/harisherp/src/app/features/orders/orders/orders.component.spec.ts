import { OrdersComponent } from './orders.component';

describe('OrdersComponent field validation', () => {
  function setup() {
    const svc = { create: jasmine.createSpy('create') } as any;
    return { component: new OrdersComponent(svc, {} as any), svc };
  }

  it('reports client, date and item errors before calling the API', () => {
    const { component, svc } = setup();
    component.form.orderDate = '';
    component.create();

    expect(component.errors['clientName']).toBeTruthy();
    expect(component.errors['orderDate']).toBeTruthy();
    expect(component.errors['item-0-productName']).toBeTruthy();
    expect(component.error).toContain('highlighted');
    expect(svc.create).not.toHaveBeenCalled();
  });

  it('validates line values and blocks an invalid order', () => {
    const { component, svc } = setup();
    component.form.clientName = 'Acme';
    component.form.items[0] = { productId: 'p1', productName: 'Widget', quantity: 0, rate: -1, taxPercent: 150 };
    component.create();

    expect(component.errors['item-0-quantity']).toBeTruthy();
    expect(component.errors['item-0-rate']).toBeTruthy();
    expect(component.errors['item-0-taxPercent']).toBeTruthy();
    expect(svc.create).not.toHaveBeenCalled();
  });
});
