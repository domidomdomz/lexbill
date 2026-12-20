import { CurrencyPipe } from '@angular/common';
import { Component, computed, inject, OnInit, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { AuthService } from '../../core/auth/auth.service';
import { parseApiError } from '../../core/http/api-error';
import { MatterDto, MattersService } from '../matters/matters.service';
import { InvoiceListItemDto, InvoicesService, InvoiceStatus } from './invoices.service';

const STATUS_FILTERS: { value: InvoiceStatus | ''; label: string }[] = [
  { value: '', label: 'All' },
  { value: 'Draft', label: 'Draft' },
  { value: 'Finalized', label: 'Finalized' },
  { value: 'Sent', label: 'Sent' },
  { value: 'PartiallyPaid', label: 'Partially Paid' },
  { value: 'Paid', label: 'Paid' },
  { value: 'Void', label: 'Void' },
];

@Component({
  selector: 'app-invoices-list',
  standalone: true,
  imports: [FormsModule, RouterLink, CurrencyPipe],
  template: `
    <div class="space-y-5">
      <!-- Page Header -->
      <div class="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-3">
        <div>
          <h1 class="text-xl sm:text-2xl font-bold text-slate-900">Invoices</h1>
          <p class="text-xs sm:text-sm text-slate-600 mt-0.5">
            Draft from unbilled WIP, finalize branded PDFs, and deliver to clients.
          </p>
        </div>

        <div class="flex flex-wrap items-center gap-2">
          @if (auth.user()?.firm?.isDemo) {
            <a
              routerLink="/app/demo-outbox"
              class="px-3.5 py-2 rounded-lg text-xs font-semibold border border-slate-300 bg-white text-slate-700 hover:bg-slate-50"
            >
              Demo Outbox
            </a>
          }
          @if (auth.canManageBilling()) {
            <a
              routerLink="/app/invoices/new"
              [queryParams]="filterMatterId ? { matterId: filterMatterId } : null"
              class="px-4 py-2 rounded-lg text-xs font-semibold text-white shadow-sm hover:opacity-95 transition"
              [style.background-color]="auth.firmAccentColor()"
            >
              + New Draft Invoice
            </a>
          }
        </div>
      </div>

      @if (errorMessage()) {
        <div
          role="alert"
          class="rounded-lg border border-red-200 bg-red-50 px-4 py-2.5 text-sm text-red-700"
        >
          {{ errorMessage() }}
        </div>
      }

      <!-- Filters & Summary -->
      <section class="bg-white border border-slate-200 rounded-2xl p-4 space-y-3">
        <!-- Status Pills -->
        <div
          class="flex items-center gap-1.5 overflow-x-auto pb-1"
          role="group"
          aria-label="Filter invoices by status"
        >
          @for (item of statusFilters; track item.value) {
            <button
              type="button"
              (click)="selectStatus(item.value)"
              class="px-3 py-1.5 rounded-full text-xs font-semibold whitespace-nowrap shrink-0 transition-colors cursor-pointer"
              [class.bg-slate-900]="filterStatus() === item.value"
              [class.text-white]="filterStatus() === item.value"
              [class.bg-slate-100]="filterStatus() !== item.value"
              [class.text-slate-700]="filterStatus() !== item.value"
              [class.hover:bg-slate-200]="filterStatus() !== item.value"
            >
              {{ item.label }}
            </button>
          }
        </div>

        <div class="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-3 pt-1">
          <div class="flex items-center gap-2 sm:max-w-xs w-full">
            <label for="invoiceMatterFilter" class="sr-only">Filter by Matter</label>
            <select
              id="invoiceMatterFilter"
              name="invoiceMatterFilter"
              [(ngModel)]="filterMatterId"
              (ngModelChange)="loadInvoices()"
              class="block w-full rounded-lg border border-slate-300 px-3 py-2 text-xs sm:text-sm bg-white"
            >
              <option value="">All Matters</option>
              @for (matter of matters(); track matter.id) {
                <option [value]="matter.id">{{ matter.code }} · {{ matter.title }}</option>
              }
            </select>
          </div>

          <div class="flex items-center gap-4 text-xs text-slate-600">
            <span>
              <strong class="text-slate-900">{{ invoices().length }}</strong>
              {{ invoices().length === 1 ? 'invoice' : 'invoices' }}
            </span>
            <span>
              Active Total:
              <strong class="text-slate-900">
                {{ activeTotal() | currency: currencyCode() : 'symbol' : '1.2-2' }}
              </strong>
            </span>
          </div>
        </div>
      </section>

      <!-- List Content -->
      @if (loading()) {
        <div class="bg-white border border-slate-200 rounded-2xl p-8 text-center text-sm text-slate-500">
          Loading invoices…
        </div>
      } @else if (invoices().length === 0) {
        <div class="bg-white border border-slate-200 rounded-2xl p-8 text-center space-y-3">
          <p class="text-sm font-medium text-slate-900">No invoices found</p>
          <p class="text-xs text-slate-500">
            @if (filterStatus() || filterMatterId) {
              Try clearing your filters or create a new draft invoice.
            } @else {
              Create a draft invoice from unbilled time entries, expenses, or manual flat-fee lines.
            }
          </p>
          @if (auth.canManageBilling()) {
            <div class="pt-1">
              <a
                routerLink="/app/invoices/new"
                [queryParams]="filterMatterId ? { matterId: filterMatterId } : null"
                class="inline-flex items-center px-4 py-2 rounded-lg text-xs font-semibold text-white"
                [style.background-color]="auth.firmAccentColor()"
              >
                + New Draft Invoice
              </a>
            </div>
          }
        </div>
      } @else {
        <!-- Mobile Cards (< sm) -->
        <div class="space-y-3 sm:hidden" aria-label="Invoices mobile list">
          @for (inv of invoices(); track inv.id) {
            <a
              [routerLink]="['/app/invoices', inv.id]"
              class="block bg-white border border-slate-200 rounded-2xl p-4 shadow-xs hover:border-slate-300 transition space-y-2"
            >
              <div class="flex items-start justify-between gap-2">
                <div class="min-w-0">
                  <div class="flex items-center gap-2 flex-wrap">
                    <span class="font-mono text-sm font-bold text-slate-900">
                      {{ inv.invoiceNumber || 'DRAFT' }}
                    </span>
                    <span
                      class="px-2 py-0.5 rounded-full text-[11px] font-semibold"
                      [class]="statusBadgeClass(inv.status)"
                    >
                      {{ formatStatus(inv.status) }}
                    </span>
                  </div>
                  <p class="text-sm font-medium text-slate-800 truncate mt-1">
                    {{ inv.clientName || 'Client' }}
                  </p>
                  <p class="text-xs text-slate-500 truncate">
                    {{ inv.matterCode }} · {{ inv.matterTitle }}
                  </p>
                </div>

                <div class="text-right shrink-0">
                  <p class="text-base font-bold text-slate-900 tabular-nums">
                    {{ inv.totalAmount | currency: inv.currencyCode : 'symbol' : '1.2-2' }}
                  </p>
                  <p class="text-[11px] text-slate-500 mt-0.5">Due {{ inv.dueDate }}</p>
                </div>
              </div>
            </a>
          }
        </div>

        <!-- Desktop Table (>= sm) -->
        <div class="hidden sm:block bg-white border border-slate-200 rounded-2xl overflow-hidden">
          <div class="overflow-x-auto">
            <table class="w-full text-sm">
              <thead class="bg-slate-50 border-b border-slate-200 text-xs uppercase tracking-wider text-slate-500">
                <tr>
                  <th class="text-left font-semibold px-4 py-3">Invoice #</th>
                  <th class="text-left font-semibold px-3 py-3">Status</th>
                  <th class="text-left font-semibold px-3 py-3">Client / Matter</th>
                  <th class="text-left font-semibold px-3 py-3">Issue Date</th>
                  <th class="text-left font-semibold px-3 py-3">Due Date</th>
                  <th class="text-right font-semibold px-3 py-3">Total</th>
                  <th class="text-right font-semibold px-4 py-3">Action</th>
                </tr>
              </thead>
              <tbody class="divide-y divide-slate-100">
                @for (inv of invoices(); track inv.id) {
                  <tr class="hover:bg-slate-50/70">
                    <td class="px-4 py-3.5 font-mono font-semibold text-slate-900 whitespace-nowrap">
                      <a [routerLink]="['/app/invoices', inv.id]" class="hover:underline">
                        {{ inv.invoiceNumber || 'DRAFT' }}
                      </a>
                    </td>
                    <td class="px-3 py-3.5 whitespace-nowrap">
                      <span
                        class="inline-flex items-center px-2.5 py-0.5 rounded-full text-xs font-semibold"
                        [class]="statusBadgeClass(inv.status)"
                      >
                        {{ formatStatus(inv.status) }}
                      </span>
                    </td>
                    <td class="px-3 py-3.5">
                      <div class="font-medium text-slate-900">{{ inv.clientName || 'Client' }}</div>
                      <div class="text-xs text-slate-500">
                        {{ inv.matterCode }} · {{ inv.matterTitle }}
                      </div>
                    </td>
                    <td class="px-3 py-3.5 text-slate-600 whitespace-nowrap">{{ inv.issueDate }}</td>
                    <td class="px-3 py-3.5 text-slate-600 whitespace-nowrap">{{ inv.dueDate }}</td>
                    <td class="px-3 py-3.5 text-right font-semibold text-slate-900 tabular-nums whitespace-nowrap">
                      {{ inv.totalAmount | currency: inv.currencyCode : 'symbol' : '1.2-2' }}
                    </td>
                    <td class="px-4 py-3.5 text-right whitespace-nowrap">
                      <a
                        [routerLink]="['/app/invoices', inv.id]"
                        class="px-3 py-1.5 rounded-lg text-xs font-semibold border border-slate-300 text-slate-700 hover:bg-slate-100"
                      >
                        View
                      </a>
                    </td>
                  </tr>
                }
              </tbody>
            </table>
          </div>
        </div>
      }
    </div>
  `,
})
export class InvoicesListComponent implements OnInit {
  readonly auth = inject(AuthService);
  private readonly route = inject(ActivatedRoute);
  private readonly invoicesService = inject(InvoicesService);
  private readonly mattersService = inject(MattersService);

  readonly statusFilters = STATUS_FILTERS;
  readonly invoices = signal<InvoiceListItemDto[]>([]);
  readonly matters = signal<MatterDto[]>([]);
  readonly filterStatus = signal<InvoiceStatus | ''>('');
  readonly loading = signal(false);
  readonly errorMessage = signal<string | null>(null);

  filterMatterId = '';

  readonly currencyCode = computed(() => this.auth.user()?.firm.currencyCode ?? 'USD');
  readonly activeTotal = computed(() =>
    this.invoices()
      .filter((i) => i.status !== 'Void')
      .reduce((sum, i) => sum + i.totalAmount, 0),
  );

  async ngOnInit(): Promise<void> {
    const qpMatterId = this.route.snapshot.queryParamMap.get('matterId');
    if (qpMatterId) {
      this.filterMatterId = qpMatterId;
    }

    const qpStatus = this.route.snapshot.queryParamMap.get('status') as InvoiceStatus | null;
    if (qpStatus && STATUS_FILTERS.some((s) => s.value === qpStatus)) {
      this.filterStatus.set(qpStatus);
    }

    this.loading.set(true);
    this.errorMessage.set(null);
    try {
      const [mattersPage, invoices] = await Promise.all([
        this.mattersService.list({ pageSize: 100 }),
        this.invoicesService.list({
          matterId: this.filterMatterId || undefined,
          status: this.filterStatus() || undefined,
        }),
      ]);
      this.matters.set(mattersPage.items);
      this.invoices.set(invoices);
    } catch (err) {
      this.errorMessage.set(parseApiError(err).message);
    } finally {
      this.loading.set(false);
    }
  }

  async selectStatus(status: InvoiceStatus | ''): Promise<void> {
    this.filterStatus.set(status);
    await this.loadInvoices();
  }

  async loadInvoices(): Promise<void> {
    this.loading.set(true);
    this.errorMessage.set(null);
    try {
      const items = await this.invoicesService.list({
        matterId: this.filterMatterId || undefined,
        status: this.filterStatus() || undefined,
      });
      this.invoices.set(items);
    } catch (err) {
      this.errorMessage.set(parseApiError(err).message);
    } finally {
      this.loading.set(false);
    }
  }

  formatStatus(status: InvoiceStatus): string {
    return status === 'PartiallyPaid' ? 'Partially Paid' : status;
  }

  statusBadgeClass(status: InvoiceStatus): string {
    switch (status) {
      case 'Draft':
        return 'bg-slate-100 text-slate-700';
      case 'Finalized':
        return 'bg-indigo-50 text-indigo-700';
      case 'Sent':
        return 'bg-sky-50 text-sky-700';
      case 'PartiallyPaid':
        return 'bg-amber-50 text-amber-800';
      case 'Paid':
        return 'bg-emerald-50 text-emerald-700';
      case 'Void':
        return 'bg-rose-50 text-rose-700';
    }
  }
}
