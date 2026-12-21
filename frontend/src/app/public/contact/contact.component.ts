import { Component, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { PublicMetaService } from '../shared/public-meta.service';
import { PublicShellComponent } from '../shared/public-shell.component';

@Component({
  selector: 'app-contact',
  standalone: true,
  imports: [RouterLink, PublicShellComponent],
  template: `
    <app-public-shell>
      <section class="max-w-4xl mx-auto px-4 sm:px-6 pt-12 pb-16 space-y-10">
        <div class="space-y-4">
          <p class="text-xs font-semibold uppercase tracking-widest text-[#1E3A5F]">Contact</p>
          <h1 class="text-3xl sm:text-4xl font-bold tracking-tight text-slate-900">
            Contact LexBill
          </h1>
          <p class="text-base text-slate-600 leading-relaxed">
            Whether you are evaluating LexBill for a solo practice or boutique law firm, integrating
            with our OpenAPI 3.1 REST endpoints, or reporting a security issue, you can reach the
            LexBill team directly through the channels below.
          </p>
        </div>

        <div class="grid grid-cols-1 sm:grid-cols-2 gap-6">
          <article class="rounded-2xl border border-slate-200 bg-white p-6 space-y-2">
            <h2 class="text-lg font-semibold text-slate-900">Product &amp; General Support</h2>
            <p class="text-sm text-slate-600 leading-relaxed">
              Questions about law firm onboarding, multi-tenant workspaces, billing configuration,
              or the interactive demo sandbox.
            </p>
            <p class="text-sm font-semibold text-[#1E3A5F]">
              <a href="mailto:support@lexbill.dev" class="underline">support&#64;lexbill.dev</a>
            </p>
          </article>

          <article class="rounded-2xl border border-slate-200 bg-white p-6 space-y-2">
            <h2 class="text-lg font-semibold text-slate-900">Developers, API &amp; Open Source</h2>
            <p class="text-sm text-slate-600 leading-relaxed">
              Inspect the source code, open bug reports, or review the OpenAPI 3.1 specification and
              agent discovery endpoints on GitHub.
            </p>
            <p class="text-sm font-semibold text-[#1E3A5F]">
              <a
                href="https://github.com/domidomdomz/lexbill"
                target="_blank"
                rel="noopener noreferrer"
                class="underline"
              >
                github.com/domidomdomz/lexbill
              </a>
            </p>
          </article>

          <article class="rounded-2xl border border-slate-200 bg-white p-6 space-y-2">
            <h2 class="text-lg font-semibold text-slate-900">Security &amp; Privacy Inquiries</h2>
            <p class="text-sm text-slate-600 leading-relaxed">
              For responsible vulnerability disclosure, tenant isolation questions, or data removal
              requests, contact our team by email with relevant reproduction details.
            </p>
            <p class="text-sm font-semibold text-[#1E3A5F]">
              <a href="mailto:support@lexbill.dev" class="underline">support&#64;lexbill.dev</a>
            </p>
          </article>

          <article class="rounded-2xl border border-slate-200 bg-white p-6 space-y-2">
            <h2 class="text-lg font-semibold text-slate-900">Office Address</h2>
            <p class="text-sm text-slate-600 leading-relaxed">
              LexBill<br />
              548 Market St<br />
              San Francisco, CA 94104<br />
              United States
            </p>
          </article>
        </div>

        <div class="rounded-2xl border border-slate-200 bg-white p-6 flex flex-wrap items-center justify-between gap-4">
          <div class="space-y-1">
            <h2 class="text-base font-semibold text-slate-900">Want to try LexBill right away?</h2>
            <p class="text-sm text-slate-600">
              Launch the pre-seeded interactive demo workspace or explore the developer API portal.
            </p>
          </div>
          <div class="flex items-center gap-3">
            <a
              routerLink="/demo"
              class="px-4 py-2 rounded-lg bg-[#1E3A5F] text-white text-sm font-semibold hover:opacity-95"
            >
              Launch Demo
            </a>
            <a
              routerLink="/developers"
              class="px-4 py-2 rounded-lg border border-slate-300 bg-white text-slate-800 text-sm font-semibold hover:bg-slate-50"
            >
              API Docs
            </a>
          </div>
        </div>
      </section>
    </app-public-shell>
  `,
})
export class ContactComponent {
  private readonly meta = inject(PublicMetaService);

  constructor() {
    this.meta.apply({
      title: 'Contact LexBill',
      description:
        'Contact the LexBill team for law firm CRM and legal billing support, API integration questions, or security inquiries.',
      path: '/contact',
    });
  }
}
