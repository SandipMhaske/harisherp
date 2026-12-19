import { PrintPreviewComponent } from './print-preview.component';

describe('PrintPreviewComponent', () => {
  function setup(id: string | null) {
    const route = { snapshot: { queryParamMap: { get: () => id } } } as any;
    const router = { navigate: jasmine.createSpy('navigate').and.resolveTo(true) } as any;
    return { component: new PrintPreviewComponent(route, router), router };
  }

  it('forwards a document id to the invoice print renderer', () => {
    const { component, router } = setup('inv-1');
    component.ngOnInit();
    expect(router.navigate).toHaveBeenCalledWith(['/invoices/print'], { queryParams: { id: 'inv-1' } });
  });

  it('stays on the empty state when no document id is given', () => {
    const { component, router } = setup(null);
    component.ngOnInit();
    expect(router.navigate).not.toHaveBeenCalled();
  });
});
