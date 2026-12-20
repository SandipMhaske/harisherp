# Mobile apps (Salesman and Delivery)

HarishERP Salesman and Delivery are Angular apps wrapped with Capacitor for Android/iOS.

## Prerequisites

- Node.js 20+
- Android Studio + Android SDK (for Android)
- Xcode on macOS (for iOS)

## Build web assets

```powershell
npm --prefix src/frontend/harisherp ci
npm --prefix src/frontend/harisherp run build:salesman
npm --prefix src/frontend/harisherp run build:delivery
```

## Add native projects (first time)

```powershell
cd src/frontend/harisherp
npx cap add android --config capacitor.salesman.config.ts
npx cap add android --config capacitor.delivery.config.ts
```

Use separate native project folders per app (rename/move the generated `android` folder after each add, or use Capacitor's `--config` with distinct project roots) before adding the second app. If you prefer, generate and maintain each mobile app in its own workspace checkout.

## Sync and open

```powershell
cd src/frontend/harisherp
npm run mobile:salesman:sync
npx cap open android --config capacitor.salesman.config.ts
```

For Delivery, use `mobile:delivery:sync` and `capacitor.delivery.config.ts`.

## Live reload (dev)

Set `CAP_SERVER_URL` to your dev machine URL (Android emulator uses `http://10.0.2.2:4201` for Salesman, `:4202` for Delivery), then run `cap sync` and launch from Android Studio.

## Notes

- The app still needs the HarishERP API/AuthServer reachable over HTTPS in production.
- Keep `cleartext` off for production; use HTTPS.
- Native `android/`/`ios/` folders are generated locally and should be reviewed before committing.
