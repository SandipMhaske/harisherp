import { Routes } from '@angular/router';
import { authGuard } from './core/auth/auth.guard';
import { LoginComponent } from './features/login/login.component';
import { CallbackComponent } from './features/auth-callback/callback.component';
import { ShellComponent } from './features/shell/shell.component';
import { HomeComponent } from './features/home/home.component';
import { VisitsComponent } from './features/visits/visits.component';
import { CustomersComponent } from './features/customers/customers.component';
import { OrdersComponent } from './features/orders/orders.component';
import { CollectionsComponent } from './features/collections/collections.component';
import { LeadsComponent } from './features/leads/leads.component';
import { ExpensesComponent } from './features/expenses/expenses.component';
import { ReturnsComponent } from './features/returns/returns.component';
import { IssuesComponent } from './features/issues/issues.component';
import { MoreComponent } from './features/more/more.component';

export const routes: Routes = [
  { path: 'login', component: LoginComponent },
  { path: 'auth/callback', component: CallbackComponent },
  { path: '', component: ShellComponent, canActivate: [authGuard], children: [
    { path: '', component: HomeComponent },
    { path: 'visits', component: VisitsComponent },
    { path: 'orders', component: OrdersComponent },
    { path: 'customers', component: CustomersComponent },
    { path: 'collections', component: CollectionsComponent },
    { path: 'leads', component: LeadsComponent },
    { path: 'expenses', component: ExpensesComponent },
    { path: 'returns', component: ReturnsComponent },
    { path: 'issues', component: IssuesComponent },
    { path: 'more', component: MoreComponent },
  ]},
  { path: '**', redirectTo: '' }
];
