# Release checklist

Use this before tagging or deploying a HarishERP release. Build once, promote the same ZIP.

## Version

- [ ] `VERSION`, `CHANGELOG.md`, `src/backend/Directory.Build.props`, and `src/authserver/Directory.Build.props` agree on the release version.
- [ ] `CHANGELOG.md` has the release notes/date.

## Verification (repeatable)

Run from the repo root:

```powershell
powershell -ExecutionPolicy Bypass -File deployment\scripts\verify-all.ps1
powershell -ExecutionPolicy Bypass -File deployment\scripts\publish.ps1 -SkipFrontend
```

- [ ] `verify-all.ps1` passes (backend/AuthServer tests, frontend builds/tests/E2E as available).
- [ ] `publish.ps1` completes and the secret scan passes.
- [ ] On a clean Windows host: run `install.ps1`/upgrade steps, then `verify-install.ps1 -AppUrl https://<host>`.
- [ ] Smoke test: login, create/print invoice PDF, export a report, trash/restore, recurring invoice generation.

## Deploy safety

- [ ] DB and uploads backup taken before deploy (`deployment/scripts/backup-databases.ps1`).
- [ ] Previous release ZIP/folder kept for rollback.
- [ ] Deploy the same tested ZIP to staging -> UAT -> production (no rebuild per environment).
- [ ] Production config/secrets/certs are set via machine env vars or secret store, not in Git.

## Known limits

- [ ] E-invoice/e-way bill are local references only unless a signed GSP/NIC adapter is configured and verified.
- [ ] UPI is a local link/QR only; no payment confirmation/reconciliation.
- [ ] OCR and email/SMS/WhatsApp/push delivery need configured gateways and live verification.
- [ ] Public core is one tenant per instance/database; no shared-DB multi-tenancy.
