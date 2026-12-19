# HarishERP Tenant Frontend

Angular 21 single-page application for the HarishERP tenant ERP. The Angular workspace in this folder also includes the salesman (`harisherp-salesman`) and delivery (`harisherp-delivery`) apps in `salesman/` and `delivery/`.

## Run locally

```powershell
npm ci
npm start
```

Open `http://localhost:4200`. The app expects the tenant API on `http://localhost:5100` and AuthServer on `http://localhost:5101` (override through `API_PROXY_TARGET` / `AUTH_PROXY_TARGET` in a local, gitignored `.env`; copy `.env.example` to start).

Other apps in the same workspace:

```powershell
npm run start:salesman   # http://localhost:4201
npm run start:delivery   # http://localhost:4202
```

Copy `src/frontend/harisherp/.env.example` to `.env` if needed; do not commit `.env`.

## Build and test

```powershell
npm run build
npm run build:salesman
npm run build:delivery
npm test
npm run test:e2e
```

The service worker at `public/sw.js` is push-only and intentionally does not cache or intercept fetches.
