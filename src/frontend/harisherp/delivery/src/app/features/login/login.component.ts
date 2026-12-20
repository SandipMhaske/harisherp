import { Component } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { AuthService } from '../../core/auth/auth.service';
import { AUTH_CONFIG } from '../../core/auth/auth.config';

@Component({
  selector: 'app-login', standalone: true, imports: [CommonModule, FormsModule],
  template: `
  <main class="login-wrap">
    <div class="login-card">
      <div class="login-logo" aria-hidden="true">H</div>
      <h1>HarishERP Delivery</h1>
      <p>Delivery workspace for your tenant.</p>
      <form (ngSubmit)="login()">
        <div class="field"><label for="tenant-key">Tenant key (optional)</label><input id="tenant-key" name="tenant" [(ngModel)]="tenant" placeholder="e.g. your-company" autocomplete="organization" /></div>
        <div class="field"><label for="username">Username</label><input id="username" name="username" [(ngModel)]="username" autocomplete="username" required /></div>
        <div class="field"><label for="password">Password</label><input id="password" name="password" [(ngModel)]="password" type="password" autocomplete="current-password" required /></div>
        <div *ngIf="error" class="msg error" role="alert">{{ error }}</div>
        <button class="btn primary" type="submit" style="width:100%;margin-top:12px" [disabled]="busy">{{ busy ? 'Signing in...' : 'Sign in' }}</button>
        <button *ngIf="ssoEnabled" class="btn" type="button" style="width:100%;margin-top:8px" (click)="loginSso()">Sign in with SSO (OpenIddict)</button>
      </form>
      <p class="muted" style="margin:14px 0 0;font-size:12px">Use your assigned HarishERP account. Tenant is resolved by your login.</p>
    </div>
  </main>`
})
export class LoginComponent {
  tenant = ''; username = ''; password = ''; error = ''; busy = false;
  readonly ssoEnabled = AUTH_CONFIG.ssoEnabled;
  constructor(private auth: AuthService, private router: Router) { if (auth.isAuthenticated()) router.navigate(['/']); }
  loginSso(){ this.error=''; if(this.tenant.trim()) localStorage.setItem('companyCode', this.tenant.trim()); this.auth.loginWithSso(); }
  login() {
    this.error = ''; this.busy = true;
    this.auth.login(this.username, this.password, this.tenant || undefined).subscribe({
      next: () => { this.busy = false; this.router.navigate(['/']); },
      error: e => { this.busy = false; this.error = e?.error?.error || e?.error?.message || 'Login failed.'; }
    });
  }
}

