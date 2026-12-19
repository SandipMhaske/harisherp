import { HttpClientTestingModule, HttpTestingController } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { AuthService } from './auth.service';

describe('AuthService', () => {
  function claimsCookie(claims: Record<string, string>): string {
    return btoa(JSON.stringify(claims)).replace(/=+$/, '').replace(/\+/g, '-').replace(/\//g, '_');
  }

  function clearCookie(name: string): void {
    document.cookie = `${name}=; path=/; expires=Thu, 01 Jan 1970 00:00:00 GMT`;
  }

  beforeEach(() => {
    clearCookie('harish_user');
    TestBed.configureTestingModule({
      imports: [HttpClientTestingModule],
      providers: [provideRouter([])]
    });
  });

  afterEach(() => {
    clearCookie('harish_user');
    sessionStorage.removeItem('accessToken');
    sessionStorage.removeItem('refreshToken');
    localStorage.removeItem('accessToken');
    localStorage.removeItem('refreshToken');
  });

  it('clears legacy token storage and never authenticates from it', () => {
    sessionStorage.setItem('accessToken', 'legacy-access');
    localStorage.setItem('refreshToken', 'legacy-refresh');
    const svc = TestBed.inject(AuthService);
    expect(sessionStorage.getItem('accessToken')).toBeNull();
    expect(localStorage.getItem('refreshToken')).toBeNull();
    expect(svc.isAuthenticated()).toBe(false);
    expect(svc.userName).toBe('Signed in');
    expect(svc.tenantKey).toBe('');
  });

  it('reads display claims from the harish_user cookie', () => {
    document.cookie = `harish_user=${claimsCookie({ userName: 'Asha', role: 'Owner', tenantKey: 'tenant-a', branchKey: 'branch-1' })}; path=/`;
    const svc = TestBed.inject(AuthService);
    expect(svc.isAuthenticated()).toBe(true);
    expect(svc.userName).toBe('Asha');
    expect(svc.role).toBe('Owner');
    expect(svc.tenantKey).toBe('tenant-a');
    expect(svc.branchKey).toBe('branch-1');
  });

  it('ignores a malformed claims cookie', () => {
    document.cookie = 'harish_user=not-valid-base64-json; path=/';
    const svc = TestBed.inject(AuthService);
    expect(svc.isAuthenticated()).toBe(false);
    expect(svc.tenantKey).toBe('');
  });

  it('shares one in-flight cookie refresh request and never stores returned tokens', () => {
    localStorage.setItem('refreshToken', 'legacy');
    const svc = TestBed.inject(AuthService);
    const http = TestBed.inject(HttpTestingController);
    const first = svc.refresh();
    const second = svc.refresh();
    expect(second).toBe(first);
    first.subscribe();
    second.subscribe();

    const req = http.expectOne(r => r.url.endsWith('/auth/refresh'));
    expect(req.request.body).toEqual({});
    // Even if a body carries tokens, the browser must not persist them.
    req.flush({ success: true, accessToken: 'body-access', refreshToken: 'body-refresh' });
    expect(localStorage.getItem('refreshToken')).toBeNull();
    expect(sessionStorage.getItem('accessToken')).toBeNull();
    http.verify();
  });

  it('logout posts to the cookie logout endpoint and clears the display cookie immediately', () => {
    document.cookie = `harish_user=${claimsCookie({ userName: 'Asha', role: 'Owner', tenantKey: 't', branchKey: 'b' })}; path=/`;
    const svc = TestBed.inject(AuthService);
    const http = TestBed.inject(HttpTestingController);
    expect(svc.isAuthenticated()).toBe(true);

    svc.logout();
    expect(svc.isAuthenticated()).toBe(false);
    const req = http.expectOne(r => r.url.endsWith('/auth/logout'));
    expect(req.request.body).toEqual({});
    req.flush({ success: true });
    http.verify();
  });

  it('rejects an SSO callback without matching state and clears PKCE state', async () => {
    sessionStorage.setItem('harisherp_sso_verifier', 'verifier');
    sessionStorage.setItem('harisherp_sso_state', 'expected');
    const svc = TestBed.inject(AuthService);
    await expectAsync(svc.completeSsoLogin()).toBeResolvedTo(false);
    expect(sessionStorage.getItem('harisherp_sso_verifier')).toBeNull();
    expect(sessionStorage.getItem('harisherp_sso_state')).toBeNull();
  });
});
