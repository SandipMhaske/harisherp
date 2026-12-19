import { Component, OnDestroy, OnInit, ViewChild } from '@angular/core';
import { DatePipe } from '@angular/common';
import { NavigationEnd, Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { filter, fromEvent, Subject, takeUntil } from 'rxjs';
import { AuthService } from '../../core/auth/auth.service';
import { CommandPaletteComponent } from '../../core/navigation/command-palette/command-palette.component';
import { NavGroup, findNavTitle, visibleNavGroups } from '../../core/navigation/nav.config';
import { SyncService } from '../../core/offline/sync.service';
import { SignalrService } from '../../core/realtime/signalr.service';
import { ExpiryService } from '../../features/expiry/expiry.service';

@Component({
  selector: 'app-main-layout',
  standalone: true,
  imports: [RouterOutlet, RouterLink, RouterLinkActive, DatePipe, CommandPaletteComponent],
  templateUrl: './main-layout.component.html',
  styleUrl: './main-layout.component.css'
})
export class MainLayoutComponent implements OnInit, OnDestroy {
  @ViewChild(CommandPaletteComponent) palette?: CommandPaletteComponent;

  groups: NavGroup[] = [];
  quickActions: { label: string; route: string }[] = [];
  pageSection = 'Workspace';
  pageTitle = 'Dashboard';
  today = new Date();
  pending = 0;
  notifications = { expired: [] as any[], expiring: [] as any[] };
  showNotifs = false;
  quickOpen = false;
  sidebarOpen = false;
  online = typeof navigator !== 'undefined' ? navigator.onLine : true;
  alertsCheckedAt: Date | null = null;
  alertsError = '';

  private readonly destroy$ = new Subject<void>();
  private readonly onEntityChanged = () => this.refreshAlerts();
  private alertsTimer?: ReturnType<typeof setInterval>;

  constructor(
    public auth: AuthService,
    private router: Router,
    private sync: SyncService,
    private signalr: SignalrService,
    private expiry: ExpiryService
  ) {}

  get expiredCount(): number { return this.notifications.expired.length; }
  get expiringCount(): number { return this.notifications.expiring.length; }
  get alertCount(): number { return this.expiredCount + this.expiringCount; }

  ngOnInit(): void {
    this.groups = visibleNavGroups(this.auth.role);
    this.quickActions = [
      { label: 'New invoice', route: '/invoices/new' },
      { label: 'New receipt', route: '/receipts' },
      { label: 'New client', route: '/clients/new' },
      { label: 'New product', route: '/products/new' },
      { label: 'New expense', route: '/expenses' }
    ].filter(action => this.canOpen(action.route));
    this.updateTitle(this.router.url);

    this.router.events.pipe(
      filter((event): event is NavigationEnd => event instanceof NavigationEnd),
      takeUntil(this.destroy$)
    ).subscribe(event => {
      this.sidebarOpen = false;
      this.quickOpen = false;
      this.showNotifs = false;
      this.updateTitle(event.urlAfterRedirects);
    });

    this.signalr.start();
    this.signalr.on('entityChanged', this.onEntityChanged);
    this.refreshAlerts();
    this.refreshPending();
    this.alertsTimer = setInterval(() => this.refreshAlerts(), 10 * 60 * 1000);

    fromEvent(window, 'online').pipe(takeUntil(this.destroy$)).subscribe(() => {
      this.online = true;
      if (this.auth.isAuthenticated()) this.syncNow();
    });
    fromEvent(window, 'offline').pipe(takeUntil(this.destroy$)).subscribe(() => this.online = false);
  }

  ngOnDestroy(): void {
    this.destroy$.next();
    this.destroy$.complete();
    this.signalr.off('entityChanged', this.onEntityChanged);
    if (this.alertsTimer) clearInterval(this.alertsTimer);
  }

  toggleSidebar(): void { this.sidebarOpen = !this.sidebarOpen; }

  refreshAlerts(): void {
    if (!this.auth.isAuthenticated()) return;
    this.expiry.alerts().subscribe({
      next: a => { this.notifications = { expired: a?.expired || [], expiring: a?.expiring || [] }; this.alertsCheckedAt = new Date(); this.alertsError = ''; },
      error: () => { this.alertsError = 'Could not refresh alerts.'; /* offline: keep the last known counts */ }
    });
  }

  openExpiry(): void {
    this.showNotifs = false;
    this.router.navigate(['/expiry']);
  }

  syncNow(): void {
    this.sync.sync().then(() => this.refreshPending());
  }

  logout(): void { this.auth.logout(); }

  logoutAll(): void {
    if (!confirm('Sign out of every device? You will need to log in again.')) return;
    this.auth.logoutAll();
  }

  private refreshPending(): void {
    if (!this.auth.isAuthenticated()) { this.pending = 0; return; }
    this.sync.pendingCount().then(n => this.pending = n);
  }

  private updateTitle(url: string): void {
    const title = findNavTitle(url);
    this.pageSection = title.section;
    this.pageTitle = title.title;
  }

  private canOpen(route: string): boolean {
    return this.groups.some(group => group.items.some(item => route === item.route || route.startsWith(item.route + '/')));
  }
}
