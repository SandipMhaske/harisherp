import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable } from '@angular/core';
import { Router } from '@angular/router';
import { Observable, finalize, firstValueFrom, shareReplay, tap } from 'rxjs';
import { AUTH_API, AUTH_CONFIG } from './auth.config';

const SSO_VERIFIER_KEY = 'harisherp_sso_verifier';
const SSO_STATE_KEY = 'harisherp_sso_state';
const LEGACY_TOKEN_KEYS = [
  'salesman_accessToken', 'salesman_refreshToken', 'accessToken', 'refreshToken',
  'access_token', 'refresh_token', 'id_token', 'id_token_claims_obj', 'access_token_stored_at',
  'refresh_token_stored_at', 'id_token_stored_at', 'granted_scopes', 'expires_at',
  'id_token_expires_at', 'PKCE_verifier', 'nonce', 'session_state'
];

@Injectable({ providedIn: 'root' })
export class AuthService {
  private refreshing$: Observable<any> | null = null;

  constructor(private http: HttpClient, private router: Router) {
    // Older builds persisted tokens in web storage; the browser session now lives in HttpOnly cookies.
    this.clearLegacyTokens();
  }

  // Display claims from the server-issued, non-HttpOnly claims cookie; no secrets are stored in JS.
  private get claims(): { userName: string; tenantKey: string } | null {
    const raw = this.cookie('harish_user');
    if (!raw) return null;
    try {
      const base64 = raw.replace(/-/g, '+').replace(/_/g, '/');
      const binary = atob(base64.padEnd(Math.ceil(base64.length / 4) * 4, '='));
      const parsed = JSON.parse(new TextDecoder().decode(Uint8Array.from(binary, c => c.charCodeAt(0)))) ?? {};
      return { userName: String(parsed.userName ?? ''), tenantKey: String(parsed.tenantKey ?? '') };
    } catch {
      return null;
    }
  }

  private cookie(name: string): string {
    for (const part of document.cookie.split(';')) {
      const index = part.indexOf('=');
      if (index > 0 && part.slice(0, index).trim() === name) return decodeURIComponent(part.slice(index + 1).trim());
    }
    return '';
  }

  get userName(): string { return this.claims?.userName || 'Signed in'; }
  get tenantKey(): string { return this.claims?.tenantKey ?? ''; }

  // Legacy fallback login kept; AuthServer sets HttpOnly cookies and returns only user info.
  login(username: string, password: string, tenant?: string): Observable<any> {
    return this.http.post<any>(`${AUTH_API}/login`, { username, password, code: null, tenant: tenant || null }).pipe(
      tap(res => { if (res?.success) this.clearLegacyTokens(); })
    );
  }

  private get ssoIssuer(): string {
    return AUTH_CONFIG.ssoIssuer.replace(/\/+$/, '');
  }

  private get ssoRedirectUri(): string {
    return window.location.origin + AUTH_CONFIG.ssoRedirectPath;
  }

  async loginWithSso(): Promise<void> {
    const verifier = this.randomToken(32);
    const state = this.randomToken(16);
    sessionStorage.setItem(SSO_VERIFIER_KEY, verifier);
    sessionStorage.setItem(SSO_STATE_KEY, state);
    const challenge = await this.sha256Base64Url(verifier);
    const params = new URLSearchParams({
      client_id: AUTH_CONFIG.ssoClientId,
      response_type: 'code',
      redirect_uri: this.ssoRedirectUri,
      scope: AUTH_CONFIG.ssoScope,
      code_challenge: challenge,
      code_challenge_method: 'S256',
      state
    });
    window.location.assign(`${this.ssoIssuer}/connect/authorize?${params.toString()}`);
  }

  async completeSsoLogin(): Promise<boolean> {
    const query = new URLSearchParams(window.location.search);
    const code = query.get('code');
    const state = query.get('state');
    const verifier = sessionStorage.getItem(SSO_VERIFIER_KEY);
    const expectedState = sessionStorage.getItem(SSO_STATE_KEY);
    sessionStorage.removeItem(SSO_VERIFIER_KEY);
    sessionStorage.removeItem(SSO_STATE_KEY);
    if (!code || !state || !verifier || state !== expectedState) return false;

    const body = new HttpParams()
      .set('grant_type', 'authorization_code')
      .set('client_id', AUTH_CONFIG.ssoClientId)
      .set('code', code)
      .set('redirect_uri', this.ssoRedirectUri)
      .set('code_verifier', verifier);
    try {
      // The token endpoint moves tokens into HttpOnly cookies and strips them from the JSON body.
      await firstValueFrom(this.http.post(AUTH_CONFIG.ssoTokenPath, body.toString(), {
        headers: { 'Content-Type': 'application/x-www-form-urlencoded' }
      }));
    } catch {
      return false;
    }
    if (!this.isAuthenticated()) return false;
    this.clearLegacyTokens();
    return true;
  }

  private randomToken(byteLength: number): string {
    return this.base64Url(crypto.getRandomValues(new Uint8Array(byteLength)));
  }

  private async sha256Base64Url(value: string): Promise<string> {
    const digest = await crypto.subtle.digest('SHA-256', new TextEncoder().encode(value));
    return this.base64Url(new Uint8Array(digest));
  }

  private base64Url(bytes: Uint8Array): string {
    return btoa(Array.from(bytes, b => String.fromCharCode(b)).join(''))
      .replace(/\+/g, '-').replace(/\//g, '_').replace(/=+$/, '');
  }

  refresh(): Observable<any> {
    if (this.refreshing$) return this.refreshing$;
    const request = this.http.post<any>(`${AUTH_API}/refresh`, {}).pipe(
      tap(() => this.clearLegacyTokens())
    );
    const shared = request.pipe(
      finalize(() => { if (this.refreshing$ === shared) this.refreshing$ = null; }),
      shareReplay({ bufferSize: 1, refCount: false })
    );
    this.refreshing$ = shared;
    return shared;
  }

  logout(): void {
    this.http.post(`${AUTH_API}/logout`, {}).subscribe({ error: () => {} });
    document.cookie = 'harish_user=; path=/; expires=Thu, 01 Jan 1970 00:00:00 GMT';
    this.clearLegacyTokens();
    this.router.navigate(['/login']);
  }

  isAuthenticated(): boolean {
    return !!this.claims;
  }

  private clearLegacyTokens(): void {
    for (const key of LEGACY_TOKEN_KEYS) {
      sessionStorage.removeItem(key);
      localStorage.removeItem(key);
    }
  }
}
