import { CurrencyPipe } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import { Component, computed, inject, OnInit, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { firstValueFrom } from 'rxjs';
import { AuthService } from '../../core/auth/auth.service';
import { parseApiError } from '../../core/http/api-error';
import { MatterDto, MattersService } from '../matters/matters.service';
import {
  EffectiveRateResponse,
  RateCardDto,
  RateScope,
  RatesService,
} from './rates.service';

interface FirmUserOption {
  id: string;
  fullName: string;
  email: string;
  role: string;
  isActive: boolean;
}

@Component({
  selector: 'app-rate-cards',
  standalone: true,
  imports: [FormsModule, CurrencyPipe],
  template: `
    <div class="space-y-5">
      <div class="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-2">
        <div>
          <h1 class="text-2xl font-bold text-slate-900">Rate Cards</h1>
          <p class="text-sm text-slate-600">
            Configure hourly rates with 4-level resolution: Matter + User &rarr; Matter &rarr; User &rarr; Firm Default.
          </p>
        </div>
        @if (!auth.canManageBilling()) {
          <span class="inline-flex items-center px-3 py-1 rounded-full text-xs font-medium bg-slate-100 text-slate-700">
            BillingAccess required to manage rates
          </span>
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

      <!-- Effective Rate Preview -->
      <section class="bg-white border border-slate-200 rounded-2xl p-4 sm:p-5 space-y-3">
        <h2 class="text-base font-semibold text-slate-900">Effective Rate Preview</h2>
        <form (ngSubmit)="resolvePreview()" class="grid grid-cols-1 sm:grid-cols-4 gap-3 items-end">
          <div class="sm:col-span-2">
            <label for="previewMatter" class="block text-xs font-medium text-slate-700">
              Matter *
            </label>
            <select
              id="previewMatter"
              name="previewMatter"
              required
              [(ngModel)]="previewMatterId"
              class="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-sm bg-white"
            >
              <option value="">Select a matter…</option>
              @for (m of matters(); track m.id) {
                <option [value]="m.id">{{ m.code }} — {{ m.title }}</option>
              }
            </select>
          </div>

          <div>
            <label for="previewAsOf" class="block text-xs font-medium text-slate-700">
              As-of Date
            </label>
            <input
              id="previewAsOf"
              name="previewAsOf"
              type="date"
              [(ngModel)]="previewAsOf"
              class="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
            />
          </div>

          <div>
            <button
              type="submit"
              [disabled]="!previewMatterId || resolving()"
              class="w-full px-4 py-2 rounded-lg text-xs font-semibold text-white cursor-pointer disabled:opacity-50"
              [style.background-color]="auth.firmAccentColor()"
            >
              {{ resolving() ? 'Checking…' : 'Resolve Rate' }}
            </button>
          </div>
        </form>

        @if (previewResult(); as result) {
          <div class="rounded-xl border border-emerald-200 bg-emerald-50 px-3.5 py-2.5 text-xs text-emerald-900 flex flex-wrap items-center justify-between gap-2">
            <span>
              Resolved Rate:
              <strong>{{ result.hourlyRate | currency: currencyCode() : 'symbol' : '1.2-2' }}/hr</strong>
            </span>
            <span class="px-2 py-0.5 rounded-full bg-white text-emerald-800 font-semibold">
              {{ scopeLabel(result.scope) }}
            </span>
          </div>
        } @else if (previewError()) {
          <div class="rounded-xl border border-amber-200 bg-amber-50 px-3.5 py-2.5 text-xs text-amber-900">
            {{ previewError() }}
          </div>
        }
      </section>

      <!-- Create / Edit Rate Card (BillingAccess only) -->
      @if (auth.canManageBilling()) {
        <section class="bg-white border border-slate-200 rounded-2xl p-4 sm:p-5 space-y-4">
          <div class="flex items-center justify-between gap-2">
            <h2 class="text-base font-semibold text-slate-900">
              {{ editingId() ? 'Edit Rate Card' : 'Add Rate Card' }}
            </h2>
            @if (editingId()) {
              <button
                type="button"
                (click)="cancelEdit()"
                class="text-xs font-medium text-slate-600 hover:text-slate-900 cursor-pointer"
              >
                Cancel Edit
              </button>
            }
          </div>

          <form (ngSubmit)="saveRateCard()" class="space-y-4">
            <div class="grid grid-cols-1 sm:grid-cols-2 gap-3">
              <div>
                <label for="rateScope" class="block text-xs font-medium text-slate-700">
                  Scope *
                </label>
                <select
                  id="rateScope"
                  name="rateScope"
                  [(ngModel)]="formScope"
                  (ngModelChange)="onScopeChanged()"
                  class="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-sm bg-white"
                >
                  <option value="FirmDefault">Firm Default</option>
                  <option value="UserDefault">User Default</option>
                  <option value="MatterDefault">Matter Default</option>
                  <option value="MatterUserOverride">Matter + User Override</option>
                </select>
              </div>

              <div>
                <label for="hourlyRate" class="block text-xs font-medium text-slate-700">
                  Hourly Rate ({{ currencyCode() }}) *
                </label>
                <input
                  id="hourlyRate"
                  name="hourlyRate"
                  type="number"
                  required
                  min="0.01"
                  step="0.01"
                  [(ngModel)]="hourlyRate"
                  class="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
                />
              </div>

              @if (formScope === 'MatterDefault' || formScope === 'MatterUserOverride') {
                <div>
                  <label for="rateMatter" class="block text-xs font-medium text-slate-700">
                    Matter *
                  </label>
                  <select
                    id="rateMatter"
                    name="rateMatter"
                    required
                    [(ngModel)]="formMatterId"
                    class="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-sm bg-white"
                  >
                    <option value="">Select a matter…</option>
                    @for (m of matters(); track m.id) {
                      <option [value]="m.id">{{ m.code }} — {{ m.title }}</option>
                    }
                  </select>
                </div>
              }

              @if (formScope === 'UserDefault' || formScope === 'MatterUserOverride') {
                <div>
                  <label for="rateUser" class="block text-xs font-medium text-slate-700">
                    User *
                  </label>
                  <select
                    id="rateUser"
                    name="rateUser"
                    required
                    [(ngModel)]="formUserId"
                    class="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-sm bg-white"
                  >
                    <option value="">Select a user…</option>
                    @for (u of users(); track u.id) {
                      <option [value]="u.id">{{ u.fullName }} ({{ u.role }})</option>
                    }
                  </select>
                </div>
              }

              <div>
                <label for="effectiveFrom" class="block text-xs font-medium text-slate-700">
                  Effective From *
                </label>
                <input
                  id="effectiveFrom"
                  name="effectiveFrom"
                  type="date"
                  required
                  [(ngModel)]="effectiveFrom"
                  class="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
                />
              </div>

              <div>
                <label for="effectiveTo" class="block text-xs font-medium text-slate-700">
                  Effective To (optional)
                </label>
                <input
                  id="effectiveTo"
                  name="effectiveTo"
                  type="date"
                  [(ngModel)]="effectiveTo"
                  class="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
                />
              </div>

              <div class="sm:col-span-2">
                <label for="rateNotes" class="block text-xs font-medium text-slate-700">
                  Notes
                </label>
                <input
                  id="rateNotes"
                  name="rateNotes"
                  type="text"
                  [(ngModel)]="notes"
                  placeholder="2026 standard partner hourly rate"
                  class="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
                />
              </div>
            </div>

            <div class="flex justify-end">
              <button
                type="submit"
                [disabled]="saving() || hourlyRate <= 0"
                class="w-full sm:w-auto px-5 py-2.5 rounded-xl text-sm font-semibold text-white cursor-pointer disabled:opacity-50"
                [style.background-color]="auth.firmAccentColor()"
              >
                {{ saving() ? 'Saving…' : editingId() ? 'Update Rate Card' : 'Save Rate Card' }}
              </button>
            </div>
          </form>
        </section>

        <!-- Rate Cards List -->
        <section class="bg-white border border-slate-200 rounded-2xl p-4 sm:p-5 space-y-4">
          <div class="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-3">
            <h2 class="text-base font-semibold text-slate-900">
              Configured Rate Cards ({{ rateCards().length }})
            </h2>

            <select
              aria-label="Filter rate cards by scope"
              [(ngModel)]="filterScope"
              (ngModelChange)="loadRateCards()"
              class="rounded-lg border border-slate-300 px-2.5 py-1.5 text-xs bg-white"
            >
              <option value="">All Scopes</option>
              <option value="FirmDefault">Firm Default</option>
              <option value="UserDefault">User Default</option>
              <option value="MatterDefault">Matter Default</option>
              <option value="MatterUserOverride">Matter + User Override</option>
            </select>
          </div>

          @if (loading()) {
            <p class="text-xs text-slate-500 py-4 text-center">Loading rate cards…</p>
          } @else if (rateCards().length === 0) {
            <p class="text-xs text-slate-500 py-4 text-center">
              No rate cards configured yet. Add a Firm Default rate card to enable billable time logging.
            </p>
          } @else {
            <ul class="divide-y divide-slate-100" aria-label="Rate cards list">
              @for (card of rateCards(); track card.id) {
                <li class="py-3.5 flex flex-col sm:flex-row sm:items-center sm:justify-between gap-3">
                  <div class="min-w-0 space-y-1">
                    <div class="flex flex-wrap items-center gap-1.5">
                      <span class="px-2 py-0.5 rounded-full text-[11px] font-semibold bg-slate-100 text-slate-800">
                        {{ scopeLabel(card.scope) }}
                      </span>
                      @if (card.matterCode) {
                        <span class="font-mono text-[11px] px-1.5 py-0.5 rounded bg-indigo-50 text-indigo-800">
                          {{ card.matterCode }}
                        </span>
                      }
                      @if (card.userDisplayName) {
                        <span class="text-xs font-medium text-slate-700">
                          {{ card.userDisplayName }}
                        </span>
                      }
                    </div>
                    <p class="text-xs text-slate-500">
                      Effective {{ card.effectiveFrom }}
                      @if (card.effectiveTo) {
                        <span> &ndash; {{ card.effectiveTo }}</span>
                      } @else {
                        <span> onwards</span>
                      }
                      @if (card.notes) {
                        <span> · {{ card.notes }}</span>
                      }
                    </p>
                  </div>

                  <div class="flex items-center justify-between sm:justify-end gap-3 shrink-0">
                    <span class="text-base font-bold text-slate-900 tabular-nums">
                      {{ card.hourlyRate | currency: currencyCode() : 'symbol' : '1.2-2' }}/hr
                    </span>
                    <div class="flex items-center gap-1.5">
                      <button
                        type="button"
                        (click)="startEdit(card)"
                        class="px-2.5 py-1 rounded-lg text-xs font-medium border border-slate-200 text-slate-700 hover:bg-slate-50 cursor-pointer"
                      >
                        Edit
                      </button>
                      <button
                        type="button"
                        (click)="deleteRateCard(card)"
                        class="px-2.5 py-1 rounded-lg text-xs font-medium border border-red-200 text-red-600 hover:bg-red-50 cursor-pointer"
                      >
                        Delete
                      </button>
                    </div>
                  </div>
                </li>
              }
            </ul>
          }
        </section>
      }
    </div>
  `,
})
export class RateCardsComponent implements OnInit {
  readonly auth = inject(AuthService);
  private readonly ratesService = inject(RatesService);
  private readonly mattersService = inject(MattersService);
  private readonly http = inject(HttpClient);

  readonly rateCards = signal<RateCardDto[]>([]);
  readonly matters = signal<MatterDto[]>([]);
  readonly users = signal<FirmUserOption[]>([]);
  readonly loading = signal(false);
  readonly saving = signal(false);
  readonly resolving = signal(false);
  readonly editingId = signal<string | null>(null);
  readonly feedback = signal<string | null>(null);
  readonly errorMessage = signal<string | null>(null);

  readonly previewResult = signal<EffectiveRateResponse | null>(null);
  readonly previewError = signal<string | null>(null);
  readonly currencyCode = computed(() => this.auth.user()?.firm.currencyCode ?? 'USD');

  previewMatterId = '';
  previewAsOf = todayIsoDate();

  formScope: RateScope = 'FirmDefault';
  formMatterId = '';
  formUserId = '';
  hourlyRate = 300;
  effectiveFrom = todayIsoDate();
  effectiveTo = '';
  notes = '';

  filterScope: RateScope | '' = '';

  scopeLabel(scope: RateScope): string {
    switch (scope) {
      case 'FirmDefault':
        return 'Firm Default';
      case 'UserDefault':
        return 'User Default';
      case 'MatterDefault':
        return 'Matter Default';
      case 'MatterUserOverride':
        return 'Matter + User';
    }
  }

  async ngOnInit(): Promise<void> {
    const tasks: Promise<unknown>[] = [this.loadMatters()];
    if (this.auth.canManageBilling()) {
      tasks.push(this.loadRateCards());
    }
    if (this.auth.isAdmin()) {
      tasks.push(this.loadUsers());
    } else if (this.auth.user()) {
      const me = this.auth.user()!;
      this.users.set([
        {
          id: me.id,
          fullName: me.fullName,
          email: me.email,
          role: me.role,
          isActive: true,
        },
      ]);
    }
    await Promise.all(tasks);
  }

  private async loadMatters(): Promise<void> {
    try {
      const page = await this.mattersService.list({ pageSize: 100 });
      this.matters.set(page.items);
      if (!this.previewMatterId && page.items.length > 0) {
        this.previewMatterId = page.items[0].id;
      }
    } catch (err) {
      this.errorMessage.set(parseApiError(err).message);
    }
  }

  private async loadUsers(): Promise<void> {
    try {
      const list = await firstValueFrom(
        this.http.get<FirmUserOption[]>('/api/firm/users', { withCredentials: true }),
      );
      this.users.set(list.filter((u) => u.isActive));
    } catch {
      const me = this.auth.user();
      if (me) {
        this.users.set([
          { id: me.id, fullName: me.fullName, email: me.email, role: me.role, isActive: true },
        ]);
      }
    }
  }

  async loadRateCards(): Promise<void> {
    this.loading.set(true);
    try {
      const items = await this.ratesService.list({
        scope: this.filterScope || undefined,
      });
      this.rateCards.set(items);
    } catch (err) {
      this.errorMessage.set(parseApiError(err).message);
    } finally {
      this.loading.set(false);
    }
  }

  async resolvePreview(): Promise<void> {
    if (!this.previewMatterId) return;
    this.resolving.set(true);
    this.previewResult.set(null);
    this.previewError.set(null);

    try {
      const result = await this.ratesService.resolveEffective(
        this.previewMatterId,
        undefined,
        this.previewAsOf || undefined,
      );
      this.previewResult.set(result);
    } catch (err) {
      this.previewError.set(parseApiError(err).message);
    } finally {
      this.resolving.set(false);
    }
  }

  onScopeChanged(): void {
    if (this.formScope === 'FirmDefault') {
      this.formMatterId = '';
      this.formUserId = '';
    } else if (this.formScope === 'UserDefault') {
      this.formMatterId = '';
    } else if (this.formScope === 'MatterDefault') {
      this.formUserId = '';
    }
  }

  async saveRateCard(): Promise<void> {
    this.saving.set(true);
    this.feedback.set(null);
    this.errorMessage.set(null);

    const payload = {
      matterId:
        this.formScope === 'MatterDefault' || this.formScope === 'MatterUserOverride'
          ? this.formMatterId || null
          : null,
      userId:
        this.formScope === 'UserDefault' || this.formScope === 'MatterUserOverride'
          ? this.formUserId || null
          : null,
      hourlyRate: Number(this.hourlyRate),
      effectiveFrom: this.effectiveFrom,
      effectiveTo: this.effectiveTo || null,
      notes: this.notes.trim() || null,
    };

    try {
      const editId = this.editingId();
      if (editId) {
        await this.ratesService.update(editId, payload);
        this.editingId.set(null);
        this.feedback.set('Rate card updated.');
      } else {
        await this.ratesService.create(payload);
        this.feedback.set('Rate card created.');
      }

      this.resetForm();
      await this.loadRateCards();
    } catch (err) {
      this.errorMessage.set(parseApiError(err).message);
    } finally {
      this.saving.set(false);
    }
  }

  startEdit(card: RateCardDto): void {
    this.editingId.set(card.id);
    this.formScope = card.scope;
    this.formMatterId = card.matterId ?? '';
    this.formUserId = card.userId ?? '';
    this.hourlyRate = card.hourlyRate;
    this.effectiveFrom = card.effectiveFrom;
    this.effectiveTo = card.effectiveTo ?? '';
    this.notes = card.notes ?? '';
  }

  cancelEdit(): void {
    this.editingId.set(null);
    this.resetForm();
  }

  async deleteRateCard(card: RateCardDto): Promise<void> {
    this.feedback.set(null);
    this.errorMessage.set(null);
    try {
      await this.ratesService.delete(card.id);
      this.rateCards.update((list) => list.filter((x) => x.id !== card.id));
      this.feedback.set('Rate card deleted.');
    } catch (err) {
      this.errorMessage.set(parseApiError(err).message);
    }
  }

  private resetForm(): void {
    this.formScope = 'FirmDefault';
    this.formMatterId = '';
    this.formUserId = '';
    this.hourlyRate = 300;
    this.effectiveFrom = todayIsoDate();
    this.effectiveTo = '';
    this.notes = '';
  }
}

function todayIsoDate(): string {
  return new Date().toISOString().slice(0, 10);
}
