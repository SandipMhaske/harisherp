import { bootstrapApplication } from '@angular/platform-browser';
import { appConfig } from './app/app.config';
import { AppComponent } from './app/app.component';

if ('serviceWorker' in navigator) {
  navigator.serviceWorker.register('/sw.js').catch(() => { /* push unavailable; the app still works */ });
}

bootstrapApplication(AppComponent, appConfig)
  .catch((err) => console.error(err));
