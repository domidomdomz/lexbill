import { HttpClient } from '@angular/common/http';
import { Component, inject, OnInit, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { firstValueFrom } from 'rxjs';
import { AuthService } from '../../core/auth/auth.service';
import { parseApiError } from '../../core/http/api-error';

interface FirmSettings {
  id: string;
  name: string;
  address: string | null;
  taxId: string | null;
  logoAttachmentId: string | null;
  accentColorHex: string;
  currencyCode: string;
  taxLabel: string;
  taxPercent: number;
  timeIncrementHours: number;
  invoicePrefix: string;
  paymentTermsDays: number;
  paymentInstructions: string | null;
  isDemo: boolean;
  updatedAt: string;
}

interface PracticeArea {
  id: string;
  name: string;
  isActive: boolean;
  sortOrder: number;
}

interface LeadStage {
  id: string;
  name: string;
  sortOrder: number;
  isWon: boolean;
  isLost: boolean;
}

interface FirmUser {
  id: string;
  fullName: string;
  email: string;
  role: 'FirmAdmin' | 'Attorney' | 'Billing' | 'Staff';
  isActive: boolean;
  createdAt: string;
}

@Component({
  selector: 'app-firm-settings',
  standalone: true,
  imports: [FormsModule],
  template: `
    <div class="space-y-6">
      <div class="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-2">
        <div>
          <h1 class="text-2xl font-bold text-slate-900">Firm Settings</h1>
          <p class="text-sm text-slate-600">
            Configure branding, billing defaults, practice areas, lead stages, and firm users.
          </p>
        </div>
        @if (!auth.isAdmin()) {
          <span class="inline-flex items-center px-3 py-1 rounded-full text-xs font-medium bg-slate-100 text-slate-700">
            Read-only (FirmAdmin required to edit)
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

      <!-- Branding & Billing Defaults -->
      <form
        (ngSubmit)="saveSettings()"
        class="bg-white border border-slate-200 rounded-2xl p-5 sm:p-6 space-y-5"
      >
        <div class="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-3 pb-4 border-b border-slate-100">
          <div>
            <h2 class="text-base font-semibold text-slate-900">Branding &amp; Billing Defaults</h2>
            <p class="text-xs text-slate-500">Live accent color preview updates invoice and navigation accents.</p>
          </div>
          <div
            class="inline-flex items-center gap-2 px-3 py-1.5 rounded-lg text-white text-xs font-semibold shadow-sm"
            [style.background-color]="accentColorHex"
          >
            <span>Accent Preview</span>
            <span class="opacity-80">{{ accentColorHex }}</span>
          </div>
        </div>

        <div class="grid grid-cols-1 sm:grid-cols-2 gap-4">
          <div>
            <label for="firmName" class="block text-xs font-medium text-slate-700">Firm Name</label>
            <input
              id="firmName"
              name="firmName"
              type="text"
              required
              [disabled]="!auth.isAdmin()"
              [(ngModel)]="name"
              class="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-sm disabled:bg-slate-50"
            />
          </div>

          <div>
            <label for="accentColorHex" class="block text-xs font-medium text-slate-700">Accent Color (#RRGGBB)</label>
            <div class="mt-1 flex items-center gap-2">
              <input
                type="color"
                name="accentPicker"
                [disabled]="!auth.isAdmin()"
                [(ngModel)]="accentColorHex"
                class="h-9 w-11 rounded border border-slate-300 p-0.5 cursor-pointer"
                aria-label="Pick accent color"
              />
              <input
                id="accentColorHex"
                name="accentColorHex"
                type="text"
                required
                [disabled]="!auth.isAdmin()"
                [(ngModel)]="accentColorHex"
                class="block w-full rounded-lg border border-slate-300 px-3 py-2 text-sm font-mono uppercase disabled:bg-slate-50"
              />
            </div>
          </div>

          <div>
            <label for="address" class="block text-xs font-medium text-slate-700">Office Address</label>
            <input
              id="address"
              name="address"
              type="text"
              [disabled]="!auth.isAdmin()"
              [(ngModel)]="address"
              class="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-sm disabled:bg-slate-50"
            />
          </div>

          <div>
            <label for="taxId" class="block text-xs font-medium text-slate-700">Tax ID / Registration</label>
            <input
              id="taxId"
              name="taxId"
              type="text"
              [disabled]="!auth.isAdmin()"
              [(ngModel)]="taxId"
              class="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-sm disabled:bg-slate-50"
            />
          </div>

          <div>
            <label for="currencyCode" class="block text-xs font-medium text-slate-700">Currency (ISO 4217)</label>
            <input
              id="currencyCode"
              name="currencyCode"
              type="text"
              maxlength="3"
              required
              [disabled]="!auth.isAdmin()"
              [(ngModel)]="currencyCode"
              class="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-sm uppercase disabled:bg-slate-50"
            />
          </div>

          <div>
            <label for="timeIncrementHours" class="block text-xs font-medium text-slate-700">Time Rounding Increment</label>
            <select
              id="timeIncrementHours"
              name="timeIncrementHours"
              [disabled]="!auth.isAdmin()"
              [(ngModel)]="timeIncrementHours"
              class="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-sm disabled:bg-slate-50"
            >
              <option [ngValue]="0.1">0.10 hr (6 minutes)</option>
              <option [ngValue]="0.25">0.25 hr (15 minutes)</option>
            </select>
          </div>

          <div>
            <label for="taxLabel" class="block text-xs font-medium text-slate-700">Tax Label</label>
            <input
              id="taxLabel"
              name="taxLabel"
              type="text"
              required
              [disabled]="!auth.isAdmin()"
              [(ngModel)]="taxLabel"
              class="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-sm disabled:bg-slate-50"
            />
          </div>

          <div>
            <label for="taxPercent" class="block text-xs font-medium text-slate-700">Default Tax %</label>
            <input
              id="taxPercent"
              name="taxPercent"
              type="number"
              min="0"
              max="100"
              step="0.01"
              required
              [disabled]="!auth.isAdmin()"
              [(ngModel)]="taxPercent"
              class="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-sm disabled:bg-slate-50"
            />
          </div>

          <div>
            <label for="invoicePrefix" class="block text-xs font-medium text-slate-700">Invoice Prefix</label>
            <input
              id="invoicePrefix"
              name="invoicePrefix"
              type="text"
              required
              [disabled]="!auth.isAdmin()"
              [(ngModel)]="invoicePrefix"
              class="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-sm disabled:bg-slate-50"
            />
          </div>

          <div>
            <label for="paymentTermsDays" class="block text-xs font-medium text-slate-700">Payment Terms (Days)</label>
            <input
              id="paymentTermsDays"
              name="paymentTermsDays"
              type="number"
              min="0"
              max="365"
              required
              [disabled]="!auth.isAdmin()"
              [(ngModel)]="paymentTermsDays"
              class="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-sm disabled:bg-slate-50"
            />
          </div>
        </div>

        <div>
          <label for="paymentInstructions" class="block text-xs font-medium text-slate-700">
            Invoice Payment Instructions
          </label>
          <textarea
            id="paymentInstructions"
            name="paymentInstructions"
            rows="3"
            [disabled]="!auth.isAdmin()"
            [(ngModel)]="paymentInstructions"
            class="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-sm disabled:bg-slate-50"
            placeholder="Bank wire details, check payable-to instructions, or billing contact."
          ></textarea>
        </div>

        @if (auth.isAdmin()) {
          <div class="flex justify-end">
            <button
              type="submit"
              [disabled]="saving()"
              class="px-4 py-2 rounded-lg text-sm font-semibold text-white cursor-pointer disabled:opacity-60"
              [style.background-color]="accentColorHex"
            >
              {{ saving() ? 'Saving…' : 'Save Settings' }}
            </button>
          </div>
        }
      </form>

      <!-- Practice Areas & Lead Stages -->
      <div class="grid grid-cols-1 lg:grid-cols-2 gap-6">
        <section class="bg-white border border-slate-200 rounded-2xl p-5 space-y-4">
          <h2 class="text-base font-semibold text-slate-900">Practice Areas</h2>
          <ul class="divide-y divide-slate-100">
            @for (area of practiceAreas(); track area.id) {
              <li class="py-2.5 flex items-center justify-between gap-2 text-sm">
                <span [class.line-through]="!area.isActive" [class.text-slate-400]="!area.isActive">
                  {{ area.name }}
                </span>
                @if (auth.isAdmin()) {
                  <div class="flex items-center gap-2">
                    <button
                      type="button"
                      (click)="togglePracticeArea(area)"
                      class="text-xs px-2 py-1 rounded border border-slate-200 text-slate-600 hover:bg-slate-50 cursor-pointer"
                    >
                      {{ area.isActive ? 'Disable' : 'Enable' }}
                    </button>
                    <button
                      type="button"
                      (click)="deletePracticeArea(area.id)"
                      class="text-xs px-2 py-1 rounded border border-red-200 text-red-600 hover:bg-red-50 cursor-pointer"
                    >
                      Delete
                    </button>
                  </div>
                }
              </li>
            }
          </ul>

          @if (auth.isAdmin()) {
            <form (ngSubmit)="addPracticeArea()" class="flex gap-2 pt-2">
              <input
                type="text"
                name="newPracticeArea"
                [(ngModel)]="newPracticeAreaName"
                placeholder="Add practice area…"
                class="flex-1 rounded-lg border border-slate-300 px-3 py-1.5 text-sm"
              />
              <button
                type="submit"
                class="px-3 py-1.5 rounded-lg text-xs font-semibold text-white cursor-pointer"
                [style.background-color]="accentColorHex"
              >
                Add
              </button>
            </form>
          }
        </section>

        <section class="bg-white border border-slate-200 rounded-2xl p-5 space-y-4">
          <h2 class="text-base font-semibold text-slate-900">Lead Pipeline Stages</h2>
          <ul class="divide-y divide-slate-100">
            @for (stage of leadStages(); track stage.id) {
              <li class="py-2.5 flex items-center justify-between gap-2 text-sm">
                <div class="flex items-center gap-2">
                  <span>{{ stage.name }}</span>
                  @if (stage.isWon) {
                    <span class="text-[10px] font-semibold px-1.5 py-0.5 rounded bg-emerald-100 text-emerald-800">Won</span>
                  }
                  @if (stage.isLost) {
                    <span class="text-[10px] font-semibold px-1.5 py-0.5 rounded bg-slate-200 text-slate-700">Lost</span>
                  }
                </div>
                @if (auth.isAdmin()) {
                  <button
                    type="button"
                    (click)="deleteLeadStage(stage.id)"
                    class="text-xs px-2 py-1 rounded border border-red-200 text-red-600 hover:bg-red-50 cursor-pointer"
                  >
                    Delete
                  </button>
                }
              </li>
            }
          </ul>

          @if (auth.isAdmin()) {
            <form (ngSubmit)="addLeadStage()" class="flex gap-2 pt-2">
              <input
                type="text"
                name="newLeadStage"
                [(ngModel)]="newLeadStageName"
                placeholder="Add lead stage…"
                class="flex-1 rounded-lg border border-slate-300 px-3 py-1.5 text-sm"
              />
              <button
                type="submit"
                class="px-3 py-1.5 rounded-lg text-xs font-semibold text-white cursor-pointer"
                [style.background-color]="accentColorHex"
              >
                Add
              </button>
            </form>
          }
        </section>
      </div>

      <!-- Firm Users (Admin Only) -->
      @if (auth.isAdmin()) {
        <section class="bg-white border border-slate-200 rounded-2xl p-5 sm:p-6 space-y-4">
          <div>
            <h2 class="text-base font-semibold text-slate-900">Firm Users</h2>
            <p class="text-xs text-slate-500">Invite attorneys, billing specialists, and staff to your firm.</p>
          </div>

          <ul class="divide-y divide-slate-100">
            @for (u of users(); track u.id) {
              <li class="py-3 flex flex-col sm:flex-row sm:items-center sm:justify-between gap-2 text-sm">
                <div>
                  <p class="font-medium text-slate-900">
                    {{ u.fullName }}
                    @if (!u.isActive) {
                      <span class="ml-1 text-xs text-red-600">(Inactive)</span>
                    }
                  </p>
                  <p class="text-xs text-slate-500">{{ u.email }} · {{ u.role }}</p>
                </div>
                @if (u.id !== auth.user()?.id && !isDemo()) {
                  <button
                    type="button"
                    (click)="toggleUserActive(u)"
                    class="self-start sm:self-auto text-xs px-2.5 py-1 rounded border border-slate-200 text-slate-700 hover:bg-slate-50 cursor-pointer"
                  >
                    {{ u.isActive ? 'Deactivate' : 'Activate' }}
                  </button>
                }
              </li>
            }
          </ul>

          @if (!isDemo()) {
            <form (ngSubmit)="addUser()" class="grid grid-cols-1 sm:grid-cols-4 gap-2 pt-3 border-t border-slate-100">
              <input
                type="text"
                name="newUserFullName"
                required
                [(ngModel)]="newUserFullName"
                placeholder="Full name"
                class="rounded-lg border border-slate-300 px-3 py-1.5 text-sm"
              />
              <input
                type="email"
                name="newUserEmail"
                required
                [(ngModel)]="newUserEmail"
                placeholder="Email"
                class="rounded-lg border border-slate-300 px-3 py-1.5 text-sm"
              />
              <input
                type="password"
                name="newUserPassword"
                required
                minlength="8"
                [(ngModel)]="newUserPassword"
                placeholder="Temp password"
                class="rounded-lg border border-slate-300 px-3 py-1.5 text-sm"
              />
              <div class="flex gap-2">
                <select
                  name="newUserRole"
                  [(ngModel)]="newUserRole"
                  class="flex-1 rounded-lg border border-slate-300 px-2 py-1.5 text-sm"
                >
                  <option value="Attorney">Attorney</option>
                  <option value="Billing">Billing</option>
                  <option value="Staff">Staff</option>
                  <option value="FirmAdmin">FirmAdmin</option>
                </select>
                <button
                  type="submit"
                  class="px-3 py-1.5 rounded-lg text-xs font-semibold text-white cursor-pointer"
                  [style.background-color]="accentColorHex"
                >
                  Add
                </button>
              </div>
            </form>
          }
        </section>
      }
    </div>
  `,
})
export class FirmSettingsComponent implements OnInit {
  readonly auth = inject(AuthService);
  private readonly http = inject(HttpClient);

  name = '';
  address = '';
  taxId = '';
  accentColorHex = '#1E3A5F';
  currencyCode = 'USD';
  taxLabel = 'Tax';
  taxPercent = 0;
  timeIncrementHours = 0.1;
  invoicePrefix = 'INV-';
  paymentTermsDays = 30;
  paymentInstructions = '';

  newPracticeAreaName = '';
  newLeadStageName = '';
  newUserFullName = '';
  newUserEmail = '';
  newUserPassword = '';
  newUserRole: 'FirmAdmin' | 'Attorney' | 'Billing' | 'Staff' = 'Attorney';

  readonly isDemo = signal(false);
  readonly saving = signal(false);
  readonly feedback = signal<string | null>(null);
  readonly errorMessage = signal<string | null>(null);
  readonly practiceAreas = signal<PracticeArea[]>([]);
  readonly leadStages = signal<LeadStage[]>([]);
  readonly users = signal<FirmUser[]>([]);

  async ngOnInit(): Promise<void> {
    await this.loadAll();
  }

  private async loadAll(): Promise<void> {
    this.errorMessage.set(null);
    try {
      const [settings, areas, stages] = await Promise.all([
        firstValueFrom(this.http.get<FirmSettings>('/api/firm/settings', { withCredentials: true })),
        firstValueFrom(this.http.get<PracticeArea[]>('/api/firm/practice-areas', { withCredentials: true })),
        firstValueFrom(this.http.get<LeadStage[]>('/api/firm/lead-stages', { withCredentials: true })),
      ]);

      this.name = settings.name;
      this.address = settings.address ?? '';
      this.taxId = settings.taxId ?? '';
      this.accentColorHex = settings.accentColorHex;
      this.currencyCode = settings.currencyCode;
      this.taxLabel = settings.taxLabel;
      this.taxPercent = settings.taxPercent;
      this.timeIncrementHours = settings.timeIncrementHours;
      this.invoicePrefix = settings.invoicePrefix;
      this.paymentTermsDays = settings.paymentTermsDays;
      this.paymentInstructions = settings.paymentInstructions ?? '';
      this.isDemo.set(settings.isDemo);

      this.practiceAreas.set(areas);
      this.leadStages.set(stages);

      if (this.auth.isAdmin()) {
        const users = await firstValueFrom(
          this.http.get<FirmUser[]>('/api/firm/users', { withCredentials: true }),
        );
        this.users.set(users);
      }
    } catch (err) {
      this.errorMessage.set(parseApiError(err).message);
    }
  }

  async saveSettings(): Promise<void> {
    this.feedback.set(null);
    this.errorMessage.set(null);
    this.saving.set(true);

    try {
      const updated = await firstValueFrom(
        this.http.put<FirmSettings>(
          '/api/firm/settings',
          {
            name: this.name,
            address: this.address || null,
            taxId: this.taxId || null,
            accentColorHex: this.accentColorHex,
            currencyCode: this.currencyCode,
            taxLabel: this.taxLabel,
            taxPercent: Number(this.taxPercent),
            timeIncrementHours: Number(this.timeIncrementHours),
            invoicePrefix: this.invoicePrefix,
            paymentTermsDays: Number(this.paymentTermsDays),
            paymentInstructions: this.paymentInstructions || null,
          },
          { withCredentials: true },
        ),
      );

      this.accentColorHex = updated.accentColorHex;
      this.auth.updateFirmSummary({
        name: updated.name,
        accentColorHex: updated.accentColorHex,
        currencyCode: updated.currencyCode,
        timeIncrementHours: updated.timeIncrementHours,
      });
      this.feedback.set('Firm settings saved.');
    } catch (err) {
      this.errorMessage.set(parseApiError(err).message);
    } finally {
      this.saving.set(false);
    }
  }

  async addPracticeArea(): Promise<void> {
    const trimmed = this.newPracticeAreaName.trim();
    if (!trimmed) return;

    this.errorMessage.set(null);
    try {
      const created = await firstValueFrom(
        this.http.post<PracticeArea>(
          '/api/firm/practice-areas',
          { name: trimmed, isActive: true, sortOrder: this.practiceAreas().length + 1 },
          { withCredentials: true },
        ),
      );
      this.practiceAreas.update((list) => [...list, created]);
      this.newPracticeAreaName = '';
    } catch (err) {
      this.errorMessage.set(parseApiError(err).message);
    }
  }

  async togglePracticeArea(area: PracticeArea): Promise<void> {
    this.errorMessage.set(null);
    try {
      const updated = await firstValueFrom(
        this.http.put<PracticeArea>(
          `/api/firm/practice-areas/${area.id}`,
          { name: area.name, isActive: !area.isActive, sortOrder: area.sortOrder },
          { withCredentials: true },
        ),
      );
      this.practiceAreas.update((list) => list.map((x) => (x.id === area.id ? updated : x)));
    } catch (err) {
      this.errorMessage.set(parseApiError(err).message);
    }
  }

  async deletePracticeArea(id: string): Promise<void> {
    this.errorMessage.set(null);
    try {
      await firstValueFrom(
        this.http.delete<void>(`/api/firm/practice-areas/${id}`, { withCredentials: true }),
      );
      this.practiceAreas.update((list) => list.filter((x) => x.id !== id));
    } catch (err) {
      this.errorMessage.set(parseApiError(err).message);
    }
  }

  async addLeadStage(): Promise<void> {
    const trimmed = this.newLeadStageName.trim();
    if (!trimmed) return;

    this.errorMessage.set(null);
    try {
      const created = await firstValueFrom(
        this.http.post<LeadStage>(
          '/api/firm/lead-stages',
          { name: trimmed, sortOrder: this.leadStages().length + 1, isWon: false, isLost: false },
          { withCredentials: true },
        ),
      );
      this.leadStages.update((list) => [...list, created]);
      this.newLeadStageName = '';
    } catch (err) {
      this.errorMessage.set(parseApiError(err).message);
    }
  }

  async deleteLeadStage(id: string): Promise<void> {
    this.errorMessage.set(null);
    try {
      await firstValueFrom(
        this.http.delete<void>(`/api/firm/lead-stages/${id}`, { withCredentials: true }),
      );
      this.leadStages.update((list) => list.filter((x) => x.id !== id));
    } catch (err) {
      this.errorMessage.set(parseApiError(err).message);
    }
  }

  async addUser(): Promise<void> {
    this.errorMessage.set(null);
    try {
      const created = await firstValueFrom(
        this.http.post<FirmUser>(
          '/api/firm/users',
          {
            fullName: this.newUserFullName.trim(),
            email: this.newUserEmail.trim(),
            password: this.newUserPassword,
            role: this.newUserRole,
          },
          { withCredentials: true },
        ),
      );
      this.users.update((list) => [...list, created]);
      this.newUserFullName = '';
      this.newUserEmail = '';
      this.newUserPassword = '';
      this.feedback.set(`Added ${created.fullName} (${created.role}).`);
    } catch (err) {
      this.errorMessage.set(parseApiError(err).message);
    }
  }

  async toggleUserActive(user: FirmUser): Promise<void> {
    this.errorMessage.set(null);
    try {
      const updated = await firstValueFrom(
        this.http.patch<FirmUser>(
          `/api/firm/users/${user.id}`,
          { isActive: !user.isActive },
          { withCredentials: true },
        ),
      );
      this.users.update((list) => list.map((x) => (x.id === user.id ? updated : x)));
    } catch (err) {
      this.errorMessage.set(parseApiError(err).message);
    }
  }
}
