import { CurrencyPipe } from '@angular/common';
import { Component, computed, inject, OnInit, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { AuthService } from '../../core/auth/auth.service';
import { parseApiError } from '../../core/http/api-error';
import { ExpenseDto, ExpensesService } from '../expenses/expenses.service';
import { MatterDto, MattersService } from '../matters/matters.service';
import { TimeEntriesService, TimeEntryDto } from '../time/time-entries.service';
import { InvoicesService, ManualInvoiceLineRequest } from './invoices.service';

interface DraftManualLine {
  localId: number;
  entryDate: string;
  description: string;
  quantity: number;
  unitPrice: number;
}

@Component({
  selector: 'app-invoice-draft-builder',
  standalone: true,
  imports: [FormsModule, RouterLink, CurrencyPipe],
  template: `
    <div class="space-y-5">
      <div class="flex flex-wrap items-center justify-between gap-2">
        <a
          routerLink="/app/invoices"
          class="text-xs font-medium text-slate-600 hover:text-slate-900"
        >
          &larr; Back to Invoices
        </a>
      </div>

      <div>
        <h1 class="text-xl sm:text-2xl font-bold text-slate-900">New Draft Invoice</h1>
        <p class="text-xs sm:text-sm text-slate-600 mt-0.5">
          Select unbilled time entries and expenses for a matter, or add manual flat-fee lines.
        </p>
      </div>

      @if (!auth.canManageBilling()) {
        <div
          role="alert"
          class="rounded-2xl border border-amber-200 bg-amber-50 p-5 text-sm text-amber-900"
        >
          Only <strong>FirmAdmin</strong> and <strong>Billing</strong> users can create invoices.
        </div>
      } @else {
        @if (errorMessage()) {
          <div
            role="alert"
            class="rounded-lg border border-red-200 bg-red-50 px-4 py-2.5 text-sm text-red-700"
          >
            {{ errorMessage() }}
          </div>
        }

        <form (ngSubmit)="submitDraft()" class="space-y-5">
          <!-- Step 1: Matter Selection -->
          <section class="bg-white border border-slate-200 rounded-2xl p-4 sm:p-5 space-y-3">
            <h2 class="text-sm font-semibold text-slate-900">1. Select Matter</h2>
            <div>
              <label for="draftMatter" class="block text-xs font-medium text-slate-700">
                Matter *
              </label>
              <select
                id="draftMatter"
                name="draftMatter"
                required
                [ngModel]="selectedMatterId()"
                (ngModelChange)="onMatterChanged($event)"
                class="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2.5 text-sm bg-white"
              >
                <option value="">Choose a matter…</option>
                @for (matter of matters(); track matter.id) {
                  <option [value]="matter.id">
                    {{ matter.code }} · {{ matter.title }} ({{ matter.clientContactName }})
                  </option>
                }
              </select>
            </div>
          </section>

          <!-- Step 2: Unbilled WIP Selection -->
          @if (selectedMatterId()) {
            <section class="bg-white border border-slate-200 rounded-2xl p-4 sm:p-5 space-y-4">
              <div class="flex items-center justify-between gap-2">
                <h2 class="text-sm font-semibold text-slate-900">
                  2. Unbilled Time Entries ({{ billableTimeEntries().length }})
                </h2>
                @if (selectableTimeEntries().length > 0) {
                  <div class="flex items-center gap-2 text-xs">
                    <button
                      type="button"
                      (click)="selectAllTime()"
                      class="font-semibold text-slate-700 hover:text-slate-900 cursor-pointer"
                    >
                      Select All
                    </button>
                    <span class="text-slate-300">|</span>
                    <button
                      type="button"
                      (click)="clearAllTime()"
                      class="text-slate-500 hover:text-slate-800 cursor-pointer"
                    >
                      Clear
                    </button>
                  </div>
                }
              </div>

              @if (loadingWip()) {
                <p class="text-xs text-slate-500">Loading unbilled WIP…</p>
              } @else if (billableTimeEntries().length === 0) {
                <p class="text-xs text-slate-500">
                  No unbilled billable time entries for this matter.
                </p>
              } @else {
                <ul class="divide-y divide-slate-100" aria-label="Unbilled time entries">
                  @for (entry of billableTimeEntries(); track entry.id) {
                    <li class="py-3 flex items-start gap-3">
                      <input
                        type="checkbox"
                        [id]="'te-' + entry.id"
                        [disabled]="entry.isRunning"
                        [checked]="isTimeSelected(entry.id)"
                        (change)="toggleTimeEntry(entry.id)"
                        class="mt-1 h-4 w-4 rounded border-slate-300 cursor-pointer disabled:opacity-40"
                      />
                      <label
                        [for]="'te-' + entry.id"
                        class="flex-1 min-w-0 flex flex-col sm:flex-row sm:items-center sm:justify-between gap-1 cursor-pointer"
                      >
                        <div class="min-w-0">
                          <div class="flex items-center gap-2 flex-wrap">
                            <span class="text-sm font-medium text-slate-900">
                              {{ entry.description }}
                            </span>
                            @if (entry.isRunning) {
                              <span class="px-2 py-0.5 rounded-full text-[11px] font-semibold bg-amber-100 text-amber-800">
                                Timer running — stop before billing
                              </span>
                            }
                          </div>
                          <p class="text-xs text-slate-500">
                            {{ entry.entryDate }}
                            @if (entry.userFullName) {
                              <span> · {{ entry.userFullName }}</span>
                            }
                            <span>
                              · {{ entry.roundedHours }}h ×
                              {{ entry.hourlyRate | currency: currencyCode() : 'symbol' : '1.2-2' }}
                            </span>
                          </p>
                        </div>
                        <span class="text-sm font-semibold text-slate-900 tabular-nums shrink-0">
                          {{ entry.amount | currency: currencyCode() : 'symbol' : '1.2-2' }}
                        </span>
                      </label>
                    </li>
                  }
                </ul>
              }
            </section>

            <section class="bg-white border border-slate-200 rounded-2xl p-4 sm:p-5 space-y-4">
              <div class="flex items-center justify-between gap-2">
                <h2 class="text-sm font-semibold text-slate-900">
                  3. Unbilled Expenses ({{ billableExpenses().length }})
                </h2>
                @if (billableExpenses().length > 0) {
                  <div class="flex items-center gap-2 text-xs">
                    <button
                      type="button"
                      (click)="selectAllExpenses()"
                      class="font-semibold text-slate-700 hover:text-slate-900 cursor-pointer"
                    >
                      Select All
                    </button>
                    <span class="text-slate-300">|</span>
                    <button
                      type="button"
                      (click)="clearAllExpenses()"
                      class="text-slate-500 hover:text-slate-800 cursor-pointer"
                    >
                      Clear
                    </button>
                  </div>
                }
              </div>

              @if (loadingWip()) {
                <p class="text-xs text-slate-500">Loading unbilled expenses…</p>
              } @else if (billableExpenses().length === 0) {
                <p class="text-xs text-slate-500">
                  No unbilled billable expenses for this matter.
                </p>
              } @else {
                <ul class="divide-y divide-slate-100" aria-label="Unbilled expenses">
                  @for (exp of billableExpenses(); track exp.id) {
                    <li class="py-3 flex items-start gap-3">
                      <input
                        type="checkbox"
                        [id]="'exp-' + exp.id"
                        [checked]="isExpenseSelected(exp.id)"
                        (change)="toggleExpense(exp.id)"
                        class="mt-1 h-4 w-4 rounded border-slate-300 cursor-pointer"
                      />
                      <label
                        [for]="'exp-' + exp.id"
                        class="flex-1 min-w-0 flex flex-col sm:flex-row sm:items-center sm:justify-between gap-1 cursor-pointer"
                      >
                        <div class="min-w-0">
                          <p class="text-sm font-medium text-slate-900">
                            {{ exp.category }}: {{ exp.description }}
                          </p>
                          <p class="text-xs text-slate-500">
                            {{ exp.expenseDate }}
                            @if (exp.userFullName) {
                              <span> · {{ exp.userFullName }}</span>
                            }
                          </p>
                        </div>
                        <span class="text-sm font-semibold text-slate-900 tabular-nums shrink-0">
                          {{ exp.amount | currency: currencyCode() : 'symbol' : '1.2-2' }}
                        </span>
                      </label>
                    </li>
                  }
                </ul>
              }
            </section>
          }

          <!-- Step 4: Manual / Flat-Fee Lines -->
          <section class="bg-white border border-slate-200 rounded-2xl p-4 sm:p-5 space-y-4">
            <div class="flex items-center justify-between gap-2">
              <div>
                <h2 class="text-sm font-semibold text-slate-900">4. Manual / Flat-Fee Lines</h2>
                <p class="text-xs text-slate-500">Optional custom charges or flat-fee milestones.</p>
              </div>
              <button
                type="button"
                (click)="addManualLine()"
                class="px-3 py-1.5 rounded-lg text-xs font-semibold border border-slate-300 text-slate-700 hover:bg-slate-50 cursor-pointer"
              >
                + Add Line
              </button>
            </div>

            @if (manualLines().length === 0) {
              <p class="text-xs text-slate-500">No manual lines added.</p>
            } @else {
              <div class="space-y-3">
                @for (line of manualLines(); track line.localId; let idx = $index) {
                  <div class="p-3 rounded-xl border border-slate-200 bg-slate-50/50 space-y-3">
                    <div class="grid grid-cols-1 sm:grid-cols-12 gap-2.5">
                      <div class="sm:col-span-5">
                        <label [for]="'ml-desc-' + line.localId" class="block text-[11px] font-medium text-slate-600">
                          Description *
                        </label>
                        <input
                          [id]="'ml-desc-' + line.localId"
                          [name]="'mlDesc' + line.localId"
                          type="text"
                          required
                          [ngModel]="line.description"
                          (ngModelChange)="updateManualLine(line.localId, 'description', $event)"
                          placeholder="Flat fee milestone"
                          class="mt-1 block w-full rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm"
                        />
                      </div>
                      <div class="sm:col-span-2">
                        <label [for]="'ml-date-' + line.localId" class="block text-[11px] font-medium text-slate-600">
                          Date
                        </label>
                        <input
                          [id]="'ml-date-' + line.localId"
                          [name]="'mlDate' + line.localId"
                          type="date"
                          [ngModel]="line.entryDate"
                          (ngModelChange)="updateManualLine(line.localId, 'entryDate', $event)"
                          class="mt-1 block w-full rounded-lg border border-slate-300 bg-white px-2.5 py-2 text-sm"
                        />
                      </div>
                      <div class="sm:col-span-2">
                        <label [for]="'ml-qty-' + line.localId" class="block text-[11px] font-medium text-slate-600">
                          Qty *
                        </label>
                        <input
                          [id]="'ml-qty-' + line.localId"
                          [name]="'mlQty' + line.localId"
                          type="number"
                          min="0.01"
                          step="0.01"
                          required
                          [ngModel]="line.quantity"
                          (ngModelChange)="updateManualLine(line.localId, 'quantity', +$event)"
                          class="mt-1 block w-full rounded-lg border border-slate-300 bg-white px-2.5 py-2 text-sm"
                        />
                      </div>
                      <div class="sm:col-span-2">
                        <label [for]="'ml-price-' + line.localId" class="block text-[11px] font-medium text-slate-600">
                          Unit Price *
                        </label>
                        <input
                          [id]="'ml-price-' + line.localId"
                          [name]="'mlPrice' + line.localId"
                          type="number"
                          min="0"
                          step="0.01"
                          required
                          [ngModel]="line.unitPrice"
                          (ngModelChange)="updateManualLine(line.localId, 'unitPrice', +$event)"
                          class="mt-1 block w-full rounded-lg border border-slate-300 bg-white px-2.5 py-2 text-sm"
                        />
                      </div>
                      <div class="sm:col-span-1 flex items-end justify-end">
                        <button
                          type="button"
                          (click)="removeManualLine(line.localId)"
                          [attr.aria-label]="'Remove manual line ' + (idx + 1)"
                          class="px-2.5 py-2 rounded-lg text-xs font-medium text-red-600 hover:bg-red-50 cursor-pointer"
                        >
                          Remove
                        </button>
                      </div>
                    </div>
                  </div>
                }
              </div>
            }
          </section>

          <!-- Step 5: Dates, Discount, Tax & Notes -->
          <section class="bg-white border border-slate-200 rounded-2xl p-4 sm:p-5 space-y-4">
            <h2 class="text-sm font-semibold text-slate-900">5. Terms &amp; Adjustments</h2>

            <div class="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-3">
              <div>
                <label for="draftIssueDate" class="block text-xs font-medium text-slate-700">
                  Issue Date
                </label>
                <input
                  id="draftIssueDate"
                  name="draftIssueDate"
                  type="date"
                  [(ngModel)]="issueDate"
                  class="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
                />
              </div>

              <div>
                <label for="draftDueDate" class="block text-xs font-medium text-slate-700">
                  Due Date
                </label>
                <input
                  id="draftDueDate"
                  name="draftDueDate"
                  type="date"
                  [(ngModel)]="dueDate"
                  class="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
                />
              </div>

              <div>
                <label for="draftDiscount" class="block text-xs font-medium text-slate-700">
                  Discount ({{ currencyCode() }})
                </label>
                <input
                  id="draftDiscount"
                  name="draftDiscount"
                  type="number"
                  min="0"
                  step="0.01"
                  [ngModel]="discountAmount()"
                  (ngModelChange)="discountAmount.set(+$event || 0)"
                  class="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
                />
              </div>

              <div>
                <label for="draftTaxPercent" class="block text-xs font-medium text-slate-700">
                  Tax % (optional override)
                </label>
                <input
                  id="draftTaxPercent"
                  name="draftTaxPercent"
                  type="number"
                  min="0"
                  max="100"
                  step="0.01"
                  placeholder="Firm default"
                  [ngModel]="taxPercent()"
                  (ngModelChange)="onTaxPercentChange($event)"
                  class="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
                />
              </div>
            </div>

            <div class="grid grid-cols-1 sm:grid-cols-2 gap-3">
              <div>
                <label for="draftNotes" class="block text-xs font-medium text-slate-700">
                  Notes
                </label>
                <textarea
                  id="draftNotes"
                  name="draftNotes"
                  rows="2"
                  [(ngModel)]="notes"
                  placeholder="Thank you for your business."
                  class="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
                ></textarea>
              </div>
              <div>
                <label for="draftPaymentInstructions" class="block text-xs font-medium text-slate-700">
                  Payment Instructions (leave blank for firm default)
                </label>
                <textarea
                  id="draftPaymentInstructions"
                  name="draftPaymentInstructions"
                  rows="2"
                  [(ngModel)]="paymentInstructions"
                  placeholder="Wire / ACH / Check details"
                  class="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
                ></textarea>
              </div>
            </div>
          </section>

          <!-- Summary & Submit -->
          <section class="bg-slate-900 text-white rounded-2xl p-5 space-y-4">
            <div class="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-4">
              <dl class="space-y-1 text-sm">
                <div class="flex items-center justify-between gap-6">
                  <dt class="text-slate-300">Selected Lines</dt>
                  <dd class="font-semibold">{{ totalSelectedLineCount() }}</dd>
                </div>
                <div class="flex items-center justify-between gap-6">
                  <dt class="text-slate-300">Subtotal</dt>
                  <dd class="font-semibold tabular-nums">
                    {{ subtotal() | currency: currencyCode() : 'symbol' : '1.2-2' }}
                  </dd>
                </div>
                @if (discountAmount() > 0) {
                  <div class="flex items-center justify-between gap-6">
                    <dt class="text-slate-300">Discount</dt>
                    <dd class="font-semibold text-emerald-400 tabular-nums">
                      -{{ discountAmount() | currency: currencyCode() : 'symbol' : '1.2-2' }}
                    </dd>
                  </div>
                }
                @if (taxPercent() !== null) {
                  <div class="flex items-center justify-between gap-6">
                    <dt class="text-slate-300">Tax ({{ taxPercent() }}%)</dt>
                    <dd class="font-semibold tabular-nums">
                      {{ estimatedTax() | currency: currencyCode() : 'symbol' : '1.2-2' }}
                    </dd>
                  </div>
                } @else {
                  <p class="text-[11px] text-slate-400">
                    Firm default tax rate will be calculated on save.
                  </p>
                }
                <div class="flex items-center justify-between gap-6 pt-1 border-t border-slate-700 text-base font-bold">
                  <dt>{{ taxPercent() !== null ? 'Estimated Total' : 'Pre-Tax Total' }}</dt>
                  <dd class="tabular-nums">
                    {{ estimatedTotal() | currency: currencyCode() : 'symbol' : '1.2-2' }}
                  </dd>
                </div>
              </dl>

              <div class="flex flex-col sm:items-end gap-2">
                @if (discountInvalid()) {
                  <p class="text-xs text-rose-300">
                    Discount must be between 0 and the subtotal.
                  </p>
                }
                <button
                  type="submit"
                  [disabled]="saving() || !canSubmit()"
                  class="w-full sm:w-auto px-5 py-3 rounded-xl text-sm font-semibold text-white shadow-sm cursor-pointer disabled:opacity-50"
                  [style.background-color]="auth.firmAccentColor()"
                >
                  {{ saving() ? 'Creating Draft…' : 'Create Draft Invoice' }}
                </button>
              </div>
            </div>
          </section>
        </form>
      }
    </div>
  `,
})
export class InvoiceDraftBuilderComponent implements OnInit {
  readonly auth = inject(AuthService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly mattersService = inject(MattersService);
  private readonly timeEntriesService = inject(TimeEntriesService);
  private readonly expensesService = inject(ExpensesService);
  private readonly invoicesService = inject(InvoicesService);

  readonly matters = signal<MatterDto[]>([]);
  readonly billableTimeEntries = signal<TimeEntryDto[]>([]);
  readonly billableExpenses = signal<ExpenseDto[]>([]);
  readonly selectedTimeIds = signal<Set<string>>(new Set());
  readonly selectedExpenseIds = signal<Set<string>>(new Set());
  readonly manualLines = signal<DraftManualLine[]>([]);

  readonly loadingWip = signal(false);
  readonly saving = signal(false);
  readonly errorMessage = signal<string | null>(null);

  readonly discountAmount = signal(0);
  readonly taxPercent = signal<number | null>(null);
  readonly selectedMatterId = signal('');

  issueDate = this.todayIso();
  dueDate = this.addDaysIso(this.todayIso(), 30);
  notes = '';
  paymentInstructions = '';

  private nextLocalLineId = 1;

  readonly currencyCode = computed(() => this.auth.user()?.firm.currencyCode ?? 'USD');

  readonly selectableTimeEntries = computed(() =>
    this.billableTimeEntries().filter((t) => !t.isRunning),
  );

  readonly totalSelectedLineCount = computed(
    () =>
      this.selectedTimeIds().size +
      this.selectedExpenseIds().size +
      this.manualLines().filter((l) => l.description.trim().length > 0).length,
  );

  readonly subtotal = computed(() => {
    const timeSum = this.billableTimeEntries()
      .filter((t) => this.selectedTimeIds().has(t.id))
      .reduce((sum, t) => sum + t.amount, 0);
    const expenseSum = this.billableExpenses()
      .filter((e) => this.selectedExpenseIds().has(e.id))
      .reduce((sum, e) => sum + e.amount, 0);
    const manualSum = this.manualLines()
      .filter((l) => l.description.trim().length > 0)
      .reduce((sum, l) => sum + Math.round(l.quantity * l.unitPrice * 100) / 100, 0);
    return Math.round((timeSum + expenseSum + manualSum) * 100) / 100;
  });

  readonly discountInvalid = computed(
    () => this.discountAmount() < 0 || this.discountAmount() > this.subtotal(),
  );

  readonly estimatedTax = computed(() => {
    const pct = this.taxPercent();
    if (pct === null || pct <= 0) return 0;
    const taxable = Math.max(0, this.subtotal() - this.discountAmount());
    return Math.round(taxable * (pct / 100) * 100) / 100;
  });

  readonly estimatedTotal = computed(() => {
    const taxable = Math.max(0, this.subtotal() - this.discountAmount());
    return Math.round((taxable + this.estimatedTax()) * 100) / 100;
  });

  readonly canSubmit = computed(
    () =>
      !!this.selectedMatterId() &&
      this.totalSelectedLineCount() > 0 &&
      !this.discountInvalid(),
  );

  async ngOnInit(): Promise<void> {
    if (!this.auth.canManageBilling()) {
      return;
    }

    try {
      const page = await this.mattersService.list({ pageSize: 100 });
      this.matters.set(page.items);
      const qpMatterId = this.route.snapshot.queryParamMap.get('matterId');
      if (qpMatterId && page.items.some((m) => m.id === qpMatterId)) {
        this.selectedMatterId.set(qpMatterId);
        await this.loadUnbilledWip(qpMatterId);
      }
    } catch (err) {
      this.errorMessage.set(parseApiError(err).message);
    }
  }

  async onMatterChanged(matterId: string): Promise<void> {
    this.selectedMatterId.set(matterId);
    this.selectedTimeIds.set(new Set());
    this.selectedExpenseIds.set(new Set());
    this.billableTimeEntries.set([]);
    this.billableExpenses.set([]);
    if (!matterId) {
      return;
    }
    await this.loadUnbilledWip(matterId);
  }

  isTimeSelected(id: string): boolean {
    return this.selectedTimeIds().has(id);
  }

  toggleTimeEntry(id: string): void {
    const next = new Set(this.selectedTimeIds());
    if (next.has(id)) {
      next.delete(id);
    } else {
      next.add(id);
    }
    this.selectedTimeIds.set(next);
  }

  selectAllTime(): void {
    this.selectedTimeIds.set(new Set(this.selectableTimeEntries().map((t) => t.id)));
  }

  clearAllTime(): void {
    this.selectedTimeIds.set(new Set());
  }

  isExpenseSelected(id: string): boolean {
    return this.selectedExpenseIds().has(id);
  }

  toggleExpense(id: string): void {
    const next = new Set(this.selectedExpenseIds());
    if (next.has(id)) {
      next.delete(id);
    } else {
      next.add(id);
    }
    this.selectedExpenseIds.set(next);
  }

  selectAllExpenses(): void {
    this.selectedExpenseIds.set(new Set(this.billableExpenses().map((e) => e.id)));
  }

  clearAllExpenses(): void {
    this.selectedExpenseIds.set(new Set());
  }

  addManualLine(): void {
    this.manualLines.update((lines) => [
      ...lines,
      {
        localId: this.nextLocalLineId++,
        entryDate: this.issueDate,
        description: '',
        quantity: 1,
        unitPrice: 0,
      },
    ]);
  }

  updateManualLine<K extends keyof DraftManualLine>(
    localId: number,
    field: K,
    value: DraftManualLine[K],
  ): void {
    this.manualLines.update((lines) =>
      lines.map((line) => (line.localId === localId ? { ...line, [field]: value } : line)),
    );
  }

  removeManualLine(localId: number): void {
    this.manualLines.update((lines) => lines.filter((l) => l.localId !== localId));
  }

  onTaxPercentChange(raw: unknown): void {
    if (raw === '' || raw === null || raw === undefined) {
      this.taxPercent.set(null);
      return;
    }
    const parsed = Number(raw);
    this.taxPercent.set(Number.isFinite(parsed) ? parsed : null);
  }

  async submitDraft(): Promise<void> {
    if (!this.canSubmit()) {
      return;
    }

    this.saving.set(true);
    this.errorMessage.set(null);

    const manualPayload: ManualInvoiceLineRequest[] = this.manualLines()
      .filter((l) => l.description.trim().length > 0)
      .map((l) => ({
        description: l.description.trim(),
        quantity: Number(l.quantity),
        unitPrice: Number(l.unitPrice),
        entryDate: l.entryDate || null,
      }));

    try {
      const created = await this.invoicesService.createDraft({
        matterId: this.selectedMatterId(),
        timeEntryIds: Array.from(this.selectedTimeIds()),
        expenseIds: Array.from(this.selectedExpenseIds()),
        manualLines: manualPayload,
        issueDate: this.issueDate || null,
        dueDate: this.dueDate || null,
        discountAmount: this.discountAmount(),
        taxPercent: this.taxPercent(),
        notes: this.notes.trim() || null,
        paymentInstructions: this.paymentInstructions.trim()
          ? this.paymentInstructions.trim()
          : null,
      });

      await this.router.navigate(['/app/invoices', created.id]);
    } catch (err) {
      this.errorMessage.set(parseApiError(err).message);
    } finally {
      this.saving.set(false);
    }
  }

  private async loadUnbilledWip(matterId: string): Promise<void> {
    this.loadingWip.set(true);
    this.errorMessage.set(null);
    try {
      const [timeEntries, expenses] = await Promise.all([
        this.timeEntriesService.list({ matterId, billableOnly: true, unbilledOnly: true }),
        this.expensesService.list({ matterId, billableOnly: true, unbilledOnly: true }),
      ]);
      this.billableTimeEntries.set(timeEntries);
      this.billableExpenses.set(expenses);
      // Pre-select all non-running billable time entries and unbilled expenses for fast drafting
      this.selectedTimeIds.set(new Set(timeEntries.filter((t) => !t.isRunning).map((t) => t.id)));
      this.selectedExpenseIds.set(new Set(expenses.map((e) => e.id)));
    } catch (err) {
      this.errorMessage.set(parseApiError(err).message);
    } finally {
      this.loadingWip.set(false);
    }
  }

  private todayIso(): string {
    return new Date().toISOString().slice(0, 10);
  }

  private addDaysIso(isoDate: string, days: number): string {
    const dt = new Date(`${isoDate}T00:00:00Z`);
    dt.setUTCDate(dt.getUTCDate() + days);
    return dt.toISOString().slice(0, 10);
  }
}
