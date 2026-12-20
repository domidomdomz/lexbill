import { CommonModule } from '@angular/common';
import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { AuthService } from '../../core/auth/auth.service';
import { parseApiError } from '../../core/http/api-error';
import {
  ArAgingReportDto,
  BilledVsCollectedReportDto,
  DashboardKpisDto,
  LeadFunnelReportDto,
  ReportsService,
} from '../reports/reports.service';

@Component({
  selector: 'app-dashboard',
  standalone: true,
  imports: [CommonModule, RouterLink],
  template: `
    <section class="space-y-6">
      <header class="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-3">
        <div>
          <div class="flex items-center gap-2 flex-wrap">
            <h1 class="text-2xl font-bold tracking-tight text-slate-900">Dashboard</h1>
            @if (kpis()?.isScopedToAttorney) {
              <span
                class="px-2 py-0.5 rounded-full text-xs font-medium bg-indigo-50 text-indigo-700 border border-indigo-200"
              >
                My Matters &amp; Leads
              </span>
            }
          </div>
          <p class="mt-1 text-sm text-slate-600">
            {{ auth.user()?.firm?.name ?? 'LexBill' }} financial overview and practice pulse.
          </p>
        </div>

        <div class="flex items-center gap-2 flex-wrap">
          <a
            routerLink="/app/time"
            class="px-3.5 py-2 rounded-lg text-sm font-semibold text-white shadow-xs"
            [style.background-color]="auth.firmAccentColor()"
          >
            + Log Time
          </a>
          @if (canViewReports()) {
            <a
              routerLink="/app/reports"
              class="px-3.5 py-2 rounded-lg text-sm font-medium text-slate-700 bg-white border border-slate-200 hover:bg-slate-50"
            >
              Full Reports
            </a>
          }
        </div>
      </header>

      @if (!canViewReports()) {
        <div class="rounded-xl border border-amber-200 bg-amber-50 p-5 text-sm text-amber-900 space-y-2">
          <p class="font-semibold">Financial KPIs are restricted for Staff accounts.</p>
          <p class="text-amber-800">
            Use the navigation to manage Contacts, Leads, Conflict Checks, and Matters.
          </p>
        </div>
      } @else {
        @if (errorMessage()) {
          <div class="rounded-lg border border-red-200 bg-red-50 px-4 py-3 text-sm text-red-700">
            {{ errorMessage() }}
          </div>
        }

        @if (loading()) {
          <div class="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-5 gap-4">
            @for (n of [1, 2, 3, 4, 5]; track n) {
              <div class="bg-white rounded-xl border border-slate-200 p-4 h-24 animate-pulse"></div>
            }
          </div>
        } @else if (kpis(); as d) {
          <!-- KPI Cards -->
          <div class="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-5 gap-4">
            <a
              routerLink="/app/reports"
              [queryParams]="{ tab: 'wip' }"
              class="bg-white rounded-xl border border-slate-200 p-4 shadow-xs hover:border-slate-300 transition-colors"
            >
              <p class="text-xs font-medium text-slate-500 uppercase tracking-wide">Unbilled WIP</p>
              <p class="mt-2 text-2xl font-bold text-slate-900 tabular-nums">
                {{ d.unbilledWipTotal | currency: d.currencyCode : 'symbol' : '1.2-2' }}
              </p>
            </a>

            <a
              routerLink="/app/reports"
              [queryParams]="{ tab: 'ar-aging' }"
              class="bg-white rounded-xl border border-slate-200 p-4 shadow-xs hover:border-slate-300 transition-colors"
            >
              <p class="text-xs font-medium text-slate-500 uppercase tracking-wide">Outstanding A/R</p>
              <p class="mt-2 text-2xl font-bold text-slate-900 tabular-nums">
                {{ d.outstandingArTotal | currency: d.currencyCode : 'symbol' : '1.2-2' }}
              </p>
            </a>

            <a
              routerLink="/app/reports"
              [queryParams]="{ tab: 'billed-vs-collected' }"
              class="bg-white rounded-xl border border-slate-200 p-4 shadow-xs hover:border-slate-300 transition-colors"
            >
              <p class="text-xs font-medium text-slate-500 uppercase tracking-wide">Collected MTD</p>
              <p class="mt-2 text-2xl font-bold text-emerald-700 tabular-nums">
                {{ d.collectedMtd | currency: d.currencyCode : 'symbol' : '1.2-2' }}
              </p>
            </a>

            <a
              routerLink="/app/matters"
              class="bg-white rounded-xl border border-slate-200 p-4 shadow-xs hover:border-slate-300 transition-colors"
            >
              <p class="text-xs font-medium text-slate-500 uppercase tracking-wide">Active Matters</p>
              <p class="mt-2 text-2xl font-bold text-slate-900 tabular-nums">{{ d.activeMatters }}</p>
            </a>

            <a
              routerLink="/app/leads"
              class="bg-white rounded-xl border border-slate-200 p-4 shadow-xs hover:border-slate-300 transition-colors"
            >
              <p class="text-xs font-medium text-slate-500 uppercase tracking-wide">Active Leads</p>
              <p class="mt-2 text-2xl font-bold text-slate-900 tabular-nums">{{ d.activeLeads }}</p>
            </a>
          </div>

          <!-- Secondary Summary Panels -->
          <div class="grid grid-cols-1 lg:grid-cols-2 gap-6">
            <!-- A/R Aging Snapshot -->
            @if (aging(); as ar) {
              <div class="bg-white rounded-xl border border-slate-200 p-5 shadow-xs space-y-4">
                <div class="flex items-center justify-between">
                  <div>
                    <h2 class="text-base font-semibold text-slate-900">A/R Aging</h2>
                    <p class="text-xs text-slate-500">As of {{ ar.asOfDate }}</p>
                  </div>
                  <a
                    routerLink="/app/reports"
                    [queryParams]="{ tab: 'ar-aging' }"
                    class="text-xs font-medium text-indigo-600 hover:underline"
                  >
                    View details →
                  </a>
                </div>

                <div class="grid grid-cols-2 sm:grid-cols-5 gap-2 text-center">
                  <div class="rounded-lg bg-slate-50 p-2.5 border border-slate-100">
                    <p class="text-[11px] font-medium text-slate-500">Current</p>
                    <p class="mt-1 text-sm font-semibold text-slate-900 tabular-nums">
                      {{ ar.summary.current | currency: ar.currencyCode : 'symbol' : '1.0-0' }}
                    </p>
                  </div>
                  <div class="rounded-lg bg-slate-50 p-2.5 border border-slate-100">
                    <p class="text-[11px] font-medium text-slate-500">1–30d</p>
                    <p class="mt-1 text-sm font-semibold text-slate-900 tabular-nums">
                      {{ ar.summary.days1To30 | currency: ar.currencyCode : 'symbol' : '1.0-0' }}
                    </p>
                  </div>
                  <div class="rounded-lg bg-amber-50 p-2.5 border border-amber-100">
                    <p class="text-[11px] font-medium text-amber-700">31–60d</p>
                    <p class="mt-1 text-sm font-semibold text-amber-900 tabular-nums">
                      {{ ar.summary.days31To60 | currency: ar.currencyCode : 'symbol' : '1.0-0' }}
                    </p>
                  </div>
                  <div class="rounded-lg bg-orange-50 p-2.5 border border-orange-100">
                    <p class="text-[11px] font-medium text-orange-700">61–90d</p>
                    <p class="mt-1 text-sm font-semibold text-orange-900 tabular-nums">
                      {{ ar.summary.days61To90 | currency: ar.currencyCode : 'symbol' : '1.0-0' }}
                    </p>
                  </div>
                  <div class="rounded-lg bg-red-50 p-2.5 border border-red-100">
                    <p class="text-[11px] font-medium text-red-700">90+d</p>
                    <p class="mt-1 text-sm font-semibold text-red-900 tabular-nums">
                      {{ ar.summary.days90Plus | currency: ar.currencyCode : 'symbol' : '1.0-0' }}
                    </p>
                  </div>
                </div>
              </div>
            }

            <!-- Billed vs Collected Snapshot -->
            @if (billedVsCollected(); as bvc) {
              <div class="bg-white rounded-xl border border-slate-200 p-5 shadow-xs space-y-4">
                <div class="flex items-center justify-between">
                  <div>
                    <h2 class="text-base font-semibold text-slate-900">Billed vs. Collected (6M)</h2>
                    <p class="text-xs text-slate-500">
                      Collection rate: <span class="font-semibold text-slate-800">{{ bvc.collectionRatePercent }}%</span>
                    </p>
                  </div>
                  <a
                    routerLink="/app/reports"
                    [queryParams]="{ tab: 'billed-vs-collected' }"
                    class="text-xs font-medium text-indigo-600 hover:underline"
                  >
                    View details →
                  </a>
                </div>

                <div class="space-y-2">
                  @for (pt of bvc.series; track pt.monthKey) {
                    <div class="grid grid-cols-12 items-center gap-2 text-xs">
                      <span class="col-span-3 text-slate-600 font-medium">{{ pt.label }}</span>
                      <div class="col-span-9 space-y-1">
                        <div class="flex items-center gap-2">
                          <div class="flex-1 h-2 bg-slate-100 rounded-full overflow-hidden">
                            <div
                              class="h-full bg-slate-700 rounded-full"
                              [style.width.%]="barWidth(pt.billed)"
                            ></div>
                          </div>
                          <span class="w-20 text-right tabular-nums text-slate-700">
                            {{ pt.billed | currency: bvc.currencyCode : 'symbol' : '1.0-0' }}
                          </span>
                        </div>
                        <div class="flex items-center gap-2">
                          <div class="flex-1 h-2 bg-slate-100 rounded-full overflow-hidden">
                            <div
                              class="h-full bg-emerald-500 rounded-full"
                              [style.width.%]="barWidth(pt.collected)"
                            ></div>
                          </div>
                          <span class="w-20 text-right tabular-nums text-emerald-700">
                            {{ pt.collected | currency: bvc.currencyCode : 'symbol' : '1.0-0' }}
                          </span>
                        </div>
                      </div>
                    </div>
                  }
                </div>
              </div>
            }
          </div>

          <!-- Lead Funnel Snapshot -->
          @if (funnel(); as lf) {
            <div class="bg-white rounded-xl border border-slate-200 p-5 shadow-xs space-y-4">
              <div class="flex items-center justify-between">
                <div>
                  <h2 class="text-base font-semibold text-slate-900">Lead Funnel</h2>
                  <p class="text-xs text-slate-500">
                    {{ lf.totalLeads }} total leads ·
                    {{ lf.totalEstimatedValue | currency: lf.currencyCode : 'symbol' : '1.0-0' }} est. value
                  </p>
                </div>
                <a
                  routerLink="/app/reports"
                  [queryParams]="{ tab: 'lead-funnel' }"
                  class="text-xs font-medium text-indigo-600 hover:underline"
                >
                  View details →
                </a>
              </div>

              <div class="grid grid-cols-2 sm:grid-cols-3 lg:grid-cols-6 gap-3">
                @for (stage of lf.stages; track stage.stageId) {
                  <div class="rounded-lg border border-slate-200 p-3 bg-slate-50">
                    <p class="text-xs font-medium text-slate-600 truncate">{{ stage.stageName }}</p>
                    <p class="mt-1 text-xl font-bold text-slate-900 tabular-nums">{{ stage.leadCount }}</p>
                    <p class="text-xs text-slate-500 tabular-nums">
                      {{ stage.estimatedValue | currency: lf.currencyCode : 'symbol' : '1.0-0' }}
                    </p>
                  </div>
                }
              </div>
            </div>
          }
        }
      }
    </section>
  `,
})
export class DashboardComponent implements OnInit {
  readonly auth = inject(AuthService);
  private readonly reportsService = inject(ReportsService);

  readonly loading = signal(false);
  readonly errorMessage = signal<string | null>(null);
  readonly kpis = signal<DashboardKpisDto | null>(null);
  readonly aging = signal<ArAgingReportDto | null>(null);
  readonly billedVsCollected = signal<BilledVsCollectedReportDto | null>(null);
  readonly funnel = signal<LeadFunnelReportDto | null>(null);

  readonly canViewReports = computed(() => {
    const role = this.auth.user()?.role;
    return role === 'FirmAdmin' || role === 'Billing' || role === 'Attorney';
  });

  private readonly maxBvcValue = computed(() => {
    const series = this.billedVsCollected()?.series ?? [];
    let max = 0;
    for (const pt of series) {
      if (pt.billed > max) max = pt.billed;
      if (pt.collected > max) max = pt.collected;
    }
    return max;
  });

  ngOnInit(): void {
    if (this.canViewReports()) {
      void this.loadAll();
    }
  }

  barWidth(value: number): number {
    const max = this.maxBvcValue();
    if (max <= 0 || value <= 0) return 0;
    return Math.max(4, Math.round((value / max) * 100));
  }

  private async loadAll(): Promise<void> {
    this.loading.set(true);
    this.errorMessage.set(null);
    try {
      const [kpis, aging, bvc, funnel] = await Promise.all([
        this.reportsService.getDashboard(),
        this.reportsService.getArAging(),
        this.reportsService.getBilledVsCollected(6),
        this.reportsService.getLeadFunnel(),
      ]);
      this.kpis.set(kpis);
      this.aging.set(aging);
      this.billedVsCollected.set(bvc);
      this.funnel.set(funnel);
    } catch (err) {
      this.errorMessage.set(parseApiError(err).message);
    } finally {
      this.loading.set(false);
    }
  }
}
