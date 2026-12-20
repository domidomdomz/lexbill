import { CurrencyPipe } from '@angular/common';
import { Component, computed, inject, OnInit, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { AuthService } from '../../core/auth/auth.service';
import { parseApiError } from '../../core/http/api-error';
import { ContactDto, ContactsService } from '../contacts/contacts.service';
import {
  BillingArrangement,
  MatterDetailDto,
  MatterPartyRole,
  MattersService,
  MatterStatus,
  PracticeAreaDto,
} from './matters.service';

export type MatterTab = 'overview' | 'parties' | 'time' | 'expenses' | 'invoices';

@Component({
  selector: 'app-matter-detail',
  standalone: true,
  imports: [FormsModule, RouterLink, CurrencyPipe],
  template: `
    <div class="space-y-5">
      <div class="flex flex-wrap items-center justify-between gap-2">
        <a
          routerLink="/app/matters"
          class="text-xs font-medium text-slate-600 hover:text-slate-900"
        >
          &larr; Back to Matters
        </a>

        @if (matter()) {
          <a
            [routerLink]="['/app/conflicts']"
            [queryParams]="{ q: matter()!.clientContactName }"
            class="px-3 py-1.5 rounded-lg text-xs font-semibold border border-slate-300 bg-white text-slate-700 hover:bg-slate-50"
          >
            Conflict Check
          </a>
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

      @if (loading()) {
        <div class="bg-white border border-slate-200 rounded-2xl p-6 text-center text-sm text-slate-500">
          Loading matter…
        </div>
      } @else if (matter(); as m) {
        <!-- Header Card -->
        <section class="bg-white border border-slate-200 rounded-2xl p-4 sm:p-5 space-y-2">
          <div class="flex flex-wrap items-center gap-2">
            <span class="font-mono text-xs font-semibold px-2 py-0.5 rounded bg-slate-100 text-slate-700">
              {{ m.code }}
            </span>
            <span
              class="px-2 py-0.5 rounded-full text-xs font-medium"
              [class.bg-emerald-50]="m.status === 'Open'"
              [class.text-emerald-700]="m.status === 'Open'"
              [class.bg-amber-50]="m.status === 'OnHold'"
              [class.text-amber-700]="m.status === 'OnHold'"
              [class.bg-slate-200]="m.status === 'Closed'"
              [class.text-slate-700]="m.status === 'Closed'"
            >
              {{ m.status }}
            </span>
            <span class="px-2 py-0.5 rounded-full text-xs font-medium bg-indigo-50 text-indigo-700">
              {{ m.billingArrangement }}
            </span>
          </div>

          <h1 class="text-xl sm:text-2xl font-bold text-slate-900 break-words">
            {{ m.title }}
          </h1>

          <p class="text-xs text-slate-600">
            Client:
            <a
              [routerLink]="['/app/contacts', m.clientContactId]"
              class="font-medium text-slate-900 hover:underline"
            >
              {{ m.clientContactName }}
            </a>
            @if (m.practiceAreaName) {
              <span> · {{ m.practiceAreaName }}</span>
            }
          </p>
        </section>

        <!-- Mobile-First Scrollable Tabs -->
        <nav
          class="flex items-center gap-1.5 overflow-x-auto pb-1 border-b border-slate-200"
          role="tablist"
          aria-label="Matter sections"
        >
          @for (tab of tabs; track tab.id) {
            <button
              type="button"
              role="tab"
              [attr.aria-selected]="activeTab() === tab.id"
              (click)="activeTab.set(tab.id)"
              class="px-3.5 py-2 rounded-t-lg text-xs font-semibold whitespace-nowrap shrink-0 border-b-2 transition-colors cursor-pointer"
              [class.border-slate-900]="activeTab() === tab.id"
              [class.text-slate-900]="activeTab() === tab.id"
              [class.bg-white]="activeTab() === tab.id"
              [class.border-transparent]="activeTab() !== tab.id"
              [class.text-slate-500]="activeTab() !== tab.id"
            >
              {{ tab.label }}
              @if (tab.id === 'parties') {
                <span>({{ m.parties.length }})</span>
              }
            </button>
          }
        </nav>

        <!-- OVERVIEW TAB -->
        @if (activeTab() === 'overview') {
          <section class="bg-white border border-slate-200 rounded-2xl p-5 space-y-4">
            <div class="flex items-center justify-between">
              <h2 class="text-base font-semibold text-slate-900">Matter Overview</h2>
              @if (auth.canManageLegalOps()) {
                <button
                  type="button"
                  (click)="editingOverview.set(!editingOverview())"
                  class="px-3 py-1.5 rounded-lg text-xs font-semibold border border-slate-300 text-slate-700 hover:bg-slate-50 cursor-pointer"
                >
                  {{ editingOverview() ? 'Cancel Edit' : 'Edit Matter' }}
                </button>
              }
            </div>

            @if (editingOverview() && auth.canManageLegalOps()) {
              <form (ngSubmit)="saveOverview()" class="space-y-4 pt-2 border-t border-slate-100">
                <div class="grid grid-cols-1 sm:grid-cols-2 gap-3">
                  <div class="sm:col-span-2">
                    <label for="editMatterTitle" class="block text-xs font-medium text-slate-700">
                      Title *
                    </label>
                    <input
                      id="editMatterTitle"
                      name="editMatterTitle"
                      type="text"
                      required
                      [(ngModel)]="editTitle"
                      class="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
                    />
                  </div>

                  <div>
                    <label for="editMatterStatus" class="block text-xs font-medium text-slate-700">
                      Status
                    </label>
                    <select
                      id="editMatterStatus"
                      name="editMatterStatus"
                      [(ngModel)]="editStatus"
                      class="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
                    >
                      <option value="Open">Open</option>
                      <option value="OnHold">On Hold</option>
                      <option value="Closed">Closed</option>
                    </select>
                  </div>

                  <div>
                    <label for="editMatterArrangement" class="block text-xs font-medium text-slate-700">
                      Billing Arrangement
                    </label>
                    <select
                      id="editMatterArrangement"
                      name="editMatterArrangement"
                      [(ngModel)]="editBillingArrangement"
                      class="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
                    >
                      <option value="Hourly">Hourly</option>
                      <option value="FlatFee">Flat Fee</option>
                      <option value="Retainer">Retainer (Operating)</option>
                    </select>
                  </div>

                  <div>
                    <label for="editMatterArea" class="block text-xs font-medium text-slate-700">
                      Practice Area
                    </label>
                    <select
                      id="editMatterArea"
                      name="editMatterArea"
                      [(ngModel)]="editPracticeAreaId"
                      class="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
                    >
                      <option value="">Unassigned</option>
                      @for (area of practiceAreas(); track area.id) {
                        <option [value]="area.id">{{ area.name }}</option>
                      }
                    </select>
                  </div>

                  @if (editBillingArrangement === 'FlatFee') {
                    <div>
                      <label for="editFlatFee" class="block text-xs font-medium text-slate-700">
                        Flat Fee Amount
                      </label>
                      <input
                        id="editFlatFee"
                        name="editFlatFee"
                        type="number"
                        min="0"
                        step="0.01"
                        [(ngModel)]="editFlatFeeAmount"
                        class="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
                      />
                    </div>
                  }

                  @if (editBillingArrangement === 'Retainer') {
                    <div>
                      <label for="editRetainer" class="block text-xs font-medium text-slate-700">
                        Retainer Target
                      </label>
                      <input
                        id="editRetainer"
                        name="editRetainer"
                        type="number"
                        min="0"
                        step="0.01"
                        [(ngModel)]="editRetainerTarget"
                        class="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
                      />
                    </div>
                  }

                  <div class="sm:col-span-2">
                    <label for="editMatterDesc" class="block text-xs font-medium text-slate-700">
                      Description
                    </label>
                    <textarea
                      id="editMatterDesc"
                      name="editMatterDesc"
                      rows="3"
                      [(ngModel)]="editDescription"
                      class="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
                    ></textarea>
                  </div>
                </div>

                <div class="flex justify-end">
                  <button
                    type="submit"
                    [disabled]="saving()"
                    class="px-4 py-2 rounded-lg text-xs font-semibold text-white cursor-pointer disabled:opacity-60"
                    [style.background-color]="auth.firmAccentColor()"
                  >
                    {{ saving() ? 'Saving…' : 'Save Changes' }}
                  </button>
                </div>
              </form>
            } @else {
              <dl class="grid grid-cols-1 sm:grid-cols-2 gap-4 text-sm">
                <div>
                  <dt class="text-xs font-medium text-slate-500">Opened Date</dt>
                  <dd class="mt-0.5 text-slate-800">{{ m.openedDate }}</dd>
                </div>
                <div>
                  <dt class="text-xs font-medium text-slate-500">Closed Date</dt>
                  <dd class="mt-0.5 text-slate-800">{{ m.closedDate || '—' }}</dd>
                </div>
                <div>
                  <dt class="text-xs font-medium text-slate-500">Responsible Attorney</dt>
                  <dd class="mt-0.5 text-slate-800">{{ m.responsibleAttorneyName || 'Unassigned' }}</dd>
                </div>
                <div>
                  <dt class="text-xs font-medium text-slate-500">Billing Arrangement</dt>
                  <dd class="mt-0.5 text-slate-800">
                    {{ m.billingArrangement }}
                    @if (m.flatFeeAmount !== null) {
                      <span>
                        · {{ m.flatFeeAmount | currency: currencyCode() : 'symbol' : '1.2-2' }}
                      </span>
                    }
                    @if (m.retainerTarget !== null) {
                      <span>
                        · Target {{ m.retainerTarget | currency: currencyCode() : 'symbol' : '1.2-2' }}
                      </span>
                    }
                  </dd>
                </div>
                <div class="sm:col-span-2">
                  <dt class="text-xs font-medium text-slate-500">Description</dt>
                  <dd class="mt-0.5 text-slate-800 whitespace-pre-line">{{ m.description || '—' }}</dd>
                </div>
              </dl>

              @if (m.billingArrangement === 'Retainer') {
                <p class="text-[11px] text-amber-800 bg-amber-50 border border-amber-200 rounded-lg px-3 py-2">
                  Operating billing only: LexBill v1 does not provide an IOLTA / client trust ledger.
                </p>
              }
            }
          </section>
        }

        <!-- PARTIES TAB -->
        @if (activeTab() === 'parties') {
          <section class="bg-white border border-slate-200 rounded-2xl p-5 space-y-4">
            <h2 class="text-base font-semibold text-slate-900">Matter Parties</h2>

            @if (m.parties.length === 0) {
              <p class="text-xs text-slate-500">
                No parties linked yet. Add opposing parties, opposing counsel, or witnesses so conflict checks detect them.
              </p>
            } @else {
              <ul class="divide-y divide-slate-100" aria-label="Matter parties list">
                @for (party of m.parties; track party.id) {
                  <li class="py-3 flex flex-col sm:flex-row sm:items-center sm:justify-between gap-2">
                    <div class="min-w-0 space-y-0.5">
                      <div class="flex items-center gap-2 flex-wrap">
                        <span class="text-sm font-semibold text-slate-900">{{ party.name }}</span>
                        <span
                          class="px-2 py-0.5 rounded-full text-[11px] font-semibold"
                          [class.bg-red-100]="party.role === 'OpposingParty'"
                          [class.text-red-800]="party.role === 'OpposingParty'"
                          [class.bg-slate-100]="party.role !== 'OpposingParty'"
                          [class.text-slate-700]="party.role !== 'OpposingParty'"
                        >
                          {{ party.role }}
                        </span>
                      </div>
                      @if (party.notes) {
                        <p class="text-xs text-slate-500">{{ party.notes }}</p>
                      }
                    </div>

                    <div class="flex items-center gap-2 shrink-0">
                      @if (party.contactId) {
                        <a
                          [routerLink]="['/app/contacts', party.contactId]"
                          class="text-xs font-medium text-slate-600 hover:text-slate-900"
                        >
                          Contact
                        </a>
                      }
                      @if (auth.canManageLegalOps()) {
                        <button
                          type="button"
                          (click)="deleteParty(party.id)"
                          class="px-2.5 py-1 rounded-lg text-xs font-medium border border-red-200 text-red-600 hover:bg-red-50 cursor-pointer"
                        >
                          Remove
                        </button>
                      }
                    </div>
                  </li>
                }
              </ul>
            }

            @if (auth.canManageLegalOps()) {
              <form (ngSubmit)="addParty()" class="pt-4 border-t border-slate-100 space-y-3">
                <h3 class="text-xs font-semibold uppercase tracking-wide text-slate-600">
                  Add Party
                </h3>
                <div class="grid grid-cols-1 sm:grid-cols-2 gap-3">
                  <div>
                    <label for="partyContact" class="block text-xs font-medium text-slate-700">
                      Link Existing Contact (optional)
                    </label>
                    <select
                      id="partyContact"
                      name="partyContact"
                      [(ngModel)]="newPartyContactId"
                      (ngModelChange)="onPartyContactSelected($event)"
                      class="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
                    >
                      <option value="">None (enter name manually)</option>
                      @for (contact of contacts(); track contact.id) {
                        <option [value]="contact.id">{{ contact.displayName }}</option>
                      }
                    </select>
                  </div>

                  <div>
                    <label for="partyRole" class="block text-xs font-medium text-slate-700">
                      Party Role *
                    </label>
                    <select
                      id="partyRole"
                      name="partyRole"
                      [(ngModel)]="newPartyRole"
                      class="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
                    >
                      <option value="OpposingParty">OpposingParty</option>
                      <option value="OpposingCounsel">OpposingCounsel</option>
                      <option value="Client">Client</option>
                      <option value="Witness">Witness</option>
                      <option value="Other">Other</option>
                    </select>
                  </div>

                  <div>
                    <label for="partyName" class="block text-xs font-medium text-slate-700">
                      Party Name *
                    </label>
                    <input
                      id="partyName"
                      name="partyName"
                      type="text"
                      required
                      [(ngModel)]="newPartyName"
                      placeholder="Horizon Holdings LLC"
                      class="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
                    />
                  </div>

                  <div>
                    <label for="partyNotes" class="block text-xs font-medium text-slate-700">
                      Notes
                    </label>
                    <input
                      id="partyNotes"
                      name="partyNotes"
                      type="text"
                      [(ngModel)]="newPartyNotes"
                      placeholder="Opposing defendant or witness details"
                      class="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
                    />
                  </div>
                </div>

                <div class="flex justify-end">
                  <button
                    type="submit"
                    [disabled]="saving()"
                    class="px-4 py-2 rounded-lg text-xs font-semibold text-white cursor-pointer disabled:opacity-60"
                    [style.background-color]="auth.firmAccentColor()"
                  >
                    {{ saving() ? 'Adding…' : 'Add Party' }}
                  </button>
                </div>
              </form>
            }
          </section>
        }

        <!-- TIME TAB -->
        @if (activeTab() === 'time') {
          <section class="bg-white border border-slate-200 rounded-2xl p-5 space-y-3">
            <div class="flex items-center justify-between gap-2">
              <h2 class="text-base font-semibold text-slate-900">Time Entries</h2>
              <a
                routerLink="/app/time"
                [queryParams]="{ matterId: m.id }"
                class="px-3 py-1.5 rounded-lg text-xs font-semibold text-white"
                [style.background-color]="auth.firmAccentColor()"
              >
                + Log Time
              </a>
            </div>
            <p class="text-sm text-slate-600">
              Start a live timer or record billable hours for <span class="font-mono">{{ m.code }}</span> on the Log Time screen.
            </p>
          </section>
        }

        <!-- EXPENSES TAB -->
        @if (activeTab() === 'expenses') {
          <section class="bg-white border border-slate-200 rounded-2xl p-5 space-y-3">
            <div class="flex items-center justify-between gap-2">
              <h2 class="text-base font-semibold text-slate-900">Expenses &amp; Receipts</h2>
              <a
                routerLink="/app/expenses"
                [queryParams]="{ matterId: m.id }"
                class="px-3 py-1.5 rounded-lg text-xs font-semibold text-white"
                [style.background-color]="auth.firmAccentColor()"
              >
                + Log Expense
              </a>
            </div>
            <p class="text-sm text-slate-600">
              Log billable disbursements and capture receipt photos for <span class="font-mono">{{ m.code }}</span> on the Expenses screen.
            </p>
          </section>
        }

        <!-- INVOICES TAB -->
        @if (activeTab() === 'invoices') {
          <section class="bg-white border border-slate-200 rounded-2xl p-5 space-y-3">
            <div class="flex flex-wrap items-center justify-between gap-2">
              <h2 class="text-base font-semibold text-slate-900">Invoices</h2>
              <div class="flex items-center gap-2">
                <a
                  routerLink="/app/invoices"
                  [queryParams]="{ matterId: m.id }"
                  class="px-3 py-1.5 rounded-lg text-xs font-semibold border border-slate-300 text-slate-700 hover:bg-slate-50"
                >
                  View Matter Invoices
                </a>
                @if (auth.canManageBilling()) {
                  <a
                    routerLink="/app/invoices/new"
                    [queryParams]="{ matterId: m.id }"
                    class="px-3 py-1.5 rounded-lg text-xs font-semibold text-white"
                    [style.background-color]="auth.firmAccentColor()"
                  >
                    + New Draft Invoice
                  </a>
                }
              </div>
            </div>
            <p class="text-sm text-slate-600">
              Create draft invoices from unbilled time &amp; expenses or manage finalized invoices for <span class="font-mono">{{ m.code }}</span>.
            </p>
          </section>
        }
      }
    </div>
  `,
})
export class MatterDetailComponent implements OnInit {
  readonly auth = inject(AuthService);
  private readonly route = inject(ActivatedRoute);
  private readonly mattersService = inject(MattersService);
  private readonly contactsService = inject(ContactsService);

  readonly tabs: { id: MatterTab; label: string }[] = [
    { id: 'overview', label: 'Overview' },
    { id: 'parties', label: 'Parties' },
    { id: 'time', label: 'Time' },
    { id: 'expenses', label: 'Expenses' },
    { id: 'invoices', label: 'Invoices' },
  ];

  readonly matter = signal<MatterDetailDto | null>(null);
  readonly contacts = signal<ContactDto[]>([]);
  readonly practiceAreas = signal<PracticeAreaDto[]>([]);
  readonly activeTab = signal<MatterTab>('overview');
  readonly editingOverview = signal(false);
  readonly loading = signal(false);
  readonly saving = signal(false);
  readonly feedback = signal<string | null>(null);
  readonly errorMessage = signal<string | null>(null);

  readonly currencyCode = computed(() => this.auth.user()?.firm.currencyCode ?? 'USD');

  editTitle = '';
  editStatus: MatterStatus = 'Open';
  editBillingArrangement: BillingArrangement = 'Hourly';
  editPracticeAreaId = '';
  editFlatFeeAmount: number | null = null;
  editRetainerTarget: number | null = null;
  editDescription = '';

  newPartyContactId = '';
  newPartyName = '';
  newPartyRole: MatterPartyRole = 'OpposingParty';
  newPartyNotes = '';

  async ngOnInit(): Promise<void> {
    const id = this.route.snapshot.paramMap.get('id');
    if (!id) {
      this.errorMessage.set('Missing matter ID.');
      return;
    }

    this.loading.set(true);
    this.errorMessage.set(null);
    try {
      const [matter, contactsPage, areas] = await Promise.all([
        this.mattersService.get(id),
        this.contactsService.list({ pageSize: 100 }),
        this.mattersService.listPracticeAreas(),
      ]);
      this.setMatter(matter);
      this.contacts.set(contactsPage.items);
      this.practiceAreas.set(areas.filter((a) => a.isActive));
    } catch (err) {
      this.errorMessage.set(parseApiError(err).message);
    } finally {
      this.loading.set(false);
    }
  }

  onPartyContactSelected(contactId: string): void {
    if (!contactId) return;
    const contact = this.contacts().find((c) => c.id === contactId);
    if (contact) {
      this.newPartyName = contact.displayName;
    }
  }

  async saveOverview(): Promise<void> {
    const current = this.matter();
    if (!current || !this.editTitle.trim()) return;

    this.saving.set(true);
    this.errorMessage.set(null);
    this.feedback.set(null);
    try {
      const updated = await this.mattersService.update(current.id, {
        title: this.editTitle.trim(),
        description: this.editDescription.trim() || null,
        clientContactId: current.clientContactId,
        responsibleAttorneyId: current.responsibleAttorneyId,
        practiceAreaId: this.editPracticeAreaId || null,
        status: this.editStatus,
        billingArrangement: this.editBillingArrangement,
        flatFeeAmount:
          this.editBillingArrangement === 'FlatFee' && this.editFlatFeeAmount !== null
            ? Number(this.editFlatFeeAmount)
            : null,
        retainerTarget:
          this.editBillingArrangement === 'Retainer' && this.editRetainerTarget !== null
            ? Number(this.editRetainerTarget)
            : null,
        openedDate: current.openedDate,
        closedDate: current.closedDate,
      });
      this.setMatter(updated);
      this.editingOverview.set(false);
      this.feedback.set('Matter updated.');
    } catch (err) {
      this.errorMessage.set(parseApiError(err).message);
    } finally {
      this.saving.set(false);
    }
  }

  async addParty(): Promise<void> {
    const current = this.matter();
    if (!current || !this.newPartyName.trim()) return;

    this.saving.set(true);
    this.errorMessage.set(null);
    this.feedback.set(null);
    try {
      const created = await this.mattersService.createParty(current.id, {
        contactId: this.newPartyContactId || null,
        name: this.newPartyName.trim(),
        role: this.newPartyRole,
        notes: this.newPartyNotes.trim() || null,
      });
      this.matter.update((m) => (m ? { ...m, parties: [...m.parties, created] } : m));
      this.newPartyContactId = '';
      this.newPartyName = '';
      this.newPartyNotes = '';
      this.feedback.set(`Added party "${created.name}".`);
    } catch (err) {
      this.errorMessage.set(parseApiError(err).message);
    } finally {
      this.saving.set(false);
    }
  }

  async deleteParty(partyId: string): Promise<void> {
    const current = this.matter();
    if (!current) return;

    this.errorMessage.set(null);
    this.feedback.set(null);
    try {
      await this.mattersService.deleteParty(current.id, partyId);
      this.matter.update((m) =>
        m ? { ...m, parties: m.parties.filter((p) => p.id !== partyId) } : m,
      );
      this.feedback.set('Removed party.');
    } catch (err) {
      this.errorMessage.set(parseApiError(err).message);
    }
  }

  private setMatter(matter: MatterDetailDto): void {
    this.matter.set(matter);
    this.editTitle = matter.title;
    this.editStatus = matter.status;
    this.editBillingArrangement = matter.billingArrangement;
    this.editPracticeAreaId = matter.practiceAreaId ?? '';
    this.editFlatFeeAmount = matter.flatFeeAmount;
    this.editRetainerTarget = matter.retainerTarget;
    this.editDescription = matter.description ?? '';
  }
}
