import { CurrencyPipe, DatePipe } from '@angular/common';
import { Component, computed, inject, OnInit, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { AuthService } from '../../core/auth/auth.service';
import { parseApiError } from '../../core/http/api-error';
import { InvoiceDetailDto, InvoicesService, InvoiceStatus } from './invoices.service';

@Component({
  selector: 'app-invoice-detail',
  standalone: true,
  imports: [FormsModule, RouterLink, CurrencyPipe, DatePipe],
  template: `
    <div class="space-y-5">
      <div class="flex flex-wrap items-center justify-between gap-2">
        <a
          routerLink="/app/invoices"
          class="text-xs font-medium text-slate-600 hover:text-slate-900"
        >
          &larr; Back to Invoices
        </a>

        @if (invoice(); as inv) {
          <div class="flex flex-wrap items-center gap-2">
            @if (inv.pdfAttachmentId) {
              <a
                [href]="invoicesService.pdfUrl(inv.id)"
                target="_blank"
                rel="noopener"
                class="px-3 py-1.5 rounded-lg text-xs font-semibold border border-slate-300 bg-white text-slate-700 hover:bg-slate-50"
              >
                Download PDF
              </a>
            }
            @if (inv.publicToken) {
              <a
                [routerLink]="['/i', inv.publicToken]"
                target="_blank"
                rel="noopener"
                class="px-3 py-1.5 rounded-lg text-xs font-semibold border border-slate-300 bg-white text-slate-700 hover:bg-slate-50"
              >
                Client View
              </a>
              <button
                type="button"
                (click)="copyClientLink(inv.publicToken)"
                class="px-3 py-1.5 rounded-lg text-xs font-semibold border border-slate-300 bg-white text-slate-700 hover:bg-slate-50 cursor-pointer"
              >
                Copy Link
              </button>
            }
          </div>
        }
      </div>

      @if (feedback()) {
        <div
          role="status"
          class="rounded-xl border border-emerald-200 bg-emerald-50 px-4 py-3 text-sm text-emerald-900 flex flex-col sm:flex-row sm:items-center sm:justify-between gap-2"
        >
          <span>{{ feedback() }}</span>
          @if (lastDemoMessageId()) {
            <a
              routerLink="/app/demo-outbox"
              [queryParams]="{ messageId: lastDemoMessageId() }"
              class="inline-flex items-center px-3 py-1.5 rounded-lg text-xs font-semibold bg-emerald-700 text-white hover:bg-emerald-800 shrink-0"
            >
              Open in Demo Outbox
            </a>
          }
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

      @if (loading()) {
        <div class="bg-white border border-slate-200 rounded-2xl p-8 text-center text-sm text-slate-500">
          Loading invoice…
        </div>
      } @else if (invoice(); as inv) {
        <!-- Invoice Header & Lifecycle Actions -->
        <section class="bg-white border border-slate-200 rounded-2xl p-5 space-y-4">
          <div class="flex flex-col sm:flex-row sm:items-start sm:justify-between gap-4">
            <div class="space-y-1 min-w-0">
              <div class="flex items-center gap-2 flex-wrap">
                <h1 class="text-xl sm:text-2xl font-bold text-slate-900 font-mono">
                  {{ inv.invoiceNumber || 'Draft Invoice' }}
                </h1>
                <span
                  class="px-2.5 py-0.5 rounded-full text-xs font-semibold"
                  [class]="statusBadgeClass(inv.status)"
                >
                  {{ formatStatus(inv.status) }}
                </span>
              </div>
              <p class="text-xs sm:text-sm text-slate-600">
                Client:
                <a
                  [routerLink]="['/app/contacts', inv.clientContactId]"
                  class="font-medium text-slate-900 hover:underline"
                >
                  {{ inv.clientName || 'Client' }}
                </a>
                @if (inv.matterTitle) {
                  <span>
                    · Matter:
                    <a
                      [routerLink]="['/app/matters', inv.matterId]"
                      class="font-medium text-slate-900 hover:underline"
                    >
                      {{ inv.matterCode }} {{ inv.matterTitle }}
                    </a>
                  </span>
                }
              </p>
            </div>

            <div class="sm:text-right shrink-0">
              <p class="text-xs font-semibold uppercase tracking-wide text-slate-500">
                Invoice Total
              </p>
              <p class="text-2xl font-bold text-slate-900 tabular-nums">
                {{ inv.totalAmount | currency: inv.currencyCode : 'symbol' : '1.2-2' }}
              </p>
              <p class="text-xs text-slate-500">
                Issued {{ inv.issueDate }} · Due {{ inv.dueDate }}
              </p>
            </div>
          </div>

          @if (inv.status === 'Void') {
            <div
              role="status"
              class="rounded-xl border border-rose-200 bg-rose-50 px-4 py-3 text-xs sm:text-sm text-rose-800 space-y-1"
            >
              <p class="font-semibold">
                Voided
                @if (inv.voidedAt) {
                  <span>on {{ inv.voidedAt | date: 'medium' }}</span>
                }
              </p>
              @if (inv.voidReason) {
                <p>Reason: {{ inv.voidReason }}</p>
              }
            </div>
          }

          <!-- Billing Action Bar -->
          @if (auth.canManageBilling()) {
            <div class="pt-3 border-t border-slate-100 flex flex-wrap items-center gap-2">
              @if (inv.status === 'Draft') {
                <button
                  type="button"
                  (click)="toggleEditDraft()"
                  class="px-3.5 py-2 rounded-lg text-xs font-semibold border border-slate-300 text-slate-700 hover:bg-slate-50 cursor-pointer"
                >
                  {{ activePanel() === 'edit' ? 'Cancel Edit' : 'Edit Draft' }}
                </button>
                <button
                  type="button"
                  (click)="togglePanel('finalize')"
                  [disabled]="busy()"
                  class="px-4 py-2 rounded-lg text-xs font-semibold text-white cursor-pointer disabled:opacity-50"
                  [style.background-color]="auth.firmAccentColor()"
                >
                  Finalize Invoice
                </button>
                <button
                  type="button"
                  (click)="togglePanel('delete')"
                  [disabled]="busy()"
                  class="px-3.5 py-2 rounded-lg text-xs font-semibold border border-rose-200 text-rose-700 hover:bg-rose-50 cursor-pointer disabled:opacity-50 sm:ml-auto"
                >
                  Delete Draft
                </button>
              }

              @if (inv.status === 'Finalized' || inv.status === 'Sent' || inv.status === 'PartiallyPaid' || inv.status === 'Paid') {
                <button
                  type="button"
                  (click)="openSendPanel()"
                  [disabled]="busy()"
                  class="px-4 py-2 rounded-lg text-xs font-semibold text-white cursor-pointer disabled:opacity-50"
                  [style.background-color]="auth.firmAccentColor()"
                >
                  {{ inv.status === 'Finalized' ? 'Send Invoice' : 'Resend Invoice' }}
                </button>
              }

              @if (canVoid()) {
                <button
                  type="button"
                  (click)="togglePanel('void')"
                  [disabled]="busy()"
                  class="px-3.5 py-2 rounded-lg text-xs font-semibold border border-rose-200 text-rose-700 hover:bg-rose-50 cursor-pointer disabled:opacity-50 sm:ml-auto"
                >
                  Void Invoice
                </button>
              }
            </div>
          }

          <!-- Inline Edit Draft Panel -->
          @if (activePanel() === 'edit' && inv.status === 'Draft') {
            <form
              (ngSubmit)="saveDraftEdits()"
              class="pt-4 border-t border-slate-200 space-y-3"
              aria-label="Edit draft invoice form"
            >
              <h2 class="text-sm font-semibold text-slate-900">Edit Draft Terms</h2>
              <div class="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-3">
                <div>
                  <label for="editIssueDate" class="block text-xs font-medium text-slate-700">
                    Issue Date *
                  </label>
                  <input
                    id="editIssueDate"
                    name="editIssueDate"
                    type="date"
                    required
                    [(ngModel)]="editIssueDate"
                    class="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
                  />
                </div>
                <div>
                  <label for="editDueDate" class="block text-xs font-medium text-slate-700">
                    Due Date *
                  </label>
                  <input
                    id="editDueDate"
                    name="editDueDate"
                    type="date"
                    required
                    [(ngModel)]="editDueDate"
                    class="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
                  />
                </div>
                <div>
                  <label for="editDiscount" class="block text-xs font-medium text-slate-700">
                    Discount ({{ inv.currencyCode }})
                  </label>
                  <input
                    id="editDiscount"
                    name="editDiscount"
                    type="number"
                    min="0"
                    [max]="inv.subtotal"
                    step="0.01"
                    [(ngModel)]="editDiscountAmount"
                    class="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
                  />
                </div>
                <div>
                  <label for="editTaxPercent" class="block text-xs font-medium text-slate-700">
                    Tax %
                  </label>
                  <input
                    id="editTaxPercent"
                    name="editTaxPercent"
                    type="number"
                    min="0"
                    max="100"
                    step="0.01"
                    [(ngModel)]="editTaxPercent"
                    class="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
                  />
                </div>
              </div>

              <div class="grid grid-cols-1 sm:grid-cols-2 gap-3">
                <div>
                  <label for="editNotes" class="block text-xs font-medium text-slate-700">
                    Notes
                  </label>
                  <textarea
                    id="editNotes"
                    name="editNotes"
                    rows="2"
                    [(ngModel)]="editNotes"
                    class="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
                  ></textarea>
                </div>
                <div>
                  <label for="editPaymentInstructions" class="block text-xs font-medium text-slate-700">
                    Payment Instructions
                  </label>
                  <textarea
                    id="editPaymentInstructions"
                    name="editPaymentInstructions"
                    rows="2"
                    [(ngModel)]="editPaymentInstructions"
                    class="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
                  ></textarea>
                </div>
              </div>

              <div class="flex justify-end gap-2">
                <button
                  type="button"
                  (click)="activePanel.set(null)"
                  class="px-3.5 py-2 rounded-lg text-xs font-semibold border border-slate-300 text-slate-700 cursor-pointer"
                >
                  Cancel
                </button>
                <button
                  type="submit"
                  [disabled]="busy()"
                  class="px-4 py-2 rounded-lg text-xs font-semibold text-white cursor-pointer disabled:opacity-50"
                  [style.background-color]="auth.firmAccentColor()"
                >
                  {{ busy() ? 'Saving…' : 'Save Draft' }}
                </button>
              </div>
            </form>
          }

          <!-- Confirm Finalize Panel -->
          @if (activePanel() === 'finalize' && inv.status === 'Draft') {
            <div
              class="pt-4 border-t border-slate-200 bg-slate-50 -mx-5 -mb-5 p-5 rounded-b-2xl space-y-3"
              role="region"
              aria-label="Confirm finalize invoice"
            >
              <h2 class="text-sm font-semibold text-slate-900">Finalize this invoice?</h2>
              <p class="text-xs text-slate-600">
                Finalizing assigns an immutable sequential invoice number, snapshots firm &amp;
                client branding, generates the branded PDF, and creates a public client link.
                Finalized invoices cannot be edited.
              </p>
              <div class="flex flex-wrap justify-end gap-2">
                <button
                  type="button"
                  (click)="activePanel.set(null)"
                  class="px-3.5 py-2 rounded-lg text-xs font-semibold border border-slate-300 bg-white text-slate-700 cursor-pointer"
                >
                  Cancel
                </button>
                <button
                  type="button"
                  (click)="confirmFinalize()"
                  [disabled]="busy()"
                  class="px-4 py-2 rounded-lg text-xs font-semibold text-white cursor-pointer disabled:opacity-50"
                  [style.background-color]="auth.firmAccentColor()"
                >
                  {{ busy() ? 'Finalizing…' : 'Confirm & Finalize' }}
                </button>
              </div>
            </div>
          }

          <!-- Confirm Delete Draft Panel -->
          @if (activePanel() === 'delete' && inv.status === 'Draft') {
            <div
              class="pt-4 border-t border-rose-200 bg-rose-50/70 -mx-5 -mb-5 p-5 rounded-b-2xl space-y-3"
              role="region"
              aria-label="Confirm delete draft invoice"
            >
              <h2 class="text-sm font-semibold text-rose-900">Delete draft invoice?</h2>
              <p class="text-xs text-rose-800">
                All linked time entries and expenses will be released back to unbilled WIP.
              </p>
              <div class="flex flex-wrap justify-end gap-2">
                <button
                  type="button"
                  (click)="activePanel.set(null)"
                  class="px-3.5 py-2 rounded-lg text-xs font-semibold border border-slate-300 bg-white text-slate-700 cursor-pointer"
                >
                  Cancel
                </button>
                <button
                  type="button"
                  (click)="confirmDeleteDraft()"
                  [disabled]="busy()"
                  class="px-4 py-2 rounded-lg text-xs font-semibold bg-rose-600 text-white hover:bg-rose-700 cursor-pointer disabled:opacity-50"
                >
                  {{ busy() ? 'Deleting…' : 'Delete Draft' }}
                </button>
              </div>
            </div>
          }

          <!-- Send Invoice Panel -->
          @if (activePanel() === 'send') {
            <form
              (ngSubmit)="confirmSend()"
              class="pt-4 border-t border-slate-200 bg-slate-50 -mx-5 -mb-5 p-5 rounded-b-2xl space-y-3"
              aria-label="Send invoice form"
            >
              <h2 class="text-sm font-semibold text-slate-900">Send Invoice to Client</h2>
              @if (auth.user()?.firm?.isDemo) {
                <p class="text-xs text-indigo-800 bg-indigo-50 border border-indigo-200 rounded-lg px-3 py-2">
                  Demo sandbox active: this email will be captured in your <strong>Demo Outbox</strong> without sending an external email.
                </p>
              }
              <div class="grid grid-cols-1 sm:grid-cols-2 gap-3">
                <div>
                  <label for="sendToEmail" class="block text-xs font-medium text-slate-700">
                    Recipient Email *
                  </label>
                  <input
                    id="sendToEmail"
                    name="sendToEmail"
                    type="email"
                    required
                    [(ngModel)]="sendToEmail"
                    placeholder="client@example.com"
                    class="mt-1 block w-full rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm"
                  />
                </div>
                <div>
                  <label for="sendSubject" class="block text-xs font-medium text-slate-700">
                    Subject (optional)
                  </label>
                  <input
                    id="sendSubject"
                    name="sendSubject"
                    type="text"
                    [(ngModel)]="sendSubject"
                    [placeholder]="'Invoice ' + (inv.invoiceNumber || '')"
                    class="mt-1 block w-full rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm"
                  />
                </div>
                <div class="sm:col-span-2">
                  <label for="sendMessage" class="block text-xs font-medium text-slate-700">
                    Personal Message (optional)
                  </label>
                  <textarea
                    id="sendMessage"
                    name="sendMessage"
                    rows="2"
                    [(ngModel)]="sendMessage"
                    placeholder="Please find your invoice attached and available online."
                    class="mt-1 block w-full rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm"
                  ></textarea>
                </div>
              </div>

              <div class="flex flex-wrap justify-end gap-2">
                <button
                  type="button"
                  (click)="activePanel.set(null)"
                  class="px-3.5 py-2 rounded-lg text-xs font-semibold border border-slate-300 bg-white text-slate-700 cursor-pointer"
                >
                  Cancel
                </button>
                <button
                  type="submit"
                  [disabled]="busy() || !sendToEmail.trim()"
                  class="px-4 py-2 rounded-lg text-xs font-semibold text-white cursor-pointer disabled:opacity-50"
                  [style.background-color]="auth.firmAccentColor()"
                >
                  {{ busy() ? 'Sending…' : 'Send Now' }}
                </button>
              </div>
            </form>
          }

          <!-- Void Invoice Panel -->
          @if (activePanel() === 'void' && canVoid()) {
            <form
              (ngSubmit)="confirmVoid()"
              class="pt-4 border-t border-rose-200 bg-rose-50/70 -mx-5 -mb-5 p-5 rounded-b-2xl space-y-3"
              aria-label="Void invoice form"
            >
              <h2 class="text-sm font-semibold text-rose-900">Void Invoice {{ inv.invoiceNumber }}?</h2>
              <p class="text-xs text-rose-800">
                Voiding marks this invoice as canceled and releases its linked time entries and
                expenses back to unbilled WIP. Invoices with active payments cannot be voided.
              </p>
              <div>
                <label for="voidReason" class="block text-xs font-medium text-rose-900">
                  Void Reason (optional)
                </label>
                <input
                  id="voidReason"
                  name="voidReason"
                  type="text"
                  maxlength="500"
                  [(ngModel)]="voidReason"
                  placeholder="e.g., Billed wrong matter / client requested revision"
                  class="mt-1 block w-full rounded-lg border border-rose-300 bg-white px-3 py-2 text-sm"
                />
              </div>
              <div class="flex flex-wrap justify-end gap-2">
                <button
                  type="button"
                  (click)="activePanel.set(null)"
                  class="px-3.5 py-2 rounded-lg text-xs font-semibold border border-slate-300 bg-white text-slate-700 cursor-pointer"
                >
                  Cancel
                </button>
                <button
                  type="submit"
                  [disabled]="busy()"
                  class="px-4 py-2 rounded-lg text-xs font-semibold bg-rose-600 text-white hover:bg-rose-700 cursor-pointer disabled:opacity-50"
                >
                  {{ busy() ? 'Voiding…' : 'Confirm Void' }}
                </button>
              </div>
            </form>
          }
        </section>

        <!-- Line Items & Totals Preview -->
        <section class="bg-white border border-slate-200 rounded-2xl overflow-hidden">
          <div class="px-5 py-4 border-b border-slate-200 flex items-center justify-between">
            <h2 class="text-sm font-semibold uppercase tracking-wider text-slate-600">
              Line Items ({{ inv.lines.length }})
            </h2>
            @if (inv.sentAt) {
              <span class="text-xs text-slate-500">
                Last sent {{ inv.sentAt | date: 'short' }}
              </span>
            }
          </div>

          <!-- Mobile Stacked Lines -->
          <div class="divide-y divide-slate-200 sm:hidden">
            @for (line of inv.lines; track line.id) {
              <div class="p-4 space-y-1">
                <div class="flex items-start justify-between gap-3">
                  <p class="text-sm font-medium text-slate-900">{{ line.description }}</p>
                  <p class="text-sm font-semibold text-slate-900 tabular-nums shrink-0">
                    {{ line.amount | currency: inv.currencyCode : 'symbol' : '1.2-2' }}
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
                    {{ line.quantity }} ×
                    {{ line.unitPrice | currency: inv.currencyCode : 'symbol' : '1.2-2' }}
                  </span>
                </div>
              </div>
            }
          </div>

          <!-- Desktop Lines Table -->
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
              <tbody class="divide-y divide-slate-100">
                @for (line of inv.lines; track line.id) {
                  <tr>
                    <td class="px-5 py-3.5 text-slate-600 whitespace-nowrap">
                      {{ line.entryDate ?? '—' }}
                    </td>
                    <td class="px-3 py-3.5 text-slate-900">
                      <div class="font-medium">{{ line.description }}</div>
                      <div class="text-xs text-slate-500">{{ line.lineType }}</div>
                    </td>
                    <td class="px-3 py-3.5 text-right text-slate-700 tabular-nums whitespace-nowrap">
                      {{ line.quantity }}
                    </td>
                    <td class="px-3 py-3.5 text-right text-slate-700 tabular-nums whitespace-nowrap">
                      {{ line.unitPrice | currency: inv.currencyCode : 'symbol' : '1.2-2' }}
                    </td>
                    <td class="px-5 py-3.5 text-right font-semibold text-slate-900 tabular-nums whitespace-nowrap">
                      {{ line.amount | currency: inv.currencyCode : 'symbol' : '1.2-2' }}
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
                <dd class="font-medium text-slate-900 tabular-nums">
                  {{ inv.subtotal | currency: inv.currencyCode : 'symbol' : '1.2-2' }}
                </dd>
              </div>
              @if (inv.discountAmount > 0) {
                <div class="flex justify-between">
                  <dt class="text-slate-600">Discount</dt>
                  <dd class="font-medium text-emerald-700 tabular-nums">
                    -{{ inv.discountAmount | currency: inv.currencyCode : 'symbol' : '1.2-2' }}
                  </dd>
                </div>
              }
              @if (inv.taxAmount > 0 || inv.taxPercent > 0) {
                <div class="flex justify-between">
                  <dt class="text-slate-600">{{ inv.taxLabel }} ({{ inv.taxPercent }}%)</dt>
                  <dd class="font-medium text-slate-900 tabular-nums">
                    {{ inv.taxAmount | currency: inv.currencyCode : 'symbol' : '1.2-2' }}
                  </dd>
                </div>
              }
              <div class="flex justify-between pt-2 border-t border-slate-200 text-base font-bold">
                <dt class="text-slate-900">Total</dt>
                <dd class="text-slate-900 tabular-nums">
                  {{ inv.totalAmount | currency: inv.currencyCode : 'symbol' : '1.2-2' }}
                </dd>
              </div>
            </dl>
          </div>
        </section>

        <!-- Notes & Payment Instructions -->
        @if (inv.notes || inv.paymentInstructions) {
          <section class="grid grid-cols-1 sm:grid-cols-2 gap-4">
            @if (inv.paymentInstructions) {
              <div class="bg-white border border-slate-200 rounded-2xl p-5 space-y-1.5">
                <h2 class="text-xs font-semibold uppercase tracking-wider text-slate-500">
                  Payment Instructions
                </h2>
                <p class="text-sm text-slate-700 whitespace-pre-line">
                  {{ inv.paymentInstructions }}
                </p>
              </div>
            }
            @if (inv.notes) {
              <div class="bg-white border border-slate-200 rounded-2xl p-5 space-y-1.5">
                <h2 class="text-xs font-semibold uppercase tracking-wider text-slate-500">
                  Notes
                </h2>
                <p class="text-sm text-slate-700 whitespace-pre-line">{{ inv.notes }}</p>
              </div>
            }
          </section>
        }
      }
    </div>
  `,
})
export class InvoiceDetailComponent implements OnInit {
  readonly auth = inject(AuthService);
  readonly invoicesService = inject(InvoicesService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);

  readonly invoice = signal<InvoiceDetailDto | null>(null);
  readonly loading = signal(false);
  readonly busy = signal(false);
  readonly feedback = signal<string | null>(null);
  readonly errorMessage = signal<string | null>(null);
  readonly lastDemoMessageId = signal<string | null>(null);
  readonly activePanel = signal<'edit' | 'finalize' | 'delete' | 'send' | 'void' | null>(null);

  // Edit draft fields
  editIssueDate = '';
  editDueDate = '';
  editDiscountAmount = 0;
  editTaxPercent = 0;
  editNotes = '';
  editPaymentInstructions = '';

  // Send fields
  sendToEmail = '';
  sendSubject = '';
  sendMessage = '';

  // Void fields
  voidReason = '';

  readonly canVoid = computed(() => {
    const status = this.invoice()?.status;
    return status === 'Finalized' || status === 'Sent';
  });

  async ngOnInit(): Promise<void> {
    const id = this.route.snapshot.paramMap.get('id');
    if (!id) {
      this.errorMessage.set('Missing invoice ID.');
      return;
    }

    this.loading.set(true);
    this.errorMessage.set(null);
    try {
      const inv = await this.invoicesService.get(id);
      this.setInvoice(inv);
    } catch (err) {
      this.errorMessage.set(parseApiError(err).message);
    } finally {
      this.loading.set(false);
    }
  }

  togglePanel(panel: 'finalize' | 'delete' | 'void'): void {
    this.errorMessage.set(null);
    this.activePanel.set(this.activePanel() === panel ? null : panel);
  }

  toggleEditDraft(): void {
    this.errorMessage.set(null);
    if (this.activePanel() === 'edit') {
      this.activePanel.set(null);
      return;
    }
    const inv = this.invoice();
    if (inv) {
      this.populateEditFields(inv);
      this.activePanel.set('edit');
    }
  }

  openSendPanel(): void {
    this.errorMessage.set(null);
    if (this.activePanel() === 'send') {
      this.activePanel.set(null);
      return;
    }
    const inv = this.invoice();
    if (inv) {
      this.sendToEmail = inv.clientEmail ?? '';
      this.sendSubject = '';
      this.sendMessage = '';
      this.activePanel.set('send');
    }
  }

  async saveDraftEdits(): Promise<void> {
    const inv = this.invoice();
    if (!inv) return;

    this.busy.set(true);
    this.errorMessage.set(null);
    this.feedback.set(null);
    this.lastDemoMessageId.set(null);
    try {
      const updated = await this.invoicesService.updateDraft(inv.id, {
        issueDate: this.editIssueDate,
        dueDate: this.editDueDate,
        discountAmount: Number(this.editDiscountAmount) || 0,
        taxPercent: Number(this.editTaxPercent),
        notes: this.editNotes.trim() || null,
        paymentInstructions: this.editPaymentInstructions.trim() || null,
        expectedVersion: inv.version,
      });
      this.setInvoice(updated);
      this.activePanel.set(null);
      this.feedback.set('Draft invoice updated.');
    } catch (err) {
      this.errorMessage.set(parseApiError(err).message);
    } finally {
      this.busy.set(false);
    }
  }

  async confirmFinalize(): Promise<void> {
    const inv = this.invoice();
    if (!inv) return;

    this.busy.set(true);
    this.errorMessage.set(null);
    this.feedback.set(null);
    this.lastDemoMessageId.set(null);
    try {
      const finalized = await this.invoicesService.finalize(inv.id);
      this.setInvoice(finalized);
      this.activePanel.set(null);
      this.feedback.set(
        `Invoice ${finalized.invoiceNumber} finalized and branded PDF generated.`,
      );
    } catch (err) {
      this.errorMessage.set(parseApiError(err).message);
    } finally {
      this.busy.set(false);
    }
  }

  async confirmDeleteDraft(): Promise<void> {
    const inv = this.invoice();
    if (!inv) return;

    this.busy.set(true);
    this.errorMessage.set(null);
    try {
      await this.invoicesService.deleteDraft(inv.id);
      await this.router.navigateByUrl('/app/invoices');
    } catch (err) {
      this.errorMessage.set(parseApiError(err).message);
    } finally {
      this.busy.set(false);
    }
  }

  async confirmSend(): Promise<void> {
    const inv = this.invoice();
    if (!inv || !this.sendToEmail.trim()) return;

    this.busy.set(true);
    this.errorMessage.set(null);
    this.feedback.set(null);
    this.lastDemoMessageId.set(null);
    try {
      const res = await this.invoicesService.send(inv.id, {
        toEmail: this.sendToEmail.trim(),
        subject: this.sendSubject.trim() || null,
        message: this.sendMessage.trim() || null,
      });
      this.setInvoice(res.invoice);
      this.activePanel.set(null);
      this.lastDemoMessageId.set(res.demoMessageId);
      this.feedback.set(
        res.demoMessageId
          ? `Captured invoice email for ${res.recipientEmail} in the Demo Outbox.`
          : `Sent invoice email to ${res.recipientEmail} via ${res.deliveryProvider}.`,
      );
    } catch (err) {
      this.errorMessage.set(parseApiError(err).message);
    } finally {
      this.busy.set(false);
    }
  }

  async confirmVoid(): Promise<void> {
    const inv = this.invoice();
    if (!inv) return;

    this.busy.set(true);
    this.errorMessage.set(null);
    this.feedback.set(null);
    this.lastDemoMessageId.set(null);
    try {
      const voided = await this.invoicesService.voidInvoice(inv.id, {
        reason: this.voidReason.trim() || null,
      });
      this.setInvoice(voided);
      this.activePanel.set(null);
      this.voidReason = '';
      this.feedback.set(
        `Invoice ${voided.invoiceNumber} has been voided and linked WIP entries were released.`,
      );
    } catch (err) {
      this.errorMessage.set(parseApiError(err).message);
    } finally {
      this.busy.set(false);
    }
  }

  async copyClientLink(token: string): Promise<void> {
    const path = this.invoicesService.publicViewPath(token);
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

  private setInvoice(inv: InvoiceDetailDto): void {
    this.invoice.set(inv);
    this.populateEditFields(inv);
  }

  private populateEditFields(inv: InvoiceDetailDto): void {
    this.editIssueDate = inv.issueDate;
    this.editDueDate = inv.dueDate;
    this.editDiscountAmount = inv.discountAmount;
    this.editTaxPercent = inv.taxPercent;
    this.editNotes = inv.notes ?? '';
    this.editPaymentInstructions = inv.paymentInstructions ?? '';
  }
}
