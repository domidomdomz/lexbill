import { Component, inject, signal } from '@angular/core';
import { Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { AuthService } from '../../core/auth/auth.service';

@Component({
  selector: 'app-workspace-shell',
  standalone: true,
  imports: [RouterOutlet, RouterLink, RouterLinkActive],
  template: `
    <div
      class="min-h-screen bg-slate-50 text-slate-900 lg:flex"
      [style.--firm-accent]="auth.firmAccentColor()"
    >
      <!-- Desktop Sidebar -->
      <aside
        class="hidden lg:flex lg:w-64 lg:flex-col lg:fixed lg:inset-y-0 bg-white border-r border-slate-200"
      >
        <div class="flex items-center gap-3 px-5 py-4 border-b border-slate-200">
          <div
            class="h-9 w-9 rounded-lg flex items-center justify-center text-white font-semibold text-sm shrink-0"
            [style.background-color]="auth.firmAccentColor()"
          >
            {{ firmInitials() }}
          </div>
          <div class="min-w-0">
            <p class="text-sm font-semibold text-slate-900 truncate">
              {{ auth.user()?.firm?.name ?? 'LexBill' }}
            </p>
            <p class="text-xs text-slate-500 truncate">
              {{ auth.user()?.fullName }} · {{ auth.user()?.role }}
            </p>
          </div>
        </div>

        <nav class="flex-1 px-3 py-4 space-y-1" aria-label="Primary navigation">
          <a
            routerLink="/app/dashboard"
            routerLinkActive="bg-slate-100 text-slate-900 font-semibold"
            class="flex items-center gap-3 px-3 py-2.5 rounded-lg text-sm text-slate-700 hover:bg-slate-50"
          >
            Dashboard
          </a>
          <a
            routerLink="/app/contacts"
            routerLinkActive="bg-slate-100 text-slate-900 font-semibold"
            class="flex items-center gap-3 px-3 py-2.5 rounded-lg text-sm text-slate-700 hover:bg-slate-50"
          >
            Contacts
          </a>
          <a
            routerLink="/app/leads"
            routerLinkActive="bg-slate-100 text-slate-900 font-semibold"
            class="flex items-center gap-3 px-3 py-2.5 rounded-lg text-sm text-slate-700 hover:bg-slate-50"
          >
            Leads
          </a>
          <a
            routerLink="/app/conflicts"
            routerLinkActive="bg-slate-100 text-slate-900 font-semibold"
            class="flex items-center gap-3 px-3 py-2.5 rounded-lg text-sm text-slate-700 hover:bg-slate-50"
          >
            Conflict Check
          </a>
          <a
            routerLink="/app/matters"
            routerLinkActive="bg-slate-100 text-slate-900 font-semibold"
            class="flex items-center gap-3 px-3 py-2.5 rounded-lg text-sm text-slate-700 hover:bg-slate-50"
          >
            Matters
          </a>
          <a
            routerLink="/app/time"
            routerLinkActive="bg-slate-100 text-slate-900 font-semibold"
            class="flex items-center gap-3 px-3 py-2.5 rounded-lg text-sm text-slate-700 hover:bg-slate-50"
          >
            + Log Time
          </a>
          <a
            routerLink="/app/invoices"
            routerLinkActive="bg-slate-100 text-slate-900 font-semibold"
            class="flex items-center gap-3 px-3 py-2.5 rounded-lg text-sm text-slate-700 hover:bg-slate-50"
          >
            Invoices
          </a>
          <a
            routerLink="/app/settings"
            routerLinkActive="bg-slate-100 text-slate-900 font-semibold"
            class="flex items-center gap-3 px-3 py-2.5 rounded-lg text-sm text-slate-700 hover:bg-slate-50"
          >
            Firm Settings
          </a>
        </nav>

        <div class="p-4 border-t border-slate-200">
          <button
            type="button"
            (click)="onLogout()"
            class="w-full px-3 py-2 text-sm font-medium text-slate-700 bg-slate-100 hover:bg-slate-200 rounded-lg transition-colors cursor-pointer"
          >
            Sign Out
          </button>
        </div>
      </aside>

      <!-- Mobile Top Bar -->
      <header
        class="lg:hidden sticky top-0 z-20 flex items-center justify-between px-4 py-3 bg-white border-b border-slate-200"
      >
        <div class="flex items-center gap-2.5 min-w-0">
          <div
            class="h-8 w-8 rounded-lg flex items-center justify-center text-white font-semibold text-xs shrink-0"
            [style.background-color]="auth.firmAccentColor()"
          >
            {{ firmInitials() }}
          </div>
          <div class="min-w-0">
            <p class="text-sm font-semibold text-slate-900 truncate">
              {{ auth.user()?.firm?.name ?? 'LexBill' }}
            </p>
            <p class="text-[11px] text-slate-500 truncate">{{ auth.user()?.role }}</p>
          </div>
        </div>
        <a
          routerLink="/app/settings"
          class="text-xs font-medium px-2.5 py-1.5 rounded-md border border-slate-200 text-slate-700"
        >
          Settings
        </a>
      </header>

      <!-- Main Content -->
      <main class="flex-1 lg:pl-64 pb-20 lg:pb-8">
        <div class="max-w-5xl mx-auto px-4 py-5 sm:px-6 lg:px-8">
          <router-outlet />
        </div>
      </main>

      <!-- Mobile More Sheet -->
      @if (moreOpen()) {
        <div
          class="lg:hidden fixed inset-0 z-30 bg-slate-900/40"
          (click)="moreOpen.set(false)"
          aria-hidden="true"
        ></div>
        <div
          class="lg:hidden fixed inset-x-0 bottom-16 z-40 bg-white border-t border-slate-200 rounded-t-2xl p-4 shadow-xl space-y-2"
          role="dialog"
          aria-label="More navigation"
        >
          <div class="flex items-center justify-between pb-2 border-b border-slate-100">
            <span class="text-xs font-semibold uppercase tracking-wide text-slate-500">
              {{ auth.user()?.fullName }} ({{ auth.user()?.role }})
            </span>
            <button
              type="button"
              (click)="moreOpen.set(false)"
              class="text-xs text-slate-500 px-2 py-1"
            >
              Close
            </button>
          </div>
          <a
            routerLink="/app/contacts"
            (click)="moreOpen.set(false)"
            class="block px-3 py-2.5 rounded-lg text-sm font-medium text-slate-800 hover:bg-slate-50"
          >
            Contacts
          </a>
          <a
            routerLink="/app/leads"
            (click)="moreOpen.set(false)"
            class="block px-3 py-2.5 rounded-lg text-sm font-medium text-slate-800 hover:bg-slate-50"
          >
            Leads Pipeline
          </a>
          <a
            routerLink="/app/conflicts"
            (click)="moreOpen.set(false)"
            class="block px-3 py-2.5 rounded-lg text-sm font-medium text-slate-800 hover:bg-slate-50"
          >
            Conflict Check
          </a>
          <a
            routerLink="/app/settings"
            (click)="moreOpen.set(false)"
            class="block px-3 py-2.5 rounded-lg text-sm font-medium text-slate-800 hover:bg-slate-50"
          >
            Firm Settings &amp; Customization
          </a>
          <button
            type="button"
            (click)="onLogout()"
            class="w-full text-left px-3 py-2.5 rounded-lg text-sm font-medium text-red-600 hover:bg-red-50"
          >
            Sign Out
          </button>
        </div>
      }

      <!-- Mobile Bottom Navigation (390px-first) -->
      <nav
        class="lg:hidden fixed inset-x-0 bottom-0 z-30 bg-white border-t border-slate-200 grid grid-cols-5 h-16"
        aria-label="Mobile bottom navigation"
      >
        <a
          routerLink="/app/dashboard"
          routerLinkActive="font-semibold text-slate-900"
          class="flex flex-col items-center justify-center text-[11px] text-slate-500"
        >
          <span>Dashboard</span>
        </a>
        <a
          routerLink="/app/matters"
          routerLinkActive="font-semibold text-slate-900"
          class="flex flex-col items-center justify-center text-[11px] text-slate-500"
        >
          <span>Matters</span>
        </a>
        <a
          routerLink="/app/time"
          class="flex flex-col items-center justify-center"
        >
          <span
            class="px-2.5 py-1.5 rounded-full text-white text-[11px] font-semibold shadow-sm"
            [style.background-color]="auth.firmAccentColor()"
          >
            + Log Time
          </span>
        </a>
        <a
          routerLink="/app/invoices"
          routerLinkActive="font-semibold text-slate-900"
          class="flex flex-col items-center justify-center text-[11px] text-slate-500"
        >
          <span>Invoices</span>
        </a>
        <button
          type="button"
          (click)="moreOpen.set(!moreOpen())"
          class="flex flex-col items-center justify-center text-[11px] text-slate-500"
        >
          <span>More</span>
        </button>
      </nav>
    </div>
  `,
})
export class WorkspaceShellComponent {
  readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  readonly moreOpen = signal(false);

  firmInitials(): string {
    const name = this.auth.user()?.firm?.name ?? 'LB';
    return name
      .split(/\s+/)
      .filter(Boolean)
      .slice(0, 2)
      .map((part) => part[0]?.toUpperCase() ?? '')
      .join('');
  }

  async onLogout(): Promise<void> {
    this.moreOpen.set(false);
    await this.auth.logout();
    await this.router.navigateByUrl('/login');
  }
}
