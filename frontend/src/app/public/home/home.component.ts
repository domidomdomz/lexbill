import { Component, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { PublicMetaService } from '../shared/public-meta.service';
import { PublicShellComponent } from '../shared/public-shell.component';

@Component({
  selector: 'app-home',
  standalone: true,
  imports: [RouterLink, PublicShellComponent],
  template: `
    <app-public-shell>
      <section class="max-w-6xl mx-auto px-4 sm:px-6 pt-14 pb-16 sm:pt-20 sm:pb-24">
        <div class="max-w-3xl space-y-6">
          <p class="text-xs font-semibold uppercase tracking-widest text-[#1E3A5F]">
            LexBill · Operating Legal CRM &amp; Billing
          </p>
          <h1 class="text-3xl sm:text-5xl font-bold tracking-tight text-slate-900 leading-tight">
            Mobile-first CRM and billing built for modern law firms
          </h1>
          <p class="text-base sm:text-lg text-slate-600 leading-relaxed">
            LexBill unifies legal intake, conflict-of-interest checks, matter management, rounded time
            capture, branded PDF invoicing, and accounts receivable tracking in one multi-tenant workspace.
          </p>
          <div class="flex flex-col sm:flex-row items-stretch sm:items-center gap-3 pt-2">
            <a
              routerLink="/demo"
              class="px-6 py-3 rounded-xl bg-[#1E3A5F] text-white text-sm font-semibold text-center shadow-sm hover:opacity-95"
            >
              Try Live Demo
            </a>
            <a
              routerLink="/register"
              class="px-6 py-3 rounded-xl bg-white border border-slate-300 text-slate-800 text-sm font-semibold text-center hover:bg-slate-50"
            >
              Register Your Firm
            </a>
            <a
              routerLink="/features"
              class="px-6 py-3 rounded-xl text-sm font-semibold text-[#1E3A5F] text-center hover:bg-slate-100"
            >
              Explore Features →
            </a>
          </div>
        </div>
      </section>

      <section class="border-t border-slate-200 bg-white py-14 sm:py-20">
        <div class="max-w-6xl mx-auto px-4 sm:px-6 space-y-10">
          <div class="max-w-2xl space-y-2">
            <h2 class="text-2xl sm:text-3xl font-bold tracking-tight text-slate-900">
              One workflow from initial inquiry to collected payment
            </h2>
            <p class="text-slate-600">
              Designed for attorneys and billing teams working across desktop and mobile without spreadsheet glue.
            </p>
          </div>

          <div class="grid grid-cols-1 md:grid-cols-3 gap-6">
            <article class="rounded-2xl border border-slate-200 bg-slate-50 p-6 space-y-3">
              <h3 class="text-lg font-semibold text-slate-900">Intake, Conflicts &amp; Matters</h3>
              <p class="text-sm text-slate-600 leading-relaxed">
                Track prospective clients on a stage-based leads board, run auditable conflict checks across
                contacts and matters, and convert qualified leads into active matters in one tap.
              </p>
            </article>

            <article class="rounded-2xl border border-slate-200 bg-slate-50 p-6 space-y-3">
              <h3 class="text-lg font-semibold text-slate-900">Rounded Time &amp; Receipt Capture</h3>
              <p class="text-sm text-slate-600 leading-relaxed">
                Run a persistent stopwatch timer with configurable 0.1h or 0.25h billing increments, apply
                firm/attorney/matter rate cards, and compress expense receipts directly from mobile.
              </p>
            </article>

            <article class="rounded-2xl border border-slate-200 bg-slate-50 p-6 space-y-3">
              <h3 class="text-lg font-semibold text-slate-900">Branded Invoices &amp; A/R Reports</h3>
              <p class="text-sm text-slate-600 leading-relaxed">
                Build draft invoices from unbilled WIP, finalize immutable PDFs, share public client invoice
                links, allocate partial or multi-invoice payments, and monitor A/R aging in real time.
              </p>
            </article>
          </div>
        </div>
      </section>

      <section class="max-w-6xl mx-auto px-4 sm:px-6 py-14 sm:py-20 space-y-8">
        <div class="max-w-2xl space-y-2">
          <h2 class="text-2xl sm:text-3xl font-bold tracking-tight text-slate-900">
            Built for strict tenant isolation and agentic discovery
          </h2>
          <p class="text-slate-600">
            Every firm operates in an isolated tenant boundary backed by OpenAPI 3.1 contracts and
            standards-compliant machine discovery.
          </p>
        </div>

        <div class="grid grid-cols-1 md:grid-cols-2 gap-6">
          <article class="rounded-2xl border border-slate-200 bg-white p-6 space-y-2">
            <h3 class="text-base font-semibold text-slate-900">Role-Based Access &amp; Audit Trail</h3>
            <p class="text-sm text-slate-600">
              Dedicated permissions for Firm Admins, Attorneys, Billing Specialists, and Staff, paired with an
              immutable audit log of billing, conflict, and payment events.
            </p>
          </article>

          <article class="rounded-2xl border border-slate-200 bg-white p-6 space-y-2">
            <h3 class="text-base font-semibold text-slate-900">OpenAPI 3.1 &amp; Developer Portal</h3>
            <p class="text-sm text-slate-600">
              Explore live public endpoints, RFC 9457 ProblemDetails error contracts, and agent-readable
              documentation in the
              <a routerLink="/developers" class="text-[#1E3A5F] font-medium underline">Developer Portal</a>.
            </p>
          </article>
        </div>
      </section>
    </app-public-shell>
  `,
})
export class HomeComponent {
  private readonly meta = inject(PublicMetaService);

  constructor() {
    this.meta.apply({
      title: 'Law Firm CRM & Operating Legal Billing',
      description:
        'Mobile-first, multi-tenant Law Firm CRM and operating legal billing platform for matters, conflict checks, rounded time capture, branded PDF invoices, and A/R tracking.',
      path: '/',
    });
  }
}
