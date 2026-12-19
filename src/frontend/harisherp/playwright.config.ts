import { defineConfig } from '@playwright/test';
import fs from 'node:fs';
import path from 'node:path';

const root = __dirname;
const envFile = path.join(root, '.env');
if (fs.existsSync(envFile)) {
  (process as unknown as { loadEnvFile?: (file: string) => void }).loadEnvFile?.(envFile);
}

function required(name: string): string {
  const value = process.env[name];
  if (!value) throw new Error(`${name} must be set (see src/frontend/harisherp/.env.example).`);
  return value;
}

const appUrl = new URL(required('E2E_APP_URL'));
const apiUrl = required('E2E_API_URL');
const authUrl = required('E2E_AUTH_URL');
const environment = required('E2E_ENVIRONMENT');
const apiConnection = required('E2E_API_CONNECTION');
const authConnection = required('E2E_AUTH_CONNECTION');
const authServer = path.join(root, '../../authserver/HarishERP.AuthServer.Api/HarishERP.AuthServer.Api.csproj');
const appPort = appUrl.port || (appUrl.protocol === 'https:' ? '443' : '80');

export default defineConfig({
  testDir: './e2e',
  testMatch: '*.spec.ts',
  fullyParallel: false,
  workers: 1,
  reporter: 'list',
  timeout: 90_000,
  use: {
    baseURL: appUrl.origin,
    channel: 'msedge',
    headless: true,
    trace: 'retain-on-failure'
  },
  webServer: [
    {
      command: `dotnet run --project "${path.join(root, '../../backend/HarishERP.Api/HarishERP.Api.csproj')}" --no-build --no-launch-profile --urls ${apiUrl}`,
      url: `${apiUrl}/api/auth/status`,
      reuseExistingServer: false,
      timeout: 120_000,
      env: {
        ConnectionStrings__Default: apiConnection,
        ASPNETCORE_ENVIRONMENT: environment,
        ASPNETCORE_URLS: apiUrl,
        // Development appsettings defaults to SaaS mode (Tenancy:DatabaseTemplate), which skips
        // reference seed data. Whitespace values force single-tenant mode so the E2E API seeds.
        Tenancy__DatabaseTemplate: ' ',
        Tenancy__Key: ' '
      }
    },
    {
      // Standalone AuthServer owns login/refresh; same JWT key/issuer/audience as the API.
      command: `dotnet run --project "${authServer}" --no-build --no-launch-profile --urls ${authUrl}`,
      url: `${authUrl}/api/auth/status`,
      reuseExistingServer: false,
      timeout: 120_000,
      env: {
        ConnectionStrings__AuthConnection: authConnection,
        ASPNETCORE_ENVIRONMENT: environment,
        ASPNETCORE_URLS: authUrl
      }
    },
    {
      command: `npx ng serve --host ${appUrl.hostname} --port ${appPort} --proxy-config proxy.conf.js`,
      url: `${appUrl.origin}/login`,
      reuseExistingServer: false,
      timeout: 180_000
    }
  ]
});