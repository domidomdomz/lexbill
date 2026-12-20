import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';

export interface DashboardKpisDto {
  unbilledWipTotal: number;
  outstandingArTotal: number;
  collectedMtd: number;
  activeMatters: number;
  activeLeads: number;
  currencyCode: string;
  isScopedToAttorney: boolean;
  asOfDate: string;
}

export interface WipByMatterDto {
  matterId: string;
  matterCode: string;
  matterTitle: string;
  clientName: string | null;
  responsibleAttorneyName: string | null;
  timeHours: number;
  timeAmount: number;
  expenseAmount: number;
  totalWip: number;
}

export interface WipByAttorneyDto {
  userId: string;
  attorneyName: string;
  timeHours: number;
  timeAmount: number;
  expenseAmount: number;
  totalWip: number;
}

export interface WipReportDto {
  currencyCode: string;
  isScopedToAttorney: boolean;
  totalTimeHours: number;
  totalTimeAmount: number;
  totalExpenseAmount: number;
  grandTotal: number;
  byMatter: WipByMatterDto[];
  byAttorney: WipByAttorneyDto[];
}

export interface ArAgingSummaryDto {
  current: number;
  days1To30: number;
  days31To60: number;
  days61To90: number;
  days90Plus: number;
  total: number;
}

export interface ArAgingInvoiceRowDto {
  invoiceId: string;
  invoiceNumber: string | null;
  matterId: string;
  matterCode: string | null;
  matterTitle: string | null;
  clientContactId: string;
  clientName: string | null;
  issueDate: string;
  dueDate: string;
  daysPastDue: number;
  bucket: string;
  totalAmount: number;
  amountPaid: number;
  balanceDue: number;
}

export interface ArAgingReportDto {
  asOfDate: string;
  currencyCode: string;
  isScopedToAttorney: boolean;
  summary: ArAgingSummaryDto;
  invoices: ArAgingInvoiceRowDto[];
}

export interface BilledVsCollectedPointDto {
  monthKey: string;
  label: string;
  billed: number;
  collected: number;
}

export interface BilledVsCollectedReportDto {
  months: number;
  currencyCode: string;
  isScopedToAttorney: boolean;
  totalBilled: number;
  totalCollected: number;
  collectionRatePercent: number;
  series: BilledVsCollectedPointDto[];
}

export interface LeadFunnelStageDto {
  stageId: string;
  stageName: string;
  sortOrder: number;
  isWon: boolean;
  isLost: boolean;
  leadCount: number;
  estimatedValue: number;
}

export interface LeadFunnelReportDto {
  currencyCode: string;
  isScopedToAttorney: boolean;
  totalLeads: number;
  activeLeads: number;
  wonLeads: number;
  lostLeads: number;
  totalEstimatedValue: number;
  stages: LeadFunnelStageDto[];
}

@Injectable({ providedIn: 'root' })
export class ReportsService {
  private readonly http = inject(HttpClient);

  getDashboard(): Promise<DashboardKpisDto> {
    return firstValueFrom(this.http.get<DashboardKpisDto>('/api/reports/dashboard'));
  }

  getWip(): Promise<WipReportDto> {
    return firstValueFrom(this.http.get<WipReportDto>('/api/reports/wip'));
  }

  getArAging(asOf?: string): Promise<ArAgingReportDto> {
    let params = new HttpParams();
    if (asOf) {
      params = params.set('asOf', asOf);
    }
    return firstValueFrom(this.http.get<ArAgingReportDto>('/api/reports/ar-aging', { params }));
  }

  getBilledVsCollected(months: 6 | 12 = 6): Promise<BilledVsCollectedReportDto> {
    const params = new HttpParams().set('months', String(months));
    return firstValueFrom(
      this.http.get<BilledVsCollectedReportDto>('/api/reports/billed-vs-collected', { params }),
    );
  }

  getLeadFunnel(): Promise<LeadFunnelReportDto> {
    return firstValueFrom(this.http.get<LeadFunnelReportDto>('/api/reports/lead-funnel'));
  }
}
