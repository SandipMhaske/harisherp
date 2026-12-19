import { Component } from '@angular/core';
import { CommonModule } from '@angular/common';
import { AuthService } from '../../core/auth/auth.service';

@Component({
  selector: 'app-more', standalone: true, imports: [CommonModule],
  template: `
  <div class="page">
    <div class="page-head"><h1>More</h1><p>Profile and session.</p></div>
    <div class="card">
      <div class="row" style="display:block">
        <div class="row-sub">Signed in as</div><div class="row-title">{{auth.userName}}</div>
        <div class="row-sub" style="margin-top:8px">Tenant</div><div>{{auth.tenantKey || '—'}}</div>
      </div>
      <div class="actions" style="margin-top:12px"><button class="btn" (click)="auth.logout()">Sign out</button></div>
    </div>
    <div class="card"><p class="muted" style="margin:0">Delivery proof uses server-side status validation and OTP hash verification. SMS/UPI gateway/push/maps background tracking are not configured in this workspace.</p></div>
  </div>`
})
export class MoreComponent { constructor(public auth: AuthService) {} }
