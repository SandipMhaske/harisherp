# Salesman App (HarishERP)

Mobile-first Angular app for field sales (SFA), backed by tenant-scoped SFA APIs.

## Run

- Run the tenant API (`HarishERP.Api`); the tenant is resolved from the signed-in user's auth context.
- Run the app from the main frontend workspace:

  ```powershell
  cd src/frontend/harisherp
  npm run start:salesman   # http://localhost:4201, proxies to the API
  ```

## Login and setup

1. An AuthServer user must exist for the tenant and be linked to an ERP Employee (`ApplicationUser.EmployeeId`).
2. Create an active `SalesmanAssignment` for that employee and assign customers (`/api/v1/sfa/assignments`, `/api/v1/sfa/customer-assignments`, or More -> Admin setup).
3. Sign in with the tenant user in the salesman app.

## Modules

- Home: day start/end (GPS), KPIs, targets and quick actions.
- Visits: plan/check-in/out with GPS capture; geofence enforced when customer latitude/longitude and radius are configured.
- Customers: assigned customers, map link, call and plan visit.
- Orders: server-validated orders (product/stock/assignment/credit limit; optional approval workflow).
- Collections: idempotent receipt posting (online) or queued offline.
- Leads/Expenses/Returns/Issues: capture and list (offline queue supported).
- More/Admin: sync queue, device revoke, configuration (GPS/geofence/offline/payment/workflow), assignments/routes/territories/customer assignment, customer geo capture, targets and team summary.

## Notes

- Tenant is resolved from auth context; clients must not send `TenantId`.
- The offline queue is device-local and syncs via `/api/v1/sfa/sync/push` (idempotent). No background job or push.
- Geofence works only when customer latitude/longitude is saved and the configured radius is greater than 0.
