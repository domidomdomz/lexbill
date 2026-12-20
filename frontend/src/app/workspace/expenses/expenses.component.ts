import { CurrencyPipe } from '@angular/common';
import { Component, computed, inject, OnDestroy, OnInit, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { AuthService } from '../../core/auth/auth.service';
import { parseApiError } from '../../core/http/api-error';
import { MatterDto, MattersService } from '../matters/matters.service';
import { ExpenseDto, ExpensesService } from './expenses.service';
import {
  CompressedReceiptResult,
  compressReceiptFile,
  formatFileSize,
} from './receipt-compressor';

const EXPENSE_CATEGORIES = [
  'Court Filing',
  'Travel & Mileage',
  'Courier & Delivery',
  'Legal Research',
  'Printing & Copying',
  'Postage',
  'Expert / Witness Fee',
  'Other',
];

@Component({
  selector: 'app-expenses',
  standalone: true,
  imports: [FormsModule, RouterLink, CurrencyPipe],
  template: `
    <div class="space-y-5">
      <div class="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-3">
        <div>
          <h1 class="text-2xl font-bold text-slate-900">Expenses &amp; Receipts</h1>
          <p class="text-sm text-slate-600">
            Log billable disbursements and snap receipt photos directly from mobile camera or gallery.
          </p>
        </div>
        <a
          routerLink="/app/time"
          [queryParams]="selectedMatterQuery()"
          class="self-start sm:self-auto px-3 py-2 rounded-lg text-xs font-semibold border border-slate-300 bg-white text-slate-700 hover:bg-slate-50"
        >
          + Log Time
        </a>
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

      <!-- Expense Form with Mobile Camera/Gallery Receipt Capture -->
      <section class="bg-white border border-slate-200 rounded-2xl p-4 sm:p-5 space-y-4">
        <div class="flex items-center justify-between gap-2">
          <h2 class="text-base font-semibold text-slate-900">
            {{ editingExpenseId() ? 'Edit Expense' : 'Log Expense' }}
          </h2>
          @if (editingExpenseId()) {
            <button
              type="button"
              (click)="cancelEdit()"
              class="text-xs font-medium text-slate-600 hover:text-slate-900 cursor-pointer"
            >
              Cancel Edit
            </button>
          }
        </div>

        <form (ngSubmit)="saveExpense()" class="space-y-4">
          <div class="grid grid-cols-1 sm:grid-cols-2 gap-3">
            <div class="sm:col-span-2">
              <label for="expenseMatter" class="block text-xs font-medium text-slate-700">
                Matter *
              </label>
              <select
                id="expenseMatter"
                name="expenseMatter"
                required
                [(ngModel)]="matterId"
                class="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2.5 text-sm bg-white"
              >
                <option value="">Select a matter…</option>
                @for (m of matters(); track m.id) {
                  <option [value]="m.id">{{ m.code }} — {{ m.title }}</option>
                }
              </select>
            </div>

            <div>
              <label for="expenseDate" class="block text-xs font-medium text-slate-700">
                Date *
              </label>
              <input
                id="expenseDate"
                name="expenseDate"
                type="date"
                required
                [(ngModel)]="expenseDate"
                class="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
              />
            </div>

            <div>
              <label for="expenseCategory" class="block text-xs font-medium text-slate-700">
                Category *
              </label>
              <select
                id="expenseCategory"
                name="expenseCategory"
                required
                [(ngModel)]="category"
                class="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-sm bg-white"
              >
                @for (cat of categories; track cat) {
                  <option [value]="cat">{{ cat }}</option>
                }
              </select>
            </div>

            <div>
              <label for="expenseAmount" class="block text-xs font-medium text-slate-700">
                Amount ({{ currencyCode() }}) *
              </label>
              <input
                id="expenseAmount"
                name="expenseAmount"
                type="number"
                required
                min="0.01"
                step="0.01"
                [(ngModel)]="amount"
                class="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
              />
            </div>

            <div class="flex items-end pb-2">
              <label class="inline-flex items-center gap-2 text-xs text-slate-700 cursor-pointer">
                <input
                  type="checkbox"
                  name="expenseIsBillable"
                  [(ngModel)]="isBillable"
                  class="rounded border-slate-300"
                />
                <span>Billable to client</span>
              </label>
            </div>

            <div class="sm:col-span-2">
              <label for="expenseDescription" class="block text-xs font-medium text-slate-700">
                Description *
              </label>
              <input
                id="expenseDescription"
                name="expenseDescription"
                type="text"
                required
                [(ngModel)]="description"
                placeholder="Superior Court civil complaint filing fee"
                class="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
              />
            </div>
          </div>

          <!-- Mobile-First Receipt Capture Zone -->
          <div class="rounded-xl border border-dashed border-slate-300 bg-slate-50 p-4 space-y-3">
            <div class="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-2">
              <div>
                <p class="text-xs font-semibold text-slate-900">Receipt Attachment (optional)</p>
                <p class="text-[11px] text-slate-500">
                  JPEG, PNG, WebP, or PDF up to 5 MB. Photos are compressed on-device before upload.
                </p>
              </div>
            </div>

            <div class="grid grid-cols-1 sm:grid-cols-2 gap-2">
              <label
                class="flex items-center justify-center gap-2 px-3 py-2.5 rounded-xl border border-slate-300 bg-white text-xs font-semibold text-slate-800 hover:bg-slate-100 cursor-pointer text-center"
              >
                <span>Take Photo (Camera)</span>
                <input
                  type="file"
                  accept="image/*"
                  capture="environment"
                  (change)="onReceiptSelected($event)"
                  class="sr-only"
                  aria-label="Take receipt photo with camera"
                />
              </label>

              <label
                class="flex items-center justify-center gap-2 px-3 py-2.5 rounded-xl border border-slate-300 bg-white text-xs font-semibold text-slate-800 hover:bg-slate-100 cursor-pointer text-center"
              >
                <span>Choose from Gallery / PDF</span>
                <input
                  type="file"
                  accept="image/jpeg,image/png,image/webp,application/pdf"
                  (change)="onReceiptSelected($event)"
                  class="sr-only"
                  aria-label="Choose receipt from gallery or PDF"
                />
              </label>
            </div>

            @if (compressing()) {
              <p class="text-xs text-slate-600">Optimizing receipt image…</p>
            }

            @if (stagedReceipt(); as staged) {
              <div class="flex items-center justify-between gap-3 rounded-lg border border-slate-200 bg-white p-2.5">
                <div class="flex items-center gap-3 min-w-0">
                  @if (stagedPreviewUrl()) {
                    <img
                      [src]="stagedPreviewUrl()"
                      alt="Receipt preview"
                      class="h-12 w-12 rounded-md object-cover border border-slate-200 shrink-0"
                    />
                  } @else {
                    <div class="h-12 w-12 rounded-md bg-slate-100 border border-slate-200 flex items-center justify-center text-[10px] font-bold text-slate-600 shrink-0">
                      PDF
                    </div>
                  }
                  <div class="min-w-0">
                    <p class="text-xs font-semibold text-slate-900 truncate">
                      {{ staged.file.name }}
                    </p>
                    <p class="text-[11px] text-slate-500">
                      @if (staged.wasCompressed) {
                        <span>
                          Compressed {{ formatBytes(staged.originalSize) }} &rarr;
                          {{ formatBytes(staged.compressedSize) }}
                        </span>
                      } @else {
                        <span>{{ formatBytes(staged.compressedSize) }}</span>
                      }
                    </p>
                  </div>
                </div>
                <button
                  type="button"
                  (click)="clearStagedReceipt()"
                  class="px-2.5 py-1 rounded-lg text-xs font-medium border border-slate-200 text-slate-600 hover:bg-slate-50 shrink-0 cursor-pointer"
                >
                  Remove
                </button>
              </div>
            } @else if (existingReceiptId()) {
              <div class="flex items-center justify-between gap-2 rounded-lg border border-slate-200 bg-white px-3 py-2 text-xs">
                <a
                  [href]="expensesService.downloadUrl(existingReceiptId()!)"
                  target="_blank"
                  rel="noopener noreferrer"
                  class="font-medium text-slate-800 underline truncate"
                >
                  {{ existingReceiptFileName() || 'View attached receipt' }}
                </a>
                <button
                  type="button"
                  (click)="existingReceiptId.set(null); existingReceiptFileName.set(null)"
                  class="text-xs text-red-600 hover:underline shrink-0 cursor-pointer"
                >
                  Detach
                </button>
              </div>
            }
          </div>

          <div class="flex justify-end">
            <button
              type="submit"
              [disabled]="saving() || compressing() || !matterId || !description.trim() || amount <= 0"
              class="w-full sm:w-auto px-5 py-2.5 rounded-xl text-sm font-semibold text-white cursor-pointer disabled:opacity-50"
              [style.background-color]="auth.firmAccentColor()"
            >
              {{ saving() ? 'Saving…' : editingExpenseId() ? 'Update Expense' : 'Save Expense' }}
            </button>
          </div>
        </form>
      </section>

      <!-- Expenses List -->
      <section class="bg-white border border-slate-200 rounded-2xl p-4 sm:p-5 space-y-4">
        <div class="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-3">
          <h2 class="text-base font-semibold text-slate-900">
            Expenses ({{ expenses().length }})
          </h2>

          <div class="flex flex-wrap items-center gap-2">
            <select
              aria-label="Filter expenses by matter"
              [(ngModel)]="filterMatterId"
              (ngModelChange)="loadExpenses()"
              class="rounded-lg border border-slate-300 px-2.5 py-1.5 text-xs bg-white max-w-full"
            >
              <option value="">All Matters</option>
              @for (m of matters(); track m.id) {
                <option [value]="m.id">{{ m.code }} — {{ m.title }}</option>
              }
            </select>

            <label class="inline-flex items-center gap-1.5 text-xs text-slate-700 cursor-pointer">
              <input
                type="checkbox"
                [(ngModel)]="filterUnbilledOnly"
                (ngModelChange)="loadExpenses()"
                class="rounded border-slate-300"
              />
              <span>Unbilled only</span>
            </label>
          </div>
        </div>

        @if (loading()) {
          <p class="text-xs text-slate-500 py-4 text-center">Loading expenses…</p>
        } @else if (expenses().length === 0) {
          <p class="text-xs text-slate-500 py-4 text-center">
            No expenses logged yet. Add a filing fee, travel cost, or receipt above.
          </p>
        } @else {
          <ul class="divide-y divide-slate-100" aria-label="Expenses list">
            @for (expense of expenses(); track expense.id) {
              <li class="py-3.5 space-y-2">
                <div class="flex flex-col sm:flex-row sm:items-start sm:justify-between gap-2">
                  <div class="min-w-0 space-y-1">
                    <div class="flex flex-wrap items-center gap-1.5">
                      <span class="font-mono text-[11px] font-semibold px-1.5 py-0.5 rounded bg-slate-100 text-slate-700">
                        {{ expense.matterCode }}
                      </span>
                      <span class="px-2 py-0.5 rounded-full text-[10px] font-semibold bg-slate-100 text-slate-700">
                        {{ expense.category }}
                      </span>
                      @if (expense.invoiceLineId) {
                        <span class="px-2 py-0.5 rounded-full text-[10px] font-semibold bg-indigo-100 text-indigo-800">
                          Billed
                        </span>
                      } @else if (!expense.isBillable) {
                        <span class="px-2 py-0.5 rounded-full text-[10px] font-semibold bg-slate-200 text-slate-700">
                          Non-billable
                        </span>
                      } @else {
                        <span class="px-2 py-0.5 rounded-full text-[10px] font-semibold bg-amber-50 text-amber-800">
                          Unbilled
                        </span>
                      }
                    </div>

                    <p class="text-sm font-medium text-slate-900 break-words">
                      {{ expense.description }}
                    </p>
                    <p class="text-xs text-slate-500">
                      {{ expense.expenseDate }} · {{ expense.matterTitle }} · {{ expense.userFullName }}
                    </p>

                    @if (expense.receiptAttachmentId) {
                      <div class="pt-0.5">
                        <a
                          [href]="expensesService.downloadUrl(expense.receiptAttachmentId)"
                          target="_blank"
                          rel="noopener noreferrer"
                          class="inline-flex items-center gap-1 text-xs font-medium text-indigo-700 hover:underline"
                        >
                          Receipt: {{ expense.receiptFileName || 'Download' }}
                        </a>
                      </div>
                    }
                  </div>

                  <div class="flex sm:flex-col items-center sm:items-end justify-between gap-2 shrink-0">
                    <p class="text-sm font-semibold text-slate-900 tabular-nums">
                      {{ expense.amount | currency: currencyCode() : 'symbol' : '1.2-2' }}
                    </p>

                    @if (canModify(expense)) {
                      <div class="flex items-center gap-1.5">
                        <button
                          type="button"
                          (click)="startEdit(expense)"
                          class="px-2.5 py-1 rounded-lg text-xs font-medium border border-slate-200 text-slate-700 hover:bg-slate-50 cursor-pointer"
                        >
                          Edit
                        </button>
                        <button
                          type="button"
                          (click)="deleteExpense(expense)"
                          class="px-2.5 py-1 rounded-lg text-xs font-medium border border-red-200 text-red-600 hover:bg-red-50 cursor-pointer"
                        >
                          Delete
                        </button>
                      </div>
                    }
                  </div>
                </div>
              </li>
            }
          </ul>
        }
      </section>
    </div>
  `,
})
export class ExpensesComponent implements OnInit, OnDestroy {
  readonly auth = inject(AuthService);
  readonly expensesService = inject(ExpensesService);
  private readonly mattersService = inject(MattersService);
  private readonly route = inject(ActivatedRoute);

  readonly categories = EXPENSE_CATEGORIES;
  readonly matters = signal<MatterDto[]>([]);
  readonly expenses = signal<ExpenseDto[]>([]);
  readonly loading = signal(false);
  readonly saving = signal(false);
  readonly compressing = signal(false);
  readonly editingExpenseId = signal<string | null>(null);
  readonly feedback = signal<string | null>(null);
  readonly errorMessage = signal<string | null>(null);

  readonly stagedReceipt = signal<CompressedReceiptResult | null>(null);
  readonly stagedPreviewUrl = signal<string | null>(null);
  readonly existingReceiptId = signal<string | null>(null);
  readonly existingReceiptFileName = signal<string | null>(null);

  readonly currencyCode = computed(() => this.auth.user()?.firm.currencyCode ?? 'USD');

  matterId = '';
  expenseDate = todayIsoDate();
  category = EXPENSE_CATEGORIES[0];
  description = '';
  amount = 0;
  isBillable = true;

  filterMatterId = '';
  filterUnbilledOnly = false;

  formatBytes(bytes: number): string {
    return formatFileSize(bytes);
  }

  selectedMatterQuery(): Record<string, string> {
    const id = this.matterId || this.filterMatterId;
    return id ? { matterId: id } : {};
  }

  async ngOnInit(): Promise<void> {
    const queryMatterId = this.route.snapshot.queryParamMap.get('matterId') ?? '';
    if (queryMatterId) {
      this.matterId = queryMatterId;
      this.filterMatterId = queryMatterId;
    }

    await Promise.all([this.loadMatters(), this.loadExpenses()]);
  }

  ngOnDestroy(): void {
    this.revokePreviewUrl();
  }

  private async loadMatters(): Promise<void> {
    try {
      const page = await this.mattersService.list({ pageSize: 100 });
      this.matters.set(page.items);
      if (!this.matterId && page.items.length > 0) {
        const openMatter = page.items.find((m) => m.status === 'Open') ?? page.items[0];
        this.matterId = openMatter.id;
      }
    } catch (err) {
      this.errorMessage.set(parseApiError(err).message);
    }
  }

  async loadExpenses(): Promise<void> {
    this.loading.set(true);
    try {
      const items = await this.expensesService.list({
        matterId: this.filterMatterId || undefined,
        unbilledOnly: this.filterUnbilledOnly || undefined,
      });
      this.expenses.set(items);
    } catch (err) {
      this.errorMessage.set(parseApiError(err).message);
    } finally {
      this.loading.set(false);
    }
  }

  async onReceiptSelected(event: Event): Promise<void> {
    const input = event.target as HTMLInputElement | null;
    const file = input?.files?.[0];
    if (!file) {
      return;
    }

    this.errorMessage.set(null);
    this.compressing.set(true);
    try {
      const result = await compressReceiptFile(file);
      this.revokePreviewUrl();
      this.stagedReceipt.set(result);
      if (result.isImage && typeof URL !== 'undefined') {
        this.stagedPreviewUrl.set(URL.createObjectURL(result.file));
      } else {
        this.stagedPreviewUrl.set(null);
      }
    } catch (err) {
      this.errorMessage.set(parseApiError(err).message);
      this.clearStagedReceipt();
    } finally {
      this.compressing.set(false);
      if (input) {
        input.value = '';
      }
    }
  }

  clearStagedReceipt(): void {
    this.revokePreviewUrl();
    this.stagedReceipt.set(null);
  }

  async saveExpense(): Promise<void> {
    if (!this.matterId || !this.description.trim() || Number(this.amount) <= 0) {
      return;
    }

    this.saving.set(true);
    this.feedback.set(null);
    this.errorMessage.set(null);

    try {
      let receiptAttachmentId: string | null = this.existingReceiptId();
      const staged = this.stagedReceipt();
      if (staged) {
        const uploaded = await this.expensesService.uploadAttachment(staged.file);
        receiptAttachmentId = uploaded.id;
      }

      const editId = this.editingExpenseId();
      if (editId) {
        await this.expensesService.update(editId, {
          matterId: this.matterId,
          expenseDate: this.expenseDate,
          category: this.category,
          description: this.description.trim(),
          amount: Number(this.amount),
          isBillable: this.isBillable,
          receiptAttachmentId,
        });
        this.editingExpenseId.set(null);
        this.feedback.set('Expense updated.');
      } else {
        await this.expensesService.create({
          matterId: this.matterId,
          expenseDate: this.expenseDate,
          category: this.category,
          description: this.description.trim(),
          amount: Number(this.amount),
          isBillable: this.isBillable,
          receiptAttachmentId,
        });
        this.feedback.set(
          receiptAttachmentId ? 'Expense and receipt saved.' : 'Expense logged.',
        );
      }

      this.resetForm();
      await this.loadExpenses();
    } catch (err) {
      this.errorMessage.set(parseApiError(err).message);
    } finally {
      this.saving.set(false);
    }
  }

  canModify(expense: ExpenseDto): boolean {
    if (expense.invoiceLineId !== null) {
      return false;
    }
    return this.auth.canManageBilling() || expense.userId === this.auth.user()?.id;
  }

  startEdit(expense: ExpenseDto): void {
    this.editingExpenseId.set(expense.id);
    this.matterId = expense.matterId;
    this.expenseDate = expense.expenseDate;
    this.category = expense.category;
    this.description = expense.description;
    this.amount = expense.amount;
    this.isBillable = expense.isBillable;
    this.existingReceiptId.set(expense.receiptAttachmentId);
    this.existingReceiptFileName.set(expense.receiptFileName);
    this.clearStagedReceipt();
  }

  cancelEdit(): void {
    this.editingExpenseId.set(null);
    this.resetForm();
  }

  async deleteExpense(expense: ExpenseDto): Promise<void> {
    this.feedback.set(null);
    this.errorMessage.set(null);
    try {
      await this.expensesService.delete(expense.id);
      this.expenses.update((list) => list.filter((x) => x.id !== expense.id));
      this.feedback.set('Expense deleted.');
    } catch (err) {
      this.errorMessage.set(parseApiError(err).message);
    }
  }

  private resetForm(): void {
    this.expenseDate = todayIsoDate();
    this.category = EXPENSE_CATEGORIES[0];
    this.description = '';
    this.amount = 0;
    this.isBillable = true;
    this.existingReceiptId.set(null);
    this.existingReceiptFileName.set(null);
    this.clearStagedReceipt();
  }

  private revokePreviewUrl(): void {
    const url = this.stagedPreviewUrl();
    if (url && typeof URL !== 'undefined') {
      URL.revokeObjectURL(url);
    }
    this.stagedPreviewUrl.set(null);
  }
}

function todayIsoDate(): string {
  return new Date().toISOString().slice(0, 10);
}
