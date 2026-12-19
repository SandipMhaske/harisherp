import { FormBuilder } from '@angular/forms';
import { Subject, of } from 'rxjs';
import { ReceiptsComponent } from './receipts.component';

describe('ReceiptsComponent field validation', () => {
  function setup() {
    const facade = {
      create: jasmine.createSpy('create').and.returnValue(of({ id: 'r1' })),
      bills: () => of([]),
      receipts$: of({ items: [], totalCount: 0, page: 1, pageSize: 50 }),
      load: () => {}
    } as any;
    return { component: new ReceiptsComponent(facade, new FormBuilder()), facade };
  }

  it('shows field errors and does not submit an invalid receipt', () => {
    const { component, facade } = setup();
    component.form.patchValue({ clientName: '', amount: 0 });
    component.submit();

    expect(component.error).toContain('highlighted');
    expect(component.showError('clientName')).toBeTrue();
    expect(component.showError('amount')).toBeTrue();
    expect(facade.create).not.toHaveBeenCalled();
  });

  it('submits a valid receipt', () => {
    const { component, facade } = setup();
    component.form.patchValue({ clientName: 'Acme', amount: 250 });
    component.submit();

    expect(facade.create).toHaveBeenCalledWith(jasmine.objectContaining({ clientName: 'Acme', amount: 250 }));
  });

  it('blocks duplicate submit while saving', () => {
    const { component, facade } = setup();
    const pending = new Subject<any>();
    facade.create.and.returnValue(pending);
    component.form.patchValue({ clientName: 'Acme', amount: 250 });
    component.submit();
    component.submit();

    expect(facade.create).toHaveBeenCalledTimes(1);
    expect(component.saving).toBeTrue();
    pending.error({ error: { error: 'Failed' } });
    expect(component.saving).toBeFalse();
  });
});
