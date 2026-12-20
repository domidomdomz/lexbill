import { CurrencyPipe, DecimalPipe } from '@angular/common';
import { Component, computed, effect, inject, OnInit, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { AuthService } from '../../core/auth/auth.service';
import { parseApiError } from '../../core/http/api-error';
import { MatterDto, MattersService } from '../matters/matters.service';
import { EffectiveRateResponse, RatesService } from '../rates/rates.service';
import { TimeEntriesService, TimeEntryDto } from './time-entries.service';
import { roundUpHours, TimerStateService } from './timer-state.service';

@Component({
  selector: 'app-time-log',
  standalone: true,
  imports: [FormsModule, RouterLink, CurrencyPipe, DecimalPipe],
  template: `
    <div class="space-y-5">
      <!-- Page Header -->
      <div class="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-3">
        <div>
          <h1 class="text-2xl font-bold text-slate-900">+ Log Time</h1>
          <p class="text-sm text-slate-600">
            Start a live timer or record manual billable hours. Rounds up to
            {{ timeIncrement() | number: '1.2-2' }} hr increments.
          </p>
        </div>
        <div class="flex flex-wrap items-center gap-2">
          <a
            routerLink="/app/expenses"
            [queryParams]="selectedMatterQuery()"
            class="px-3 py-2 rounded-lg text-xs font-semibold border border-slate-300 bg-white text-slate-700 hover:bg-slate-50"
          >
            + Log Expense
          </a>
          @if (auth.canManageBilling()) {
            <a
              routerLink="/app/rates"
              class="px-3 py-2 rounded-lg text-xs font-semibold border border-slate-300 bg-white text-slate-700 hover:bg-slate-50"
            >
              Rate Cards
            </a>
          }
        </div>
      </div>

      @if (feedback()) {
        <div
          role="status"
          class="rounded-lg border border-emerald-200 bg-emerald-50 px-4 py-2.5 text-sm text-emerald-800"
        >
          {{ feedback() }}
        </div>
      }

      @if (errorMessage() || timerState.errorMessage()) {
        <div
          role="alert"
          class="rounded-lg border border-red-200 bg-red-50 px-4 py-2.5 text-sm text-red-700"
        >
          {{ errorMessage() || timerState.errorMessage() }}
        </div>
      }

      <!-- Live Timer Card -->
      <section class="bg-white border border-slate-200 rounded-2xl p-4 sm:p-5 space-y-4">
        <div class="flex items-center justify-between gap-2">
          <div class="flex items-center gap-2">
            <span
              class="h-2.5 w-2.5 rounded-full"
              [class.bg-emerald-500]="!!timerState.activeTimer()"
              [class.animate-pulse]="!!timerState.activeTimer()"
              [class.bg-slate-300]="!timerState.activeTimer()"
            ></span>
            <h2 class="text-base font-semibold text-slate-900">Live Timer</h2>
          </div>
          @if (timerState.activeTimer()) {
            <span class="px-2.5 py-0.5 rounded-full text-xs font-semibold bg-emerald-50 text-emerald-700">
              Running
            </span>
          }
        </div>

        @if (timerState.activeTimer(); as running) {
          <div class="rounded-xl bg-slate-900 text-white p-4 space-y-4">
            <div class="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-2">
              <div class="min-w-0">
                <p class="text-[11px] uppercase tracking-wide text-slate-400">Active Matter</p>
                <p class="text-sm font-semibold truncate">
                  {{ running.matterCode }} · {{ running.matterTitle }}
                </p>
              </div>
              <p
                class="font-mono text-3xl sm:text-4xl font-bold tracking-tight tabular-nums text-emerald-400"
                aria-label="Elapsed timer duration"
              >
                {{ timerState.formattedElapsed() }}
              </p>
            </div>

            <div class="space-y-3 pt-2 border-t border-slate-800">
              <div>
                <label for="stopDescription" class="block text-xs font-medium text-slate-300">
                  Work Description (saved on stop)
                </label>
                <input
                  id="stopDescription"
                  name="stopDescription"
                  type="text"
                  [(ngModel)]="stopDescription"
                  placeholder="Drafted motion to compel, client call…"
                  class="mt-1 block w-full rounded-lg border border-slate-700 bg-slate-800 px-3 py-2 text-sm text-white placeholder:text-slate-400"
                />
              </div>

              <div class="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-3">
                <label class="inline-flex items-center gap-2 text-xs text-slate-200 cursor-pointer">
                  <input
                    type="checkbox"
                    name="stopIsBillable"
                    [(ngModel)]="stopIsBillable"
                    class="rounded border-slate-600"
                  />
                  <span>Billable entry</span>
                </label>

                <button
                  type="button"
                  (click)="onStopTimer()"
                  [disabled]="timerState.busy()"
                  class="w-full sm:w-auto px-5 py-2.5 rounded-xl text-sm font-semibold bg-red-600 hover:bg-red-700 text-white transition-colors cursor-pointer disabled:opacity-60"
                >
                  {{ timerState.busy() ? 'Stopping…' : 'Stop & Save Timer' }}
                </button>
              </div>
            </div>
          </div>
        } @else {
          <form (ngSubmit)="onStartTimer()" class="space-y-3">
            <div class="grid grid-cols-1 sm:grid-cols-2 gap-3">
              <div>
                <label for="timerMatter" class="block text-xs font-medium text-slate-700">
                  Matter *
                </label>
                <select
                  id="timerMatter"
                  name="timerMatter"
                  required
                  [(ngModel)]="timerMatterId"
                  class="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2.5 text-sm bg-white"
                >
                  <option value="">Select a matter…</option>
                  @for (m of matters(); track m.id) {
                    <option [value]="m.id">{{ m.code }} — {{ m.title }}</option>
                  }
                </select>
              </div>

              <div>
                <label for="timerNote" class="block text-xs font-medium text-slate-700">
                  Description (optional)
                </label>
                <input
                  id="timerNote"
                  name="timerNote"
                  type="text"
                  [(ngModel)]="timerDescription"
                  placeholder="Research, client call, drafting…"
                  class="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2.5 text-sm"
                />
              </div>
            </div>

            <div class="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-3 pt-1">
              <label class="inline-flex items-center gap-2 text-xs text-slate-700 cursor-pointer">
                <input
                  type="checkbox"
                  name="timerIsBillable"
                  [(ngModel)]="timerIsBillable"
                  class="rounded border-slate-300"
                />
                <span>Billable</span>
              </label>

              <button
                type="submit"
                [disabled]="timerState.busy() || !timerMatterId"
                class="w-full sm:w-auto px-5 py-2.5 rounded-xl text-sm font-semibold text-white cursor-pointer disabled:opacity-50"
                [style.background-color]="auth.firmAccentColor()"
              >
                {{ timerState.busy() ? 'Starting…' : 'Start Live Timer' }}
              </button>
            </div>
          </form>
        }
      </section>

      <!-- Manual Time Entry Form -->
      <section class="bg-white border border-slate-200 rounded-2xl p-4 sm:p-5 space-y-4">
        <div class="flex items-center justify-between gap-2">
          <h2 class="text-base font-semibold text-slate-900">
            {{ editingEntryId() ? 'Edit Time Entry' : 'Manual Time Entry' }}
          </h2>
          @if (editingEntryId()) {
            <button
              type="button"
              (click)="cancelEdit()"
              class="text-xs font-medium text-slate-600 hover:text-slate-900 cursor-pointer"
            >
              Cancel Edit
            </button>
          }
        </div>

        <form (ngSubmit)="saveManualEntry()" class="space-y-4">
          <div class="grid grid-cols-1 sm:grid-cols-2 gap-3">
            <div class="sm:col-span-2">
              <label for="entryMatter" class="block text-xs font-medium text-slate-700">
                Matter *
              </label>
              <select
                id="entryMatter"
                name="entryMatter"
                required
                [(ngModel)]="entryMatterId"
                (ngModelChange)="refreshEffectiveRate()"
                class="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2.5 text-sm bg-white"
              >
                <option value="">Select a matter…</option>
                @for (m of matters(); track m.id) {
                  <option [value]="m.id">{{ m.code }} — {{ m.title }}</option>
                }
              </select>
            </div>

            <div>
              <label for="entryDate" class="block text-xs font-medium text-slate-700">
                Date *
              </label>
              <input
                id="entryDate"
                name="entryDate"
                type="date"
                required
                [(ngModel)]="entryDate"
                (ngModelChange)="refreshEffectiveRate()"
                class="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
              />
            </div>

            <div>
              <label for="entryHours" class="block text-xs font-medium text-slate-700">
                Hours *
              </label>
              <input
                id="entryHours"
                name="entryHours"
                type="number"
                required
                min="0.01"
                max="24"
                step="0.05"
                [(ngModel)]="entryHours"
                class="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
              />
            </div>

            <div class="sm:col-span-2">
              <label for="entryDescription" class="block text-xs font-medium text-slate-700">
                Description *
              </label>
              <textarea
                id="entryDescription"
                name="entryDescription"
                rows="2"
                required
                [(ngModel)]="entryDescription"
                placeholder="Reviewed commercial lease indemnity clause and sent redlines."
                class="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
              ></textarea>
            </div>
          </div>

          <!-- Effective Rate & Rounding Preview -->
          @if (entryMatterId) {
            <div class="rounded-xl border border-slate-200 bg-slate-50 px-3.5 py-2.5 text-xs space-y-1">
              @if (!entryIsBillable) {
                <p class="text-slate-600">
                  Non-billable entry · Rounded to
                  <span class="font-semibold text-slate-900">
                    {{ previewRoundedHours() | number: '1.2-2' }} hrs
                  </span>
                  ({{ 0 | currency: currencyCode() : 'symbol' : '1.2-2' }})
                </p>
              } @else if (rateLoading()) {
                <p class="text-slate-500">Resolving effective hourly rate…</p>
              } @else if (effectiveRate(); as rate) {
                <div class="flex flex-wrap items-center justify-between gap-2">
                  <span class="text-slate-700">
                    Rate:
                    <strong class="text-slate-900">
                      {{ rate.hourlyRate | currency: currencyCode() : 'symbol' : '1.2-2' }}/hr
                    </strong>
                    <span class="text-slate-500">({{ rate.scope }})</span>
                  </span>
                  <span class="text-slate-700">
                    Est. {{ previewRoundedHours() | number: '1.2-2' }} hrs =
                    <strong class="text-slate-900">
                      {{ previewAmount() | currency: currencyCode() : 'symbol' : '1.2-2' }}
                    </strong>
                  </span>
                </div>
              } @else if (rateError()) {
                <p class="text-amber-800">
                  {{ rateError() }}
                  @if (auth.canManageBilling()) {
                    <a routerLink="/app/rates" class="underline font-semibold ml-1">
                      Configure Rate Cards
                    </a>
                  }
                </p>
              }
            </div>
          }

          <div class="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-3">
            <label class="inline-flex items-center gap-2 text-xs text-slate-700 cursor-pointer">
              <input
                type="checkbox"
                name="entryIsBillable"
                [(ngModel)]="entryIsBillable"
                (ngModelChange)="refreshEffectiveRate()"
                class="rounded border-slate-300"
              />
              <span>Billable</span>
            </label>

            <button
              type="submit"
              [disabled]="saving() || !entryMatterId || !entryDescription.trim()"
              class="w-full sm:w-auto px-5 py-2.5 rounded-xl text-sm font-semibold text-white cursor-pointer disabled:opacity-50"
              [style.background-color]="auth.firmAccentColor()"
            >
              {{ saving() ? 'Saving…' : editingEntryId() ? 'Update Entry' : 'Save Time Entry' }}
            </button>
          </div>
        </form>
      </section>

      <!-- Recent Time Entries List -->
      <section class="bg-white border border-slate-200 rounded-2xl p-4 sm:p-5 space-y-4">
        <div class="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-3">
          <h2 class="text-base font-semibold text-slate-900">
            Time Entries ({{ entries().length }})
          </h2>

          <div class="flex flex-wrap items-center gap-2">
            <select
              aria-label="Filter by matter"
              [(ngModel)]="filterMatterId"
              (ngModelChange)="loadEntries()"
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
                (ngModelChange)="loadEntries()"
                class="rounded border-slate-300"
              />
              <span>Unbilled only</span>
            </label>
          </div>
        </div>

        @if (loadingEntries()) {
          <p class="text-xs text-slate-500 py-4 text-center">Loading time entries…</p>
        } @else if (entries().length === 0) {
          <p class="text-xs text-slate-500 py-4 text-center">
            No time entries yet. Start a live timer or log manual hours above.
          </p>
        } @else {
          <ul class="divide-y divide-slate-100" aria-label="Time entries list">
            @for (entry of entries(); track entry.id) {
              <li class="py-3.5 space-y-2">
                <div class="flex flex-col sm:flex-row sm:items-start sm:justify-between gap-2">
                  <div class="min-w-0 space-y-1">
                    <div class="flex flex-wrap items-center gap-1.5">
                      <span class="font-mono text-[11px] font-semibold px-1.5 py-0.5 rounded bg-slate-100 text-slate-700">
                        {{ entry.matterCode }}
                      </span>
                      <span class="text-xs font-medium text-slate-900 truncate">
                        {{ entry.matterTitle }}
                      </span>
                      @if (entry.isRunning) {
                        <span class="px-2 py-0.5 rounded-full text-[10px] font-semibold bg-emerald-100 text-emerald-800">
                          Running
                        </span>
                      } @else if (entry.invoiceLineId) {
                        <span class="px-2 py-0.5 rounded-full text-[10px] font-semibold bg-indigo-100 text-indigo-800">
                          Billed
                        </span>
                      } @else if (!entry.isBillable) {
                        <span class="px-2 py-0.5 rounded-full text-[10px] font-semibold bg-slate-200 text-slate-700">
                          Non-billable
                        </span>
                      } @else {
                        <span class="px-2 py-0.5 rounded-full text-[10px] font-semibold bg-amber-50 text-amber-800">
                          Unbilled
                        </span>
                      }
                    </div>

                    <p class="text-sm text-slate-800 break-words">
                      {{ entry.description || '(No description)' }}
                    </p>

                    <p class="text-xs text-slate-500">
                      {{ entry.entryDate }} · {{ entry.userFullName }}
                    </p>
                  </div>

                  <div class="flex sm:flex-col items-center sm:items-end justify-between gap-2 shrink-0">
                    <div class="text-left sm:text-right">
                      <p class="text-sm font-semibold text-slate-900 tabular-nums">
                        {{ entry.roundedHours | number: '1.2-2' }} hrs
                        @if (entry.isBillable && !entry.isRunning) {
                          <span class="text-slate-500 font-normal">
                            · {{ entry.amount | currency: currencyCode() : 'symbol' : '1.2-2' }}
                          </span>
                        }
                      </p>
                      @if (entry.isBillable && !entry.isRunning) {
                        <p class="text-[11px] text-slate-500 tabular-nums">
                          {{ entry.hourlyRate | currency: currencyCode() : 'symbol' : '1.2-2' }}/hr
                        </p>
                      }
                    </div>

                    @if (canModify(entry)) {
                      <div class="flex items-center gap-1.5">
                        <button
                          type="button"
                          (click)="startEdit(entry)"
                          class="px-2.5 py-1 rounded-lg text-xs font-medium border border-slate-200 text-slate-700 hover:bg-slate-50 cursor-pointer"
                        >
                          Edit
                        </button>
                        <button
                          type="button"
                          (click)="deleteEntry(entry)"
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
export class TimeLogComponent implements OnInit {
  readonly auth = inject(AuthService);
  readonly timerState = inject(TimerStateService);
  private readonly route = inject(ActivatedRoute);
  private readonly mattersService = inject(MattersService);
  private readonly ratesService = inject(RatesService);
  private readonly timeEntriesService = inject(TimeEntriesService);

  readonly matters = signal<MatterDto[]>([]);
  readonly entries = signal<TimeEntryDto[]>([]);
  readonly loadingEntries = signal(false);
  readonly saving = signal(false);
  readonly editingEntryId = signal<string | null>(null);
  readonly feedback = signal<string | null>(null);
  readonly errorMessage = signal<string | null>(null);

  readonly effectiveRate = signal<EffectiveRateResponse | null>(null);
  readonly rateLoading = signal(false);
  readonly rateError = signal<string | null>(null);

  readonly currencyCode = computed(() => this.auth.user()?.firm.currencyCode ?? 'USD');
  readonly timeIncrement = computed(() => this.auth.user()?.firm.timeIncrementHours ?? 0.1);

  timerMatterId = '';
  timerDescription = '';
  timerIsBillable = true;

  stopDescription = '';
  stopIsBillable = true;

  entryMatterId = '';
  entryDate = todayIsoDate();
  entryHours = 0.5;
  entryDescription = '';
  entryIsBillable = true;

  filterMatterId = '';
  filterUnbilledOnly = false;

  private lastSyncedStoppedId: string | null = null;

  constructor() {
    effect(() => {
      const running = this.timerState.activeTimer();
      if (running) {
        this.stopDescription = running.description ?? '';
        this.stopIsBillable = running.isBillable;
      }
    });

    effect(() => {
      const stopped = this.timerState.lastStoppedEntry();
      if (stopped && stopped.id !== this.lastSyncedStoppedId) {
        this.lastSyncedStoppedId = stopped.id;
        void this.loadEntries();
      }
    });
  }

  selectedMatterQuery(): Record<string, string> {
    const id = this.entryMatterId || this.timerMatterId || this.filterMatterId;
    return id ? { matterId: id } : {};
  }

  previewRoundedHours(): number {
    return roundUpHours(Number(this.entryHours) || 0, this.timeIncrement());
  }

  previewAmount(): number {
    const rate = this.effectiveRate()?.hourlyRate ?? 0;
    return Math.round(this.previewRoundedHours() * rate * 100) / 100;
  }

  async ngOnInit(): Promise<void> {
    const queryMatterId = this.route.snapshot.queryParamMap.get('matterId') ?? '';
    if (queryMatterId) {
      this.timerMatterId = queryMatterId;
      this.entryMatterId = queryMatterId;
      this.filterMatterId = queryMatterId;
    }

    await Promise.all([this.loadMatters(), this.loadEntries(), this.timerState.refresh()]);
    if (this.entryMatterId) {
      await this.refreshEffectiveRate();
    }
  }

  private async loadMatters(): Promise<void> {
    try {
      const page = await this.mattersService.list({ pageSize: 100 });
      this.matters.set(page.items);
      if (!this.timerMatterId && page.items.length > 0) {
        const openMatter = page.items.find((m) => m.status === 'Open') ?? page.items[0];
        this.timerMatterId = openMatter.id;
      }
    } catch (err) {
      this.errorMessage.set(parseApiError(err).message);
    }
  }

  async loadEntries(): Promise<void> {
    this.loadingEntries.set(true);
    try {
      const items = await this.timeEntriesService.list({
        matterId: this.filterMatterId || undefined,
        unbilledOnly: this.filterUnbilledOnly || undefined,
      });
      this.entries.set(items);
    } catch (err) {
      this.errorMessage.set(parseApiError(err).message);
    } finally {
      this.loadingEntries.set(false);
    }
  }

  async refreshEffectiveRate(): Promise<void> {
    if (!this.entryMatterId || !this.entryIsBillable) {
      this.effectiveRate.set(null);
      this.rateError.set(null);
      return;
    }

    this.rateLoading.set(true);
    this.rateError.set(null);
    try {
      const resolved = await this.ratesService.resolveEffective(
        this.entryMatterId,
        undefined,
        this.entryDate || undefined,
      );
      this.effectiveRate.set(resolved);
    } catch (err) {
      this.effectiveRate.set(null);
      this.rateError.set(parseApiError(err).message);
    } finally {
      this.rateLoading.set(false);
    }
  }

  async onStartTimer(): Promise<void> {
    if (!this.timerMatterId) return;
    this.feedback.set(null);
    this.errorMessage.set(null);
    this.timerState.clearError();

    try {
      await this.timerState.start({
        matterId: this.timerMatterId,
        description: this.timerDescription.trim() || null,
        isBillable: this.timerIsBillable,
      });
      this.timerDescription = '';
      this.feedback.set('Live timer started.');
      await this.loadEntries();
    } catch (err) {
      this.errorMessage.set(parseApiError(err).message);
    }
  }

  async onStopTimer(): Promise<void> {
    this.feedback.set(null);
    this.errorMessage.set(null);
    this.timerState.clearError();

    try {
      const stopped = await this.timerState.stop({
        description: this.stopDescription.trim(),
        isBillable: this.stopIsBillable,
      });
      this.feedback.set(
        `Timer stopped & saved (${stopped.roundedHours.toFixed(2)} hrs · ${stopped.hourlyRate.toFixed(2)}/hr).`,
      );
      await this.loadEntries();
    } catch (err) {
      this.errorMessage.set(parseApiError(err).message);
    }
  }

  async saveManualEntry(): Promise<void> {
    if (!this.entryMatterId || !this.entryDescription.trim()) return;
    this.saving.set(true);
    this.feedback.set(null);
    this.errorMessage.set(null);

    try {
      const editId = this.editingEntryId();
      if (editId) {
        await this.timeEntriesService.update(editId, {
          matterId: this.entryMatterId,
          entryDate: this.entryDate,
          hours: Number(this.entryHours),
          description: this.entryDescription.trim(),
          isBillable: this.entryIsBillable,
        });
        this.editingEntryId.set(null);
        this.feedback.set('Time entry updated.');
      } else {
        await this.timeEntriesService.create({
          matterId: this.entryMatterId,
          entryDate: this.entryDate,
          hours: Number(this.entryHours),
          description: this.entryDescription.trim(),
          isBillable: this.entryIsBillable,
        });
        this.feedback.set('Time entry logged.');
      }

      this.entryDescription = '';
      this.entryHours = 0.5;
      await this.loadEntries();
    } catch (err) {
      this.errorMessage.set(parseApiError(err).message);
    } finally {
      this.saving.set(false);
    }
  }

  canModify(entry: TimeEntryDto): boolean {
    if (entry.isRunning || entry.invoiceLineId !== null) {
      return false;
    }
    return this.auth.canManageBilling() || entry.userId === this.auth.user()?.id;
  }

  startEdit(entry: TimeEntryDto): void {
    this.editingEntryId.set(entry.id);
    this.entryMatterId = entry.matterId;
    this.entryDate = entry.entryDate;
    this.entryHours = entry.rawHours || entry.roundedHours;
    this.entryDescription = entry.description;
    this.entryIsBillable = entry.isBillable;
    void this.refreshEffectiveRate();
  }

  cancelEdit(): void {
    this.editingEntryId.set(null);
    this.entryDescription = '';
    this.entryHours = 0.5;
    this.entryDate = todayIsoDate();
    this.entryIsBillable = true;
  }

  async deleteEntry(entry: TimeEntryDto): Promise<void> {
    this.feedback.set(null);
    this.errorMessage.set(null);
    try {
      await this.timeEntriesService.delete(entry.id);
      this.entries.update((list) => list.filter((x) => x.id !== entry.id));
      this.feedback.set('Time entry deleted.');
    } catch (err) {
      this.errorMessage.set(parseApiError(err).message);
    }
  }
}

function todayIsoDate(): string {
  return new Date().toISOString().slice(0, 10);
}
