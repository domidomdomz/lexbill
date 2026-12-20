import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { AuthService } from '../../core/auth/auth.service';
import { ReportsService } from '../reports/reports.service';
import { DashboardComponent } from './dashboard.component';

describe('DashboardComponent', () => {
  it('renders KPIs and attorney scope badge for Attorney role', async () => {
    const reportsStub = {
      getDashboard: async () => ({
        unbilledWipTotal: 725,
        outstandingArTotal: 1450,
        collectedMtd: 500,
        activeMatters: 3,
        activeLeads: 2,
        currencyCode: 'USD',
        isScopedToAttorney: true,
        asOfDate: '2026-12-21',
      }),
      getArAging: async () => ({
        asOfDate: '2026-12-21',
        currencyCode: 'USD',
        isScopedToAttorney: true,
        summary: {
          current: 1000,
          days1To30: 450,
          days31To60: 0,
          days61To90: 0,
          days90Plus: 0,
          total: 1450,
        },
        invoices: [],
      }),
      getBilledVsCollected: async () => ({
        months: 6,
        currencyCode: 'USD',
        isScopedToAttorney: true,
        totalBilled: 2000,
        totalCollected: 500,
        collectionRatePercent: 25,
        series: [{ monthKey: '2026-12', label: 'Dec 2026', billed: 2000, collected: 500 }],
      }),
      getLeadFunnel: async () => ({
        currencyCode: 'USD',
        isScopedToAttorney: true,
        totalLeads: 2,
        activeLeads: 2,
        wonLeads: 0,
        lostLeads: 0,
        totalEstimatedValue: 15000,
        stages: [
          {
            stageId: 's1',
            stageName: 'New Inquiry',
            sortOrder: 1,
            isWon: false,
            isLost: false,
            leadCount: 2,
            estimatedValue: 15000,
          },
        ],
      }),
    };

    const authStub = {
      user: signal({ role: 'Attorney', firm: { name: 'Vanguard LLP' } }),
      firmAccentColor: () => '#1E3A5F',
    };

    await TestBed.configureTestingModule({
      imports: [DashboardComponent],
      providers: [
        provideRouter([]),
        { provide: ReportsService, useValue: reportsStub },
        { provide: AuthService, useValue: authStub },
      ],
    }).compileComponents();

    const fixture = TestBed.createComponent(DashboardComponent);
    fixture.detectChanges();
    await new Promise((resolve) => setTimeout(resolve, 0));
    fixture.detectChanges();

    const text = fixture.nativeElement.textContent as string;
    expect(text).toContain('My Matters & Leads');
    expect(text).toContain('$725.00');
    expect(text).toContain('$1,450.00');
    expect(text).toContain('New Inquiry');
  });

  it('shows restriction notice for Staff role', async () => {
    const authStub = {
      user: signal({ role: 'Staff', firm: { name: 'Vanguard LLP' } }),
      firmAccentColor: () => '#1E3A5F',
    };

    await TestBed.configureTestingModule({
      imports: [DashboardComponent],
      providers: [
        provideRouter([]),
        { provide: ReportsService, useValue: {} },
        { provide: AuthService, useValue: authStub },
      ],
    }).compileComponents();

    const fixture = TestBed.createComponent(DashboardComponent);
    fixture.detectChanges();

    expect(fixture.nativeElement.textContent).toContain('restricted for Staff accounts');
  });
});
