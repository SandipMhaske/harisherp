import { Component } from '@angular/core';
import { CommonModule } from '@angular/common';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { AuthService } from '../../core/auth/auth.service';

@Component({
  selector: 'app-shell', standalone: true,
  imports: [CommonModule, RouterOutlet, RouterLink, RouterLinkActive],
  template: `
  <div class="shell">
    <header class="topbar">
      <div class="brand">
        <div class="logo">H</div>
        <div>
          <div class="brand-title">HarishERP Delivery</div>
          <div class="brand-sub">{{ auth.userName }}<span *ngIf="auth.tenantKey"> · {{ auth.tenantKey }}</span></div>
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
      <button routerLink="/deliveries" routerLinkActive="active" type="button"><span class="navicon" aria-hidden="true">D</span><span>Deliveries</span></button>
      <button routerLink="/more" routerLinkActive="active" type="button"><span class="navicon" aria-hidden="true">M</span><span>More</span></button>
    </nav>
  </div>`
})
export class ShellComponent {
  online = navigator.onLine;
  constructor(public auth: AuthService) {
    window.addEventListener('online', () => this.online = true);
    window.addEventListener('offline', () => this.online = false);
  }
  logout() { this.auth.logout(); }
}
