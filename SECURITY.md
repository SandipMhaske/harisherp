# Security policy

## Supported versions

HarishERP is under active development. Security fixes are applied to the latest `main` branch and the latest release; older versions are not separately maintained unless announced.

The project is not yet production-signed-off. Review the deployment documentation and validate the system in your own environment before handling production data.

## Reporting a vulnerability

Do not report security vulnerabilities through public GitHub issues, discussions or pull requests.

Use GitHub's private vulnerability reporting for this repository (the **Report a vulnerability** button on the Security tab) and include:

- a short description of the issue and its impact;
- affected component (tenant API, AuthServer, or frontend) and version/commit;
- reproduction steps or a minimal proof of concept;
- any suggested mitigation.

Please remove real customer data, credentials, JWTs, database dumps, `.env` files and other secrets from logs and screenshots before submitting a report.

We will acknowledge reports as soon as practical and coordinate a fix and disclosure timeline with the reporter. There is no bug bounty program at this time.

## Scope and deployment notes

- In scope: the open-source code in this repository (tenant API, AuthServer, and frontend apps).
- Out of scope: the separately maintained proprietary SaaS control plane, third-party services and infrastructure, and findings that require a compromised host or valid production credentials.
- Production deployments must use HTTPS, strong unique secrets, persisted OpenIddict signing/encryption certificates, an explicit CORS allow-list, database backups and reverse-proxy rate limiting. See `deployment/` for the current deployment notes.
- Database backups, uploads and logs contain business data. Store and share them only through encrypted, access-controlled channels.
