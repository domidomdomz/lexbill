import { Routes } from '@angular/router';
import { authGuard, guestGuard } from './core/auth/auth.guard';
import { HomeComponent } from './public/home.component';
import { LoginComponent } from './workspace/auth/login.component';
import { RegisterFirmComponent } from './workspace/auth/register-firm.component';
import { WorkspaceSectionComponent } from './workspace/dashboard/workspace-section.component';
import { WorkspaceShellComponent } from './workspace/layout/workspace-shell.component';

export const routes: Routes = [
  { path: '', component: HomeComponent },
  { path: 'login', component: LoginComponent, canActivate: [guestGuard] },
  { path: 'register', component: RegisterFirmComponent, canActivate: [guestGuard] },
  {
    path: 'i/:token',
    loadComponent: () =>
      import('./portal/client-invoice.component').then((m) => m.ClientInvoiceComponent),
  },
  {
    path: 'app',
    component: WorkspaceShellComponent,
    canActivate: [authGuard],
    children: [
      { path: '', pathMatch: 'full', redirectTo: 'dashboard' },
      { path: 'dashboard', component: WorkspaceSectionComponent, data: { title: 'Dashboard' } },
      {
        path: 'contacts',
        loadComponent: () =>
          import('./workspace/contacts/contacts-list.component').then(
            (m) => m.ContactsListComponent,
          ),
      },
      {
        path: 'contacts/:id',
        loadComponent: () =>
          import('./workspace/contacts/contact-detail.component').then(
            (m) => m.ContactDetailComponent,
          ),
      },
      {
        path: 'leads',
        loadComponent: () =>
          import('./workspace/leads/leads-board.component').then((m) => m.LeadsBoardComponent),
      },
      {
        path: 'conflicts',
        loadComponent: () =>
          import('./workspace/conflicts/conflict-check.component').then(
            (m) => m.ConflictCheckComponent,
          ),
      },
      {
        path: 'matters',
        loadComponent: () =>
          import('./workspace/matters/matters-list.component').then((m) => m.MattersListComponent),
      },
      {
        path: 'matters/:id',
        loadComponent: () =>
          import('./workspace/matters/matter-detail.component').then(
            (m) => m.MatterDetailComponent,
          ),
      },
      {
        path: 'time',
        loadComponent: () =>
          import('./workspace/time/time-log.component').then((m) => m.TimeLogComponent),
      },
      {
        path: 'expenses',
        loadComponent: () =>
          import('./workspace/expenses/expenses.component').then((m) => m.ExpensesComponent),
      },
      {
        path: 'rates',
        loadComponent: () =>
          import('./workspace/rates/rate-cards.component').then((m) => m.RateCardsComponent),
      },
      { path: 'invoices', component: WorkspaceSectionComponent, data: { title: 'Invoices' } },
      {
        path: 'settings',
        loadComponent: () =>
          import('./workspace/settings/firm-settings.component').then(
            (m) => m.FirmSettingsComponent,
          ),
      },
    ],
  },
  { path: '**', redirectTo: '' },
];
