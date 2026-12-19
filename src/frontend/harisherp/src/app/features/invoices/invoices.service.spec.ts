import { of } from 'rxjs';
import { InvoicesService } from './invoices.service';

describe('InvoicesService client credit', () => {
  function setup() {
    const get = jasmine.createSpy('get').and.returnValue(of({ available: 10 }));
    const post = jasmine.createSpy('post').and.returnValue(of({ amountApplied: 10 }));
    return { svc: new InvoicesService({ get, post } as any, {} as any), get, post };
  }

  it('loads credit by client id', () => {
    const { svc, get } = setup();
    svc.getClientCredit('client-1').subscribe();
    expect(get).toHaveBeenCalledWith('/api/clients/client-1/credit');
  });

  it('applies credit without offline queueing', () => {
    const { svc, post } = setup();
    svc.applyCredit('bill-1', 25).subscribe();
    expect(post).toHaveBeenCalledWith('/api/invoices/bill-1/apply-credit', { amount: 25 });
  });
});

describe('InvoicesService numbering and PDF filename', () => {
  function setup() {
    const get = jasmine.createSpy('get').and.returnValue(of({ next: '' }));
    return { svc: new InvoicesService({ get } as any, {} as any), get };
  }

  it('uses the COMP counter for composition invoices', () => {
    const { svc, get } = setup();
    svc.nextNumber('composition').subscribe();
    expect(get).toHaveBeenCalledWith('/api/meta/counter_COMP');
  });

  it('falls back to INV for an unknown invoice type', () => {
    const { svc } = setup();
    expect(svc.prefixForType('mystery')).toBe('INV');
  });

  it('builds the PDF filename from type and sanitised invoice number', () => {
    const { svc } = setup();
    expect(svc.pdfFileName({ invoiceType: 'composition', invoiceNumber: 'COMP/2026-27/0001' }))
      .toBe('COMP_COMP-2026-27-0001.pdf');
  });
});
