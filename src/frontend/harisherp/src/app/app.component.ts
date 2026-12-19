import { Component, OnDestroy, OnInit } from '@angular/core';
import { Router, RouterOutlet } from '@angular/router';
import { fromEvent, Subject, takeUntil } from 'rxjs';
import { AuthService } from './core/auth/auth.service';

@Component({
  selector: 'app-root',
  standalone: true,
  imports: [RouterOutlet],
  templateUrl: './app.component.html'
})
export class AppComponent implements OnInit, OnDestroy {
  private readonly destroy$ = new Subject<void>();
  private readonly shortcutRoutes: Record<string, string> = {
    '1': '/dashboard', '2': '/invoices/new', '3': '/clients', '4': '/products',
    '5': '/purchases', '6': '/expenses', '7': '/invoices', '8': '/deliveries', '9': '/reports'
  };

  constructor(public auth: AuthService, private router: Router) {}

  ngOnInit(): void {
    fromEvent<KeyboardEvent>(document, 'keydown').pipe(takeUntil(this.destroy$)).subscribe(e => {
      if (e.ctrlKey || e.altKey || e.metaKey || e.repeat) return;
      const el = e.target as HTMLElement | null;
      if (el && (el.isContentEditable ||
          ['INPUT', 'TEXTAREA', 'SELECT'].includes(el.tagName))) return;
      // Don't navigate away from an unsaved create form.
      if (this.router.url.includes('/new')) return;
      const route = this.shortcutRoutes[e.key];
      if (route && this.auth.isAuthenticated()) {
        e.preventDefault();
        this.router.navigate([route]);
      }
    });
  }

  ngOnDestroy(): void {
    this.destroy$.next();
    this.destroy$.complete();
  }
}
