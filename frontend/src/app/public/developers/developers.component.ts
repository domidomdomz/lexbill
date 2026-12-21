import { Component, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { PublicMetaService } from '../shared/public-meta.service';
import { PublicShellComponent } from '../shared/public-shell.component';

@Component({
  selector: 'app-developers',
  standalone: true,
  imports: [RouterLink, PublicShellComponent],
  template: `
    <app-public-shell>
      <section class="max-w-5xl mx-auto px-4 sm:px-6 pt-12 pb-16 space-y-12">
        <div class="space-y-4">
          <p class="text-xs font-semibold uppercase tracking-widest text-[#1E3A5F]">
            Developer &amp; Agent Portal
          </p>
          <h1 class="text-3xl sm:text-4xl font-bold tracking-tight text-slate-900">
            LexBill Developer Portal &amp; Agentic API Reference
          </h1>
          <p class="max-w-3xl text-base text-slate-600">
            LexBill exposes a typed OpenAPI 3.1 REST API, RFC 9457 ProblemDetails error responses, and
            machine-readable discovery files so both engineers and AI agents can inspect and integrate cleanly.
          </p>
        </div>

        <section class="space-y-4">
          <h2 class="text-2xl font-bold text-slate-900">Machine-Readable Discovery</h2>
          <div class="grid grid-cols-1 sm:grid-cols-2 gap-4">
            <article class="rounded-2xl border border-slate-200 bg-white p-5 space-y-1.5">
              <h3 class="text-base font-semibold text-slate-900">OpenAPI 3.1 Specification</h3>
              <p class="text-sm text-slate-600">
                Complete JSON schema for every authenticated and public endpoint.
              </p>
              <a href="/openapi.json" class="inline-block text-sm font-semibold text-[#1E3A5F] underline">
                /openapi.json
              </a>
            </article>

            <article class="rounded-2xl border border-slate-200 bg-white p-5 space-y-1.5">
              <h3 class="text-base font-semibold text-slate-900">LLM Index (llms.txt)</h3>
              <p class="text-sm text-slate-600">
                Curated Markdown map of public pages, API endpoints, and demo capabilities.
              </p>
              <a href="/llms.txt" class="inline-block text-sm font-semibold text-[#1E3A5F] underline">
                /llms.txt
              </a>
            </article>

            <article class="rounded-2xl border border-slate-200 bg-white p-5 space-y-1.5">
              <h3 class="text-base font-semibold text-slate-900">RFC 9727 API Catalog</h3>
              <p class="text-sm text-slate-600">
                Standard <code>application/linkset+json</code> catalog linking to the OpenAPI spec and docs.
              </p>
              <a
                href="/.well-known/api-catalog"
                class="inline-block text-sm font-semibold text-[#1E3A5F] underline"
              >
                /.well-known/api-catalog
              </a>
            </article>

            <article class="rounded-2xl border border-slate-200 bg-white p-5 space-y-1.5">
              <h3 class="text-base font-semibold text-slate-900">Markdown Content Negotiation</h3>
              <p class="text-sm text-slate-600">
                Send <code>Accept: text/markdown</code> to any public showcase route to receive clean
                Markdown with <code>Vary: Accept</code>.
              </p>
            </article>
          </div>
        </section>

        <section class="space-y-4">
          <h2 class="text-2xl font-bold text-slate-900">Quickstart: Authenticate with the Demo API</h2>
          <p class="text-sm text-slate-600">
            LexBill uses HttpOnly JWT cookies for session authentication. You can test authenticated routes
            against the <a routerLink="/demo" class="text-[#1E3A5F] font-semibold underline">demo sandbox</a>
            using <code>curl</code>:
          </p>
          <pre class="rounded-2xl bg-slate-900 text-slate-100 p-5 text-xs sm:text-sm overflow-x-auto"><code>curl -c cookies.txt -X POST https://lexbill-one.vercel.app/api/auth/demo-login \
  -H "Content-Type: application/json" \
  -d '&#123;"role":"FirmAdmin"&#125;'

curl -b cookies.txt https://lexbill-one.vercel.app/api/reports/dashboard</code></pre>
        </section>

        <section class="space-y-4">
          <h2 class="text-2xl font-bold text-slate-900">Public Endpoints (No Auth Required)</h2>
          <div class="rounded-2xl border border-slate-200 bg-white divide-y divide-slate-100">
            <div class="p-4 flex flex-col sm:flex-row sm:items-center justify-between gap-2">
              <div>
                <h3 class="text-sm font-semibold text-slate-900"><code>GET /api/health</code></h3>
                <p class="text-xs text-slate-600">Liveness check returning service status.</p>
              </div>
              <span class="text-xs font-medium text-emerald-700 bg-emerald-50 px-2.5 py-1 rounded-full self-start">
                200 OK
              </span>
            </div>
            <div class="p-4 flex flex-col sm:flex-row sm:items-center justify-between gap-2">
              <div>
                <h3 class="text-sm font-semibold text-slate-900"><code>GET /api/health/ready</code></h3>
                <p class="text-xs text-slate-600">Readiness check verifying PostgreSQL connectivity.</p>
              </div>
              <span class="text-xs font-medium text-emerald-700 bg-emerald-50 px-2.5 py-1 rounded-full self-start">
                200 OK
              </span>
            </div>
            <div class="p-4 flex flex-col sm:flex-row sm:items-center justify-between gap-2">
              <div>
                <h3 class="text-sm font-semibold text-slate-900"><code>GET /api/public/demo-summary</code></h3>
                <p class="text-xs text-slate-600">
                  Returns seeded demo firm metadata, role options, entity counts, and a sample invoice token.
                </p>
              </div>
              <span class="text-xs font-medium text-emerald-700 bg-emerald-50 px-2.5 py-1 rounded-full self-start">
                200 OK
              </span>
            </div>
            <div class="p-4 flex flex-col sm:flex-row sm:items-center justify-between gap-2">
              <div>
                <h3 class="text-sm font-semibold text-slate-900">
                  <code>GET /api/public/invoices/&#123;token&#125;</code>
                </h3>
                <p class="text-xs text-slate-600">
                  Returns public invoice details for a finalized invoice token (rate-limited).
                </p>
              </div>
              <span class="text-xs font-medium text-emerald-700 bg-emerald-50 px-2.5 py-1 rounded-full self-start">
                200 OK
              </span>
            </div>
          </div>
        </section>

        <section class="space-y-4">
          <h2 class="text-2xl font-bold text-slate-900">Error Contract (RFC 9457 ProblemDetails)</h2>
          <p class="text-sm text-slate-600">
            All 4xx and 5xx API errors return <code>application/problem+json</code> with machine-readable
            <code>status</code>, <code>title</code>, <code>detail</code>, and optional validation
            <code>errors</code>.
          </p>
          <pre class="rounded-2xl bg-slate-900 text-slate-100 p-5 text-xs sm:text-sm overflow-x-auto"><code>&#123;
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.1",
  "title": "One or more validation errors occurred.",
  "status": 400,
  "detail": "Duration minutes must be greater than zero.",
  "instance": "/api/time-entries"
&#125;</code></pre>
        </section>
      </section>
    </app-public-shell>
  `,
})
export class DevelopersComponent {
  private readonly meta = inject(PublicMetaService);

  constructor() {
    this.meta.apply({
      title: 'Developer Portal & API Reference',
      description:
        'LexBill Developer Portal: OpenAPI 3.1 specification, llms.txt, RFC 9727 API catalog, public endpoints, demo authentication quickstart, and RFC 9457 ProblemDetails examples.',
      path: '/developers',
    });
  }
}
