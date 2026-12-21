import { Component, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { PublicMetaService } from '../shared/public-meta.service';
import { PublicShellComponent } from '../shared/public-shell.component';

@Component({
  selector: 'app-about',
  standalone: true,
  imports: [RouterLink, PublicShellComponent],
  template: `
    <app-public-shell>
      <section class="max-w-4xl mx-auto px-4 sm:px-6 pt-12 pb-16 space-y-10">
        <div class="space-y-4">
          <p class="text-xs font-semibold uppercase tracking-widest text-[#1E3A5F]">About the Platform</p>
          <h1 class="text-3xl sm:text-4xl font-bold tracking-tight text-slate-900">About LexBill</h1>
          <p class="text-base text-slate-600 leading-relaxed">
            LexBill is a mobile-first, multi-tenant Law Firm CRM and operating legal billing platform designed
            for solo practitioners and boutique law firms that want fast intake, accurate time capture, and
            dependable accounts receivable tracking without enterprise bloat.
          </p>
        </div>

        <section class="space-y-3">
          <h2 class="text-2xl font-bold text-slate-900">Focused Operating Scope</h2>
          <p class="text-sm sm:text-base text-slate-600 leading-relaxed">
            LexBill intentionally focuses on operating legal CRM, matter management, time and expense billing,
            branded PDF invoicing, payment allocations, and financial reporting. It does not perform IOLTA
            trust accounting or escrow ledgering, keeping regulatory boundaries clear and auditable.
          </p>
        </section>

        <section class="space-y-4">
          <h2 class="text-2xl font-bold text-slate-900">Architecture &amp; Engineering Stack</h2>
          <div class="grid grid-cols-1 sm:grid-cols-2 gap-4">
            <article class="rounded-2xl border border-slate-200 bg-white p-5 space-y-1.5">
              <h3 class="text-base font-semibold text-slate-900">Backend API</h3>
              <p class="text-sm text-slate-600">
                .NET 10 Minimal APIs, Entity Framework Core with global multi-tenant query filters,
                PostgreSQL, QuestPDF for invoice rendering, and OpenAPI 3.1 schema generation.
              </p>
            </article>
            <article class="rounded-2xl border border-slate-200 bg-white p-5 space-y-1.5">
              <h3 class="text-base font-semibold text-slate-900">Frontend &amp; Edge</h3>
              <p class="text-sm text-slate-600">
                Angular 21 with static prerendering for public pages, Tailwind CSS v4, strict TypeScript
                types generated from OpenAPI, and agentic Markdown negotiation.
              </p>
            </article>
          </div>
        </section>

        <section class="space-y-3">
          <h2 class="text-2xl font-bold text-slate-900">Try It Yourself</h2>
          <p class="text-sm sm:text-base text-slate-600">
            Explore the full workflow in the
            <a routerLink="/demo" class="text-[#1E3A5F] font-semibold underline">live demo sandbox</a>
            or inspect the API in the
            <a routerLink="/developers" class="text-[#1E3A5F] font-semibold underline">developer portal</a>.
          </p>
        </section>
      </section>
    </app-public-shell>
  `,
})
export class AboutComponent {
  private readonly meta = inject(PublicMetaService);

  constructor() {
    this.meta.apply({
      title: 'About',
      description:
        'Learn about LexBill: a mobile-first, multi-tenant Law Firm CRM and operating legal billing platform built with .NET 10, PostgreSQL, and Angular 21.',
      path: '/about',
    });
  }
}
