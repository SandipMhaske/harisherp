import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { PayrollService } from '../payroll.service';

type Kind = 'component' | 'structure' | 'rule';

@Component({
  selector: 'app-payroll-setup',
  standalone: true,
  imports: [CommonModule, FormsModule, RouterLink],
  templateUrl: './payroll-setup.component.html'
})
export class PayrollSetupComponent implements OnInit {
  components: any[] = [];
  structures: any[] = [];
  rules: any[] = [];
  message = '';
  error = '';

  modal: Kind | null = null;
  editing = false;
  form: any = {};

  constructor(private svc: PayrollService) {}

  ngOnInit(): void { this.load(); }

  load(): void {
    this.svc.salaryComponents().subscribe({ next: rows => this.components = rows, error: () => this.error = 'Could not load salary components.' });
    this.svc.salaryStructures().subscribe({ next: rows => this.structures = rows, error: () => { this.error = 'Could not load salary structures.'; } });
    this.svc.statutoryRules().subscribe({ next: rows => this.rules = rows, error: () => { this.error = 'Could not load statutory rules.'; } });
  }

  open(kind: Kind, row?: any): void {
    this.message = '';
    this.error = '';
    this.modal = kind;
    this.editing = !!row;
    if (kind === 'component') this.form = row ? { ...row } : { name: '', type: 'earning', defaultAmount: 0 };
    else if (kind === 'structure') this.form = row ? { ...row } : { name: '', componentsJson: '[]' };
    else this.form = row
      ? { ...row, effectiveFrom: row.effectiveFrom?.slice(0, 10) || '' }
      : { name: '', code: 'PF_EMPLOYEE', value: '', rate: 0, ceiling: 0, threshold: 0, flatAmount: 0, effectiveFrom: '', active: true };
  }

  close(): void { this.modal = null; this.form = {}; }

  save(): void {
    const name = String(this.form.name ?? '').trim();
    if (!name) { this.error = 'Name is required.'; return; }
    if (this.modal === 'component' && Number(this.form.defaultAmount || 0) < 0) { this.error = 'Default amount cannot be negative.'; return; }
    if (this.modal === 'rule') {
      const rate = Number(this.form.rate || 0);
      const ceiling = Number(this.form.ceiling || 0);
      const threshold = Number(this.form.threshold || 0);
      const flatAmount = Number(this.form.flatAmount || 0);
      if ([rate, ceiling, threshold, flatAmount].some(v => v < 0)) { this.error = 'Rule values cannot be negative.'; return; }
      if (rate > 100 && (this.form.code || '').toUpperCase() !== 'TDS') { this.error = 'Rate looks too high. Enter a percentage value (for example 12 for 12%).'; return; }
    }
    this.form.name = name;
    this.message = '';
    this.error = '';
    const id = this.form.id;
    const create = () => {
      if (this.modal === 'component') return this.svc.createSalaryComponent({ name: this.form.name, type: this.form.type, defaultAmount: Number(this.form.defaultAmount || 0) });
      if (this.modal === 'structure') return this.svc.createSalaryStructure({ name: this.form.name, componentsJson: this.form.componentsJson || '[]' });
      return this.svc.createStatutoryRule(this.rulePayload());
    };
    const update = () => {
      if (this.modal === 'component') return this.svc.updateSalaryComponent(id, { name: this.form.name, type: this.form.type, defaultAmount: Number(this.form.defaultAmount || 0) });
      if (this.modal === 'structure') return this.svc.updateSalaryStructure(id, { name: this.form.name, componentsJson: this.form.componentsJson || '[]' });
      return this.svc.updateStatutoryRule(id, this.rulePayload());
    };
    (this.editing ? update() : create()).subscribe({
      next: () => { this.close(); this.message = 'Saved.'; this.load(); },
      error: (e: any) => this.error = e?.error?.error || 'Could not save. Check the JSON and try again.'
    });
  }

  remove(kind: Kind, row: any): void {
    if (!confirm(`Delete "${row.name}"?`)) return;
    this.message = '';
    this.error = '';
    const call = kind === 'component' ? this.svc.deleteSalaryComponent(row.id)
      : kind === 'structure' ? this.svc.deleteSalaryStructure(row.id)
      : this.svc.deleteStatutoryRule(row.id);
    call.subscribe({
      next: () => { this.message = 'Deleted.'; this.load(); },
      error: (e: any) => this.error = e?.error?.error || 'Could not delete. It may be in use.'
    });
  }

  private rulePayload(): any {
    return {
      name: this.form.name,
      code: this.form.code || '',
      value: String(this.form.value ?? ''),
      rate: Number(this.form.rate || 0),
      ceiling: Number(this.form.ceiling || 0),
      threshold: Number(this.form.threshold || 0),
      flatAmount: Number(this.form.flatAmount || 0),
      effectiveFrom: this.form.effectiveFrom || null,
      active: this.form.active !== false
    };
  }

  seedDefaults(): void {
    const defaults = [
      { name: 'Provident fund (employee)', code: 'PF_EMPLOYEE', rate: 12, ceiling: 15000 },
      { name: 'Provident fund (employer)', code: 'PF_EMPLOYER', rate: 12, ceiling: 15000 },
      { name: 'ESI (employee)', code: 'ESI_EMPLOYEE', rate: 0.75, ceiling: 21000 },
      { name: 'ESI (employer)', code: 'ESI_EMPLOYER', rate: 3.25, ceiling: 21000 },
      { name: 'Professional tax', code: 'PT', flatAmount: 200 },
      { name: 'TDS', code: 'TDS', rate: 10, threshold: 500000 },
      { name: 'Labour welfare fund', code: 'LWF', flatAmount: 20 }
    ].filter(d => !this.rules.some(r => (r.code || '').toUpperCase() === d.code));
    if (!defaults.length) { this.message = 'Default statutory rules already exist.'; return; }
    let remaining = defaults.length;
    this.message = ''; this.error = '';
    for (const d of defaults) {
      this.svc.createStatutoryRule({ ...d, value: '', active: true }).subscribe({
        next: () => { if (--remaining === 0) { this.message = 'Default statutory rules added. Review rates before finalizing payroll.'; this.load(); } },
        error: (e: any) => { this.error = e?.error?.error || 'Could not add defaults.'; }
      });
    }
  }

  pretty(json: string): string {
    try { return JSON.stringify(JSON.parse(json || '[]')); } catch { return json || ''; }
  }
}
