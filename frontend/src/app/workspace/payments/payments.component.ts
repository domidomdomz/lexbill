import { CommonModule } from '@angular/common';
import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { AuthService } from '../../core/auth/auth.service';
import { parseApiError } from '../../core/http/api-error';
import { ContactDto, ContactsService } from '../contacts/contacts.service';
import {
  OpenInvoiceForPaymentDto,
  PaymentAllocationItemRequest,
  PaymentDto,
  PaymentsService,
} from './payments.service';

@Component({
  selector: 'app-payments',
  standalone: true,
  imports: [CommonModule, FormsModule, RouterLink],
  template: `
    <section class="space-y-6">
      <header class="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-3">
        <div>
          <h1 class="text-2xl font-bold tracking-tight text-slate-900">Payments &amp; Allocations</h1>
          <p class="mt-1 text-sm text-slate-600">
            Record manual client payments, allocate across open invoices, and reverse allocations.
          </p>
        </div>
        @if (canManagePayments()) {
          <button
            type="button"
            (click)="toggleForm()"
            class="inline-flex items-center justify-center px-4 py-2.5 rounded-lg text-sm font-semibold text-white shadow-sm cursor-pointer"
            [style.background-color]="auth.firmAccentColor()"
          >
            {{ showForm() ? 'Close Form' : '+ Record Payment' }}
          </button>
        }
      </header>

      @if (!canManagePayments()) {
        <div class="rounded-xl border border-amber-200 bg-amber-50 p-4 text-sm text-amber-800">
          Payments and allocations are restricted to Firm Admin and Billing roles.
        </div>
      } @else {
        @if (errorMessage()) {
          <div class="rounded-lg border border-red-200 bg-red-50 px-4 py-3 text-sm text-red-700">
            {{ errorMessage() }}
          </div>
        }

        @if (successMessage()) {
          <div class="rounded-lg border border-emerald-200 bg-emerald-50 px-4 py-3 text-sm text-emerald-800">
            {{ successMessage() }}
          </div>
        }

        <!-- Record Payment Form -->
        @if (showForm()) {
          <form
            (ngSubmit)="onRecordPayment()"
            class="bg-white rounded-xl border border-slate-200 p-4 sm:p-5 shadow-xs space-y-4"
          >
            <h2 class="text-base font-semibold text-slate-900">Record Client Payment</h2>

            <div class="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-4">
              <div>
                <label class="block text-xs font-medium text-slate-700 mb-1" for="pay-client">
                  Client *
                </label>
                <select
                  id="pay-client"
                  name="clientContactId"
                  [ngModel]="clientContactId()"
                  (ngModelChange)="onClientChanged($event)"
                  required
                  class="w-full rounded-lg border border-slate-300 px-3 py-2 text-sm bg-white"
                >
                  <option value="">Select client…</option>
                  @for (c of contacts(); track c.id) {
                    <option [value]="c.id">{{ c.displayName }}</option>
                  }
                </select>
              </div>

              <div>
                <label class="block text-xs font-medium text-slate-700 mb-1" for="pay-date">
                  Payment Date *
                </label>
                <input
                  id="pay-date"
                  name="paymentDate"
                  type="date"
                  [(ngModel)]="paymentDate"
                  required
                  class="w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
                />
              </div>

              <div>
                <label class="block text-xs font-medium text-slate-700 mb-1" for="pay-amount">
                  Amount *
                </label>
                <input
                  id="pay-amount"
                  name="amount"
                  type="number"
                  step="0.01"
                  min="0.01"
                  [(ngModel)]="amount"
                  required
                  class="w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
                />
              </div>

              <div>
                <label class="block text-xs font-medium text-slate-700 mb-1" for="pay-method">
                  Method *
                </label>
                <select
                  id="pay-method"
                  name="method"
                  [(ngModel)]="method"
                  class="w-full rounded-lg border border-slate-300 px-3 py-2 text-sm bg-white"
                >
                  <option value="BankTransfer">Bank Transfer</option>
                  <option value="Check">Check</option>
                  <option value="Card">Card</option>
                  <option value="Cash">Cash</option>
                  <option value="Other">Other</option>
                </select>
              </div>
            </div>

            <div class="grid grid-cols-1 sm:grid-cols-2 gap-4">
              <div>
                <label class="block text-xs font-medium text-slate-700 mb-1" for="pay-ref">
                  Reference (Check #, Wire ID)
                </label>
                <input
                  id="pay-ref"
                  name="reference"
                  type="text"
                  [(ngModel)]="reference"
                  maxlength="100"
                  placeholder="Optional reference"
                  class="w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
                />
              </div>
              <div>
                <label class="block text-xs font-medium text-slate-700 mb-1" for="pay-notes">
                  Notes
                </label>
                <input
                  id="pay-notes"
                  name="notes"
                  type="text"
                  [(ngModel)]="notes"
                  maxlength="2000"
                  placeholder="Optional notes"
                  class="w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
                />
              </div>
            </div>

            <!-- Inline Multi-Invoice Allocation Picker -->
            @if (clientContactId()) {
              <div class="border-t border-slate-100 pt-4 space-y-2">
                <div class="flex items-center justify-between">
                  <h3 class="text-sm font-semibold text-slate-800">
                    Allocate to Open Invoices (optional)
                  </h3>
                  <span class="text-xs text-slate-500">
                    Planned: {{ plannedAllocationTotal() | number: '1.2-2' }} / {{ amount | number: '1.2-2' }}
                  </span>
                </div>

                @if (openInvoices().length === 0) {
                  <p class="text-xs text-slate-500">No open invoices for this client.</p>
                } @else {
                  <div class="space-y-2">
                    @for (inv of openInvoices(); track inv.id) {
                      <div
                        class="flex flex-col sm:flex-row sm:items-center justify-between gap-2 rounded-lg border border-slate-200 p-3 text-sm"
                      >
                        <div class="min-w-0">
                          <div class="font-medium text-slate-900">
                            {{ inv.invoiceNumber ?? 'Invoice' }}
                            <span class="text-xs font-normal text-slate-500">· {{ inv.status }}</span>
                          </div>
                          <div class="text-xs text-slate-500">
                            Due {{ inv.dueDate }} · Remaining:
                            <strong class="text-slate-800">
                              {{ inv.currencyCode }} {{ inv.remainingBalance | number: '1.2-2' }}
                            </strong>
                          </div>
                        </div>
                        <div class="flex items-center gap-2 shrink-0">
                          <input
                            type="number"
                            step="0.01"
                            min="0"
                            [max]="inv.remainingBalance"
                            [name]="'alloc-' + inv.id"
                            [ngModel]="allocationDraft()[inv.id] || ''"
                            (ngModelChange)="setAllocationDraft(inv.id, $event)"
                            placeholder="0.00"
                            class="w-28 rounded-lg border border-slate-300 px-2.5 py-1.5 text-sm text-right"
                          />
                        </div>
                      </div>
                    }
                  </div>
                }
              </div>
            }

            <div class="flex items-center justify-end gap-2 pt-2">
              <button
                type="button"
                (click)="showForm.set(false)"
                class="px-3 py-2 rounded-lg border border-slate-300 text-sm font-medium text-slate-700 hover:bg-slate-50 cursor-pointer"
              >
                Cancel
              </button>
              <button
                type="submit"
                [disabled]="saving()"
                class="px-4 py-2 rounded-lg text-sm font-semibold text-white cursor-pointer disabled:opacity-60"
                [style.background-color]="auth.firmAccentColor()"
              >
                {{ saving() ? 'Saving…' : 'Save Payment' }}
              </button>
            </div>
          </form>
        }

        <!-- Payments List -->
        @if (loading()) {
          <div class="bg-white rounded-xl border border-slate-200 p-8 text-center text-sm text-slate-500">
            Loading payments…
          </div>
        } @else if (payments().length === 0) {
          <div class="bg-white rounded-xl border border-slate-200 p-8 text-center space-y-2">
            <p class="text-sm font-medium text-slate-800">No payments recorded yet.</p>
            <p class="text-xs text-slate-500">
              Record a client payment to allocate it across one or more open invoices.
            </p>
          </div>
        } @else {
          <div class="space-y-4">
            @for (p of payments(); track p.id) {
              <article class="bg-white rounded-xl border border-slate-200 p-4 sm:p-5 shadow-xs space-y-3">
                <div class="flex flex-col sm:flex-row sm:items-start sm:justify-between gap-2">
                  <div>
                    <div class="flex items-center gap-2 flex-wrap">
                      <span class="text-base font-semibold text-slate-900">
                        {{ p.currencyCode }} {{ p.amount | number: '1.2-2' }}
                      </span>
                      <span class="px-2 py-0.5 rounded-full text-xs font-medium bg-slate-100 text-slate-700">
                        {{ p.method }}
                      </span>
                      @if (p.unallocatedAmount > 0) {
                        <span class="px-2 py-0.5 rounded-full text-xs font-medium bg-amber-50 text-amber-800">
                          Unallocated: {{ p.currencyCode }} {{ p.unallocatedAmount | number: '1.2-2' }}
                        </span>
                      } @else {
                        <span class="px-2 py-0.5 rounded-full text-xs font-medium bg-emerald-50 text-emerald-700">
                          Fully Allocated
                        </span>
                      }
                    </div>
                    <p class="mt-1 text-xs text-slate-500">
                      {{ p.clientName ?? 'Client' }} · {{ p.paymentDate }}
                      @if (p.reference) {
                        · Ref: {{ p.reference }}
                      }
                    </p>
                  </div>
                </div>

                @if (p.allocations.length > 0) {
                  <div class="border-t border-slate-100 pt-3 space-y-2">
                    <p class="text-xs font-semibold uppercase tracking-wide text-slate-500">
                      Allocations
                    </p>
                    @for (a of p.allocations; track a.id) {
                      <div
                        class="flex flex-col sm:flex-row sm:items-center justify-between gap-2 rounded-lg bg-slate-50 px-3 py-2 text-xs"
                      >
                        <div class="flex items-center gap-2 flex-wrap">
                          <a
                            [routerLink]="['/app/invoices', a.invoiceId]"
                            class="font-semibold text-slate-900 hover:underline"
                          >
                            {{ a.invoiceNumber ?? 'Invoice' }}
                          </a>
                          <span class="text-slate-600">
                            {{ p.currencyCode }} {{ a.amount | number: '1.2-2' }}
                          </span>
                          <span class="px-1.5 py-0.5 rounded bg-white border border-slate-200 text-slate-600">
                            {{ a.invoiceStatus }}
                          </span>
                          @if (a.reversedAt) {
                            <span class="px-1.5 py-0.5 rounded bg-red-50 text-red-700 font-medium">
                              Reversed
                            </span>
                          }
                        </div>
                        @if (!a.reversedAt) {
                          <button
                            type="button"
                            (click)="onReverseAllocation(p, a.id)"
                            [disabled]="saving()"
                            class="text-xs font-medium text-red-600 hover:text-red-700 cursor-pointer disabled:opacity-50"
                          >
                            Reverse
                          </button>
                        }
                      </div>
                    }
                  </div>
                }
              </article>
            }
          </div>
        }
      }
    </section>
  `,
})
export class PaymentsComponent implements OnInit {
  readonly auth = inject(AuthService);
  private readonly paymentsService = inject(PaymentsService);
  private readonly contactsService = inject(ContactsService);

  readonly loading = signal(true);
  readonly saving = signal(false);
  readonly showForm = signal(false);
  readonly errorMessage = signal<string | null>(null);
  readonly successMessage = signal<string | null>(null);

  readonly payments = signal<PaymentDto[]>([]);
  readonly contacts = signal<ContactDto[]>([]);
  readonly openInvoices = signal<OpenInvoiceForPaymentDto[]>([]);
  readonly clientContactId = signal('');
  readonly allocationDraft = signal<Record<string, number>>({});

  paymentDate = new Date().toISOString().slice(0, 10);
  amount = 0;
  method = 'BankTransfer';
  reference = '';
  notes = '';

  readonly canManagePayments = computed(() => {
    const role = this.auth.user()?.role;
    return role === 'FirmAdmin' || role === 'Billing';
  });

  readonly plannedAllocationTotal = computed(() =>
    Object.values(this.allocationDraft()).reduce((sum, val) => sum + (Number(val) || 0), 0),
  );

  ngOnInit(): void {
    if (!this.canManagePayments()) {
      this.loading.set(false);
      return;
    }
    void this.loadInitial();
  }

  toggleForm(): void {
    this.showForm.update((v) => !v);
    this.errorMessage.set(null);
    this.successMessage.set(null);
  }

  async onClientChanged(contactId: string): Promise<void> {
    this.clientContactId.set(contactId);
    this.allocationDraft.set({});
    if (!contactId) {
      this.openInvoices.set([]);
      return;
    }
    try {
      const open = await this.paymentsService.listOpenInvoices(contactId);
      this.openInvoices.set(open);
    } catch (err) {
      this.errorMessage.set(parseApiError(err).message);
    }
  }

  setAllocationDraft(invoiceId: string, rawValue: string | number): void {
    const num = Number(rawValue);
    this.allocationDraft.update((current) => {
      const next = { ...current };
      if (!Number.isFinite(num) || num <= 0) {
        delete next[invoiceId];
      } else {
        next[invoiceId] = num;
      }
      return next;
    });
  }

  async onRecordPayment(): Promise<void> {
    this.errorMessage.set(null);
    this.successMessage.set(null);
    if (!this.clientContactId() || this.amount <= 0) {
      this.errorMessage.set('Please select a client and enter a valid payment amount.');
      return;
    }

    const allocations: PaymentAllocationItemRequest[] = Object.entries(this.allocationDraft())
      .filter(([, amt]) => amt > 0)
      .map(([invoiceId, amt]) => ({ invoiceId, amount: amt }));

    this.saving.set(true);
    try {
      await this.paymentsService.create({
        clientContactId: this.clientContactId(),
        paymentDate: this.paymentDate,
        amount: this.amount,
        method: this.method,
        reference: this.reference.trim() || null,
        notes: this.notes.trim() || null,
        allocations: allocations.length > 0 ? allocations : null,
      });

      this.showForm.set(false);
      this.amount = 0;
      this.reference = '';
      this.notes = '';
      this.allocationDraft.set({});
      this.openInvoices.set([]);
      this.clientContactId.set('');
      this.successMessage.set('Payment recorded.');
      await this.refreshPayments();
    } catch (err) {
      this.errorMessage.set(parseApiError(err).message);
    } finally {
      this.saving.set(false);
    }
  }

  async onReverseAllocation(payment: PaymentDto, allocationId: string): Promise<void> {
    this.errorMessage.set(null);
    this.successMessage.set(null);
    this.saving.set(true);
    try {
      await this.paymentsService.reverseAllocation(
        payment.id,
        allocationId,
        'Reversed from workspace',
        payment.version,
      );
      this.successMessage.set('Allocation reversed and invoice balance restored.');
      await this.refreshPayments();
    } catch (err) {
      this.errorMessage.set(parseApiError(err).message);
    } finally {
      this.saving.set(false);
    }
  }

  private async loadInitial(): Promise<void> {
    this.loading.set(true);
    try {
      const [payments, contacts] = await Promise.all([
        this.paymentsService.list(),
        this.contactsService.list(),
      ]);
      this.payments.set(payments);
      this.contacts.set(contacts.items);
    } catch (err) {
      this.errorMessage.set(parseApiError(err).message);
    } finally {
      this.loading.set(false);
    }
  }

  private async refreshPayments(): Promise<void> {
    const payments = await this.paymentsService.list();
    this.payments.set(payments);
  }
}
