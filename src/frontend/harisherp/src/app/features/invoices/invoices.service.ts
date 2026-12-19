import { HttpClient } from '@angular/common/http';
import { Injectable } from '@angular/core';
import { Observable, from, map } from 'rxjs';
import { OfflineStorageService } from '../../core/offline/offline-storage.service';

@Injectable({ providedIn: 'root' })
export class InvoicesService {
  private readonly prefixes: Record<string, string> = {
    'tax-invoice': 'INV', 'proforma': 'EST', 'credit-note': 'CN',
    'bill-of-supply': 'BOS', 'composition': 'COMP', 'delivery-challan': 'DC'
  };
  constructor(private http: HttpClient, private offline: OfflineStorageService) {}
  list(page = 1, pageSize = 50, filters: { search?: string; status?: string } = {}) {
    const params: Record<string, string | number> = { page, pageSize };
    if (filters.search?.trim()) params['search'] = filters.search.trim();
    if (filters.status && filters.status !== 'all') params['status'] = filters.status;
    return this.http.get<any>('/api/bills', { params });
  }
  get(id: string) { return this.http.get<any>(`/api/bills/${id}`); }
  remove(id: string, force = false) { return this.http.delete(`/api/bills/${id}${force ? '?force=1' : ''}`); }
  private counterKey(type: string) { return `counter_${this.prefixForType(type)}`; }
  prefixForType(type: string) { return this.prefixes[type] ?? 'INV'; }
  pdfFileName(invoice: any): string {
    const number = String(invoice?.invoiceNumber ?? '').replaceAll('/', '-');
    return `${this.prefixForType(invoice?.invoiceType ?? '')}_${number}.pdf`;
  }
  async buildPdf(element: HTMLElement, invoice: any): Promise<{ blob: Blob; fileName: string }> {
    const [{ default: html2canvas }, { jsPDF }] = await Promise.all([import('html2canvas'), import('jspdf')]);
    const canvas = await html2canvas(element, { scale: 2, backgroundColor: '#ffffff', logging: false });
    if (!canvas.width || !canvas.height) throw new Error('Empty print area');
    const pdf = new jsPDF({ unit: 'pt', format: 'a4' });
    const width = pdf.internal.pageSize.getWidth();
    const pageHeight = pdf.internal.pageSize.getHeight();
    const imageHeight = canvas.height * width / canvas.width;
    const image = canvas.toDataURL('image/jpeg', 0.95);
    let offset = 0;
    do {
      pdf.addImage(image, 'JPEG', 0, offset, width, imageHeight);
      offset -= pageHeight;
    } while (offset + imageHeight > pageHeight);
    return { blob: pdf.output('blob'), fileName: this.pdfFileName(invoice) };
  }
  async downloadPdf(element: HTMLElement, invoice: any): Promise<void> {
    const { blob, fileName } = await this.buildPdf(element, invoice);
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = fileName;
    a.click();
    URL.revokeObjectURL(url);
  }
  upiQr(params: { upiId: string; name?: string; amount: number; note?: string }) {
    return this.http.get('/api/upi/qr', { params, responseType: 'blob' });
  }
  nextNumber(type: string) { return this.http.get<any>(`/api/meta/${this.counterKey(type)}`); }
  reserveNumber(type: string) { return this.http.post<any>(`/api/meta/${this.counterKey(type)}/increment`, {}); }
  getClientCredit(clientId: string) { return this.http.get<any>(`/api/clients/${clientId}/credit`); }
  applyCredit(invoiceId: string, amount: number) { return this.http.post<any>(`/api/invoices/${invoiceId}/apply-credit`, { amount }); }
  create(payload: any): Observable<any> {
    const headers = { 'Idempotency-Key': crypto.randomUUID() };
    if (!navigator.onLine) {
      return from(this.offline.enqueue({ type: 'CREATE_INVOICE', payload, headers })).pipe(map(() => ({ offline: true })));
    }
    return this.http.post<any>('/api/bills', payload, { headers });
  }
}
