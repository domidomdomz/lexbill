import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { AuthService } from '../../core/auth/auth.service';
import { ReportsComponent } from './reports.component';
import { ReportsService } from './reports.service';

describe('ReportsComponent', () => {
  it('loads WIP report by default and switches to A/R Aging tab', async () => {
    const reportsStub = {
      getWip: async () => ({
        currencyCode: 'USD',
        isScopedToAttorney: false,
        totalTimeHours: 2,
        totalTimeAmount: 600,
        totalExpenseAmount: 125,
        grandTotal: 725,
        byMatter: [
          {
            matterId: 'm1',
            matterCode: 'M-001',
            matterTitle: 'Fleet Contract',
            clientName: 'Northstar Logistics',
            responsibleAttorneyName: 'Firm Admin',
            timeHours: 2,
            timeAmount: 600,
            expenseAmount: 125,
            totalWip: 725,
          },
        ],
        byAttorney: [
          {
            userId: 'u1',
            attorneyName: 'Firm Admin',
            timeHours: 2,
            timeAmount: 600,
            expenseAmount: 125,
            totalWip: 725,
          },
        ],
      }),
      getArAging: async () => ({
        asOfDate: '2026-12-21',
        currencyCode: 'USD',
        isScopedToAttorney: false,
        summary: {
          current: 100,
          days1To30: 150,
          days31To60: 300,
          days61To90: 400,
          days90Plus: 500,
          total: 1450,
        },
        invoices: [],
      }),
    };

    const authStub = {
      user: signal({ role: 'FirmAdmin' }),
      firmAccentColor: () => '#1E3A5F',
    };

    await TestBed.configureTestingModule({
      imports: [ReportsComponent],
      providers: [
        provideRouter([]),
        { provide: ReportsService, useValue: reportsStub },
        { provide: AuthService, useValue: authStub },
      ],
    }).compileComponents();

    const fixture = TestBed.createComponent(ReportsComponent);
    fixture.detectChanges();
    await new Promise((resolve) => setTimeout(resolve, 0));
    fixture.detectChanges();

    expect(fixture.nativeElement.textContent).toContain('Fleet Contract');
    expect(fixture.nativeElement.textContent).toContain('$725.00');

    fixture.componentInstance.selectTab('ar-aging');
    await new Promise((resolve) => setTimeout(resolve, 0));
    fixture.detectChanges();

    expect(fixture.nativeElement.textContent).toContain('$1,450.00');
    expect(fixture.nativeElement.textContent).toContain('90+ Days');
  });
});
