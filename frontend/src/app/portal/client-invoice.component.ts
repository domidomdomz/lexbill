import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Component, OnDestroy, OnInit, computed, inject, signal } from '@angular/core';
import { Meta, Title } from '@angular/platform-browser';
import { ActivatedRoute } from '@angular/router';

export interface PublicInvoiceFirm {
  name: string;
  address: string | null;
  taxId: string | null;
  accentColorHex: string;
  hasLogo: boolean;
  logoUrl: string | null;
}

export interface PublicInvoiceClient {
  displayName: string;
  email: string | null;
  phone: string | null;
  address: string | null;
}

export interface PublicInvoiceLine {
  lineType: string;
  sortOrder: number;
  entryDate: string | null;
  description: string;
  quantity: number;
  unitPrice: number;
  amount: number;
}

export interface PublicInvoice {
  invoiceNumber: string;
  status: string;
  issueDate: string;
  dueDate: string;
  matterCode: string | null;
  matterTitle: string | null;
  currencyCode: string;
  taxLabel: string;
  taxPercent: number;
  subtotal: number;
  discountAmount: number;
  taxableAmount: number;
  taxAmount: number;
  totalAmount: number;
  amountPaid: number;
  balanceDue: number;
  notes: string | null;
  paymentInstructions: string | null;
  finalizedAt: string | null;
  sentAt: string | null;
  voidedAt: string | null;
  firm: PublicInvoiceFirm;
  client: PublicInvoiceClient;
  lines: PublicInvoiceLine[];
  pdfDownloadUrl: string;
}

const HEX_COLOR_RE = /^#[0-9a-fA-F]{6}$/;

@Component({
  selector: 'app-client-invoice',
  standalone: true,
  template: `
    <main class="min-h-screen bg-slate-50 text-slate-900 pb-12">
      @if (loading()) {
        <div class="max-w-3xl mx-auto px-4 pt-8 space-y-4" aria-busy="true">
          <div class="h-32 rounded-2xl bg-slate-200 animate-pulse"></div>
          <div class="h-24 rounded-2xl bg-slate-200 animate-pulse"></div>
          <div class="h-56 rounded-2xl bg-slate-200 animate-pulse"></div>
        </div>
      } @else if (notFound()) {
        <div class="max-w-md mx-auto px-4 pt-20 text-center">
          <div class="bg-white border border-slate-200 rounded-2xl p-8 shadow-sm space-y-3">
            <p class="text-xs font-semibold uppercase tracking-widest text-slate-500">
              Invoice Unavailable
            </p>
            <h1 class="text-xl font-bold text-slate-900">We couldn't find this invoice</h1>
            <p class="text-sm text-slate-600">
              This link may be invalid or no longer available. Please contact the law firm that
              issued the invoice for an updated link.
            </p>
          </div>
        </div>
      } @else if (errorMessage()) {
        <div class="max-w-md mx-auto px-4 pt-20 text-center">
          <div class="bg-white border border-rose-200 rounded-2xl p-8 shadow-sm space-y-4">
            <h1 class="text-lg font-bold text-slate-900">Unable to load invoice</h1>
            <p class="text-sm text-slate-600">{{ errorMessage() }}</p>
            <button
              type="button"
              (click)="reload()"
              class="px-5 py-2.5 rounded-xl bg-slate-900 text-white text-sm font-semibold hover:opacity-90"
            >
              Try Again
            </button>
          </div>
        </div>
      } @else if (invoice(); as inv) {
        <div class="max-w-3xl mx-auto px-4 pt-6 sm:pt-10 space-y-5">
          <!-- Branded Firm Header -->
          <header
            class="rounded-2xl text-white p-5 sm:p-7 shadow-sm"
            [style.backgroundColor]="accentColor()"
          >
            <div class="flex flex-col sm:flex-row sm:items-start sm:justify-between gap-4">
              <div class="flex items-start gap-3.5 min-w-0">
                @if (inv.firm.hasLogo && inv.firm.logoUrl) {
                  <img
                    [src]="inv.firm.logoUrl"
                    [alt]="inv.firm.name + ' logo'"
                    class="h-12 w-12 rounded-xl bg-white/95 object-contain p-1 shrink-0"
                  />
                } @else {
                  <div
                    class="h-12 w-12 rounded-xl bg-white/15 border border-white/25 flex items-center justify-center text-base font-bold shrink-0"
                    aria-hidden="true"
                  >
                    {{ firmInitials() }}
                  </div>
                }
                <div class="min-w-0">
                  <h1 class="text-xl sm:text-2xl font-bold tracking-tight truncate">
                    {{ inv.firm.name }}
                  </h1>
                  @if (inv.firm.address) {
                    <p class="text-xs sm:text-sm text-white/85 whitespace-pre-line mt-0.5">
                      {{ inv.firm.address }}
                    </p>
                  }
                  @if (inv.firm.taxId) {
                    <p class="text-xs text-white/75 mt-0.5">Tax ID: {{ inv.firm.taxId }}</p>
                  }
                </div>
              </div>

              <div class="flex sm:flex-col items-center sm:items-end justify-between gap-2 shrink-0">
                <span class="text-sm font-semibold tracking-wide text-white/95">
                  Invoice {{ inv.invoiceNumber }}
                </span>
                <span
                  class="inline-flex items-center px-2.5 py-0.5 rounded-full text-xs font-semibold"
                  [class]="statusBadgeClass(inv.status)"
                >
                  {{ formatStatus(inv.status) }}
                </span>
              </div>
            </div>
          </header>

          @if (inv.status === 'Void') {
            <div
              role="status"
              class="rounded-xl border border-rose-200 bg-rose-50 px-4 py-3 text-sm text-rose-800"
            >
              This invoice has been <strong>voided</strong>. No payment is due.
            </div>
          }

          <!-- Balance Due & Primary Action -->
          <section
            class="bg-white border border-slate-200 rounded-2xl p-5 sm:p-6 shadow-sm flex flex-col sm:flex-row sm:items-center sm:justify-between gap-4"
          >
            <div>
              <p class="text-xs font-semibold uppercase tracking-wider text-slate-500">
                Balance Due
              </p>
              <p class="text-3xl font-bold tracking-tight text-slate-900 mt-0.5">
                {{ formatMoney(inv.balanceDue, inv.currencyCode) }}
              </p>
              <p class="text-xs text-slate-500 mt-1">
                Issued {{ inv.issueDate }} · Due {{ inv.dueDate }}
              </p>
            </div>

            <a
              [href]="inv.pdfDownloadUrl"
              download
              class="inline-flex items-center justify-center gap-2 w-full sm:w-auto px-5 py-3 rounded-xl text-white text-sm font-semibold shadow-sm hover:opacity-95 transition"
              [style.backgroundColor]="accentColor()"
            >
              Download PDF
            </a>
          </section>

          <!-- Client & Matter Details -->
          <section class="grid grid-cols-1 sm:grid-cols-2 gap-4">
            <div class="bg-white border border-slate-200 rounded-2xl p-5 shadow-sm space-y-1">
              <p class="text-xs font-semibold uppercase tracking-wider text-slate-500">Bill To</p>
              <p class="text-base font-semibold text-slate-900">{{ inv.client.displayName }}</p>
              @if (inv.client.email) {
                <p class="text-sm text-slate-600 break-all">{{ inv.client.email }}</p>
              }
              @if (inv.client.phone) {
                <p class="text-sm text-slate-600">{{ inv.client.phone }}</p>
              }
              @if (inv.client.address) {
                <p class="text-sm text-slate-600 whitespace-pre-line">{{ inv.client.address }}</p>
              }
            </div>

            <div class="bg-white border border-slate-200 rounded-2xl p-5 shadow-sm space-y-2">
              <p class="text-xs font-semibold uppercase tracking-wider text-slate-500">
                Invoice Details
              </p>
              <dl class="text-sm space-y-1.5">
                @if (inv.matterTitle || inv.matterCode) {
                  <div class="flex justify-between gap-3">
                    <dt class="text-slate-500">Matter</dt>
                    <dd class="font-medium text-slate-900 text-right">
                      @if (inv.matterCode) {
                        <span class="text-slate-500">{{ inv.matterCode }} · </span>
                      }
                      {{ inv.matterTitle }}
                    </dd>
                  </div>
                }
                <div class="flex justify-between gap-3">
                  <dt class="text-slate-500">Issue Date</dt>
                  <dd class="font-medium text-slate-900">{{ inv.issueDate }}</dd>
                </div>
                <div class="flex justify-between gap-3">
                  <dt class="text-slate-500">Due Date</dt>
                  <dd class="font-medium text-slate-900">{{ inv.dueDate }}</dd>
                </div>
                <div class="flex justify-between gap-3">
                  <dt class="text-slate-500">Invoice Total</dt>
                  <dd class="font-medium text-slate-900">
                    {{ formatMoney(inv.totalAmount, inv.currencyCode) }}
                  </dd>
                </div>
              </dl>
            </div>
          </section>

          <!-- Line Items -->
          <section class="bg-white border border-slate-200 rounded-2xl shadow-sm overflow-hidden">
            <div class="px-5 py-4 border-b border-slate-200">
              <h2 class="text-sm font-semibold uppercase tracking-wider text-slate-600">
                Line Items
              </h2>
            </div>

            <!-- Mobile stacked cards (< sm) -->
            <div class="divide-y divide-slate-200 sm:hidden">
              @for (line of inv.lines; track line.sortOrder) {
                <div class="p-4 space-y-1.5">
                  <div class="flex items-start justify-between gap-3">
                    <p class="text-sm font-medium text-slate-900">{{ line.description }}</p>
                    <p class="text-sm font-semibold text-slate-900 shrink-0">
                      {{ formatMoney(line.amount, inv.currencyCode) }}
                    </p>
                  </div>
                  <div class="flex items-center justify-between text-xs text-slate-500">
                    <span>
                      @if (line.entryDate) {
                        {{ line.entryDate }} ·
                      }
                      {{ line.lineType }}
                    </span>
                    <span>
                      {{ line.quantity }} × {{ formatMoney(line.unitPrice, inv.currencyCode) }}
                    </span>
                  </div>
                </div>
              }
            </div>

            <!-- Desktop table (>= sm) -->
            <div class="hidden sm:block overflow-x-auto">
              <table class="w-full text-sm">
                <thead class="bg-slate-50 text-slate-500 text-xs uppercase tracking-wider">
                  <tr>
                    <th class="text-left font-semibold px-5 py-3">Date</th>
                    <th class="text-left font-semibold px-3 py-3">Description</th>
                    <th class="text-right font-semibold px-3 py-3">Qty</th>
                    <th class="text-right font-semibold px-3 py-3">Rate</th>
                    <th class="text-right font-semibold px-5 py-3">Amount</th>
                  </tr>
                </thead>
                <tbody class="divide-y divide-slate-200">
                  @for (line of inv.lines; track line.sortOrder) {
                    <tr>
                      <td class="px-5 py-3.5 text-slate-600 whitespace-nowrap">
                        {{ line.entryDate ?? '—' }}
                      </td>
                      <td class="px-3 py-3.5 text-slate-900">
                        <div class="font-medium">{{ line.description }}</div>
                        <div class="text-xs text-slate-500">{{ line.lineType }}</div>
                      </td>
                      <td class="px-3 py-3.5 text-right text-slate-700 whitespace-nowrap">
                        {{ line.quantity }}
                      </td>
                      <td class="px-3 py-3.5 text-right text-slate-700 whitespace-nowrap">
                        {{ formatMoney(line.unitPrice, inv.currencyCode) }}
                      </td>
                      <td class="px-5 py-3.5 text-right font-semibold text-slate-900 whitespace-nowrap">
                        {{ formatMoney(line.amount, inv.currencyCode) }}
                      </td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>

            <!-- Totals -->
            <div class="bg-slate-50 border-t border-slate-200 px-5 py-4">
              <dl class="max-w-xs ml-auto space-y-1.5 text-sm">
                <div class="flex justify-between">
                  <dt class="text-slate-600">Subtotal</dt>
                  <dd class="font-medium text-slate-900">
                    {{ formatMoney(inv.subtotal, inv.currencyCode) }}
                  </dd>
                </div>
                @if (inv.discountAmount > 0) {
                  <div class="flex justify-between">
                    <dt class="text-slate-600">Discount</dt>
                    <dd class="font-medium text-emerald-700">
                      -{{ formatMoney(inv.discountAmount, inv.currencyCode) }}
                    </dd>
                  </div>
                }
                @if (inv.taxAmount > 0 || inv.taxPercent > 0) {
                  <div class="flex justify-between">
                    <dt class="text-slate-600">{{ inv.taxLabel }} ({{ inv.taxPercent }}%)</dt>
                    <dd class="font-medium text-slate-900">
                      {{ formatMoney(inv.taxAmount, inv.currencyCode) }}
                    </dd>
                  </div>
                }
                <div class="flex justify-between pt-2 border-t border-slate-200 text-base font-bold">
                  <dt class="text-slate-900">Total</dt>
                  <dd class="text-slate-900">
                    {{ formatMoney(inv.totalAmount, inv.currencyCode) }}
                  </dd>
                </div>
                @if (inv.amountPaid > 0) {
                  <div class="flex justify-between text-sm">
                    <dt class="text-slate-600">Amount Paid</dt>
                    <dd class="font-medium text-emerald-700">
                      -{{ formatMoney(inv.amountPaid, inv.currencyCode) }}
                    </dd>
                  </div>
                }
                <div class="flex justify-between text-base font-bold">
                  <dt class="text-slate-900">Balance Due</dt>
                  <dd [style.color]="accentColor()">
                    {{ formatMoney(inv.balanceDue, inv.currencyCode) }}
                  </dd>
                </div>
              </dl>
            </div>
          </section>

          <!-- Payment Instructions & Notes -->
          @if (inv.paymentInstructions || inv.notes) {
            <section class="grid grid-cols-1 sm:grid-cols-2 gap-4">
              @if (inv.paymentInstructions) {
                <div class="bg-white border border-slate-200 rounded-2xl p-5 shadow-sm space-y-1.5">
                  <h2 class="text-xs font-semibold uppercase tracking-wider text-slate-500">
                    Payment Instructions
                  </h2>
                  <p class="text-sm text-slate-700 whitespace-pre-line">
                    {{ inv.paymentInstructions }}
                  </p>
                </div>
              }
              @if (inv.notes) {
                <div class="bg-white border border-slate-200 rounded-2xl p-5 shadow-sm space-y-1.5">
                  <h2 class="text-xs font-semibold uppercase tracking-wider text-slate-500">
                    Notes
                  </h2>
                  <p class="text-sm text-slate-700 whitespace-pre-line">{{ inv.notes }}</p>
                </div>
              }
            </section>
          }

          <footer class="text-center text-xs text-slate-400 pt-2">
            Powered by LexBill · Secure Client Invoice View
          </footer>
        </div>
      }
    </main>
  `,
})
export class ClientInvoiceComponent implements OnInit, OnDestroy {
  private readonly route = inject(ActivatedRoute);
  private readonly http = inject(HttpClient);
  private readonly meta = inject(Meta);
  private readonly title = inject(Title);

  protected readonly loading = signal(true);
  protected readonly notFound = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly invoice = signal<PublicInvoice | null>(null);

  protected readonly accentColor = computed(() => {
    const raw = this.invoice()?.firm.accentColorHex ?? '';
    return HEX_COLOR_RE.test(raw) ? raw : '#1E3A5F';
  });

  protected readonly firmInitials = computed(() => {
    const name = this.invoice()?.firm.name?.trim() ?? 'LF';
    const parts = name.split(/\s+/).filter(Boolean);
    if (parts.length === 1) {
      return parts[0].slice(0, 2).toUpperCase();
    }
    return (parts[0][0] + parts[1][0]).toUpperCase();
  });

  private token = '';

  ngOnInit(): void {
    this.meta.updateTag({ name: 'robots', content: 'noindex, nofollow' });
    this.token = this.route.snapshot.paramMap.get('token') ?? '';
    this.loadInvoice();
  }

  ngOnDestroy(): void {
    this.meta.removeTag("name='robots'");
  }

  protected reload(): void {
    this.loadInvoice();
  }

  protected formatMoney(amount: number, currencyCode: string): string {
    try {
      return new Intl.NumberFormat('en-US', {
        style: 'currency',
        currency: currencyCode || 'USD',
      }).format(amount);
    } catch {
      return `${currencyCode} ${amount.toFixed(2)}`;
    }
  }

  protected formatStatus(status: string): string {
    if (status === 'PartiallyPaid') {
      return 'Partially Paid';
    }
    return status;
  }

  protected statusBadgeClass(status: string): string {
    switch (status) {
      case 'Paid':
        return 'bg-emerald-100 text-emerald-900';
      case 'PartiallyPaid':
        return 'bg-amber-100 text-amber-900';
      case 'Void':
        return 'bg-rose-100 text-rose-900';
      case 'Sent':
        return 'bg-sky-100 text-sky-900';
      default:
        return 'bg-white/20 text-white';
    }
  }

  private loadInvoice(): void {
    if (!this.token) {
      this.loading.set(false);
      this.notFound.set(true);
      return;
    }

    this.loading.set(true);
    this.notFound.set(false);
    this.errorMessage.set(null);

    this.http
      .get<PublicInvoice>(`/api/public/invoices/${encodeURIComponent(this.token)}`)
      .subscribe({
        next: (data) => {
          this.invoice.set(data);
          this.title.setTitle(`Invoice ${data.invoiceNumber} · ${data.firm.name}`);
          this.loading.set(false);
        },
        error: (err: unknown) => {
          this.loading.set(false);
          if (err instanceof HttpErrorResponse && err.status === 404) {
            this.notFound.set(true);
            return;
          }
          this.errorMessage.set('Could not load this invoice right now. Please try again shortly.');
        },
      });
  }
}
