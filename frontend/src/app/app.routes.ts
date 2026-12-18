import { Routes } from '@angular/router';
import { authGuard, guestGuard } from './core/auth/auth.guard';
import { HomeComponent } from './public/home.component';
import { LoginComponent } from './workspace/auth/login.component';
import { RegisterFirmComponent } from './workspace/auth/register-firm.component';
import { WorkspaceSectionComponent } from './workspace/dashboard/workspace-section.component';
import { WorkspaceShellComponent } from './workspace/layout/workspace-shell.component';
import { FirmSettingsComponent } from './workspace/settings/firm-settings.component';

export const routes: Routes = [
  { path: '', component: HomeComponent },
  { path: 'login', component: LoginComponent, canActivate: [guestGuard] },
  { path: 'register', component: RegisterFirmComponent, canActivate: [guestGuard] },
  {
    path: 'app',
    component: WorkspaceShellComponent,
    canActivate: [authGuard],
    children: [
      { path: '', pathMatch: 'full', redirectTo: 'dashboard' },
      { path: 'dashboard', component: WorkspaceSectionComponent, data: { title: 'Dashboard' } },
      { path: 'matters', component: WorkspaceSectionComponent, data: { title: 'Matters' } },
      { path: 'time', component: WorkspaceSectionComponent, data: { title: 'Log Time' } },
      { path: 'invoices', component: WorkspaceSectionComponent, data: { title: 'Invoices' } },
      { path: 'settings', component: FirmSettingsComponent },
    ],
  },
  { path: '**', redirectTo: '' },
];
