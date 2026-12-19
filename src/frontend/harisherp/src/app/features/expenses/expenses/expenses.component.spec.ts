import { ExpensesComponent } from './expenses.component';

describe('ExpensesComponent field validation', () => {
  function setup() {
    const svc = { create: jasmine.createSpy('create') } as any;
    return { component: new ExpensesComponent(svc), svc };
  }

  it('reports description and amount errors before calling the API', () => {
    const { component, svc } = setup();
    component.create();

    expect(component.errors['description']).toBeTruthy();
    expect(component.errors['amount']).toBeTruthy();
    expect(component.error).toContain('highlighted');
    expect(svc.create).not.toHaveBeenCalled();
  });

  it('flags negative GST values as field errors', () => {
    const { component, svc } = setup();
    component.form.description = 'Transport';
    component.form.amount = 100;
    component.form.gstAmount = -5;
    component.form.gstPercent = 150;
    component.create();

    expect(component.errors['gstAmount']).toBeTruthy();
    expect(component.errors['gstPercent']).toBeTruthy();
    expect(svc.create).not.toHaveBeenCalled();
  });
});
