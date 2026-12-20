import { CommonModule } from '@angular/common';
import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { AuthService } from '../../core/auth/auth.service';
import { parseApiError } from '../../core/http/api-error';
import {
  ArAgingReportDto,
  BilledVsCollectedReportDto,
  LeadFunnelReportDto,
  ReportsService,
  WipReportDto,
} from './reports.service';

type ReportTab = 'wip' | 'ar-aging' | 'billed-vs-collected' | 'lead-funnel';

@Component({
  selector: 'app-reports',
  standalone: true,
  imports: [CommonModule, FormsModule, RouterLink],
  template: `
    <section class="space-y-6">
      <header class="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-3">
        <div>
          <div class="flex items-center gap-2 flex-wrap">
            <h1 class="text-2xl font-bold tracking-tight text-slate-900">Financial Reports</h1>
            @if (isScopedToAttorney()) {
              <span
                class="px-2 py-0.5 rounded-full text-xs font-medium bg-indigo-50 text-indigo-700 border border-indigo-200"
              >
                My Matters &amp; Leads
              </span>
            }
          </div>
          <p class="mt-1 text-sm text-slate-600">
            Unbilled WIP, A/R Aging buckets, Billed vs. Collected trends, and Lead Funnel.
          </p>
        </div>
      </header>

      @if (!canViewReports()) {
        <div class="rounded-xl border border-amber-200 bg-amber-50 p-4 text-sm text-amber-800">
          Financial reports are restricted to Firm Admin, Billing, and Attorney roles.
        </div>
      } @else {
        <!-- Tabs -->
        <div class="flex items-center gap-2 overflow-x-auto pb-1 border-b border-slate-200">
          <button
            type="button"
            (click)="selectTab('wip')"
            class="px-3.5 py-2 rounded-t-lg text-sm font-medium whitespace-nowrap cursor-pointer border-b-2 transition-colors"
            [class.border-slate-900]="activeTab() === 'wip'"
            [class.text-slate-900]="activeTab() === 'wip'"
            [class.border-transparent]="activeTab() !== 'wip'"
            [class.text-slate-500]="activeTab() !== 'wip'"
          >
            Unbilled WIP
          </button>
          <button
            type="button"
            (click)="selectTab('ar-aging')"
            class="px-3.5 py-2 rounded-t-lg text-sm font-medium whitespace-nowrap cursor-pointer border-b-2 transition-colors"
            [class.border-slate-900]="activeTab() === 'ar-aging'"
            [class.text-slate-900]="activeTab() === 'ar-aging'"
            [class.border-transparent]="activeTab() !== 'ar-aging'"
            [class.text-slate-500]="activeTab() !== 'ar-aging'"
          >
            A/R Aging
          </button>
          <button
            type="button"
            (click)="selectTab('billed-vs-collected')"
            class="px-3.5 py-2 rounded-t-lg text-sm font-medium whitespace-nowrap cursor-pointer border-b-2 transition-colors"
            [class.border-slate-900]="activeTab() === 'billed-vs-collected'"
            [class.text-slate-900]="activeTab() === 'billed-vs-collected'"
            [class.border-transparent]="activeTab() !== 'billed-vs-collected'"
            [class.text-slate-500]="activeTab() !== 'billed-vs-collected'"
          >
            Billed vs. Collected
          </button>
          <button
            type="button"
            (click)="selectTab('lead-funnel')"
            class="px-3.5 py-2 rounded-t-lg text-sm font-medium whitespace-nowrap cursor-pointer border-b-2 transition-colors"
            [class.border-slate-900]="activeTab() === 'lead-funnel'"
            [class.text-slate-900]="activeTab() === 'lead-funnel'"
            [class.border-transparent]="activeTab() !== 'lead-funnel'"
            [class.text-slate-500]="activeTab() !== 'lead-funnel'"
          >
            Lead Funnel
          </button>
        </div>

        @if (errorMessage()) {
          <div class="rounded-lg border border-red-200 bg-red-50 px-4 py-3 text-sm text-red-700">
            {{ errorMessage() }}
          </div>
        }

        @if (loading()) {
          <div class="bg-white rounded-xl border border-slate-200 p-8 text-center text-sm text-slate-500">
            Loading report…
          </div>
        } @else {
          <!-- WIP Tab -->
          @if (activeTab() === 'wip' && wip(); as w) {
            <div class="space-y-6">
              <div class="grid grid-cols-2 lg:grid-cols-4 gap-4">
                <div class="bg-white rounded-xl border border-slate-200 p-4">
                  <p class="text-xs font-medium text-slate-500 uppercase">Unbilled Hours</p>
                  <p class="mt-1 text-xl font-bold text-slate-900 tabular-nums">{{ w.totalTimeHours | number: '1.2-2' }}h</p>
                </div>
                <div class="bg-white rounded-xl border border-slate-200 p-4">
                  <p class="text-xs font-medium text-slate-500 uppercase">Unbilled Time</p>
                  <p class="mt-1 text-xl font-bold text-slate-900 tabular-nums">
                    {{ w.totalTimeAmount | currency: w.currencyCode : 'symbol' : '1.2-2' }}
                  </p>
                </div>
                <div class="bg-white rounded-xl border border-slate-200 p-4">
                  <p class="text-xs font-medium text-slate-500 uppercase">Unbilled Expenses</p>
                  <p class="mt-1 text-xl font-bold text-slate-900 tabular-nums">
                    {{ w.totalExpenseAmount | currency: w.currencyCode : 'symbol' : '1.2-2' }}
                  </p>
                </div>
                <div class="bg-white rounded-xl border border-slate-200 p-4">
                  <p class="text-xs font-medium text-slate-500 uppercase">Total WIP</p>
                  <p class="mt-1 text-xl font-bold text-indigo-700 tabular-nums">
                    {{ w.grandTotal | currency: w.currencyCode : 'symbol' : '1.2-2' }}
                  </p>
                </div>
              </div>

              <!-- By Matter -->
              <div class="bg-white rounded-xl border border-slate-200 overflow-hidden shadow-xs">
                <div class="px-5 py-3.5 border-b border-slate-200">
                  <h2 class="text-sm font-semibold text-slate-900">WIP by Matter</h2>
                </div>
                @if (w.byMatter.length === 0) {
                  <p class="p-5 text-sm text-slate-500">No unbilled WIP found.</p>
                } @else {
                  <div class="overflow-x-auto">
                    <table class="min-w-full divide-y divide-slate-200 text-sm">
                      <thead class="bg-slate-50 text-left text-xs font-semibold uppercase text-slate-500">
                        <tr>
                          <th class="px-4 py-3">Matter</th>
                          <th class="px-4 py-3">Client</th>
                          <th class="px-4 py-3 text-right">Hours</th>
                          <th class="px-4 py-3 text-right">Time</th>
                          <th class="px-4 py-3 text-right">Expenses</th>
                          <th class="px-4 py-3 text-right">Total WIP</th>
                        </tr>
                      </thead>
                      <tbody class="divide-y divide-slate-100">
                        @for (m of w.byMatter; track m.matterId) {
                          <tr class="hover:bg-slate-50">
                            <td class="px-4 py-3">
                              <a [routerLink]="['/app/matters', m.matterId]" class="font-medium text-slate-900 hover:underline">
                                {{ m.matterCode }} · {{ m.matterTitle }}
                              </a>
                            </td>
                            <td class="px-4 py-3 text-slate-600">{{ m.clientName ?? '—' }}</td>
                            <td class="px-4 py-3 text-right tabular-nums">{{ m.timeHours | number: '1.2-2' }}</td>
                            <td class="px-4 py-3 text-right tabular-nums">{{ m.timeAmount | currency: w.currencyCode : 'symbol' : '1.2-2' }}</td>
                            <td class="px-4 py-3 text-right tabular-nums">{{ m.expenseAmount | currency: w.currencyCode : 'symbol' : '1.2-2' }}</td>
                            <td class="px-4 py-3 text-right font-semibold tabular-nums">{{ m.totalWip | currency: w.currencyCode : 'symbol' : '1.2-2' }}</td>
                          </tr>
                        }
                      </tbody>
                    </table>
                  </div>
                }
              </div>

              <!-- By Attorney -->
              <div class="bg-white rounded-xl border border-slate-200 overflow-hidden shadow-xs">
                <div class="px-5 py-3.5 border-b border-slate-200">
                  <h2 class="text-sm font-semibold text-slate-900">WIP by Attorney / Timekeeper</h2>
                </div>
                @if (w.byAttorney.length === 0) {
                  <p class="p-5 text-sm text-slate-500">No unbilled WIP found.</p>
                } @else {
                  <div class="overflow-x-auto">
                    <table class="min-w-full divide-y divide-slate-200 text-sm">
                      <thead class="bg-slate-50 text-left text-xs font-semibold uppercase text-slate-500">
                        <tr>
                          <th class="px-4 py-3">Timekeeper</th>
                          <th class="px-4 py-3 text-right">Hours</th>
                          <th class="px-4 py-3 text-right">Time</th>
                          <th class="px-4 py-3 text-right">Expenses</th>
                          <th class="px-4 py-3 text-right">Total WIP</th>
                        </tr>
                      </thead>
                      <tbody class="divide-y divide-slate-100">
                        @for (a of w.byAttorney; track a.userId) {
                          <tr class="hover:bg-slate-50">
                            <td class="px-4 py-3 font-medium text-slate-900">{{ a.attorneyName }}</td>
                            <td class="px-4 py-3 text-right tabular-nums">{{ a.timeHours | number: '1.2-2' }}</td>
                            <td class="px-4 py-3 text-right tabular-nums">{{ a.timeAmount | currency: w.currencyCode : 'symbol' : '1.2-2' }}</td>
                            <td class="px-4 py-3 text-right tabular-nums">{{ a.expenseAmount | currency: w.currencyCode : 'symbol' : '1.2-2' }}</td>
                            <td class="px-4 py-3 text-right font-semibold tabular-nums">{{ a.totalWip | currency: w.currencyCode : 'symbol' : '1.2-2' }}</td>
                          </tr>
                        }
                      </tbody>
                    </table>
                  </div>
                }
              </div>
            </div>
          }

          <!-- A/R Aging Tab -->
          @if (activeTab() === 'ar-aging' && aging(); as ar) {
            <div class="space-y-6">
              <div class="flex items-center justify-between flex-wrap gap-3">
                <p class="text-sm text-slate-600">
                  Total Open A/R:
                  <span class="font-bold text-slate-900">
                    {{ ar.summary.total | currency: ar.currencyCode : 'symbol' : '1.2-2' }}
                  </span>
                </p>
                <div class="flex items-center gap-2">
                  <label for="ar-as-of" class="text-xs font-medium text-slate-600">As of:</label>
                  <input
                    id="ar-as-of"
                    type="date"
                    [ngModel]="asOfDate()"
                    (ngModelChange)="onAsOfChange($event)"
                    class="rounded-lg border border-slate-300 px-2.5 py-1.5 text-sm bg-white"
                  />
                </div>
              </div>

              <div class="grid grid-cols-2 sm:grid-cols-3 lg:grid-cols-5 gap-3">
                <div class="bg-white rounded-xl border border-slate-200 p-4">
                  <p class="text-xs font-medium text-slate-500">Current</p>
                  <p class="mt-1 text-lg font-bold text-slate-900 tabular-nums">
                    {{ ar.summary.current | currency: ar.currencyCode : 'symbol' : '1.2-2' }}
                  </p>
                </div>
                <div class="bg-white rounded-xl border border-slate-200 p-4">
                  <p class="text-xs font-medium text-slate-500">1–30 Days</p>
                  <p class="mt-1 text-lg font-bold text-slate-900 tabular-nums">
                    {{ ar.summary.days1To30 | currency: ar.currencyCode : 'symbol' : '1.2-2' }}
                  </p>
                </div>
                <div class="bg-amber-50 rounded-xl border border-amber-200 p-4">
                  <p class="text-xs font-medium text-amber-700">31–60 Days</p>
                  <p class="mt-1 text-lg font-bold text-amber-900 tabular-nums">
                    {{ ar.summary.days31To60 | currency: ar.currencyCode : 'symbol' : '1.2-2' }}
                  </p>
                </div>
                <div class="bg-orange-50 rounded-xl border border-orange-200 p-4">
                  <p class="text-xs font-medium text-orange-700">61–90 Days</p>
                  <p class="mt-1 text-lg font-bold text-orange-900 tabular-nums">
                    {{ ar.summary.days61To90 | currency: ar.currencyCode : 'symbol' : '1.2-2' }}
                  </p>
                </div>
                <div class="bg-red-50 rounded-xl border border-red-200 p-4">
                  <p class="text-xs font-medium text-red-700">90+ Days</p>
                  <p class="mt-1 text-lg font-bold text-red-900 tabular-nums">
                    {{ ar.summary.days90Plus | currency: ar.currencyCode : 'symbol' : '1.2-2' }}
                  </p>
                </div>
              </div>

              <div class="bg-white rounded-xl border border-slate-200 overflow-hidden shadow-xs">
                @if (ar.invoices.length === 0) {
                  <p class="p-5 text-sm text-slate-500">No open invoices with balance due.</p>
                } @else {
                  <div class="overflow-x-auto">
                    <table class="min-w-full divide-y divide-slate-200 text-sm">
                      <thead class="bg-slate-50 text-left text-xs font-semibold uppercase text-slate-500">
                        <tr>
                          <th class="px-4 py-3">Invoice</th>
                          <th class="px-4 py-3">Client / Matter</th>
                          <th class="px-4 py-3">Due Date</th>
                          <th class="px-4 py-3">Bucket</th>
                          <th class="px-4 py-3 text-right">Total</th>
                          <th class="px-4 py-3 text-right">Paid</th>
                          <th class="px-4 py-3 text-right">Balance Due</th>
                        </tr>
                      </thead>
                      <tbody class="divide-y divide-slate-100">
                        @for (inv of ar.invoices; track inv.invoiceId) {
                          <tr class="hover:bg-slate-50">
                            <td class="px-4 py-3">
                              <a [routerLink]="['/app/invoices', inv.invoiceId]" class="font-medium text-indigo-700 hover:underline">
                                {{ inv.invoiceNumber ?? 'Invoice' }}
                              </a>
                            </td>
                            <td class="px-4 py-3">
                              <p class="text-slate-900 font-medium">{{ inv.clientName ?? '—' }}</p>
                              <p class="text-xs text-slate-500">{{ inv.matterCode }} · {{ inv.matterTitle }}</p>
                            </td>
                            <td class="px-4 py-3 text-slate-600 tabular-nums">
                              {{ inv.dueDate }}
                              @if (inv.daysPastDue > 0) {
                                <span class="text-xs text-red-600 ml-1">({{ inv.daysPastDue }}d)</span>
                              }
                            </td>
                            <td class="px-4 py-3">
                              <span class="px-2 py-0.5 rounded-full text-xs font-medium bg-slate-100 text-slate-700">
                                {{ formatBucket(inv.bucket) }}
                              </span>
                            </td>
                            <td class="px-4 py-3 text-right tabular-nums">{{ inv.totalAmount | currency: ar.currencyCode : 'symbol' : '1.2-2' }}</td>
                            <td class="px-4 py-3 text-right tabular-nums text-emerald-700">{{ inv.amountPaid | currency: ar.currencyCode : 'symbol' : '1.2-2' }}</td>
                            <td class="px-4 py-3 text-right font-semibold tabular-nums">{{ inv.balanceDue | currency: ar.currencyCode : 'symbol' : '1.2-2' }}</td>
                          </tr>
                        }
                      </tbody>
                    </table>
                  </div>
                }
              </div>
            </div>
          }

          <!-- Billed vs. Collected Tab -->
          @if (activeTab() === 'billed-vs-collected' && billedVsCollected(); as bvc) {
            <div class="space-y-6">
              <div class="flex items-center justify-between flex-wrap gap-3">
                <div class="flex items-center gap-4 text-sm">
                  <span>
                    Billed:
                    <strong class="text-slate-900">{{ bvc.totalBilled | currency: bvc.currencyCode : 'symbol' : '1.2-2' }}</strong>
                  </span>
                  <span>
                    Collected:
                    <strong class="text-emerald-700">{{ bvc.totalCollected | currency: bvc.currencyCode : 'symbol' : '1.2-2' }}</strong>
                  </span>
                  <span>
                    Rate: <strong class="text-slate-900">{{ bvc.collectionRatePercent }}%</strong>
                  </span>
                </div>

                <div class="inline-flex rounded-lg border border-slate-200 bg-white p-0.5 text-xs font-medium">
                  <button
                    type="button"
                    (click)="onMonthsChange(6)"
                    class="px-3 py-1.5 rounded-md cursor-pointer"
                    [class.bg-slate-900]="months() === 6"
                    [class.text-white]="months() === 6"
                  >
                    6 Months
                  </button>
                  <button
                    type="button"
                    (click)="onMonthsChange(12)"
                    class="px-3 py-1.5 rounded-md cursor-pointer"
                    [class.bg-slate-900]="months() === 12"
                    [class.text-white]="months() === 12"
                  >
                    12 Months
                  </button>
                </div>
              </div>

              <div class="bg-white rounded-xl border border-slate-200 overflow-hidden shadow-xs">
                <div class="overflow-x-auto">
                  <table class="min-w-full divide-y divide-slate-200 text-sm">
                    <thead class="bg-slate-50 text-left text-xs font-semibold uppercase text-slate-500">
                      <tr>
                        <th class="px-4 py-3">Month</th>
                        <th class="px-4 py-3 text-right">Billed</th>
                        <th class="px-4 py-3 text-right">Collected</th>
                        <th class="px-4 py-3 text-right">Net Variance</th>
                      </tr>
                    </thead>
                    <tbody class="divide-y divide-slate-100">
                      @for (pt of bvc.series; track pt.monthKey) {
                        <tr class="hover:bg-slate-50">
                          <td class="px-4 py-3 font-medium text-slate-900">{{ pt.label }}</td>
                          <td class="px-4 py-3 text-right tabular-nums">{{ pt.billed | currency: bvc.currencyCode : 'symbol' : '1.2-2' }}</td>
                          <td class="px-4 py-3 text-right tabular-nums text-emerald-700">{{ pt.collected | currency: bvc.currencyCode : 'symbol' : '1.2-2' }}</td>
                          <td class="px-4 py-3 text-right tabular-nums text-slate-600">
                            {{ pt.collected - pt.billed | currency: bvc.currencyCode : 'symbol' : '1.2-2' }}
                          </td>
                        </tr>
                      }
                    </tbody>
                  </table>
                </div>
              </div>
            </div>
          }

          <!-- Lead Funnel Tab -->
          @if (activeTab() === 'lead-funnel' && funnel(); as lf) {
            <div class="space-y-6">
              <div class="grid grid-cols-2 lg:grid-cols-4 gap-4">
                <div class="bg-white rounded-xl border border-slate-200 p-4">
                  <p class="text-xs font-medium text-slate-500 uppercase">Total Leads</p>
                  <p class="mt-1 text-xl font-bold text-slate-900 tabular-nums">{{ lf.totalLeads }}</p>
                </div>
                <div class="bg-white rounded-xl border border-slate-200 p-4">
                  <p class="text-xs font-medium text-slate-500 uppercase">Active Pipeline</p>
                  <p class="mt-1 text-xl font-bold text-indigo-700 tabular-nums">{{ lf.activeLeads }}</p>
                </div>
                <div class="bg-white rounded-xl border border-slate-200 p-4">
                  <p class="text-xs font-medium text-slate-500 uppercase">Won / Lost</p>
                  <p class="mt-1 text-xl font-bold text-slate-900 tabular-nums">
                    <span class="text-emerald-700">{{ lf.wonLeads }}</span> /
                    <span class="text-slate-500">{{ lf.lostLeads }}</span>
                  </p>
                </div>
                <div class="bg-white rounded-xl border border-slate-200 p-4">
                  <p class="text-xs font-medium text-slate-500 uppercase">Est. Pipeline Value</p>
                  <p class="mt-1 text-xl font-bold text-slate-900 tabular-nums">
                    {{ lf.totalEstimatedValue | currency: lf.currencyCode : 'symbol' : '1.2-2' }}
                  </p>
                </div>
              </div>

              <div class="bg-white rounded-xl border border-slate-200 overflow-hidden shadow-xs">
                <div class="overflow-x-auto">
                  <table class="min-w-full divide-y divide-slate-200 text-sm">
                    <thead class="bg-slate-50 text-left text-xs font-semibold uppercase text-slate-500">
                      <tr>
                        <th class="px-4 py-3">Stage</th>
                        <th class="px-4 py-3">Type</th>
                        <th class="px-4 py-3 text-right">Leads</th>
                        <th class="px-4 py-3 text-right">Estimated Value</th>
                      </tr>
                    </thead>
                    <tbody class="divide-y divide-slate-100">
                      @for (s of lf.stages; track s.stageId) {
                        <tr class="hover:bg-slate-50">
                          <td class="px-4 py-3 font-medium text-slate-900">{{ s.stageName }}</td>
                          <td class="px-4 py-3">
                            @if (s.isWon) {
                              <span class="px-2 py-0.5 rounded-full text-xs font-medium bg-emerald-50 text-emerald-700">Won</span>
                            } @else if (s.isLost) {
                              <span class="px-2 py-0.5 rounded-full text-xs font-medium bg-slate-100 text-slate-600">Lost</span>
                            } @else {
                              <span class="px-2 py-0.5 rounded-full text-xs font-medium bg-indigo-50 text-indigo-700">Open</span>
                            }
                          </td>
                          <td class="px-4 py-3 text-right font-semibold tabular-nums">{{ s.leadCount }}</td>
                          <td class="px-4 py-3 text-right tabular-nums">
                            {{ s.estimatedValue | currency: lf.currencyCode : 'symbol' : '1.2-2' }}
                          </td>
                        </tr>
                      }
                    </tbody>
                  </table>
                </div>
              </div>
            </div>
          }
        }
      }
    </section>
  `,
})
export class ReportsComponent implements OnInit {
  readonly auth = inject(AuthService);
  private readonly reportsService = inject(ReportsService);
  private readonly route = inject(ActivatedRoute);

  readonly activeTab = signal<ReportTab>('wip');
  readonly loading = signal(false);
  readonly errorMessage = signal<string | null>(null);
  readonly asOfDate = signal<string>(new Date().toISOString().slice(0, 10));
  readonly months = signal<6 | 12>(6);

  readonly wip = signal<WipReportDto | null>(null);
  readonly aging = signal<ArAgingReportDto | null>(null);
  readonly billedVsCollected = signal<BilledVsCollectedReportDto | null>(null);
  readonly funnel = signal<LeadFunnelReportDto | null>(null);

  readonly canViewReports = computed(() => {
    const role = this.auth.user()?.role;
    return role === 'FirmAdmin' || role === 'Billing' || role === 'Attorney';
  });

  readonly isScopedToAttorney = computed(
    () =>
      this.wip()?.isScopedToAttorney ||
      this.aging()?.isScopedToAttorney ||
      this.billedVsCollected()?.isScopedToAttorney ||
      this.funnel()?.isScopedToAttorney ||
      false,
  );

  ngOnInit(): void {
    const tabParam = this.route.snapshot.queryParamMap.get('tab');
    if (
      tabParam === 'wip' ||
      tabParam === 'ar-aging' ||
      tabParam === 'billed-vs-collected' ||
      tabParam === 'lead-funnel'
    ) {
      this.activeTab.set(tabParam);
    }

    if (this.canViewReports()) {
      void this.loadActiveTab();
    }
  }

  selectTab(tab: ReportTab): void {
    this.activeTab.set(tab);
    void this.loadActiveTab();
  }

  onAsOfChange(date: string): void {
    this.asOfDate.set(date);
    void this.loadActiveTab();
  }

  onMonthsChange(m: 6 | 12): void {
    this.months.set(m);
    void this.loadActiveTab();
  }

  formatBucket(bucket: string): string {
    switch (bucket) {
      case 'Current':
        return 'Current';
      case 'Days1To30':
        return '1–30 Days';
      case 'Days31To60':
        return '31–60 Days';
      case 'Days61To90':
        return '61–90 Days';
      case 'Days90Plus':
        return '90+ Days';
      default:
        return bucket;
    }
  }

  private async loadActiveTab(): Promise<void> {
    this.loading.set(true);
    this.errorMessage.set(null);
    try {
      switch (this.activeTab()) {
        case 'wip':
          this.wip.set(await this.reportsService.getWip());
          break;
        case 'ar-aging':
          this.aging.set(await this.reportsService.getArAging(this.asOfDate()));
          break;
        case 'billed-vs-collected':
          this.billedVsCollected.set(await this.reportsService.getBilledVsCollected(this.months()));
          break;
        case 'lead-funnel':
          this.funnel.set(await this.reportsService.getLeadFunnel());
          break;
      }
    } catch (err) {
      this.errorMessage.set(parseApiError(err).message);
    } finally {
      this.loading.set(false);
    }
  }
}
