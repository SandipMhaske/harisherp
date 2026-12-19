import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { AuthService } from '../../core/auth/auth.service';
import { BranchService } from '../branches/branch.service';

@Component({ selector: 'app-tenants-admin', standalone: true, imports: [CommonModule], templateUrl: './tenants-admin.component.html' })
export class TenantsAdminComponent implements OnInit {
  tenantKey = ''; branches: any[] = []; error = '';
  constructor(private auth: AuthService, private svc: BranchService) {}

  ngOnInit(): void {
    this.tenantKey = this.auth.tenantKey || '(single-tenant / no tenant_id)';
    this.svc.list().subscribe({ next: (r: any[]) => this.branches = r, error: () => this.error = 'Could not load branches.' });
  }
}
