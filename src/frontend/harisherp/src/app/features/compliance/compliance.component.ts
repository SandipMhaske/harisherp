import { CommonModule } from '@angular/common';
import { Component, OnInit } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { HttpClient } from '@angular/common/http';
import { ComplianceService } from './compliance.service';

@Component({
  selector: 'app-compliance',
  standalone: true,
  imports: [CommonModule, FormsModule],
  templateUrl: './compliance.component.html'
})
export class ComplianceComponent implements OnInit {
  gstr2b: any = null;
  gstrError = '';
  error = '';
  gstrBusy = false;

  gstFrom = '';
  gstTo = '';
  gstFy = '';
  gst3b: any = null;
  gst9: any = null;
  gstReturnError = '';
  gstReturnBusy = false;

  itr = {
    salary: 0, businessIncome: 0, housePropertyIncome: 0, otherSources: 0,
    regime: 'new', presumptiveSection: '', digitalReceipts: 0, cashReceipts: 0,
    declaredIncome: null as number | null,
    deductions: { '80C': 0, '80CCD1B': 0, '80D': 0, '80TTA': 0, '80E': 0, '80G': 0, '80CCD2': 0 }
  };
  itrResult: any = null;
  itrError = '';
  itrBusy = false;

  csvText = '';
  bankResult: any = null;
  bankError = '';
  bankBusy = false;

  taxSets: any[] = [];
  taxForm: any = null;
  taxResolveHsn = '';
  taxResolve: any = null;
  taxError = '';

  constructor(private svc: ComplianceService, private http: HttpClient) {}

  ngOnInit(): void {
    const now = new Date();
    this.gstFrom = new Date(now.getFullYear(), now.getMonth(), 1).toISOString().slice(0, 10);
    this.gstTo = now.toISOString().slice(0, 10);
    const fyStart = now.getMonth() >= 3 ? now.getFullYear() : now.getFullYear() - 1;
    this.gstFy = `${fyStart}-${String((fyStart + 1) % 100).padStart(2, '0')}`;
    this.loadTaxSets();
  }

  loadTaxSets(): void {
    this.http.get<any[]>('/api/tax-rule-sets').subscribe({ next: r => this.taxSets = r, error: (e: any) => this.error = e?.error?.error || 'Could not load tax rule sets.' });
  }

  editTaxSet(s?: any): void {
    this.taxForm = s ? { ...s, effectiveFrom: s.effectiveFrom?.slice(0, 10) || '' }
      : { id: '', code: '', name: '', effectiveFrom: new Date().toISOString().slice(0, 10), active: true, rulesJson: '[{"hsn":"*","rate":18,"cess":0}]' };
  }

  saveTaxSet(): void {
    if (!this.taxForm?.code?.trim()) { this.taxError = 'Code required.'; return; }
    this.taxError = '';
    this.http.post<any>('/api/tax-rule-sets', { ...this.taxForm, effectiveFrom: this.taxForm.effectiveFrom || null }).subscribe({
      next: () => { this.taxForm = null; this.loadTaxSets(); },
      error: (e: any) => this.taxError = e?.error?.error || 'Could not save tax rules.'
    });
  }

  removeTaxSet(s: any): void {
    if (!confirm(`Delete tax rule set "${s.code}"?`)) return;
    this.http.delete(`/api/tax-rule-sets/${s.id}`).subscribe({ next: () => this.loadTaxSets(), error: (e: any) => this.error = e?.error?.error || 'Could not delete tax rule set.' });
  }

  resolveTax(): void {
    this.taxResolve = null;
    this.taxError = '';
    this.http.get<any>(`/api/tax-rule-sets/resolve?hsn=${encodeURIComponent(this.taxResolveHsn)}`).subscribe({
      next: r => this.taxResolve = r,
      error: (e: any) => this.taxError = e?.error?.error || 'No tax rule matched.'
    });
  }

  onGstrFile(event: Event): void {
    const file = (event.target as HTMLInputElement).files?.[0];
    if (!file) return;
    this.gstrError = '';
    this.gstr2b = null;
    const reader = new FileReader();
    reader.onload = () => {
      try {
        this.matchGstr2b(JSON.parse(String(reader.result)));
      } catch {
        this.gstrError = 'That file is not valid JSON.';
      }
    };
    reader.readAsText(file);
  }

  private matchGstr2b(payload: any): void {
    this.gstrBusy = true;
    this.svc.matchGstr2b(payload).subscribe({
      next: r => { this.gstr2b = r; this.gstrBusy = false; },
      error: err => { this.gstrError = err?.error?.error || 'Could not match GSTR-2B.'; this.gstrBusy = false; }
    });
  }

  loadGstr3b(): void {
    this.gstReturnBusy = true;
    this.gstReturnError = '';
    this.svc.gstr3b(this.gstFrom, this.gstTo).subscribe({
      next: r => { this.gst3b = r; this.gstReturnBusy = false; },
      error: err => { this.gstReturnError = err?.error?.error || 'Could not build the GSTR-3B summary.'; this.gstReturnBusy = false; }
    });
  }

  loadGstr9(): void {
    this.gstReturnBusy = true;
    this.gstReturnError = '';
    this.svc.gstr9(this.gstFy).subscribe({
      next: r => { this.gst9 = r; this.gstReturnBusy = false; },
      error: err => { this.gstReturnError = err?.error?.error || 'Could not build the GSTR-9 summary.'; this.gstReturnBusy = false; }
    });
  }

  downloadGstr1(): void {
    this.gstReturnBusy = true;
    this.gstReturnError = '';
    this.svc.gstr1Json(this.gstFrom, this.gstTo).subscribe({
      next: r => { this.downloadJson(this.fileName('gstr1'), r); this.gstReturnBusy = false; },
      error: err => { this.gstReturnError = err?.error?.error || 'Could not build GSTR-1 JSON.'; this.gstReturnBusy = false; }
    });
  }

  downloadHsn(): void {
    this.gstReturnBusy = true;
    this.gstReturnError = '';
    this.svc.gstr1Hsn(this.gstFrom, this.gstTo).subscribe({
      next: r => { this.downloadJson(this.fileName('hsn'), r); this.gstReturnBusy = false; },
      error: err => { this.gstReturnError = err?.error?.error || 'Could not build the HSN summary.'; this.gstReturnBusy = false; }
    });
  }

  private fileName(prefix: string): string {
    return `${prefix}-${this.gstFrom || 'all'}-to-${this.gstTo || 'all'}.json`;
  }

  private downloadJson(name: string, data: any): void {
    const url = URL.createObjectURL(new Blob([JSON.stringify(data, null, 2)], { type: 'application/json' }));
    const link = document.createElement('a');
    link.href = url;
    link.download = name;
    link.click();
    URL.revokeObjectURL(url);
  }

  computeItr(): void {
    this.itrBusy = true;
    this.itrError = '';
    const payload = {
      ...this.itr,
      fy: '2025-26',
      deductions: Object.fromEntries(Object.entries(this.itr.deductions).map(([k, v]) => [k, Number(v) || 0])),
      declaredIncome: this.itr.declaredIncome || undefined
    };
    this.svc.itr4(payload).subscribe({
      next: r => { this.itrResult = r; this.itrBusy = false; },
      error: err => { this.itrError = err?.error?.error || 'Could not build the ITR-4 field map.'; this.itrBusy = false; }
    });
  }

  onBankFile(event: Event): void {
    const file = (event.target as HTMLInputElement).files?.[0];
    if (!file) return;
    const reader = new FileReader();
    reader.onload = () => { this.csvText = String(reader.result || ''); this.parseBank(); };
    reader.readAsText(file);
  }

  parseBank(): void {
    this.bankBusy = true;
    this.bankError = '';
    this.bankResult = null;
    this.svc.parseBankStatement(this.csvText).subscribe({
      next: r => { this.bankResult = r; this.bankBusy = false; },
      error: err => { this.bankError = err?.error?.error || 'Could not read this bank statement.'; this.bankBusy = false; }
    });
  }
}
