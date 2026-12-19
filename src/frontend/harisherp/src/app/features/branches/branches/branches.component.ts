import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { BranchService } from '../branch.service';

@Component({ selector: 'app-branches', standalone: true, imports: [CommonModule, FormsModule], templateUrl: './branches.component.html' })
export class BranchesComponent implements OnInit {
  rows: any[] = []; form: any = this.empty(); editing = false; message = ''; error = ''; loading = true;
  constructor(private svc: BranchService) {}
  ngOnInit(): void { this.load(); }
  private empty(): any { return { name: '', code: '', active: true }; }
  load(): void { this.loading = true; this.svc.list().subscribe({ next: r => { this.rows = r; this.loading = false; }, error: () => { this.error = 'Could not load branches.'; this.loading = false; } }); }
  openNew(): void { this.form = this.empty(); this.editing = false; }
  openEdit(b: any): void { this.form = { ...b }; this.editing = true; }
  save(): void {
    this.message=''; this.error='';
    const name = String(this.form.name ?? '').trim();
    const code = String(this.form.code ?? '').trim();
    if (!name) { this.error='Branch name is required.'; return; }
    const payload = { ...this.form, name, code };
    const req = this.editing ? this.svc.update(this.form.id, payload) : this.svc.create(payload);
    req.subscribe({ next: () => { this.message='Saved.'; this.openNew(); this.load(); }, error: (e: any) => this.error = e?.error?.error || 'Could not save branch.' });
  }
  remove(b: any): void { if (!confirm(`Delete branch ${b.name}?`)) return; this.message=''; this.error=''; this.svc.remove(b.id).subscribe({ next: () => { this.message='Deleted.'; this.load(); }, error: (e: any) => this.error = e?.error?.error || 'Could not delete branch.' }); }
}
