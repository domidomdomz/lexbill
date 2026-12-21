import { Component, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { PublicMetaService } from '../shared/public-meta.service';
import { PublicShellComponent } from '../shared/public-shell.component';

@Component({
  selector: 'app-features',
  standalone: true,
  imports: [RouterLink, PublicShellComponent],
  template: `
    <app-public-shell>
      <section class="max-w-6xl mx-auto px-4 sm:px-6 pt-12 pb-10 space-y-4">
        <p class="text-xs font-semibold uppercase tracking-widest text-[#1E3A5F]">Platform Capabilities</p>
        <h1 class="text-3xl sm:text-4xl font-bold tracking-tight text-slate-900">
          Everything a growing law firm needs from intake to paid invoice
        </h1>
        <p class="max-w-3xl text-base text-slate-600">
          LexBill focuses on high-velocity operating legal CRM and billing workflows—cleanly separated from
          IOLTA trust accounting so boutique firms can adopt it without friction.
        </p>
      </section>

      <section class="max-w-6xl mx-auto px-4 sm:px-6 pb-16 space-y-12">
        <div class="space-y-4">
          <h2 class="text-2xl font-bold text-slate-900">Legal CRM &amp; Matter Intake</h2>
          <div class="grid grid-cols-1 md:grid-cols-3 gap-5">
            <article class="rounded-2xl border border-slate-200 bg-white p-5 space-y-2">
              <h3 class="text-base font-semibold text-slate-900">Contacts &amp; Organizations</h3>
              <p class="text-sm text-slate-600">
                Manage individuals and corporate clients with matter history, billing contact details, and
                fast search across names, emails, and opposing parties.
              </p>
            </article>
            <article class="rounded-2xl border border-slate-200 bg-white p-5 space-y-2">
              <h3 class="text-base font-semibold text-slate-900">Conflict-of-Interest Checks</h3>
              <p class="text-sm text-slate-600">
                Run instant searches across existing contacts, leads, and matters before engagement, with
                logged results for compliance review.
              </p>
            </article>
            <article class="rounded-2xl border border-slate-200 bg-white p-5 space-y-2">
              <h3 class="text-base font-semibold text-slate-900">Leads Board &amp; Matter Conversion</h3>
              <p class="text-sm text-slate-600">
                Move inquiries from New to Qualified and Engaged, then convert won leads directly into
                numbered matters with default billing rates.
              </p>
            </article>
          </div>
        </div>

        <div class="space-y-4">
          <h2 class="text-2xl font-bold text-slate-900">Time, Expenses &amp; Rate Cards</h2>
          <div class="grid grid-cols-1 md:grid-cols-3 gap-5">
            <article class="rounded-2xl border border-slate-200 bg-white p-5 space-y-2">
              <h3 class="text-base font-semibold text-slate-900">Configurable Billing Increments</h3>
              <p class="text-sm text-slate-600">
                Capture time with a persistent stopwatch or manual entry and automatically round to your
                firm&apos;s configured 0.1h (6-minute) or 0.25h (15-minute) increment.
              </p>
            </article>
            <article class="rounded-2xl border border-slate-200 bg-white p-5 space-y-2">
              <h3 class="text-base font-semibold text-slate-900">Hierarchical Rate Cards</h3>
              <p class="text-sm text-slate-600">
                Resolve hourly rates automatically by matter override, attorney default, or firm baseline so
                every entry prices consistently.
              </p>
            </article>
            <article class="rounded-2xl border border-slate-200 bg-white p-5 space-y-2">
              <h3 class="text-base font-semibold text-slate-900">Mobile Receipt Capture</h3>
              <p class="text-sm text-slate-600">
                Attach filing fees, travel, and disbursement receipts with client-side image compression
                before upload to object storage.
              </p>
            </article>
          </div>
        </div>

        <div class="space-y-4">
          <h2 class="text-2xl font-bold text-slate-900">Invoicing, Client Portal &amp; Payments</h2>
          <div class="grid grid-cols-1 md:grid-cols-3 gap-5">
            <article class="rounded-2xl border border-slate-200 bg-white p-5 space-y-2">
              <h3 class="text-base font-semibold text-slate-900">Draft-to-Finalized PDF Invoices</h3>
              <p class="text-sm text-slate-600">
                Assemble unbilled time and expenses into draft invoices, review line items, and finalize into
                branded PDFs with sequential invoice numbering.
              </p>
            </article>
            <article class="rounded-2xl border border-slate-200 bg-white p-5 space-y-2">
              <h3 class="text-base font-semibold text-slate-900">Tokenized Client Invoice View</h3>
              <p class="text-sm text-slate-600">
                Share secure, unauthenticated client links (<code>/i/:token</code>) so clients can inspect
                balances, line items, and download PDFs without creating an account.
              </p>
            </article>
            <article class="rounded-2xl border border-slate-200 bg-white p-5 space-y-2">
              <h3 class="text-base font-semibold text-slate-900">Multi-Invoice Payment Allocations</h3>
              <p class="text-sm text-slate-600">
                Record check, ACH, wire, or card payments and split a single remittance across multiple open
                invoices with automatic status updates.
              </p>
            </article>
          </div>
        </div>

        <div class="space-y-4">
          <h2 class="text-2xl font-bold text-slate-900">Financial Reports &amp; Governance</h2>
          <div class="grid grid-cols-1 md:grid-cols-2 gap-5">
            <article class="rounded-2xl border border-slate-200 bg-white p-5 space-y-2">
              <h3 class="text-base font-semibold text-slate-900">WIP, A/R Aging &amp; Collections</h3>
              <p class="text-sm text-slate-600">
                Track unbilled work-in-progress, 0–30 / 31–60 / 61–90 / 90+ day aging buckets, billed vs.
                collected trends, and lead conversion funnels.
              </p>
            </article>
            <article class="rounded-2xl border border-slate-200 bg-white p-5 space-y-2">
              <h3 class="text-base font-semibold text-slate-900">Immutable Audit Log &amp; Demo Outbox</h3>
              <p class="text-sm text-slate-600">
                Inspect every sensitive action by actor, entity, and timestamp, and verify outbound invoice
                emails safely inside the Demo Outbox.
              </p>
            </article>
          </div>
        </div>

        <div class="rounded-2xl bg-[#1E3A5F] text-white p-6 sm:p-8 flex flex-col sm:flex-row items-start sm:items-center justify-between gap-4">
          <div class="space-y-1">
            <h2 class="text-xl font-bold">See every workflow live in seconds</h2>
            <p class="text-sm text-slate-200">
              Launch the pre-seeded Vanguard &amp; Reyes Law LLP sandbox with one-click role sign-in.
            </p>
          </div>
          <a
            routerLink="/demo"
            class="px-5 py-2.5 rounded-xl bg-white text-[#1E3A5F] text-sm font-semibold hover:bg-slate-100 shrink-0"
          >
            Open Live Demo
          </a>
        </div>
      </section>
    </app-public-shell>
  `,
})
export class FeaturesComponent {
  private readonly meta = inject(PublicMetaService);

  constructor() {
    this.meta.apply({
      title: 'Features',
      description:
        'Explore LexBill capabilities: legal CRM, conflict checks, rounded time capture, mobile receipt uploads, branded PDF invoices, client portal, payment allocations, and A/R reports.',
      path: '/features',
    });
  }
}
