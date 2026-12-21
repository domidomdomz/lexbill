import { isPlatformBrowser } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import { Component, inject, OnInit, PLATFORM_ID, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { AuthService } from '../../core/auth/auth.service';
import { parseApiError } from '../../core/http/api-error';
import { PublicMetaService } from '../shared/public-meta.service';
import { PublicShellComponent } from '../shared/public-shell.component';

type DemoRole = 'FirmAdmin' | 'Attorney' | 'Billing';

interface DemoRoleCard {
  role: DemoRole;
  buttonLabel: string;
  persona: string;
  description: string;
}

interface DemoSummaryResponse {
  firmId: string;
  firmName: string;
  accentColorHex: string;
  currencyCode: string;
  counts: {
    contacts: number;
    leads: number;
    matters: number;
    invoices: number;
    payments: number;
  };
  sampleInvoicePublicToken?: string | null;
}

interface DemoResetResponse {
  firmId: string;
  firmName: string;
  resetAt: string;
  message: string;
}

@Component({
  selector: 'app-demo',
  standalone: true,
  imports: [RouterLink, PublicShellComponent],
  template: `
    <app-public-shell>
      <section class="max-w-5xl mx-auto px-4 sm:px-6 pt-12 pb-16 space-y-10">
        <div class="space-y-4">
          <p class="text-xs font-semibold uppercase tracking-widest text-[#1E3A5F]">
            Interactive Sandbox · Vanguard &amp; Reyes Law LLP
          </p>
          <h1 class="text-3xl sm:text-4xl font-bold tracking-tight text-slate-900">
            Explore LexBill in a live, resettable law firm sandbox
          </h1>
          <p class="max-w-3xl text-base text-slate-600">
            Sign in with one click as a Managing Partner, Senior Attorney, or Billing Specialist. Outbound
            invoice emails are captured safely in the in-app Demo Outbox rather than sent externally.
          </p>
        </div>

        @if (errorMessage()) {
          <div
            role="alert"
            class="rounded-xl border border-rose-200 bg-rose-50 px-4 py-3 text-sm text-rose-800"
          >
            {{ errorMessage() }}
          </div>
        }

        @if (statusMessage()) {
          <div
            role="status"
            class="rounded-xl border border-emerald-200 bg-emerald-50 px-4 py-3 text-sm text-emerald-800"
          >
            {{ statusMessage() }}
          </div>
        }

        <div class="space-y-4">
          <h2 class="text-xl font-bold text-slate-900">Choose a Demo Role</h2>
          <div class="grid grid-cols-1 md:grid-cols-3 gap-5">
            @for (card of roleCards; track card.role) {
              <article class="rounded-2xl border border-slate-200 bg-white p-6 flex flex-col justify-between gap-5 shadow-xs">
                <div class="space-y-2">
                  <p class="text-xs font-semibold uppercase tracking-wider text-[#1E3A5F]">
                    {{ card.role }}
                  </p>
                  <h3 class="text-lg font-semibold text-slate-900">{{ card.persona }}</h3>
                  <p class="text-sm text-slate-600 leading-relaxed">{{ card.description }}</p>
                </div>

                <button
                  type="button"
                  (click)="signInAs(card.role)"
                  [disabled]="signingInRole() !== null"
                  class="w-full px-4 py-2.5 rounded-xl bg-[#1E3A5F] text-white text-sm font-semibold hover:opacity-95 disabled:opacity-60 cursor-pointer"
                >
                  @if (signingInRole() === card.role) {
                    Signing in…
                  } @else {
                    {{ card.buttonLabel }}
                  }
                </button>
              </article>
            }
          </div>
        </div>

        <div class="rounded-2xl border border-slate-200 bg-white p-6 space-y-5">
          <div class="flex flex-col sm:flex-row sm:items-center justify-between gap-4">
            <div class="space-y-1">
              <h2 class="text-lg font-bold text-slate-900">Demo Firm Snapshot &amp; Reset</h2>
              <p class="text-sm text-slate-600">
                Pre-seeded with realistic contacts, leads, active matters, time entries, invoices, and payments.
              </p>
            </div>
            <button
              type="button"
              (click)="resetDemo()"
              [disabled]="resetting()"
              class="px-4 py-2 rounded-xl border border-slate-300 bg-slate-50 text-slate-800 text-sm font-semibold hover:bg-slate-100 disabled:opacity-60 cursor-pointer shrink-0"
            >
              @if (resetting()) {
                Resetting…
              } @else {
                Reset Demo Data
              }
            </button>
          </div>

          @if (summary(); as s) {
            <dl class="grid grid-cols-2 sm:grid-cols-5 gap-3 pt-2">
              <div class="rounded-xl bg-slate-50 border border-slate-200 p-3 text-center">
                <dt class="text-xs text-slate-500">Contacts</dt>
                <dd class="text-xl font-bold text-slate-900">{{ s.counts.contacts }}</dd>
              </div>
              <div class="rounded-xl bg-slate-50 border border-slate-200 p-3 text-center">
                <dt class="text-xs text-slate-500">Leads</dt>
                <dd class="text-xl font-bold text-slate-900">{{ s.counts.leads }}</dd>
              </div>
              <div class="rounded-xl bg-slate-50 border border-slate-200 p-3 text-center">
                <dt class="text-xs text-slate-500">Matters</dt>
                <dd class="text-xl font-bold text-slate-900">{{ s.counts.matters }}</dd>
              </div>
              <div class="rounded-xl bg-slate-50 border border-slate-200 p-3 text-center">
                <dt class="text-xs text-slate-500">Invoices</dt>
                <dd class="text-xl font-bold text-slate-900">{{ s.counts.invoices }}</dd>
              </div>
              <div class="rounded-xl bg-slate-50 border border-slate-200 p-3 text-center">
                <dt class="text-xs text-slate-500">Payments</dt>
                <dd class="text-xl font-bold text-slate-900">{{ s.counts.payments }}</dd>
              </div>
            </dl>

            @if (s.sampleInvoicePublicToken) {
              <p class="text-sm text-slate-600">
                Want to preview the unauthenticated client portal first?
                <a
                  [routerLink]="['/i', s.sampleInvoicePublicToken]"
                  class="text-[#1E3A5F] font-semibold underline"
                >
                  Open sample public client invoice →
                </a>
              </p>
            }
          }
        </div>
      </section>
    </app-public-shell>
  `,
})
export class DemoComponent implements OnInit {
  private readonly auth = inject(AuthService);
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);
  private readonly platformId = inject(PLATFORM_ID);
  private readonly meta = inject(PublicMetaService);

  readonly signingInRole = signal<DemoRole | null>(null);
  readonly resetting = signal(false);
  readonly errorMessage = signal<string | null>(null);
  readonly statusMessage = signal<string | null>(null);
  readonly summary = signal<DemoSummaryResponse | null>(null);

  readonly roleCards: DemoRoleCard[] = [
    {
      role: 'FirmAdmin',
      buttonLabel: 'Sign in as Managing Partner (FirmAdmin)',
      persona: 'Managing Partner',
      description: 'Full access: firm settings, users, rate cards, billing, reports, and audit log.',
    },
    {
      role: 'Attorney',
      buttonLabel: 'Sign in as Senior Attorney (Attorney)',
      persona: 'Senior Attorney',
      description: 'Matters, leads, conflict checks, time & expense tracking, and own-matter reports.',
    },
    {
      role: 'Billing',
      buttonLabel: 'Sign in as Billing Specialist (Billing)',
      persona: 'Billing Specialist',
      description: 'Invoicing, PDFs, demo outbox, payment allocations, and financial reports.',
    },
  ];

  constructor() {
    this.meta.apply({
      title: 'Live Demo Sandbox',
      description:
        'Try LexBill instantly with one-click role logins (FirmAdmin, Attorney, Billing) in the pre-seeded, resettable Vanguard & Reyes Law LLP sandbox.',
      path: '/demo',
    });
  }

  ngOnInit(): void {
    if (isPlatformBrowser(this.platformId)) {
      void this.loadSummary();
    }
  }

  async signInAs(role: DemoRole): Promise<void> {
    this.errorMessage.set(null);
    this.statusMessage.set(null);
    this.signingInRole.set(role);
    try {
      await this.auth.demoLogin(role);
      await this.router.navigateByUrl('/app/dashboard');
    } catch (err) {
      this.errorMessage.set(parseApiError(err).message);
    } finally {
      this.signingInRole.set(null);
    }
  }

  async resetDemo(): Promise<void> {
    this.errorMessage.set(null);
    this.statusMessage.set(null);
    this.resetting.set(true);
    try {
      const res = await firstValueFrom(
        this.http.post<DemoResetResponse>('/api/demo/reset', null, { withCredentials: true }),
      );
      this.statusMessage.set(res.message);
      await this.loadSummary();
    } catch (err) {
      this.errorMessage.set(parseApiError(err).message);
    } finally {
      this.resetting.set(false);
    }
  }

  private async loadSummary(): Promise<void> {
    try {
      const data = await firstValueFrom(this.http.get<DemoSummaryResponse>('/api/public/demo-summary'));
      this.summary.set(data);
    } catch {
      // Non-blocking: static role cards remain usable even if summary is unavailable.
    }
  }
}
