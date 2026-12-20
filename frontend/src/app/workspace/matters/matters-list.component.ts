import { Component, computed, inject, OnInit, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { AuthService } from '../../core/auth/auth.service';
import { parseApiError } from '../../core/http/api-error';
import { ContactDto, ContactsService } from '../contacts/contacts.service';
import {
  BillingArrangement,
  MatterDto,
  MattersService,
  MatterStatus,
  PracticeAreaDto,
} from './matters.service';

@Component({
  selector: 'app-matters-list',
  standalone: true,
  imports: [FormsModule, RouterLink],
  template: `
    <div class="space-y-5">
      <div class="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-3">
        <div>
          <h1 class="text-2xl font-bold text-slate-900">Matters</h1>
          <p class="text-sm text-slate-600">
            Manage client cases, parties, billing arrangements, and case activity.
          </p>
        </div>

        <div class="flex items-center gap-2">
          <a
            routerLink="/app/conflicts"
            class="px-3 py-2 rounded-lg text-xs font-semibold border border-slate-300 bg-white text-slate-700 hover:bg-slate-50"
          >
            Conflict Check
          </a>
          @if (auth.canManageLegalOps()) {
            <button
              type="button"
              (click)="toggleCreateForm()"
              class="px-3.5 py-2 rounded-lg text-xs font-semibold text-white cursor-pointer"
              [style.background-color]="auth.firmAccentColor()"
            >
              {{ showCreateForm() ? 'Close Form' : '+ New Matter' }}
            </button>
          } @else {
            <span class="px-2.5 py-1 rounded-full text-[11px] font-medium bg-slate-100 text-slate-600">
              View-only
            </span>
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

      @if (showCreateForm() && auth.canManageLegalOps()) {
        <form
          (ngSubmit)="createMatter()"
          class="bg-white border border-slate-200 rounded-2xl p-4 sm:p-5 space-y-4 shadow-sm"
        >
          <h2 class="text-base font-semibold text-slate-900">Open New Matter</h2>

          <div class="grid grid-cols-1 sm:grid-cols-2 gap-3">
            <div class="sm:col-span-2">
              <label for="matterTitle" class="block text-xs font-medium text-slate-700">
                Matter Title *
              </label>
              <input
                id="matterTitle"
                name="matterTitle"
                type="text"
                required
                [(ngModel)]="newTitle"
                placeholder="Series A Financing & Governance"
                class="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
              />
            </div>

            <div>
              <label for="matterClient" class="block text-xs font-medium text-slate-700">
                Client Contact *
              </label>
              <select
                id="matterClient"
                name="matterClient"
                required
                [(ngModel)]="newClientContactId"
                class="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
              >
                <option value="">Select client…</option>
                @for (contact of contacts(); track contact.id) {
                  <option [value]="contact.id">{{ contact.displayName }}</option>
                }
              </select>
            </div>

            <div>
              <label for="matterPracticeArea" class="block text-xs font-medium text-slate-700">
                Practice Area
              </label>
              <select
                id="matterPracticeArea"
                name="matterPracticeArea"
                [(ngModel)]="newPracticeAreaId"
                class="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
              >
                <option value="">Unassigned</option>
                @for (area of practiceAreas(); track area.id) {
                  <option [value]="area.id">{{ area.name }}</option>
                }
              </select>
            </div>

            <div>
              <label for="matterArrangement" class="block text-xs font-medium text-slate-700">
                Billing Arrangement *
              </label>
              <select
                id="matterArrangement"
                name="matterArrangement"
                [(ngModel)]="newBillingArrangement"
                class="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
              >
                <option value="Hourly">Hourly</option>
                <option value="FlatFee">Flat Fee</option>
                <option value="Retainer">Retainer (Operating)</option>
              </select>
            </div>

            <div>
              <label for="matterOpenedDate" class="block text-xs font-medium text-slate-700">
                Opened Date
              </label>
              <input
                id="matterOpenedDate"
                name="matterOpenedDate"
                type="date"
                [(ngModel)]="newOpenedDate"
                class="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
              />
            </div>

            @if (newBillingArrangement === 'FlatFee') {
              <div>
                <label for="flatFeeAmount" class="block text-xs font-medium text-slate-700">
                  Flat Fee Amount ({{ currencyCode() }})
                </label>
                <input
                  id="flatFeeAmount"
                  name="flatFeeAmount"
                  type="number"
                  min="0"
                  step="0.01"
                  [(ngModel)]="newFlatFeeAmount"
                  class="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
                />
              </div>
            }

            @if (newBillingArrangement === 'Retainer') {
              <div>
                <label for="retainerTarget" class="block text-xs font-medium text-slate-700">
                  Retainer Target ({{ currencyCode() }})
                </label>
                <input
                  id="retainerTarget"
                  name="retainerTarget"
                  type="number"
                  min="0"
                  step="0.01"
                  [(ngModel)]="newRetainerTarget"
                  class="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
                />
              </div>
              <p class="sm:col-span-2 text-[11px] text-amber-800 bg-amber-50 border border-amber-200 rounded-lg px-3 py-2">
                Note: Retainer tracking in LexBill v1 is for operating billing only and is not an IOLTA trust ledger.
              </p>
            }

            <div class="sm:col-span-2">
              <label for="matterDescription" class="block text-xs font-medium text-slate-700">
                Description
              </label>
              <textarea
                id="matterDescription"
                name="matterDescription"
                rows="2"
                [(ngModel)]="newDescription"
                placeholder="Scope of representation or key case notes"
                class="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
              ></textarea>
            </div>
          </div>

          <div class="flex justify-end gap-2">
            <button
              type="button"
              (click)="showCreateForm.set(false)"
              class="px-3.5 py-2 rounded-lg text-xs font-medium border border-slate-300 text-slate-700 hover:bg-slate-50 cursor-pointer"
            >
              Cancel
            </button>
            <button
              type="submit"
              [disabled]="saving()"
              class="px-4 py-2 rounded-lg text-xs font-semibold text-white cursor-pointer disabled:opacity-60"
              [style.background-color]="auth.firmAccentColor()"
            >
              {{ saving() ? 'Creating…' : 'Create Matter' }}
            </button>
          </div>
        </form>
      }

      <!-- Search & Status Filter -->
      <section class="bg-white border border-slate-200 rounded-2xl p-4 space-y-3">
        <form (ngSubmit)="onSearch()" class="flex gap-2">
          <input
            type="search"
            name="matterSearch"
            [(ngModel)]="searchQuery"
            placeholder="Search by code (MAT-0001), title, or client…"
            aria-label="Search matters"
            class="flex-1 min-w-0 rounded-lg border border-slate-300 px-3 py-2 text-sm"
          />
          <button
            type="submit"
            class="px-3.5 py-2 rounded-lg text-xs font-semibold text-white shrink-0 cursor-pointer"
            [style.background-color]="auth.firmAccentColor()"
          >
            Search
          </button>
        </form>

        <div class="flex flex-wrap items-center gap-2">
          @for (option of statusFilters; track option.value) {
            <button
              type="button"
              (click)="selectStatus(option.value)"
              class="px-3 py-1.5 rounded-full text-xs font-medium border transition-colors cursor-pointer"
              [class.bg-slate-900]="statusFilter() === option.value"
              [class.text-white]="statusFilter() === option.value"
              [class.border-slate-900]="statusFilter() === option.value"
              [class.bg-white]="statusFilter() !== option.value"
              [class.text-slate-600]="statusFilter() !== option.value"
              [class.border-slate-200]="statusFilter() !== option.value"
            >
              {{ option.label }}
            </button>
          }
          <span class="ml-auto text-xs text-slate-500">
            {{ totalCount() }} {{ totalCount() === 1 ? 'matter' : 'matters' }}
          </span>
        </div>
      </section>

      <!-- Matter Cards -->
      @if (loading()) {
        <div class="bg-white border border-slate-200 rounded-2xl p-6 text-center text-sm text-slate-500">
          Loading matters…
        </div>
      } @else if (matters().length === 0) {
        <div class="bg-white border border-slate-200 rounded-2xl p-6 text-center space-y-2">
          <p class="text-sm font-medium text-slate-800">No matters found.</p>
          <p class="text-xs text-slate-500">
            Open a new matter directly or convert a lead from the Leads pipeline.
          </p>
        </div>
      } @else {
        <ul class="space-y-3" aria-label="Matters list">
          @for (matter of matters(); track matter.id) {
            <li class="bg-white border border-slate-200 rounded-2xl p-4 hover:border-slate-300 transition-colors">
              <div class="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-3">
                <div class="min-w-0 space-y-1">
                  <div class="flex items-center gap-2 flex-wrap">
                    <span class="font-mono text-xs font-semibold px-2 py-0.5 rounded bg-slate-100 text-slate-700">
                      {{ matter.code }}
                    </span>
                    <a
                      [routerLink]="['/app/matters', matter.id]"
                      class="text-sm font-semibold text-slate-900 hover:underline truncate"
                    >
                      {{ matter.title }}
                    </a>
                    <span
                      class="px-2 py-0.5 rounded-full text-[11px] font-medium"
                      [class.bg-emerald-50]="matter.status === 'Open'"
                      [class.text-emerald-700]="matter.status === 'Open'"
                      [class.bg-amber-50]="matter.status === 'OnHold'"
                      [class.text-amber-700]="matter.status === 'OnHold'"
                      [class.bg-slate-200]="matter.status === 'Closed'"
                      [class.text-slate-700]="matter.status === 'Closed'"
                    >
                      {{ matter.status }}
                    </span>
                  </div>

                  <div class="flex flex-wrap gap-x-3 gap-y-0.5 text-xs text-slate-500">
                    <span>Client: {{ matter.clientContactName }}</span>
                    <span>{{ matter.billingArrangement }}</span>
                    @if (matter.practiceAreaName) {
                      <span>{{ matter.practiceAreaName }}</span>
                    }
                    <span>{{ matter.partyCount }} {{ matter.partyCount === 1 ? 'party' : 'parties' }}</span>
                  </div>
                </div>

                <a
                  [routerLink]="['/app/matters', matter.id]"
                  class="self-start sm:self-center px-3 py-1.5 rounded-lg text-xs font-semibold text-white shrink-0"
                  [style.background-color]="auth.firmAccentColor()"
                >
                  Open Matter
                </a>
              </div>
            </li>
          }
        </ul>
      }
    </div>
  `,
})
export class MattersListComponent implements OnInit {
  readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly mattersService = inject(MattersService);
  private readonly contactsService = inject(ContactsService);

  readonly statusFilters: { label: string; value: MatterStatus | '' }[] = [
    { label: 'All', value: '' },
    { label: 'Open', value: 'Open' },
    { label: 'On Hold', value: 'OnHold' },
    { label: 'Closed', value: 'Closed' },
  ];

  readonly matters = signal<MatterDto[]>([]);
  readonly contacts = signal<ContactDto[]>([]);
  readonly practiceAreas = signal<PracticeAreaDto[]>([]);
  readonly statusFilter = signal<MatterStatus | ''>('');
  readonly totalCount = signal(0);
  readonly loading = signal(false);
  readonly saving = signal(false);
  readonly showCreateForm = signal(false);
  readonly errorMessage = signal<string | null>(null);

  readonly currencyCode = computed(() => this.auth.user()?.firm.currencyCode ?? 'USD');

  searchQuery = '';
  newTitle = '';
  newClientContactId = '';
  newPracticeAreaId = '';
  newBillingArrangement: BillingArrangement = 'Hourly';
  newFlatFeeAmount: number | null = null;
  newRetainerTarget: number | null = null;
  newOpenedDate = '';
  newDescription = '';

  async ngOnInit(): Promise<void> {
    await Promise.all([this.loadMatters(), this.loadLookups()]);
  }

  toggleCreateForm(): void {
    this.showCreateForm.update((open) => !open);
    this.errorMessage.set(null);
  }

  async onSearch(): Promise<void> {
    await this.loadMatters();
  }

  async selectStatus(status: MatterStatus | ''): Promise<void> {
    this.statusFilter.set(status);
    await this.loadMatters();
  }

  async loadMatters(): Promise<void> {
    this.loading.set(true);
    this.errorMessage.set(null);
    try {
      const response = await this.mattersService.list({
        q: this.searchQuery,
        status: this.statusFilter(),
        pageSize: 50,
      });
      this.matters.set(response.items);
      this.totalCount.set(response.totalCount);
    } catch (err) {
      this.errorMessage.set(parseApiError(err).message);
    } finally {
      this.loading.set(false);
    }
  }

  private async loadLookups(): Promise<void> {
    try {
      const [contactsPage, areas] = await Promise.all([
        this.contactsService.list({ pageSize: 100 }),
        this.mattersService.listPracticeAreas(),
      ]);
      this.contacts.set(contactsPage.items);
      this.practiceAreas.set(areas.filter((a) => a.isActive));
    } catch {
      // Lookup errors surface if user tries to open create form.
    }
  }

  async createMatter(): Promise<void> {
    if (!this.newTitle.trim() || !this.newClientContactId) {
      this.errorMessage.set('Title and Client Contact are required.');
      return;
    }

    this.saving.set(true);
    this.errorMessage.set(null);
    try {
      const created = await this.mattersService.create({
        title: this.newTitle.trim(),
        description: this.newDescription.trim() || null,
        clientContactId: this.newClientContactId,
        responsibleAttorneyId: null,
        practiceAreaId: this.newPracticeAreaId || null,
        status: 'Open',
        billingArrangement: this.newBillingArrangement,
        flatFeeAmount:
          this.newBillingArrangement === 'FlatFee' && this.newFlatFeeAmount !== null
            ? Number(this.newFlatFeeAmount)
            : null,
        retainerTarget:
          this.newBillingArrangement === 'Retainer' && this.newRetainerTarget !== null
            ? Number(this.newRetainerTarget)
            : null,
        openedDate: this.newOpenedDate || null,
        closedDate: null,
      });
      this.showCreateForm.set(false);
      await this.router.navigate(['/app/matters', created.id]);
    } catch (err) {
      this.errorMessage.set(parseApiError(err).message);
    } finally {
      this.saving.set(false);
    }
  }
}
