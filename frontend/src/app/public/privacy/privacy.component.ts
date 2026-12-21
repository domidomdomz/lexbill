import { Component, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { PublicMetaService } from '../shared/public-meta.service';
import { PublicShellComponent } from '../shared/public-shell.component';

@Component({
  selector: 'app-privacy',
  standalone: true,
  imports: [RouterLink, PublicShellComponent],
  template: `
    <app-public-shell>
      <section class="max-w-4xl mx-auto px-4 sm:px-6 pt-12 pb-16 space-y-10">
        <div class="space-y-4">
          <p class="text-xs font-semibold uppercase tracking-widest text-[#1E3A5F]">Trust &amp; Privacy</p>
          <h1 class="text-3xl sm:text-4xl font-bold tracking-tight text-slate-900">
            Privacy Policy &amp; Data Handling
          </h1>
          <p class="text-sm text-slate-500">Effective Date: December 2026</p>
          <p class="text-base text-slate-600 leading-relaxed">
            LexBill is designed to protect law firm operational data through strict multi-tenant isolation,
            least-privilege role access, and transparent data handling practices.
          </p>
        </div>

        <section class="space-y-3">
          <h2 class="text-2xl font-bold text-slate-900">Information Processed</h2>
          <p class="text-sm sm:text-base text-slate-600 leading-relaxed">
            When a firm registers an account, LexBill stores firm configuration (name, accent color, currency,
            billing increment), user account credentials (salted password hashes and roles), and firm-entered
            CRM and billing records (contacts, leads, matters, time entries, expenses, invoices, payments, and
            audit log entries).
          </p>
        </section>

        <section class="space-y-3">
          <h2 class="text-2xl font-bold text-slate-900">Multi-Tenant Isolation &amp; Security</h2>
          <ul class="list-disc pl-5 space-y-2 text-sm sm:text-base text-slate-600">
            <li>
              Every tenant-owned database record is scoped by <code>FirmId</code> and enforced through
              application-level query filters and authorization policies.
            </li>
            <li>
              Authentication sessions use HttpOnly, Secure cookies with short-lived access tokens and rotating
              refresh tokens.
            </li>
            <li>
              Sensitive endpoints including login, registration, demo reset, and public invoice views are
              protected by rate limiting.
            </li>
          </ul>
        </section>

        <section class="space-y-3">
          <h2 class="text-2xl font-bold text-slate-900">Public Demo Sandbox Notice</h2>
          <p class="text-sm sm:text-base text-slate-600 leading-relaxed">
            The <a routerLink="/demo" class="text-[#1E3A5F] font-semibold underline">Vanguard &amp; Reyes Law LLP</a>
            demo workspace is a shared, public sandbox that is periodically reset. Do not enter real client
            names, privileged legal communications, or personally identifiable information into the demo
            environment.
          </p>
        </section>

        <section class="space-y-3">
          <h2 class="text-2xl font-bold text-slate-900">Data Retention &amp; Contact</h2>
          <p class="text-sm sm:text-base text-slate-600 leading-relaxed">
            Registered firms retain ownership of their CRM and billing data. Audit logs are retained to
            support billing integrity and compliance reviews. For privacy or data deletion inquiries, contact
            your workspace administrator or reach out via the repository support channels.
          </p>
        </section>
      </section>
    </app-public-shell>
  `,
})
export class PrivacyComponent {
  private readonly meta = inject(PublicMetaService);

  constructor() {
    this.meta.apply({
      title: 'Privacy Policy',
      description:
        'LexBill Privacy Policy: how we handle law firm CRM and billing data, multi-tenant isolation, session security, and the public demo sandbox.',
      path: '/privacy',
    });
  }
}
