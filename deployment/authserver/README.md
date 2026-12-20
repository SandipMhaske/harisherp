# Deploying standalone HarishERP.AuthServer

`HarishERP.AuthServer` is a self-hosted identity server built on **ASP.NET Core Identity** and **OpenIddict 5.0** on **.NET 10**. It does not require Duende IdentityServer or an external paid identity provider; you only pay for your hosting and SQL Server.

## What it provides

- `/api/auth/*`: `setup`, `login`, `refresh`, `logout`, `me`, `accounts`, `change-password`, `2fa/*`, `status`, `health`. Tokens are HS256 JWT with issuer/audience `HarishERP`.
- OpenIddict `/connect/*` (authorization-code+PKCE, password, client-credentials, refresh), `/connect/userinfo`, `/connect/introspect`, `/connect/logout`, scope `harisherp_api`.
- Admin MVC at `/Admin`. Server-side `permission` + `tenant_id` + `module` claims.
- Rotating SHA-256 refresh tokens in families; replay revokes the family.
- TOTP no-replay and an in-process auth rate limit (10/min by default, `Security:AuthRateLimitPerMinute`).
- Anonymous `/health` and append-only `audit_logs`.

## Production model

One AuthServer instance serves one tenant with its own `AuthServer_<Tenant>` database. To host multiple customers, run a separate AuthServer instance, tenant API and SQL databases per customer. Shared-database `TenantId` isolation (`Tenancy__SharedDatabase=true`) and multi-tenant hosting from one instance are not supported in this build; AuthServer refuses to start when that setting is true.

- For the supported single-tenant install, leave `Tenancy__Key` empty or set it to the same `<tenant-key>` on AuthServer and `HarishERP.Api`. If `HarishERP.Api` has `Tenancy__Key` set, also set `ConnectionStrings__TenantDatabases__<tenant-key>` to that tenant database; otherwise leave `Tenancy__Key` empty on both so `ConnectionStrings__Default` is used.
- `tenant_id` is emitted from `Tenancy__Key` when set; do not put tenant ids in the browser.
- No implicit super-admin access to tenant business data.

## Required environment

Never commit real values; the full list is in `deployment/authserver/.env.example`.

```text
ASPNETCORE_ENVIRONMENT=Production
Jwt__Key=<strong random >=32, not a placeholder/dev value>   # must equal HarishERP.Api Jwt__Key
Jwt__Issuer=HarishERP
Jwt__Audience=HarishERP
ConnectionStrings__AuthConnection=<SQL Server, auth db>
Cors__AllowedOrigins__0=https://app.example                 # explicit origins only; no wildcard in prod
AngularAppUrl=https://app.example
OpenIddict__Issuer=https://app.example                     # public app/auth origin reached through the proxy
OpenIddict__ApiClientSecret=<strong random secret>
OpenIddict__SpaRedirectUris__0=https://app.example/auth/callback
OpenIddict__SpaPostLogoutRedirectUris__0=https://app.example/
OpenIddict__SigningCertPath=/run/secrets/signing.pfx
OpenIddict__EncryptionCertPath=/run/secrets/encryption.pfx
# plus certificate passwords, OpenIddict client IDs/scope/resource
# (non-secret defaults in appsettings.json) and optional notification credentials
```

`Program`/`OpenIddictSeeder` throw on startup in Production if `Jwt__Key` is missing, a placeholder or shorter than 32 characters; if CORS or `AngularAppUrl` is missing; if OpenIddict client IDs/scope/resource/redirect arrays/API client secret are missing; or if persisted signing/encryption certificates are not configured. Secrets come from environment variables or a secret manager only, never `appsettings.json` or source.

## Deploy steps

1. Build: `dotnet publish src/authserver/HarishERP.AuthServer.Api -c Release -o out`
   (or `docker build -f src/authserver/Dockerfile -t harisherp-authserver .`).
2. Provision a SQL Server database `AuthServer_<Tenant>`; apply the schema with `database/migrations/authserver.sql` or EF migrations:
   `dotnet ef database update --project src/authserver/HarishERP.AuthServer.Api --connection "<auth connection>"`.
   `Microsoft.EntityFrameworkCore.Tools` is referenced. `EnsureCreated` only helps a fresh empty database; production uses migrations.
3. Back up the database first. `deployment/scripts/migrate-tenant-users-to-authserver.sql` can copy tenant users, verbatim password hashes, TOTP state and roles into the AuthServer database. Rollback is restoring the `.bak` file.
4. Set `Jwt__Key`, `OpenIddict__ApiClientSecret` and certificate settings from the secret store; ensure `HarishERP.Api` uses the same key, issuer and audience and reaches AuthServer's JWKS endpoint (for example set `AuthServer__JwksUrl` to the loopback `/.well-known/jwks`, or rely on the public issuer `/.well-known/jwks`).
5. Put both APIs behind one reverse proxy over HTTPS on the public app origin:
   - `/auth-api` -> AuthServer (path stripped) [frontend `AUTH_API`]
   - `/api`, `/hubs` -> `HarishERP.Api`
   - `/connect`, `/.well-known` and `/Admin` -> AuthServer (path unchanged) for SSO, discovery/JWKS and the Admin UI
   - Set `OpenIddict__Issuer` to that public origin and `OpenIddict__SpaRedirectUris__0` to `<origin>/auth/callback`; the SPA SSO button uses same-origin `/connect/authorize` and `/connect/token`.
   - Rate-limit `/auth-api/api/auth/*` and `/connect/*` at the proxy as well.
   - Loopback proxies are trusted automatically. If the proxy is on another host or container, set `ForwardedHeaders__KnownProxies__0=<proxy IP>` or `ForwardedHeaders__KnownNetworks__0=<proxy CIDR>` (comma-free indexed keys: `__0`, `__1`, ...) on both AuthServer and `HarishERP.Api`.
   - Set `AllowedHosts`.
6. Set the explicit CORS allow-list (`Cors__AllowedOrigins__0` and so on); do not use wildcards in production.
7. Run `GET /health` and `GET /api/auth/status`.
8. Run AuthServer as a non-root user, with a read-only file system where possible and secrets supplied through environment variables or a secret store.

## Operational notes

- No `Duende.*`, `Auth0`, `IdentityServer` or paid identity packages are required; the server uses OpenIddict and `Microsoft.AspNetCore.Identity`.
- No secrets are committed. Production startup validates required secret and certificate configuration.
- OpenIddict `/connect/*` is not rate-limited in-process in this build; rate-limit it at the reverse proxy.
- A live production deployment (HTTPS, SQL Server authentication, proxy rate limiting, secret rotation and load testing) is operator-run and should be validated on the target environment before go-live.
