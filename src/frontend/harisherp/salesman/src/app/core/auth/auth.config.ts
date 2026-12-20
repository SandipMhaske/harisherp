import { environment } from '../../../environments/environment';

export interface AuthRuntimeConfig {
  authApiBase: string;
  ssoIssuer: string;
  ssoEnabled: boolean;
  ssoClientId: string;
  ssoScope: string;
  ssoRedirectPath: string;
  ssoTokenPath: string;
}

// Optional runtime overrides injected as window.__HARISHERP_CONFIG__ (no secrets).
const overrides = (globalThis as { __HARISHERP_CONFIG__?: Partial<AuthRuntimeConfig> }).__HARISHERP_CONFIG__ ?? {};

export const AUTH_CONFIG: AuthRuntimeConfig = {
  authApiBase: environment.authApiBase,
  ssoIssuer: environment.ssoIssuer,
  ssoEnabled: environment.ssoEnabled,
  ssoClientId: environment.ssoClientId,
  ssoScope: environment.ssoScope,
  ssoRedirectPath: environment.ssoRedirectPath,
  ssoTokenPath: environment.ssoTokenPath,
  ...overrides
};

export const AUTH_API = AUTH_CONFIG.authApiBase;
