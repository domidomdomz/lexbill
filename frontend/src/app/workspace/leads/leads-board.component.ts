import { CurrencyPipe, DatePipe } from '@angular/common';
import { Component, computed, inject, OnInit, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { AuthService } from '../../core/auth/auth.service';
import { parseApiError } from '../../core/http/api-error';
import { ContactDto, ContactsService } from '../contacts/contacts.service';
import { BillingArrangement, MattersService, PracticeAreaDto } from '../matters/matters.service';
import { LeadDetailDto, LeadDto, LeadsService, LeadStageDto } from './leads.service';

@Component({
  selector: 'app-leads-board',
  standalone: true,
  imports: [FormsModule, RouterLink, CurrencyPipe, DatePipe],
  template: `
    <div class="space-y-5">
      <div class="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-3">
        <div>
          <h1 class="text-2xl font-bold text-slate-900">Leads Pipeline</h1>
          <p class="text-sm text-slate-600">
            Track intake opportunities, move stages, log notes, and convert won leads to matters.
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
              {{ showCreateForm() ? 'Close Form' : '+ New Lead' }}
            </button>
          } @else {
            <span class="px-2.5 py-1 rounded-full text-[11px] font-medium bg-slate-100 text-slate-600">
              View-only
            </span>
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

      @if (errorMessage()) {
        <div
          role="alert"
          class="rounded-lg border border-red-200 bg-red-50 px-4 py-2.5 text-sm text-red-700"
        >
          {{ errorMessage() }}
        </div>
      }

      <!-- Create Lead Form -->
      @if (showCreateForm() && auth.canManageLegalOps()) {
        <form
          (ngSubmit)="createLead()"
          class="bg-white border border-slate-200 rounded-2xl p-4 sm:p-5 space-y-4 shadow-sm"
        >
          <h2 class="text-base font-semibold text-slate-900">New Lead</h2>
          <div class="grid grid-cols-1 sm:grid-cols-2 gap-3">
            <div class="sm:col-span-2">
              <label for="leadTitle" class="block text-xs font-medium text-slate-700">
                Lead Title *
              </label>
              <input
                id="leadTitle"
                name="leadTitle"
                type="text"
                required
                [(ngModel)]="newTitle"
                placeholder="Commercial Lease Dispute — Acme Corp"
                class="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
              />
            </div>

            <div>
              <label for="leadStage" class="block text-xs font-medium text-slate-700">Stage *</label>
              <select
                id="leadStage"
                name="leadStage"
                required
                [(ngModel)]="newStageId"
                class="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
              >
                @for (stage of stages(); track stage.id) {
                  <option [value]="stage.id">{{ stage.name }}</option>
                }
              </select>
            </div>

            <div>
              <label for="leadContact" class="block text-xs font-medium text-slate-700">
                Linked Contact
              </label>
              <select
                id="leadContact"
                name="leadContact"
                [(ngModel)]="newContactId"
                class="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
              >
                <option value="">None (link later)</option>
                @for (contact of contacts(); track contact.id) {
                  <option [value]="contact.id">{{ contact.displayName }}</option>
                }
              </select>
            </div>

            <div>
              <label for="leadValue" class="block text-xs font-medium text-slate-700">
                Estimated Value ({{ currencyCode() }})
              </label>
              <input
                id="leadValue"
                name="leadValue"
                type="number"
                min="0"
                step="0.01"
                [(ngModel)]="newEstimatedValue"
                placeholder="15000"
                class="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
              />
            </div>

            <div>
              <label for="leadSource" class="block text-xs font-medium text-slate-700">Source</label>
              <input
                id="leadSource"
                name="leadSource"
                type="text"
                [(ngModel)]="newSource"
                placeholder="Referral, Website, Bar Directory"
                class="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
              />
            </div>

            <div class="sm:col-span-2">
              <label for="leadDesc" class="block text-xs font-medium text-slate-700">Description</label>
              <textarea
                id="leadDesc"
                name="leadDesc"
                rows="2"
                [(ngModel)]="newDescription"
                placeholder="Brief summary of prospective matter and key dates"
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
              {{ saving() ? 'Creating…' : 'Create Lead' }}
            </button>
          </div>
        </form>
      }

      <!-- Mobile-First Stage Menu & Search -->
      <section class="bg-white border border-slate-200 rounded-2xl p-4 space-y-3">
        <form (ngSubmit)="loadLeads()" class="flex gap-2">
          <input
            type="search"
            name="leadSearch"
            [(ngModel)]="searchQuery"
            placeholder="Search leads by title or source…"
            aria-label="Search leads"
            class="flex-1 min-w-0 rounded-lg border border-slate-300 px-3 py-2 text-sm"
          />
          <button
            type="submit"
            class="px-3.5 py-2 rounded-lg text-xs font-semibold text-white shrink-0 cursor-pointer"
            [style.background-color]="auth.firmAccentColor()"
          >
            Filter
          </button>
        </form>

        <div
          class="flex items-center gap-2 overflow-x-auto pb-1"
          role="tablist"
          aria-label="Lead pipeline stages"
        >
          <button
            type="button"
            role="tab"
            [attr.aria-selected]="selectedStageId() === ''"
            (click)="selectStage('')"
            class="px-3 py-1.5 rounded-full text-xs font-medium border whitespace-nowrap shrink-0 cursor-pointer"
            [class.bg-slate-900]="selectedStageId() === ''"
            [class.text-white]="selectedStageId() === ''"
            [class.border-slate-900]="selectedStageId() === ''"
            [class.bg-white]="selectedStageId() !== ''"
            [class.text-slate-600]="selectedStageId() !== ''"
            [class.border-slate-200]="selectedStageId() !== ''"
          >
            All Stages ({{ allLeads().length }})
          </button>

          @for (stage of stages(); track stage.id) {
            <button
              type="button"
              role="tab"
              [attr.aria-selected]="selectedStageId() === stage.id"
              (click)="selectStage(stage.id)"
              class="px-3 py-1.5 rounded-full text-xs font-medium border whitespace-nowrap shrink-0 cursor-pointer"
              [class.bg-slate-900]="selectedStageId() === stage.id"
              [class.text-white]="selectedStageId() === stage.id"
              [class.border-slate-900]="selectedStageId() === stage.id"
              [class.bg-white]="selectedStageId() !== stage.id"
              [class.text-slate-600]="selectedStageId() !== stage.id"
              [class.border-slate-200]="selectedStageId() !== stage.id"
            >
              {{ stage.name }} ({{ stageCount(stage.id) }})
            </button>
          }
        </div>
      </section>

      <!-- Lead Cards -->
      @if (loading()) {
        <div class="bg-white border border-slate-200 rounded-2xl p-6 text-center text-sm text-slate-500">
          Loading leads…
        </div>
      } @else if (visibleLeads().length === 0) {
        <div class="bg-white border border-slate-200 rounded-2xl p-6 text-center space-y-1">
          <p class="text-sm font-medium text-slate-800">No leads in this stage.</p>
          <p class="text-xs text-slate-500">
            Select another stage above or create a new intake lead.
          </p>
        </div>
      } @else {
        <div class="space-y-3" aria-label="Leads list">
          @for (lead of visibleLeads(); track lead.id) {
            <article class="bg-white border border-slate-200 rounded-2xl p-4 space-y-3">
              <div class="flex flex-col sm:flex-row sm:items-start sm:justify-between gap-2">
                <div class="min-w-0 space-y-1">
                  <div class="flex items-center gap-2 flex-wrap">
                    <h2 class="text-sm font-semibold text-slate-900 break-words">
                      {{ lead.title }}
                    </h2>
                    <span
                      class="px-2 py-0.5 rounded-full text-[11px] font-medium"
                      [class.bg-emerald-100]="lead.isWonStage"
                      [class.text-emerald-800]="lead.isWonStage"
                      [class.bg-slate-200]="lead.isLostStage"
                      [class.text-slate-700]="lead.isLostStage"
                      [class.bg-indigo-50]="!lead.isWonStage && !lead.isLostStage"
                      [class.text-indigo-700]="!lead.isWonStage && !lead.isLostStage"
                    >
                      {{ lead.leadStageName }}
                    </span>
                  </div>

                  <div class="flex flex-wrap gap-x-3 gap-y-0.5 text-xs text-slate-500">
                    @if (lead.contactName) {
                      <span>Contact: {{ lead.contactName }}</span>
                    }
                    @if (lead.estimatedValue !== null) {
                      <span class="font-medium text-slate-700">
                        {{ lead.estimatedValue | currency: currencyCode() : 'symbol' : '1.0-2' }}
                      </span>
                    }
                    @if (lead.source) {
                      <span>Source: {{ lead.source }}</span>
                    }
                    <span>{{ lead.noteCount }} {{ lead.noteCount === 1 ? 'note' : 'notes' }}</span>
                  </div>
                </div>

                <!-- Mobile-Friendly Stage Menu Selector -->
                @if (auth.canManageLegalOps()) {
                  <div class="flex items-center gap-2 shrink-0">
                    <label [for]="'stage-' + lead.id" class="sr-only">Move stage</label>
                    <select
                      [id]="'stage-' + lead.id"
                      [ngModel]="lead.leadStageId"
                      (ngModelChange)="moveStage(lead, $event)"
                      class="rounded-lg border border-slate-300 bg-slate-50 px-2.5 py-1.5 text-xs font-medium text-slate-800"
                    >
                      @for (stage of stages(); track stage.id) {
                        <option [value]="stage.id">{{ stage.name }}</option>
                      }
                    </select>
                  </div>
                }
              </div>

              @if (lead.description) {
                <p class="text-xs text-slate-600 line-clamp-2">{{ lead.description }}</p>
              }

              <div class="flex flex-wrap items-center gap-2 pt-2 border-t border-slate-100">
                <button
                  type="button"
                  (click)="toggleLeadDetail(lead.id)"
                  class="px-2.5 py-1.5 rounded-lg text-xs font-medium border border-slate-200 text-slate-700 hover:bg-slate-50 cursor-pointer"
                >
                  {{ expandedLeadId() === lead.id ? 'Hide Notes & Details' : 'Notes & Details' }}
                </button>

                <a
                  [routerLink]="['/app/conflicts']"
                  [queryParams]="{ q: lead.contactName || lead.title }"
                  class="px-2.5 py-1.5 rounded-lg text-xs font-medium border border-slate-200 text-slate-700 hover:bg-slate-50"
                >
                  Conflict Check
                </a>

                @if (auth.canManageLegalOps()) {
                  <button
                    type="button"
                    (click)="openConvertPanel(lead)"
                    class="ml-auto px-3 py-1.5 rounded-lg text-xs font-semibold text-white cursor-pointer"
                    [style.background-color]="auth.firmAccentColor()"
                  >
                    Convert to Matter
                  </button>
                }
              </div>

              <!-- Expanded Notes & Detail Section -->
              @if (expandedLeadId() === lead.id) {
                <div class="pt-3 border-t border-slate-100 space-y-3 bg-slate-50/70 -mx-4 px-4 pb-1 rounded-b-2xl">
                  <h3 class="text-xs font-semibold uppercase tracking-wide text-slate-600">
                    Activity Notes
                  </h3>

                  @if (loadingDetail()) {
                    <p class="text-xs text-slate-500">Loading notes…</p>
                  } @else if (expandedLeadDetail(); as detail) {
                    @if (auth.canManageLegalOps()) {
                      <form (ngSubmit)="addNote(detail.id)" class="flex gap-2">
                        <input
                          type="text"
                          name="newNoteBody"
                          [(ngModel)]="newNoteBody"
                          placeholder="Log a call, intake note, or follow-up…"
                          aria-label="New activity note"
                          class="flex-1 min-w-0 rounded-lg border border-slate-300 bg-white px-3 py-1.5 text-xs"
                        />
                        <button
                          type="submit"
                          [disabled]="saving()"
                          class="px-3 py-1.5 rounded-lg text-xs font-semibold text-white shrink-0 cursor-pointer disabled:opacity-60"
                          [style.background-color]="auth.firmAccentColor()"
                        >
                          Add Note
                        </button>
                      </form>
                    }

                    @if (detail.notes.length === 0) {
                      <p class="text-xs text-slate-500">No activity notes logged yet.</p>
                    } @else {
                      <ul class="space-y-2">
                        @for (note of detail.notes; track note.id) {
                          <li class="bg-white border border-slate-200 rounded-xl p-3 text-xs space-y-1">
                            <div class="flex items-center justify-between gap-2 text-[11px] text-slate-500">
                              <span class="font-medium text-slate-700">{{ note.authorName }}</span>
                              <div class="flex items-center gap-2">
                                <span>{{ note.createdAt | date: 'short' }}</span>
                                @if (auth.canManageLegalOps()) {
                                  <button
                                    type="button"
                                    (click)="deleteNote(detail.id, note.id)"
                                    class="text-red-600 hover:underline cursor-pointer"
                                  >
                                    Delete
                                  </button>
                                }
                              </div>
                            </div>
                            <p class="text-slate-800 whitespace-pre-line">{{ note.body }}</p>
                          </li>
                        }
                      </ul>
                    }
                  }
                </div>
              }

              <!-- Convert to Matter Inline Panel -->
              @if (convertingLeadId() === lead.id && auth.canManageLegalOps()) {
                <form
                  (ngSubmit)="convertLead(lead)"
                  class="pt-3 border-t border-slate-200 space-y-3 bg-slate-50 -mx-4 px-4 pb-2 rounded-b-2xl"
                >
                  <div class="flex items-center justify-between">
                    <h3 class="text-xs font-semibold uppercase tracking-wide text-slate-700">
                      Convert Lead to Matter
                    </h3>
                    <button
                      type="button"
                      (click)="convertingLeadId.set(null)"
                      class="text-xs text-slate-500 hover:text-slate-800 cursor-pointer"
                    >
                      Cancel
                    </button>
                  </div>

                  <div class="grid grid-cols-1 sm:grid-cols-2 gap-3">
                    <div>
                      <label for="convertTitle" class="block text-xs font-medium text-slate-700">
                        Matter Title
                      </label>
                      <input
                        id="convertTitle"
                        name="convertTitle"
                        type="text"
                        required
                        [(ngModel)]="convertTitle"
                        class="mt-1 block w-full rounded-lg border border-slate-300 bg-white px-3 py-1.5 text-xs"
                      />
                    </div>

                    <div>
                      <label for="convertClient" class="block text-xs font-medium text-slate-700">
                        Client Contact *
                      </label>
                      <select
                        id="convertClient"
                        name="convertClient"
                        required
                        [(ngModel)]="convertClientContactId"
                        class="mt-1 block w-full rounded-lg border border-slate-300 bg-white px-3 py-1.5 text-xs"
                      >
                        <option value="">Select client contact…</option>
                        @for (contact of contacts(); track contact.id) {
                          <option [value]="contact.id">{{ contact.displayName }}</option>
                        }
                      </select>
                    </div>

                    <div>
                      <label for="convertArrangement" class="block text-xs font-medium text-slate-700">
                        Billing Arrangement
                      </label>
                      <select
                        id="convertArrangement"
                        name="convertArrangement"
                        [(ngModel)]="convertBillingArrangement"
                        class="mt-1 block w-full rounded-lg border border-slate-300 bg-white px-3 py-1.5 text-xs"
                      >
                        <option value="Hourly">Hourly</option>
                        <option value="FlatFee">Flat Fee</option>
                        <option value="Retainer">Retainer (Operating)</option>
                      </select>
                    </div>

                    <div>
                      <label for="convertPracticeArea" class="block text-xs font-medium text-slate-700">
                        Practice Area
                      </label>
                      <select
                        id="convertPracticeArea"
                        name="convertPracticeArea"
                        [(ngModel)]="convertPracticeAreaId"
                        class="mt-1 block w-full rounded-lg border border-slate-300 bg-white px-3 py-1.5 text-xs"
                      >
                        <option value="">Unassigned</option>
                        @for (area of practiceAreas(); track area.id) {
                          <option [value]="area.id">{{ area.name }}</option>
                        }
                      </select>
                    </div>
                  </div>

                  <div class="flex justify-end">
                    <button
                      type="submit"
                      [disabled]="saving()"
                      class="px-3.5 py-1.5 rounded-lg text-xs font-semibold text-white cursor-pointer disabled:opacity-60"
                      [style.background-color]="auth.firmAccentColor()"
                    >
                      {{ saving() ? 'Converting…' : 'Confirm Conversion' }}
                    </button>
                  </div>
                </form>
              }
            </article>
          }
        </div>
      }
    </div>
  `,
})
export class LeadsBoardComponent implements OnInit {
  readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly leadsService = inject(LeadsService);
  private readonly contactsService = inject(ContactsService);
  private readonly mattersService = inject(MattersService);

  readonly stages = signal<LeadStageDto[]>([]);
  readonly allLeads = signal<LeadDto[]>([]);
  readonly contacts = signal<ContactDto[]>([]);
  readonly practiceAreas = signal<PracticeAreaDto[]>([]);
  readonly selectedStageId = signal<string>('');
  readonly expandedLeadId = signal<string | null>(null);
  readonly expandedLeadDetail = signal<LeadDetailDto | null>(null);
  readonly convertingLeadId = signal<string | null>(null);

  readonly loading = signal(false);
  readonly loadingDetail = signal(false);
  readonly saving = signal(false);
  readonly showCreateForm = signal(false);
  readonly feedback = signal<string | null>(null);
  readonly errorMessage = signal<string | null>(null);

  readonly currencyCode = computed(() => this.auth.user()?.firm.currencyCode ?? 'USD');
  readonly visibleLeads = computed(() => {
    const stageId = this.selectedStageId();
    if (!stageId) {
      return this.allLeads();
    }
    return this.allLeads().filter((lead) => lead.leadStageId === stageId);
  });

  searchQuery = '';
  newTitle = '';
  newStageId = '';
  newContactId = '';
  newEstimatedValue: number | null = null;
  newSource = '';
  newDescription = '';
  newNoteBody = '';

  convertTitle = '';
  convertClientContactId = '';
  convertBillingArrangement: BillingArrangement = 'Hourly';
  convertPracticeAreaId = '';

  async ngOnInit(): Promise<void> {
    await this.loadInitialData();
  }

  stageCount(stageId: string): number {
    return this.allLeads().filter((lead) => lead.leadStageId === stageId).length;
  }

  selectStage(stageId: string): void {
    this.selectedStageId.set(stageId);
  }

  toggleCreateForm(): void {
    this.showCreateForm.update((open) => !open);
    this.errorMessage.set(null);
  }

  async loadInitialData(): Promise<void> {
    this.loading.set(true);
    this.errorMessage.set(null);
    try {
      const [stages, leadsPage, contactsPage, areas] = await Promise.all([
        this.leadsService.listStages(),
        this.leadsService.list({ q: this.searchQuery, pageSize: 100 }),
        this.contactsService.list({ pageSize: 100 }),
        this.mattersService.listPracticeAreas(),
      ]);
      this.stages.set(stages);
      this.allLeads.set(leadsPage.items);
      this.contacts.set(contactsPage.items);
      this.practiceAreas.set(areas.filter((a) => a.isActive));
      if (!this.newStageId && stages.length > 0) {
        this.newStageId = stages[0].id;
      }
    } catch (err) {
      this.errorMessage.set(parseApiError(err).message);
    } finally {
      this.loading.set(false);
    }
  }

  async loadLeads(): Promise<void> {
    this.loading.set(true);
    this.errorMessage.set(null);
    try {
      const leadsPage = await this.leadsService.list({
        q: this.searchQuery,
        pageSize: 100,
      });
      this.allLeads.set(leadsPage.items);
    } catch (err) {
      this.errorMessage.set(parseApiError(err).message);
    } finally {
      this.loading.set(false);
    }
  }

  async createLead(): Promise<void> {
    if (!this.newTitle.trim() || !this.newStageId) return;

    this.saving.set(true);
    this.errorMessage.set(null);
    this.feedback.set(null);
    try {
      const created = await this.leadsService.create({
        title: this.newTitle.trim(),
        leadStageId: this.newStageId,
        contactId: this.newContactId || null,
        assignedAttorneyId: null,
        estimatedValue:
          this.newEstimatedValue !== null && `${this.newEstimatedValue}` !== ''
            ? Number(this.newEstimatedValue)
            : null,
        source: this.newSource.trim() || null,
        description: this.newDescription.trim() || null,
      });
      this.newTitle = '';
      this.newContactId = '';
      this.newEstimatedValue = null;
      this.newSource = '';
      this.newDescription = '';
      this.showCreateForm.set(false);
      this.feedback.set(`Created lead "${created.title}".`);
      await this.loadLeads();
    } catch (err) {
      this.errorMessage.set(parseApiError(err).message);
    } finally {
      this.saving.set(false);
    }
  }

  async moveStage(lead: LeadDto, targetStageId: string): Promise<void> {
    if (lead.leadStageId === targetStageId) return;

    this.errorMessage.set(null);
    this.feedback.set(null);
    try {
      const updated = await this.leadsService.moveStage(lead.id, targetStageId);
      this.allLeads.update((items) =>
        items.map((item) =>
          item.id === lead.id
            ? {
                ...item,
                leadStageId: updated.leadStageId,
                leadStageName: updated.leadStageName,
                isWonStage: updated.isWonStage,
                isLostStage: updated.isLostStage,
                updatedAt: updated.updatedAt,
              }
            : item,
        ),
      );
      if (this.expandedLeadDetail()?.id === lead.id) {
        this.expandedLeadDetail.set(updated);
      }
      this.feedback.set(`Moved "${lead.title}" to ${updated.leadStageName}.`);
    } catch (err) {
      this.errorMessage.set(parseApiError(err).message);
    }
  }

  async toggleLeadDetail(leadId: string): Promise<void> {
    if (this.expandedLeadId() === leadId) {
      this.expandedLeadId.set(null);
      this.expandedLeadDetail.set(null);
      return;
    }

    this.expandedLeadId.set(leadId);
    this.loadingDetail.set(true);
    this.errorMessage.set(null);
    try {
      const detail = await this.leadsService.get(leadId);
      this.expandedLeadDetail.set(detail);
    } catch (err) {
      this.errorMessage.set(parseApiError(err).message);
    } finally {
      this.loadingDetail.set(false);
    }
  }

  async addNote(leadId: string): Promise<void> {
    const body = this.newNoteBody.trim();
    if (!body) return;

    this.saving.set(true);
    this.errorMessage.set(null);
    try {
      const created = await this.leadsService.createNote(leadId, body);
      this.newNoteBody = '';
      this.expandedLeadDetail.update((detail) =>
        detail && detail.id === leadId
          ? { ...detail, notes: [created, ...detail.notes] }
          : detail,
      );
      this.allLeads.update((items) =>
        items.map((item) =>
          item.id === leadId ? { ...item, noteCount: item.noteCount + 1 } : item,
        ),
      );
    } catch (err) {
      this.errorMessage.set(parseApiError(err).message);
    } finally {
      this.saving.set(false);
    }
  }

  async deleteNote(leadId: string, noteId: string): Promise<void> {
    this.errorMessage.set(null);
    try {
      await this.leadsService.deleteNote(leadId, noteId);
      this.expandedLeadDetail.update((detail) =>
        detail && detail.id === leadId
          ? { ...detail, notes: detail.notes.filter((n) => n.id !== noteId) }
          : detail,
      );
      this.allLeads.update((items) =>
        items.map((item) =>
          item.id === leadId ? { ...item, noteCount: Math.max(0, item.noteCount - 1) } : item,
        ),
      );
    } catch (err) {
      this.errorMessage.set(parseApiError(err).message);
    }
  }

  openConvertPanel(lead: LeadDto): void {
    this.convertingLeadId.set(lead.id);
    this.convertTitle = lead.title;
    this.convertClientContactId = lead.contactId ?? '';
    this.convertBillingArrangement = 'Hourly';
    this.convertPracticeAreaId = '';
    this.errorMessage.set(null);
  }

  async convertLead(lead: LeadDto): Promise<void> {
    if (!this.convertClientContactId) {
      this.errorMessage.set('Select a client contact to convert this lead into a matter.');
      return;
    }

    this.saving.set(true);
    this.errorMessage.set(null);
    try {
      const matter = await this.leadsService.convertToMatter(lead.id, {
        title: this.convertTitle.trim() || lead.title,
        clientContactId: this.convertClientContactId,
        billingArrangement: this.convertBillingArrangement,
        practiceAreaId: this.convertPracticeAreaId || null,
      });
      this.convertingLeadId.set(null);
      await this.router.navigate(['/app/matters', matter.id]);
    } catch (err) {
      this.errorMessage.set(parseApiError(err).message);
    } finally {
      this.saving.set(false);
    }
  }
}
