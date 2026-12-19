# Delivery App (HarishERP)

Mobile-first Angular app for delivery staff, backed by the tenant delivery APIs.

## Run

- Run the tenant API (`HarishERP.Api`).
- Run the app from the main frontend workspace:

  ```powershell
  cd src/frontend/harisherp
  npm run start:delivery   # http://localhost:4202, proxies to the API
  ```

## Screens

- Login (AuthServer) and auth callback
- Home
- Deliveries list and delivery detail (status and delivery updates)
- More (additional delivery actions/settings)

## Notes

- Tenant is resolved from auth context; clients must not send `TenantId`.
- Sign in with a tenant user authorized for delivery operations.
