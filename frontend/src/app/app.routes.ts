import { Routes } from '@angular/router';
import { authGuard, guestGuard } from './core/auth/auth.guard';
import { AboutComponent } from './public/about/about.component';
import { ContactComponent } from './public/contact/contact.component';
import { DemoComponent } from './public/demo/demo.component';
import { DevelopersComponent } from './public/developers/developers.component';
import { FeaturesComponent } from './public/features/features.component';
import { HomeComponent } from './public/home/home.component';
import { PrivacyComponent } from './public/privacy/privacy.component';
import { LoginComponent } from './workspace/auth/login.component';
import { RegisterFirmComponent } from './workspace/auth/register-firm.component';
import { WorkspaceShellComponent } from './workspace/layout/workspace-shell.component';

export const routes: Routes = [
  { path: '', component: HomeComponent },
  { path: 'features', component: FeaturesComponent },
  { path: 'demo', component: DemoComponent },
  { path: 'developers', component: DevelopersComponent },
  { path: 'about', component: AboutComponent },
  { path: 'contact', component: ContactComponent },
  { path: 'privacy', component: PrivacyComponent },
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
      {
        path: 'dashboard',
        loadComponent: () =>
          import('./workspace/dashboard/dashboard.component').then((m) => m.DashboardComponent),
      },
      {
        path: 'reports',
        loadComponent: () =>
          import('./workspace/reports/reports.component').then((m) => m.ReportsComponent),
      },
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
      {
        path: 'invoices',
        loadComponent: () =>
          import('./workspace/invoices/invoices-list.component').then(
            (m) => m.InvoicesListComponent,
          ),
      },
      {
        path: 'invoices/new',
        loadComponent: () =>
          import('./workspace/invoices/invoice-draft-builder.component').then(
            (m) => m.InvoiceDraftBuilderComponent,
          ),
      },
      {
        path: 'invoices/:id',
        loadComponent: () =>
          import('./workspace/invoices/invoice-detail.component').then(
            (m) => m.InvoiceDetailComponent,
          ),
      },
      {
        path: 'payments',
        loadComponent: () =>
          import('./workspace/payments/payments.component').then((m) => m.PaymentsComponent),
      },
      {
        path: 'demo-outbox',
        loadComponent: () =>
          import('./workspace/demo-outbox/demo-outbox.component').then(
            (m) => m.DemoOutboxComponent,
          ),
      },
      {
        path: 'audit',
        loadComponent: () =>
          import('./workspace/audit/audit-log.component').then((m) => m.AuditLogComponent),
      },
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
