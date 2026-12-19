import { Component, OnDestroy } from '@angular/core';
import { CommonModule } from '@angular/common';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { AuthService } from '../../core/auth/auth.service';
import { SfaDataService } from '../sfa-data.service';

@Component({
  selector: 'app-shell', standalone: true,
  imports: [CommonModule, RouterOutlet, RouterLink, RouterLinkActive],
  template: `
  <div class="shell">
    <header class="topbar">
      <div class="brand">
        <div class="logo">H</div>
        <div>
          <div class="brand-title">HarishERP Sales</div>
          <div class="brand-sub">{{ data.profile?.employeeName || auth.userName }}<span *ngIf="auth.tenantKey"> · {{ auth.tenantKey }}</span></div>
        </div>
      </div>
      <div class="actions">
        <span class="badge" [class.ok]="online" [class.bad]="!online">{{ online ? 'Online' : 'Offline' }}</span>
        <button class="btn ghost sm" (click)="logout()">Sign out</button>
      </div>
    </header>
    <main class="app-main"><router-outlet /></main>
        <nav class="bottom-nav" aria-label="Primary">
      <button routerLink="/" routerLinkActive="active" [routerLinkActiveOptions]="{exact:true}" type="button"><span class="navicon" aria-hidden="true">H</span><span>Home</span></button>
      <button routerLink="/visits" routerLinkActive="active" type="button"><span class="navicon" aria-hidden="true">V</span><span>Visits</span></button>
      <button routerLink="/orders" routerLinkActive="active" type="button"><span class="navicon" aria-hidden="true">O</span><span>Orders</span></button>
      <button routerLink="/customers" routerLinkActive="active" type="button"><span class="navicon" aria-hidden="true">C</span><span>Customers</span></button>
      <button routerLink="/more" routerLinkActive="active" type="button"><span class="navicon" aria-hidden="true">M</span><span>More</span></button>
    </nav>
  </div>`
})
export class ShellComponent implements OnDestroy {
  online = navigator.onLine;
  private timer: any;
  constructor(public auth: AuthService, public data: SfaDataService) {
    window.addEventListener('online', this.onOnline);
    window.addEventListener('offline', this.onOffline);
    this.data.bootstrap();
    this.timer = setInterval(() => this.data.tryAutoSync(), 30000);
  }
  private onOnline = () => { this.online = true; this.data.tryAutoSync(); };
  private onOffline = () => { this.online = false; };
  logout() { this.auth.logout(); }
  ngOnDestroy() { clearInterval(this.timer); window.removeEventListener('online', this.onOnline); window.removeEventListener('offline', this.onOffline); }
}
