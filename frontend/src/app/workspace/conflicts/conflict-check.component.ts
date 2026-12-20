import { Component, inject, OnInit, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { AuthService } from '../../core/auth/auth.service';
import { parseApiError } from '../../core/http/api-error';
import { ConflictSearchResponse, ConflictsService } from './conflicts.service';

@Component({
  selector: 'app-conflict-check',
  standalone: true,
  imports: [FormsModule, RouterLink],
  template: `
    <div class="space-y-5">
      <div>
        <h1 class="text-2xl font-bold text-slate-900">Conflict Check</h1>
        <p class="text-sm text-slate-600">
          Fuzzy search across firm contacts and matter parties before opening a new matter.
        </p>
      </div>

      <form
        (ngSubmit)="runSearch()"
        class="bg-white border border-slate-200 rounded-2xl p-4 sm:p-5 space-y-3"
      >
        <label for="conflictQuery" class="block text-xs font-medium text-slate-700">
          Person, Organization, or Opposing Party Name
        </label>
        <div class="flex flex-col sm:flex-row gap-2">
          <input
            id="conflictQuery"
            name="conflictQuery"
            type="search"
            [(ngModel)]="query"
            placeholder="e.g., Horizon Holdings or Johnathan Doe"
            class="flex-1 min-w-0 rounded-lg border border-slate-300 px-3 py-2 text-sm"
          />
          <button
            type="submit"
            [disabled]="searching()"
            class="px-4 py-2 rounded-lg text-sm font-semibold text-white shrink-0 cursor-pointer disabled:opacity-60"
            [style.background-color]="auth.firmAccentColor()"
          >
            {{ searching() ? 'Checking…' : 'Run Conflict Check' }}
          </button>
        </div>
        <p class="text-[11px] text-slate-500">
          Uses fuzzy similarity matching (pg_trgm) and logs every check to the firm audit trail.
        </p>
      </form>

      @if (errorMessage()) {
        <div
          role="alert"
          class="rounded-lg border border-red-200 bg-red-50 px-4 py-2.5 text-sm text-red-700"
        >
          {{ errorMessage() }}
        </div>
      }

      @if (result(); as res) {
        <!-- Summary Banner -->
        @if (res.opposingPartyMatchCount > 0) {
          <div
            role="alert"
            class="rounded-2xl border border-red-300 bg-red-50 p-4 space-y-1"
          >
            <p class="text-sm font-bold text-red-800">
              Potential Opposing Party Conflict Detected ({{ res.opposingPartyMatchCount }})
            </p>
            <p class="text-xs text-red-700">
              Found {{ res.totalMatches }} total {{ res.totalMatches === 1 ? 'match' : 'matches' }}
              for "{{ res.query }}", including {{ res.opposingPartyMatchCount }} opposing-party
              {{ res.opposingPartyMatchCount === 1 ? 'record' : 'records' }}. Review before onboarding.
            </p>
          </div>
        } @else if (res.hasPotentialConflict) {
          <div
            role="status"
            class="rounded-2xl border border-amber-300 bg-amber-50 p-4 space-y-1"
          >
            <p class="text-sm font-semibold text-amber-900">
              Potential Matches Found ({{ res.totalMatches }})
            </p>
            <p class="text-xs text-amber-800">
              No opposing-party flags were found for "{{ res.query }}", but related records exist.
            </p>
          </div>
        } @else {
          <div
            role="status"
            class="rounded-2xl border border-emerald-200 bg-emerald-50 p-4 space-y-1"
          >
            <p class="text-sm font-semibold text-emerald-900">No Conflicts Found</p>
            <p class="text-xs text-emerald-800">
              Zero matching contacts or matter parties were found for "{{ res.query }}".
            </p>
          </div>
        }

        <!-- Match Cards -->
        @if (res.matches.length > 0) {
          <ul class="space-y-3" aria-label="Conflict check matches">
            @for (match of res.matches; track match.source + '-' + match.entityId) {
              <li
                class="bg-white rounded-2xl p-4 border"
                [class.border-red-300]="match.isOpposingParty"
                [class.bg-red-50/30]="match.isOpposingParty"
                [class.border-slate-200]="!match.isOpposingParty"
              >
                <div class="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-3">
                  <div class="min-w-0 space-y-1">
                    <div class="flex items-center gap-2 flex-wrap">
                      <span class="text-sm font-semibold text-slate-900">
                        {{ match.displayName }}
                      </span>

                      @if (match.isOpposingParty) {
                        <span class="px-2 py-0.5 rounded-full text-[11px] font-semibold bg-red-100 text-red-800">
                          Opposing Party
                        </span>
                      } @else if (match.partyRole) {
                        <span class="px-2 py-0.5 rounded-full text-[11px] font-medium bg-slate-100 text-slate-700">
                          {{ match.partyRole }}
                        </span>
                      } @else {
                        <span class="px-2 py-0.5 rounded-full text-[11px] font-medium bg-sky-50 text-sky-700">
                          Contact · {{ match.contactType }}
                        </span>
                      }

                      <span class="text-[11px] text-slate-500">
                        {{ similarityPercent(match.similarityScore) }}% match
                      </span>
                    </div>

                    @if (match.source === 'MatterParty' && match.matterCode) {
                      <p class="text-xs text-slate-600">
                        Matter: <span class="font-medium">{{ match.matterCode }}</span> — {{ match.matterTitle }}
                      </p>
                    } @else if (match.email) {
                      <p class="text-xs text-slate-500">{{ match.email }}</p>
                    }
                  </div>

                  <div class="shrink-0">
                    @if (match.source === 'MatterParty' && match.matterId) {
                      <a
                        [routerLink]="['/app/matters', match.matterId]"
                        class="inline-block px-3 py-1.5 rounded-lg text-xs font-semibold border border-slate-300 bg-white text-slate-700 hover:bg-slate-50"
                      >
                        Open Matter
                      </a>
                    } @else if (match.source === 'Contact') {
                      <a
                        [routerLink]="['/app/contacts', match.entityId]"
                        class="inline-block px-3 py-1.5 rounded-lg text-xs font-semibold border border-slate-300 bg-white text-slate-700 hover:bg-slate-50"
                      >
                        Open Contact
                      </a>
                    }
                  </div>
                </div>
              </li>
            }
          </ul>
        }
      }
    </div>
  `,
})
export class ConflictCheckComponent implements OnInit {
  readonly auth = inject(AuthService);
  private readonly route = inject(ActivatedRoute);
  private readonly conflictsService = inject(ConflictsService);

  query = '';
  readonly searching = signal(false);
  readonly errorMessage = signal<string | null>(null);
  readonly result = signal<ConflictSearchResponse | null>(null);

  async ngOnInit(): Promise<void> {
    const initialQuery = this.route.snapshot.queryParamMap.get('q');
    if (initialQuery && initialQuery.trim().length >= 2) {
      this.query = initialQuery.trim();
      await this.runSearch();
    }
  }

  async runSearch(): Promise<void> {
    const trimmed = this.query.trim();
    if (trimmed.length < 2) {
      this.errorMessage.set('Enter at least 2 characters to run a conflict check.');
      return;
    }

    this.searching.set(true);
    this.errorMessage.set(null);
    try {
      const response = await this.conflictsService.search(trimmed);
      this.result.set(response);
    } catch (err) {
      this.errorMessage.set(parseApiError(err).message);
    } finally {
      this.searching.set(false);
    }
  }

  similarityPercent(score: number): number {
    return Math.round(Math.max(0, Math.min(1, score)) * 100);
  }
}
