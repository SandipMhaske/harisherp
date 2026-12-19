import { Component, ElementRef, Input, OnInit, ViewChild } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { CommonModule } from '@angular/common';
import { firstValueFrom } from 'rxjs';
import { InvoicesService } from '../../invoices/invoices.service';
import { ClientsService } from '../../clients/clients.service';
import { SettingsService } from '../../settings/settings.service';
import { ensureToken, findOrCreateFolder, uploadPDF } from '../../../core/google-drive';
import { whatsappUrl } from '../../../core/share/whatsapp';
import { AttachmentsComponent } from '../../../core/attachments/attachments.component';
import { numberToWords } from './amount-in-words';

const NO_GST_TYPES = ['bill-of-supply', 'composition', 'delivery-challan'];

@Component({
  selector: 'app-invoice-print',
  standalone: true,
  imports: [CommonModule, AttachmentsComponent],
  templateUrl: './invoice-print.component.html',
  styleUrl: './invoice-print.component.css'
})
export class InvoicePrintComponent implements OnInit {
  @Input() invoice: any = (history.state as any)?.invoice ?? null;
  @ViewChild('printArea') printArea?: ElementRef<HTMLElement>;
  busy = false;
  error = '';
  profile: any = null;
  qrUrl = '';
  driveBusy = false;
  driveMessage = '';
  driveLink = '';
  client: any = null;

  constructor(private svc: InvoicesService, private clients: ClientsService,
              private settings: SettingsService, private route: ActivatedRoute) {}

  get title(): string {
    switch (this.invoice?.invoiceType) {
      case 'proforma': return 'PROFORMA INVOICE';
      case 'bill-of-supply':
      case 'composition': return 'BILL OF SUPPLY';
      case 'credit-note': return 'CREDIT NOTE';
      case 'delivery-challan': return 'DELIVERY CHALLAN';
      default: return 'TAX INVOICE';
    }
  }

  get isCreditNote(): boolean { return this.invoice?.invoiceType === 'credit-note'; }
  get amountInWords(): string { return numberToWords(Number(this.invoice?.total ?? 0)); }
  get isInterstate(): boolean { return !!this.invoice?.isInterstate; }
  get taxBreakdown(): { rate: number; cgst: number; sgst: number; igst: number }[] {
    const groups = new Map<number, number>();
    for (const it of this.invoice?.items ?? []) {
      const rate = Number(it.taxPercent ?? 0);
      if (rate <= 0) continue;
      groups.set(rate, (groups.get(rate) ?? 0) + Number(it.tax ?? 0));
    }
    return [...groups.entries()].sort((a, b) => a[0] - b[0]).map(([rate, tax]) => ({
      rate,
      cgst: this.isInterstate ? 0 : tax / 2,
      sgst: this.isInterstate ? 0 : tax / 2,
      igst: this.isInterstate ? tax : 0
    }));
  }
  get supplierAddressLine(): string {
    const p = this.profile;
    return p ? [p.address, p.city, p.pin, p.state, p.country].filter(Boolean).join(', ') : '';
  }
  get clientAddressLine(): string {
    const c = this.client;
    return c ? [c.address, c.city, c.pin, c.state].filter(Boolean).join(', ') : '';
  }
  get showGST(): boolean { return !NO_GST_TYPES.includes(this.invoice?.invoiceType); }
  // A tax invoice/credit note is only valid once the supplier GSTIN is configured.
  get missingSupplierGstin(): boolean {
    return !!this.profile && this.showGST && this.invoice?.invoiceType !== 'proforma' && !this.profile.gstin;
  }
  get recipientGstin(): string { return this.invoice?.clientGstin || this.client?.gstin || ''; }

  ngOnInit(): void {
    this.settings.getProfile().subscribe({
      next: p => { this.profile = p; this.loadQr(); },
      error: () => { /* QR is optional */ }
    });
    if (this.invoice) { this.loadClient(); return; }
    const id = this.route.snapshot.queryParamMap.get('id');
    if (!id) return;
    this.svc.get(id).subscribe({
      next: inv => { this.invoice = inv; this.loadClient(); this.loadQr(); },
      error: () => { this.error = 'Could not load this invoice.'; }
    });
  }

  private loadClient(): void {
    if (!this.invoice?.clientId) return;
    this.clients.get(this.invoice.clientId).subscribe({
      next: c => this.client = c,
      error: () => { /* phone is optional */ }
    });
  }

  print(): void { window.print(); }

  shareWhatsApp(): void {
    if (!this.invoice) return;
    const amount = new Intl.NumberFormat('en-IN', {
      style: 'currency', currency: this.invoice.currency || 'INR', maximumFractionDigits: 2
    }).format(Number(this.invoice.total || 0));
    const business = this.profile?.businessName ? `*${this.profile.businessName}*\n` : '';
    const message = `${business}${this.title} ${this.invoice.invoiceNumber}\n` +
      `Date: ${String(this.invoice.invoiceDate).slice(0, 10)}\nAmount: ${amount}\n` +
      `Dear ${this.invoice.clientName || 'Customer'}, thank you for your business.`;
    const phone = String(this.client?.phone || '');
    window.open(whatsappUrl(phone, message), '_blank', 'noopener');
  }

  async downloadPdf(): Promise<void> {
    if (!this.printArea || !this.invoice) return;
    this.busy = true;
    this.error = '';
    try {
      await this.svc.downloadPdf(this.printArea.nativeElement, this.invoice);
    } catch {
      this.error = 'PDF export failed';
    } finally {
      this.busy = false;
    }
  }

  async saveToDrive(): Promise<void> {
    if (!this.printArea || !this.invoice) return;
    this.driveBusy = true;
    this.driveMessage = '';
    this.driveLink = '';
    try {
      const enabled = (await firstValueFrom(this.settings.getMeta('googleDriveEnabled')))?.value;
      if (enabled === 'false') {
        this.driveMessage = 'Google Drive is turned off in Settings.';
        return;
      }
      const clientId = (await firstValueFrom(this.settings.getMeta('googleDriveClientId')))?.value;
      if (!clientId) {
        this.driveMessage = 'Add your Google OAuth Client ID in Settings first.';
        return;
      }
      if (!(await ensureToken(clientId))) {
        this.driveMessage = 'Google Drive sign-in was cancelled.';
        return;
      }
      const folderName = (await firstValueFrom(this.settings.getMeta('googleDriveFolder')))?.value || 'HarishERP Invoices';
      const folderId = await findOrCreateFolder(folderName);
      const { blob, fileName } = await this.svc.buildPdf(this.printArea.nativeElement, this.invoice);
      const uploaded = await uploadPDF(fileName, blob, folderId);
      this.driveLink = uploaded.webViewLink ?? '';
      this.driveMessage = 'Uploaded to Google Drive.';
    } catch (err: any) {
      this.driveMessage = err?.message || 'Google Drive upload failed.';
    } finally {
      this.driveBusy = false;
    }
  }

  private loadQr(): void {
    const upiId = this.profile?.upiId;
    const amount = Number(this.invoice?.total ?? 0);
    if (!upiId || amount <= 0 || (this.invoice?.currency ?? 'INR') !== 'INR') return;
    this.svc.upiQr({
      upiId,
      name: this.profile?.businessName ?? '',
      amount,
      note: `Payment for ${this.invoice?.invoiceNumber ?? 'Invoice'}`
    }).subscribe({
      next: blob => { this.qrUrl = URL.createObjectURL(blob); },
      error: () => { /* QR is optional */ }
    });
  }
}
