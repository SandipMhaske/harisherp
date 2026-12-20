import { Component, OnInit, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { AuthService } from '../../../core/auth/auth.service';
import { AUTH_API, AUTH_CONFIG } from '../../../core/auth/auth.config';

@Component({
  selector: 'app-login',
  standalone: true,
  imports: [FormsModule],
  templateUrl: './login.component.html',
  styleUrl: './login.component.css'
})
export class LoginComponent implements OnInit {
  private auth = inject(AuthService);
  private router = inject(Router);
  private http = inject(HttpClient);
  username = '';
  password = '';
  code = '';
  name = '';
  email = '';
  // SaaS only: company code / tenant slug. Empty on single-tenant installs.
  tenant = localStorage.getItem('companyCode') ?? '';
  twoFactorRequired = false;
  signup = false;
  canSetup = false;
  readonly ssoEnabled = AUTH_CONFIG.ssoEnabled;
  error = '';
  message = '';

  ngOnInit(): void {
    this.http.get<any>(`${AUTH_API}/status`).subscribe({
      next: s => { this.canSetup = !!s?.needsSetup; },
      error: () => { this.canSetup = false; }
    });
  }

  submit(): void {
    this.error = ''; this.message = '';
    const username = this.username.trim();
    if (!username || !this.password) { this.error = 'Username and password are required.'; return; }
    if (this.twoFactorRequired && !this.code.trim()) { this.error = 'Enter the authentication code.'; return; }
    if (this.signup) { this.doSignup(); return; }
    this.auth.login(username, this.password, this.twoFactorRequired ? this.code.trim() : undefined, this.tenant).subscribe({
      next: res => {
        if (res?.twoFactorRequired && !res?.success) { this.twoFactorRequired = true; return; }
        if (this.tenant.trim()) localStorage.setItem('companyCode', this.tenant.trim());
        this.router.navigate(['/dashboard']);
      },
      error: err => this.error = this.twoFactorRequired
        ? 'Invalid code'
        : (err?.error?.tenantRequired ? 'Company code required' : (err?.error?.error || 'Invalid credentials'))
    });
  }

  loginSso(): void {
    this.error = '';
    if (this.tenant.trim()) localStorage.setItem('companyCode', this.tenant.trim());
    this.auth.loginWithSso();
  }

  doSignup(): void {
    if (!this.username.trim() || !this.password) { this.error = 'Username and password required.'; return; }
    this.http.post<any>(`${AUTH_API}/setup`, { username: this.username, password: this.password, email: this.email || null, name: this.name || null, tenant: this.tenant || null }).subscribe({
      next: () => { this.message = 'Account created. Sign in now.'; this.signup = false; this.password = ''; this.canSetup = false; },
      error: err => this.error = this.apiError(err, 'Signup not available. Ask an admin to create your account.')
    });
  }

  private apiError(err: any, fallback: string): string {
    const body = err?.error;
    if (typeof body === 'string' && body.trim()) return body;
    if (Array.isArray(body?.errors) && body.errors.length) return body.errors.join(' ');
    if (body?.errors && typeof body.errors === 'object') return Object.values(body.errors).flat().join(' ') || fallback;
    return body?.error || body?.title || fallback;
  }
}
