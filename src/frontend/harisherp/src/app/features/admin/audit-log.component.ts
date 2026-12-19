import { CommonModule } from '@angular/common';
import { Component, OnInit } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { HttpClient } from '@angular/common/http';

@Component({
  selector: 'app-audit-log',
  standalone: true,
  imports: [CommonModule, FormsModule],
  templateUrl: './audit-log.component.html'
})
export class AuditLogComponent implements OnInit {
  rows: any[] = [];
  total = 0;
  page = 1;
  readonly pageSize = 100;
  action = '';
  search = '';
  from = '';
  to = '';
  busy = false;
  error = '';

  constructor(private http: HttpClient) {}

  ngOnInit(): void { this.load(); }

  get pages(): number { return Math.max(1, Math.ceil(this.total / this.pageSize)); }

  load(): void {
    this.busy = true;
    this.error = '';
    const params = [
      `page=${this.page}`, `pageSize=${this.pageSize}`,
      this.action && `action=${encodeURIComponent(this.action)}`,
      this.search && `search=${encodeURIComponent(this.search)}`,
      this.from && `from=${this.from}`, this.to && `to=${this.to}`
    ].filter(Boolean).join('&');
    this.http.get<any>(`/api/audit?${params}`).subscribe({
      next: r => { this.rows = r.items ?? []; this.total = r.totalCount ?? 0; this.busy = false; },
      error: (e: any) => { this.error = e?.error?.error || 'Could not load the audit trail (Owner/Admin only).'; this.busy = false; }
    });
  }

  filter(): void { this.page = 1; this.load(); }
  prev(): void { if (this.page > 1) { this.page--; this.load(); } }
  next(): void { if (this.page < this.pages) { this.page++; this.load(); } }
}
