import { Routes } from '@angular/router';
import { authGuard } from './core/auth/auth.guard';
import { LoginComponent } from './features/login/login.component';
import { CallbackComponent } from './features/auth-callback/callback.component';
import { ShellComponent } from './features/shell/shell.component';
import { HomeComponent } from './features/home/home.component';
import { DeliveriesComponent } from './features/deliveries/deliveries.component';
import { DeliveryDetailComponent } from './features/deliveries/delivery-detail.component';
import { MoreComponent } from './features/more/more.component';

export const routes: Routes = [
  { path: 'login', component: LoginComponent },
  { path: 'auth/callback', component: CallbackComponent },
  { path: '', component: ShellComponent, canActivate: [authGuard], children: [
    { path: '', component: HomeComponent },
    { path: 'deliveries', component: DeliveriesComponent },
    { path: 'deliveries/:id', component: DeliveryDetailComponent },
    { path: 'more', component: MoreComponent },
  ]},
  { path: '**', redirectTo: '' }
];
