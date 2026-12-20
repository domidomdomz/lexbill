import { CommonModule } from '@angular/common';
import { Component, inject, OnInit, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { AuthService } from '../../core/auth/auth.service';
import { parseApiError } from '../../core/http/api-error';
import { AuditEntryDto, AuditService } from './audit.service';

@Component({
  selector: 'app-audit-log',
  standalone: true,
  imports: [CommonModule, FormsModule],
  template: `
    <div class="space-y-5">
      <div class="flex flex-col gap-2 sm:flex-row sm:items-center sm:justify-between">
        <div>
          <h1 class="text-xl font-bold text-slate-900">Audit Log</h1>
          <p class="text-sm text-slate-600">
            Append-only trail of key firm, billing, matter, payment, and conflict check activity.
          </p>
        </div>
        @if (auth.isAdmin()) {
          <button
            type="button"
            (click)="load()"
            [disabled]="loading()"
            class="self-start sm:self-auto px-3.5 py-2 rounded-lg text-sm font-medium border border-slate-200 bg-white text-slate-700 hover:bg-slate-50 cursor-pointer disabled:opacity-60"
          >
            {{ loading() ? 'Refreshing…' : 'Refresh' }}
          </button>
        }
      </div>

      @if (!auth.isAdmin()) {
        <div
          class="rounded-xl border border-amber-200 bg-amber-50 p-5 text-sm text-amber-900"
          role="alert"
        >
          <p class="font-semibold">Administrator access required</p>
          <p class="mt-1 text-amber-800">
            Audit Log is restricted to FirmAdmin users. Contact your firm administrator if you need
            access to audit records.
          </p>
        </div>
      } @else {
        <!-- Filters -->
        <form
          (ngSubmit)="applyFilters()"
          class="bg-white rounded-xl border border-slate-200 p-4 space-y-3"
        >
          <div class="grid grid-cols-1 gap-3 sm:grid-cols-2 lg:grid-cols-4">
            <div>
              <label for="audit-q" class="block text-xs font-medium text-slate-600 mb-1">
                Search
              </label>
              <input
                id="audit-q"
                name="q"
                type="search"
                [(ngModel)]="q"
                placeholder="Actor, action, metadata…"
                class="w-full rounded-lg border border-slate-300 px-3 py-2 text-sm focus:outline-none focus:ring-2 focus:ring-slate-400"
              />
            </div>

            <div>
              <label for="audit-entity-type" class="block text-xs font-medium text-slate-600 mb-1">
                Entity Type
              </label>
              <select
                id="audit-entity-type"
                name="entityType"
                [(ngModel)]="entityType"
                class="w-full rounded-lg border border-slate-300 px-3 py-2 text-sm bg-white focus:outline-none focus:ring-2 focus:ring-slate-400"
              >
                <option value="">All entities</option>
                @for (type of entityTypes; track type) {
                  <option [value]="type">{{ type }}</option>
                }
              </select>
            </div>

            <div>
              <label for="audit-action" class="block text-xs font-medium text-slate-600 mb-1">
                Action
              </label>
              <input
                id="audit-action"
                name="action"
                type="text"
                [(ngModel)]="action"
                placeholder="e.g. invoice.finalized"
                class="w-full rounded-lg border border-slate-300 px-3 py-2 text-sm focus:outline-none focus:ring-2 focus:ring-slate-400"
              />
            </div>

            <div class="grid grid-cols-2 gap-2">
              <div>
                <label for="audit-from" class="block text-xs font-medium text-slate-600 mb-1">
                  From
                </label>
                <input
                  id="audit-from"
                  name="fromDate"
                  type="date"
                  [(ngModel)]="fromDate"
                  class="w-full rounded-lg border border-slate-300 px-2 py-2 text-sm focus:outline-none focus:ring-2 focus:ring-slate-400"
                />
              </div>
              <div>
                <label for="audit-to" class="block text-xs font-medium text-slate-600 mb-1">
                  To
                </label>
                <input
                  id="audit-to"
                  name="toDate"
                  type="date"
                  [(ngModel)]="toDate"
                  class="w-full rounded-lg border border-slate-300 px-2 py-2 text-sm focus:outline-none focus:ring-2 focus:ring-slate-400"
                />
              </div>
            </div>
          </div>

          <div class="flex flex-wrap items-center justify-between gap-2 pt-1">
            <p class="text-xs text-slate-500">
              Showing {{ entries().length }} of {{ totalCount() }}
              {{ totalCount() === 1 ? 'entry' : 'entries' }}
            </p>
            <div class="flex items-center gap-2">
              <button
                type="button"
                (click)="resetFilters()"
                class="px-3 py-1.5 rounded-lg text-xs font-medium border border-slate-200 text-slate-700 hover:bg-slate-50 cursor-pointer"
              >
                Reset
              </button>
              <button
                type="submit"
                class="px-3.5 py-1.5 rounded-lg text-xs font-semibold text-white cursor-pointer"
                [style.background-color]="auth.firmAccentColor()"
              >
                Apply Filters
              </button>
            </div>
          </div>
        </form>

        @if (error()) {
          <div
            class="rounded-xl border border-red-200 bg-red-50 px-4 py-3 text-sm text-red-700"
            role="alert"
          >
            {{ error() }}
          </div>
        }

        @if (loading() && entries().length === 0) {
          <div class="bg-white rounded-xl border border-slate-200 p-8 text-center text-sm text-slate-500">
            Loading audit entries…
          </div>
        } @else if (entries().length === 0) {
          <div class="bg-white rounded-xl border border-slate-200 p-8 text-center text-sm text-slate-500">
            No audit entries match the current filters.
          </div>
        } @else {
          <!-- Mobile Card List -->
          <div class="space-y-3 lg:hidden">
            @for (entry of entries(); track entry.id) {
              <article class="bg-white rounded-xl border border-slate-200 p-4 space-y-2.5">
                <div class="flex items-start justify-between gap-2">
                  <span
                    class="inline-flex items-center px-2 py-0.5 rounded-md text-xs font-semibold bg-slate-100 text-slate-800 font-mono"
                  >
                    {{ entry.action }}
                  </span>
                  <time class="text-[11px] text-slate-500 shrink-0">
                    {{ entry.occurredAt | date: 'MMM d, y, h:mm a' }}
                  </time>
                </div>

                <div class="flex flex-wrap items-center gap-2 text-xs text-slate-600">
                  <span class="font-medium text-slate-800">
                    {{ entry.actorName || entry.actorEmail || 'System' }}
                  </span>
                  @if (entry.actorRole) {
                    <span class="px-1.5 py-0.5 rounded bg-indigo-50 text-indigo-700 font-medium">
                      {{ entry.actorRole }}
                    </span>
                  }
                  <span class="text-slate-400">·</span>
                  <span>{{ entry.entityType }}</span>
                  @if (entry.entityId) {
                    <span class="font-mono text-[11px] text-slate-400">
                      {{ shortId(entry.entityId) }}
                    </span>
                  }
                </div>

                @if (entry.metadataJson) {
                  <button
                    type="button"
                    (click)="toggleExpanded(entry.id)"
                    class="text-xs font-medium text-slate-600 hover:text-slate-900 underline cursor-pointer"
                  >
                    {{ isExpanded(entry.id) ? 'Hide details' : 'View details' }}
                  </button>
                  @if (isExpanded(entry.id)) {
                    <pre
                      class="mt-1 p-2.5 rounded-lg bg-slate-900 text-slate-100 text-[11px] overflow-x-auto font-mono"
                    >{{ formatMetadata(entry.metadataJson) }}</pre>
                  }
                }
              </article>
            }
          </div>

          <!-- Desktop Table -->
          <div class="hidden lg:block bg-white rounded-xl border border-slate-200 overflow-hidden">
            <table class="w-full text-left border-collapse">
              <thead>
                <tr class="border-b border-slate-200 bg-slate-50 text-xs font-semibold text-slate-600 uppercase tracking-wide">
                  <th class="px-4 py-3">Timestamp</th>
                  <th class="px-4 py-3">Actor</th>
                  <th class="px-4 py-3">Action</th>
                  <th class="px-4 py-3">Entity</th>
                  <th class="px-4 py-3">Details</th>
                </tr>
              </thead>
              <tbody class="divide-y divide-slate-100 text-sm">
                @for (entry of entries(); track entry.id) {
                  <tr class="hover:bg-slate-50/60 align-top">
                    <td class="px-4 py-3 text-xs text-slate-600 whitespace-nowrap">
                      {{ entry.occurredAt | date: 'MMM d, y, h:mm:ss a' }}
                    </td>
                    <td class="px-4 py-3">
                      <div class="font-medium text-slate-900 text-xs">
                        {{ entry.actorName || entry.actorEmail || 'System' }}
                      </div>
                      @if (entry.actorRole) {
                        <span class="inline-block mt-0.5 px-1.5 py-0.5 rounded text-[11px] bg-indigo-50 text-indigo-700 font-medium">
                          {{ entry.actorRole }}
                        </span>
                      }
                    </td>
                    <td class="px-4 py-3">
                      <span class="inline-flex items-center px-2 py-0.5 rounded-md text-xs font-semibold bg-slate-100 text-slate-800 font-mono">
                        {{ entry.action }}
                      </span>
                    </td>
                    <td class="px-4 py-3 text-xs text-slate-700">
                      <div class="font-medium">{{ entry.entityType }}</div>
                      @if (entry.entityId) {
                        <div class="font-mono text-[11px] text-slate-400">
                          {{ shortId(entry.entityId) }}
                        </div>
                      }
                    </td>
                    <td class="px-4 py-3 text-xs">
                      @if (entry.metadataJson) {
                        <button
                          type="button"
                          (click)="toggleExpanded(entry.id)"
                          class="font-medium text-slate-600 hover:text-slate-900 underline cursor-pointer"
                        >
                          {{ isExpanded(entry.id) ? 'Hide JSON' : 'Show JSON' }}
                        </button>
                        @if (isExpanded(entry.id)) {
                          <pre
                            class="mt-2 p-2.5 rounded-lg bg-slate-900 text-slate-100 text-[11px] max-w-md overflow-x-auto font-mono"
                          >{{ formatMetadata(entry.metadataJson) }}</pre>
                        }
                      } @else {
                        <span class="text-slate-400">—</span>
                      }
                    </td>
                  </tr>
                }
              </tbody>
            </table>
          </div>

          <!-- Pagination -->
          @if (totalPages() > 1) {
            <div class="flex items-center justify-between pt-2">
              <button
                type="button"
                (click)="goToPage(page() - 1)"
                [disabled]="page() <= 1 || loading()"
                class="px-3 py-1.5 rounded-lg text-xs font-medium border border-slate-200 bg-white text-slate-700 hover:bg-slate-50 cursor-pointer disabled:opacity-50"
              >
                Previous
              </button>
              <span class="text-xs text-slate-600">
                Page {{ page() }} of {{ totalPages() }}
              </span>
              <button
                type="button"
                (click)="goToPage(page() + 1)"
                [disabled]="page() >= totalPages() || loading()"
                class="px-3 py-1.5 rounded-lg text-xs font-medium border border-slate-200 bg-white text-slate-700 hover:bg-slate-50 cursor-pointer disabled:opacity-50"
              >
                Next
              </button>
            </div>
          }
        }
      }
    </div>
  `,
})
export class AuditLogComponent implements OnInit {
  readonly auth = inject(AuthService);
  private readonly auditService = inject(AuditService);

  readonly entityTypes = [
    'Invoice',
    'Payment',
    'PaymentAllocation',
    'Matter',
    'TimeEntry',
    'Expense',
    'RateCard',
    'Firm',
    'PracticeArea',
    'LeadStage',
    'AppUser',
    'ConflictCheck',
    'Attachment',
  ];

  readonly entries = signal<AuditEntryDto[]>([]);
  readonly loading = signal(false);
  readonly error = signal<string | null>(null);
  readonly page = signal(1);
  readonly pageSize = 25;
  readonly totalCount = signal(0);
  readonly totalPages = signal(0);
  readonly expandedIds = signal<Set<string>>(new Set());

  q = '';
  entityType = '';
  action = '';
  fromDate = '';
  toDate = '';

  ngOnInit(): void {
    if (this.auth.isAdmin()) {
      void this.load();
    }
  }

  async load(): Promise<void> {
    if (!this.auth.isAdmin()) {
      return;
    }

    this.loading.set(true);
    this.error.set(null);

    try {
      const res = await this.auditService.list({
        q: this.q,
        entityType: this.entityType,
        action: this.action,
        from: this.fromDate ? `${this.fromDate}T00:00:00Z` : undefined,
        to: this.toDate ? `${this.toDate}T23:59:59Z` : undefined,
        page: this.page(),
        pageSize: this.pageSize,
      });

      this.entries.set(res.items);
      this.page.set(res.page);
      this.totalCount.set(res.totalCount);
      this.totalPages.set(res.totalPages);
    } catch (err) {
      this.error.set(parseApiError(err).message);
    } finally {
      this.loading.set(false);
    }
  }

  applyFilters(): void {
    this.page.set(1);
    void this.load();
  }

  resetFilters(): void {
    this.q = '';
    this.entityType = '';
    this.action = '';
    this.fromDate = '';
    this.toDate = '';
    this.page.set(1);
    void this.load();
  }

  goToPage(nextPage: number): void {
    if (nextPage < 1 || nextPage > this.totalPages()) {
      return;
    }
    this.page.set(nextPage);
    void this.load();
  }

  toggleExpanded(id: string): void {
    const next = new Set(this.expandedIds());
    if (next.has(id)) {
      next.delete(id);
    } else {
      next.add(id);
    }
    this.expandedIds.set(next);
  }

  isExpanded(id: string): boolean {
    return this.expandedIds().has(id);
  }

  shortId(id: string): string {
    return id.length > 8 ? `${id.slice(0, 8)}…` : id;
  }

  formatMetadata(json: string): string {
    try {
      return JSON.stringify(JSON.parse(json), null, 2);
    } catch {
      return json;
    }
  }
}
