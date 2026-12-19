import { Component } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { HttpClient } from '@angular/common/http';

@Component({
  selector: 'app-income-tax',
  standalone: true,
  imports: [CommonModule, FormsModule],
  templateUrl: './income-tax.component.html'
})
export class IncomeTaxComponent {
  form: any = {
    salary: 0, businessIncome: 0, housePropertyIncome: 0, otherSources: 0, stcgAtSpecialRate: 0, ltcgAtSpecialRate: 0,
    regime: 'new', fy: '2025-26', age: 30, selfSenior: false, parentsSenior: false, isGovtEmployee: false,
    presumptiveSection: '', digitalReceipts: 0, cashReceipts: 0, declaredIncome: null, heavyVehicleMonths: 0, heavyVehicleTonnage: 0, lightVehicleMonths: 0
  };
  deductionsJson = ''; result: any = null; error = ''; csv = ''; bankResult: any = null;
  constructor(private http: HttpClient) {}

  payload(): any {
    let d: any = null;
    const raw = String(this.deductionsJson ?? '').trim();
    if (raw) {
      try { d = JSON.parse(raw); } catch { throw new Error('Deductions JSON is invalid.'); }
    }
    return { ...this.form, deductions: d };
  }

  private run(url: string): void {
    this.result = null; this.error = '';
    try {
      const payload = this.payload();
      this.http.post<any>(url, payload).subscribe({ next: r => this.result = r, error: (e: any) => this.error = e?.error?.error || 'Failed.' });
    } catch (e: any) {
      this.error = e?.message || 'Invalid input.';
    }
  }

  compute(): void { this.run('/api/tax/income/compute'); }
  compare(): void { this.run('/api/tax/income/compare'); }
  itr4(): void { this.run('/api/tax/income/itr4-field-map'); }
  bank(): void { this.bankResult=null; this.error=''; if (!String(this.csv ?? '').trim()) { this.error = 'Paste bank CSV first.'; return; } this.http.post<any>('/api/tax/income/bank-statement', { csv: this.csv }).subscribe({ next: r => this.bankResult=r, error: (e: any) => this.error = e?.error?.error || 'Could not parse CSV.' }); }
}
