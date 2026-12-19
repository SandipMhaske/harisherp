import { of } from 'rxjs';
import { InvoicePrintComponent } from './invoice-print.component';

describe('InvoicePrintComponent', () => {
  it('loads the invoice from the query id when history state is missing', () => {
    const invoice = { id: 'inv-1', invoiceNumber: 'INV-1', clientId: 'client-1', items: [] };
    const svc = { get: jasmine.createSpy('get').and.returnValue(of(invoice)), upiQr: jasmine.createSpy('upiQr') } as any;
    const clients = { get: jasmine.createSpy('get').and.returnValue(of({ phone: '9999999999' })) } as any;
    const settings = { getProfile: () => of({ businessName: 'Test', upiId: '' }) } as any;
    const route = { snapshot: { queryParamMap: { get: (k: string) => k === 'id' ? 'inv-1' : null } } } as any;

    const component = new InvoicePrintComponent(svc, clients, settings, route);
    component.invoice = null;
    component.ngOnInit();

    expect(svc.get).toHaveBeenCalledWith('inv-1');
    expect(component.invoice).toEqual(invoice);
    expect(clients.get).toHaveBeenCalledWith('client-1');
    expect(component.client.phone).toBe('9999999999');
  });
});
