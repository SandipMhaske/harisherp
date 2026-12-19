import { CommonModule } from '@angular/common';
import { Component, OnInit } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { HttpClient } from '@angular/common/http';
import { ReferenceService } from '../../core/reference/reference.service';

/**
 * ERP foundation administration: read-only reference data, scoped business
 * configuration and supplier master. Owner/Admin only (server enforces it).
 */
@Component({
  selector: 'app-foundation-admin',
  standalone: true,
  imports: [CommonModule, FormsModule],
  templateUrl: './foundation-admin.component.html'
})
export class FoundationAdminComponent implements OnInit {
  tab: 'reference' | 'configuration' | 'suppliers' | 'package' = 'reference';

  readonly importableDatasets = [
    'IND-GEO-STATES', 'IND-GEO-LOCAL', 'IND-PIN', 'GLOBAL-LANGUAGES',
    'GLOBAL-UOM', 'IND-GST', 'IND-HSN-SAC', 'FIN-PAYMENT'
  ];
  datasets: any[] = [];
  importForm: any = this.emptyImport();
  importBatch: any = null;
  importErrors: any[] = [];
  importError = '';
  importMessage = '';

  countries: any[] = [];
  states: any[] = [];
  currencies: any[] = [];
  units: any[] = [];
  paymentMethods: any[] = [];
  lookups: any[] = [];
  referenceError = '';
  referenceMessage = '';
  unitForm = { code: '', name: '', kind: 'count' };
  paymentMethodForm = { code: '', name: '' };
  lookupForm = { domain: '', code: '', name: '', sortOrder: 0 };

  resolved: { key: string; value: any; sourceScope: string }[] = [];
  entries: any[] = [];
  history: any[] = [];
  configForm = { key: '', value: '' };
  configError = '';
  configMessage = '';

  suppliers: any[] = [];
  supplierSearch = '';
  supplierForm: any = this.emptySupplier();
  editingSupplierId: string | null = null;
  supplierError = '';
  supplierMessage = '';

  constructor(private http: HttpClient, private refs: ReferenceService) {}

  ngOnInit(): void {
    this.loadReference();
    this.loadConfiguration();
    this.loadSuppliers();
    this.loadPackage();
  }

  loadReference(): void {
    this.referenceError = '';
    const fail = (e: any) => this.referenceError = this.errorOf(e);
    this.refs.countries().subscribe({ next: r => this.countries = r, error: fail });
    this.refs.states('IN').subscribe({ next: r => this.states = r, error: fail });
    this.refs.currencies().subscribe({ next: r => this.currencies = r, error: fail });
    this.refs.units().subscribe({ next: r => this.units = r, error: fail });
    this.refs.paymentMethods().subscribe({ next: r => this.paymentMethods = r, error: fail });
    this.refs.lookups().subscribe({ next: r => this.lookups = r, error: fail });
  }

  addUnit(): void {
    this.saveReference('/api/reference/units', this.unitForm,
      () => { this.unitForm = { code: '', name: '', kind: 'count' }; this.loadReference(); }, 'Unit added.');
  }

  addPaymentMethod(): void {
    this.saveReference('/api/reference/payment-methods', this.paymentMethodForm,
      () => { this.paymentMethodForm = { code: '', name: '' }; this.loadReference(); }, 'Payment method added.');
  }

  addLookup(): void {
    this.saveReference('/api/reference/lookups', this.lookupForm,
      () => { this.lookupForm = { domain: '', code: '', name: '', sortOrder: 0 }; this.loadReference(); }, 'Lookup added.');
  }

  deactivateReference(kind: string, row: any): void {
    if (!confirm(`Deactivate ${row.code}? The platform row, if any, becomes visible again.`)) return;
    this.http.delete(`/api/reference/${kind}/${row.id}`).subscribe({
      next: () => { this.referenceMessage = 'Deactivated.'; this.refs.clear(); this.loadReference(); },
      error: e => this.referenceError = this.errorOf(e)
    });
  }

  private saveReference(url: string, body: any, done: () => void, message: string): void {
    this.referenceError = '';
    this.referenceMessage = '';
    if (!body.code?.trim() || !body.name?.trim()) { this.referenceError = 'Code and name are required'; return; }
    this.http.post(url, body).subscribe({
      next: () => { this.referenceMessage = message; this.refs.clear(); done(); },
      error: e => this.referenceError = this.errorOf(e)
    });
  }

  loadConfiguration(): void {
    this.configError = '';
    this.http.get<{ [key: string]: any }>('/api/configurations').subscribe({
      next: r => this.resolved = Object.keys(r).sort().map(k => ({ key: k, value: r[k].value, sourceScope: r[k].sourceScope })),
      error: e => this.configError = this.errorOf(e)
    });
    this.http.get<any[]>('/api/configurations/entries').subscribe({ next: r => this.entries = r, error: () => { this.configError = 'Could not load configuration entries.'; } });
    this.http.get<any[]>('/api/configurations/history').subscribe({ next: r => this.history = r, error: () => { this.configError = 'Could not load configuration history.'; } });
  }

  saveConfig(): void {
    this.configError = '';
    this.configMessage = '';
    if (!this.configForm.key.trim()) { this.configError = 'Key required'; return; }
    let value: any;
    try { value = JSON.parse(this.configForm.value); }
    catch { value = this.configForm.value; }

    this.http.put<any>('/api/configurations/entries', {
      key: this.configForm.key.trim(), scope: 'tenant', scopeRef: null, value, isActive: true
    }).subscribe({
      next: () => { this.configMessage = 'Tenant override saved.'; this.configForm.value = ''; this.loadConfiguration(); },
      error: e => this.configError = this.errorOf(e)
    });
  }

  deactivateEntry(entry: any): void {
    if (!confirm(`Deactivate ${entry.key} at ${entry.scope} scope?`)) return;
    this.http.delete(`/api/configurations/entries/${entry.id}`).subscribe({
      next: () => this.loadConfiguration(), error: e => this.configError = this.errorOf(e)
    });
  }

  loadSuppliers(): void {
    this.supplierError = '';
    const search = this.supplierSearch.trim();
    const url = '/api/suppliers?pageSize=200' + (search ? `&search=${encodeURIComponent(search)}` : '');
    this.http.get<any>(url).subscribe({
      next: r => this.suppliers = r.items ?? [],
      error: e => this.supplierError = this.errorOf(e)
    });
  }

  editSupplier(s: any): void {
    this.editingSupplierId = s.id;
    this.supplierForm = { ...s };
  }

  resetSupplier(): void {
    this.editingSupplierId = null;
    this.supplierForm = this.emptySupplier();
  }

  saveSupplier(): void {
    this.supplierError = '';
    this.supplierMessage = '';
    if (!this.supplierForm.name?.trim()) { this.supplierError = 'Name required'; return; }

    const request = this.editingSupplierId
      ? this.http.put<any>(`/api/suppliers/${this.editingSupplierId}`, this.supplierForm)
      : this.http.post<any>('/api/suppliers', this.supplierForm);

    request.subscribe({
      next: () => {
        this.supplierMessage = this.editingSupplierId ? 'Supplier updated.' : 'Supplier added.';
        this.resetSupplier();
        this.loadSuppliers();
      },
      error: e => this.supplierError = this.errorOf(e)
    });
  }

  deactivateSupplier(s: any): void {
    if (!confirm(`Deactivate ${s.name}? Historical bills keep the link.`)) return;
    this.http.delete(`/api/suppliers/${s.id}`).subscribe({
      next: () => { this.supplierMessage = 'Supplier deactivated.'; this.loadSuppliers(); },
      error: e => this.supplierError = this.errorOf(e)
    });
  }

  valueText(value: any): string {
    return typeof value === 'string' ? value : JSON.stringify(value);
  }

  private emptySupplier(): any {
    return {
      name: '', gstin: '', pan: '', address: '', city: '', state: '', country: 'India',
      email: '', phone: '', paymentTerms: '', isActive: true
    };
  }

  private emptyImport(): any {
    return {
      datasetCode: 'IND-GEO-LOCAL', sourceName: '', sourceVersion: '',
      sourceUrl: '', license: '', fileName: '', content: ''
    };
  }

  loadPackage(): void {
    this.http.get<any[]>('/api/reference-package/datasets').subscribe({
      next: r => this.datasets = r, error: e => this.importError = this.errorOf(e)
    });
  }

  onImportFile(input: Event): void {
    const file = (input.target as HTMLInputElement).files?.[0];
    if (!file) return;
    if (/\.(xlsx|xls)$/i.test(file.name)) {
      this.importError = 'XLSX has no parser in this build. Save the sheet as CSV or JSON.';
      return;
    }
    const reader = new FileReader();
    reader.onload = () => {
      this.importForm.fileName = file.name;
      this.importForm.content = String(reader.result ?? '');
      this.importError = '';
    };
    reader.readAsText(file);
  }

  previewImport(): void {
    this.importError = '';
    this.importMessage = '';
    this.importBatch = null;
    this.importErrors = [];
    if (!this.importForm.content.trim()) { this.importError = 'Choose a CSV or JSON file first'; return; }
    this.http.post<any>('/api/reference-package/imports/preview', this.importForm).subscribe({
      next: r => {
        this.importBatch = r.batch;
        this.importErrors = r.errors ?? [];
        this.importMessage = `Preview: ${r.batch.validRecords} valid, ${r.batch.errorRecords} rejected. Nothing is saved yet.`;
      },
      error: e => this.importError = this.errorOf(e)
    });
  }

  applyImport(): void {
    if (!this.importBatch) return;
    if (!confirm(`Apply ${this.importBatch.validRecords} valid rows to ${this.importBatch.datasetCode}?`)) return;
    this.http.post<any>(`/api/reference-package/imports/${this.importBatch.id}/apply`, {}).subscribe({
      next: r => {
        this.importMessage = `Applied: ${r.inserted} inserted, ${r.updated} updated, ${r.skipped} skipped, ${r.failed} rejected.`;
        this.importBatch = null;
        this.importErrors = [];
        this.importForm = this.emptyImport();
        this.loadPackage();
      },
      error: e => this.importError = this.errorOf(e)
    });
  }

  private errorOf(e: any): string {
    return e?.error?.error || 'Request failed.';
  }
}
