import { DatePipe } from '@angular/common';
import { Component, computed, inject, OnInit, signal } from '@angular/core';
import { DomSanitizer, SafeHtml } from '@angular/platform-browser';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { AuthService } from '../../core/auth/auth.service';
import { parseApiError } from '../../core/http/api-error';
import {
  DemoEmailDetailDto,
  DemoEmailListItemDto,
  DemoOutboxService,
} from './demo-outbox.service';

const PUBLIC_INVOICE_PATH_RE = /\/i\/([A-Za-z0-9_-]{16,})/;

@Component({
  selector: 'app-demo-outbox',
  standalone: true,
  imports: [RouterLink, DatePipe],
  template: `
    <div class="space-y-5">
      <div class="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-3">
        <div>
          <div class="flex items-center gap-2">
            <h1 class="text-xl sm:text-2xl font-bold text-slate-900">Demo Outbox</h1>
            <span class="px-2 py-0.5 rounded-full text-[11px] font-semibold bg-indigo-50 text-indigo-700">
              Sandbox
            </span>
          </div>
          <p class="text-xs sm:text-sm text-slate-600 mt-0.5">
            Emails sent by demo firms are captured here instead of being dispatched externally.
          </p>
        </div>

        @if (auth.user()?.firm?.isDemo) {
          <button
            type="button"
            (click)="loadMessages()"
            [disabled]="loading()"
            class="self-start sm:self-auto px-3.5 py-2 rounded-lg text-xs font-semibold border border-slate-300 bg-white text-slate-700 hover:bg-slate-50 cursor-pointer disabled:opacity-50"
          >
            {{ loading() ? 'Refreshing…' : 'Refresh' }}
          </button>
        }
      </div>

      @if (feedback()) {
        <div
          role="status"
          class="rounded-lg border border-emerald-200 bg-emerald-50 px-4 py-2.5 text-sm text-emerald-800"
        >
          {{ feedback() }}
        </div>
      }

      @if (errorMessage()) {
        <div
          role="alert"
          class="rounded-lg border border-red-200 bg-red-50 px-4 py-2.5 text-sm text-red-700"
        >
          {{ errorMessage() }}
        </div>
      }

      @if (!auth.user()?.firm?.isDemo) {
        <div class="bg-white border border-slate-200 rounded-2xl p-6 text-sm text-slate-600 space-y-2">
          <p class="font-semibold text-slate-900">Demo Outbox is only available for demo firms.</p>
          <p>
            Production firms deliver invoice emails directly via the configured HTTPS email provider.
          </p>
        </div>
      } @else if (loading() && messages().length === 0) {
        <div class="bg-white border border-slate-200 rounded-2xl p-8 text-center text-sm text-slate-500">
          Loading captured emails…
        </div>
      } @else if (messages().length === 0) {
        <div class="bg-white border border-slate-200 rounded-2xl p-8 text-center space-y-3">
          <p class="text-sm font-medium text-slate-900">No captured emails yet</p>
          <p class="text-xs text-slate-500">
            Finalize an invoice and tap <strong>Send Invoice</strong> to see the branded email here.
          </p>
          <a
            routerLink="/app/invoices"
            class="inline-flex items-center px-4 py-2 rounded-lg text-xs font-semibold text-white"
            [style.background-color]="auth.firmAccentColor()"
          >
            Go to Invoices
          </a>
        </div>
      } @else {
        <div class="grid grid-cols-1 lg:grid-cols-12 gap-4">
          <!-- Message List (hidden on mobile when a message is open) -->
          <section
            class="lg:col-span-5 bg-white border border-slate-200 rounded-2xl overflow-hidden"
            [class.hidden]="!!selectedMessage()"
            [class.lg:block]="true"
            aria-label="Captured demo emails"
          >
            <div class="px-4 py-3 border-b border-slate-200 bg-slate-50 flex items-center justify-between">
              <span class="text-xs font-semibold uppercase tracking-wider text-slate-600">
                Messages ({{ messages().length }})
              </span>
            </div>
            <ul class="divide-y divide-slate-100">
              @for (msg of messages(); track msg.id) {
                <li>
                  <button
                    type="button"
                    (click)="selectMessage(msg.id)"
                    class="w-full text-left px-4 py-3.5 hover:bg-slate-50 transition cursor-pointer space-y-1"
                    [class.bg-slate-100]="selectedMessage()?.id === msg.id"
                  >
                    <div class="flex items-center justify-between gap-2">
                      <span class="text-sm font-semibold text-slate-900 truncate">
                        {{ msg.subject }}
                      </span>
                    </div>
                    <p class="text-xs text-slate-600 truncate">
                      To: {{ msg.toName ? msg.toName + ' <' + msg.toEmail + '>' : msg.toEmail }}
                    </p>
                    <p class="text-[11px] text-slate-400">
                      {{ msg.createdAt | date: 'medium' }}
                    </p>
                  </button>
                </li>
              }
            </ul>
          </section>

          <!-- Message Detail Drawer / Pane -->
          <section
            class="lg:col-span-7 bg-white border border-slate-200 rounded-2xl overflow-hidden"
            [class.hidden]="!selectedMessage()"
            [class.lg:block]="true"
            aria-label="Email message preview"
          >
            @if (loadingDetail()) {
              <div class="p-8 text-center text-sm text-slate-500">Loading email…</div>
            } @else if (selectedMessage(); as detail) {
              <div class="p-4 sm:p-5 border-b border-slate-200 space-y-3">
                <div class="flex items-center justify-between gap-2 lg:hidden">
                  <button
                    type="button"
                    (click)="selectedMessage.set(null)"
                    class="text-xs font-semibold text-slate-600 hover:text-slate-900 cursor-pointer"
                  >
                    &larr; Back to messages
                  </button>
                </div>

                <h2 class="text-base sm:text-lg font-bold text-slate-900 break-words">
                  {{ detail.subject }}
                </h2>

                <dl class="text-xs text-slate-600 space-y-1">
                  <div>
                    <dt class="inline font-semibold text-slate-700">From: </dt>
                    <dd class="inline">
                      {{ detail.fromName ? detail.fromName + ' <' + detail.fromEmail + '>' : detail.fromEmail }}
                    </dd>
                  </div>
                  <div>
                    <dt class="inline font-semibold text-slate-700">To: </dt>
                    <dd class="inline">
                      {{ detail.toName ? detail.toName + ' <' + detail.toEmail + '>' : detail.toEmail }}
                    </dd>
                  </div>
                  <div>
                    <dt class="inline font-semibold text-slate-700">Captured: </dt>
                    <dd class="inline">{{ detail.createdAt | date: 'medium' }}</dd>
                  </div>
                </dl>

                <!-- Quick Links -->
                <div class="flex flex-wrap items-center gap-2 pt-1">
                  @if (clientInvoiceToken(); as token) {
                    <a
                      [routerLink]="['/i', token]"
                      target="_blank"
                      rel="noopener"
                      class="px-3.5 py-2 rounded-lg text-xs font-semibold text-white"
                      [style.background-color]="auth.firmAccentColor()"
                    >
                      Open Client Invoice (/i/…)
                    </a>
                    <button
                      type="button"
                      (click)="copyClientLink(token)"
                      class="px-3 py-2 rounded-lg text-xs font-semibold border border-slate-300 text-slate-700 hover:bg-slate-50 cursor-pointer"
                    >
                      Copy Client Link
                    </button>
                  }
                  @if (detail.invoiceId) {
                    <a
                      [routerLink]="['/app/invoices', detail.invoiceId]"
                      class="px-3 py-2 rounded-lg text-xs font-semibold border border-slate-300 text-slate-700 hover:bg-slate-50"
                    >
                      View Workspace Invoice
                    </a>
                  }
                </div>

                <!-- HTML / Plain Text Switcher -->
                <div class="flex items-center gap-1 pt-2">
                  <button
                    type="button"
                    (click)="viewMode.set('html')"
                    class="px-3 py-1 rounded-md text-xs font-semibold cursor-pointer"
                    [class.bg-slate-900]="viewMode() === 'html'"
                    [class.text-white]="viewMode() === 'html'"
                    [class.bg-slate-100]="viewMode() !== 'html'"
                    [class.text-slate-700]="viewMode() !== 'html'"
                  >
                    HTML Preview
                  </button>
                  @if (detail.textBody) {
                    <button
                      type="button"
                      (click)="viewMode.set('text')"
                      class="px-3 py-1 rounded-md text-xs font-semibold cursor-pointer"
                      [class.bg-slate-900]="viewMode() === 'text'"
                      [class.text-white]="viewMode() === 'text'"
                      [class.bg-slate-100]="viewMode() !== 'text'"
                      [class.text-slate-700]="viewMode() !== 'text'"
                    >
                      Plain Text
                    </button>
                  }
                </div>
              </div>

              @if (viewMode() === 'html') {
                <div class="bg-slate-50 p-2 sm:p-4">
                  <iframe
                    title="Captured email HTML preview"
                    sandbox="allow-popups allow-popups-to-escape-sandbox"
                    [srcdoc]="safeHtmlBody()"
                    class="w-full min-h-[460px] rounded-xl border border-slate-200 bg-white"
                  ></iframe>
                </div>
              } @else {
                <pre class="p-4 sm:p-5 text-xs text-slate-800 whitespace-pre-wrap font-mono bg-slate-50 overflow-x-auto">{{ detail.textBody }}</pre>
              }
            } @else {
              <div class="p-8 text-center text-sm text-slate-500">
                Select a captured email to inspect its HTML content and client invoice link.
              </div>
            }
          </section>
        </div>
      }
    </div>
  `,
})
export class DemoOutboxComponent implements OnInit {
  readonly auth = inject(AuthService);
  private readonly outboxService = inject(DemoOutboxService);
  private readonly route = inject(ActivatedRoute);
  private readonly sanitizer = inject(DomSanitizer);

  readonly messages = signal<DemoEmailListItemDto[]>([]);
  readonly selectedMessage = signal<DemoEmailDetailDto | null>(null);
  readonly viewMode = signal<'html' | 'text'>('html');
  readonly loading = signal(false);
  readonly loadingDetail = signal(false);
  readonly errorMessage = signal<string | null>(null);
  readonly feedback = signal<string | null>(null);

  readonly safeHtmlBody = computed<SafeHtml>(() => {
    const html = this.selectedMessage()?.htmlBody ?? '';
    return this.sanitizer.bypassSecurityTrustHtml(html);
  });

  readonly clientInvoiceToken = computed<string | null>(() => {
    const msg = this.selectedMessage();
    if (!msg) return null;
    const source = msg.textBody || msg.htmlBody;
    const match = PUBLIC_INVOICE_PATH_RE.exec(source);
    return match ? match[1] : null;
  });

  async ngOnInit(): Promise<void> {
    if (!this.auth.user()?.firm?.isDemo) {
      return;
    }

    await this.loadMessages();

    const qpMessageId = this.route.snapshot.queryParamMap.get('messageId');
    if (qpMessageId) {
      await this.selectMessage(qpMessageId);
    } else if (this.messages().length > 0 && typeof window !== 'undefined' && window.innerWidth >= 1024) {
      await this.selectMessage(this.messages()[0].id);
    }
  }

  async loadMessages(): Promise<void> {
    this.loading.set(true);
    this.errorMessage.set(null);
    try {
      const items = await this.outboxService.list();
      this.messages.set(items);
    } catch (err) {
      this.errorMessage.set(parseApiError(err).message);
    } finally {
      this.loading.set(false);
    }
  }

  async selectMessage(id: string): Promise<void> {
    this.loadingDetail.set(true);
    this.errorMessage.set(null);
    this.viewMode.set('html');
    try {
      const detail = await this.outboxService.get(id);
      this.selectedMessage.set(detail);
    } catch (err) {
      this.errorMessage.set(parseApiError(err).message);
    } finally {
      this.loadingDetail.set(false);
    }
  }

  async copyClientLink(token: string): Promise<void> {
    const path = `/i/${encodeURIComponent(token)}`;
    const fullUrl =
      typeof window !== 'undefined' ? `${window.location.origin}${path}` : path;
    try {
      if (typeof navigator !== 'undefined' && navigator.clipboard?.writeText) {
        await navigator.clipboard.writeText(fullUrl);
        this.feedback.set('Client invoice link copied to clipboard.');
      } else {
        this.feedback.set(`Client invoice link: ${fullUrl}`);
      }
    } catch {
      this.feedback.set(`Client invoice link: ${fullUrl}`);
    }
  }
}
