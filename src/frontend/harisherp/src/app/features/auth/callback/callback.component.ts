import { Component, OnInit, inject } from '@angular/core';
import { Router } from '@angular/router';
import { AuthService } from '../../../core/auth/auth.service';

@Component({
  selector: 'app-auth-callback',
  standalone: true,
  template: '<main class="login-page"><section class="login-card"><p class="login-sub">Signing in...</p></section></main>'
})
export class CallbackComponent implements OnInit {
  private auth = inject(AuthService);
  private router = inject(Router);
  async ngOnInit() {
    const ok = await this.auth.completeSsoLogin();
    this.router.navigateByUrl(ok ? '/dashboard' : '/login');
  }
}
