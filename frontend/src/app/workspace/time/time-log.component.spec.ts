import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import { AuthService, AuthUser } from '../../core/auth/auth.service';
import { TimeLogComponent } from './time-log.component';
import { TimerStateService } from './timer-state.service';

const MOCK_AUTH = {
  user: signal<AuthUser | null>({
    id: 'u-1',
    email: 'attorney@lexbill.test',
    fullName: 'Elena Vance',
    role: 'Attorney',
    firm: {
      id: 'f-1',
      name: 'Sterling LLP',
      accentColorHex: '#1E3A5F',
      currencyCode: 'USD',
      timeIncrementHours: 0.1,
      isDemo: false,
    },
  }).asReadonly(),
  isAdmin: () => false,
  canWriteContacts: () => true,
  canManageLegalOps: () => true,
  canManageBilling: () => false,
  firmAccentColor: () => '#1E3A5F',
};

describe('TimeLogComponent', () => {
  let httpMock: HttpTestingController;
  let timerState: TimerStateService;

  beforeEach(() => {
    TestBed.configureTestingModule({
      imports: [TimeLogComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: AuthService, useValue: MOCK_AUTH },
        {
          provide: ActivatedRoute,
          useValue: { snapshot: { queryParamMap: convertToParamMap({}) } },
        },
      ],
    });
    httpMock = TestBed.inject(HttpTestingController);
    timerState = TestBed.inject(TimerStateService);
  });

  afterEach(() => {
    timerState.clear();
    httpMock.verify();
  });

  function flushInitialLoad() {
    httpMock.expectOne('/api/matters?pageSize=100').flush({
      items: [
        {
          id: 'm-1',
          code: 'MAT-0001',
          title: 'Commercial Lease Litigation',
          description: null,
          clientContactId: 'c-1',
          clientContactName: 'Acme Corp',
          responsibleAttorneyId: 'u-1',
          responsibleAttorneyName: 'Elena Vance',
          practiceAreaId: null,
          practiceAreaName: null,
          status: 'Open',
          billingArrangement: 'Hourly',
          flatFeeAmount: null,
          retainerTarget: null,
          openedDate: '2026-12-01',
          closedDate: null,
          partyCount: 1,
          createdAt: '2026-12-01T00:00:00Z',
          updatedAt: '2026-12-01T00:00:00Z',
        },
      ],
      page: 1,
      pageSize: 100,
      totalCount: 1,
      totalPages: 1,
    });
    httpMock.expectOne('/api/time-entries').flush([]);
    httpMock
      .expectOne('/api/time-entries/timer/active')
      .flush(null, { status: 204, statusText: 'No Content' });
  }

  it('logs a manual time entry and previews effective rate', async () => {
    const fixture = TestBed.createComponent(TimeLogComponent);
    const component = fixture.componentInstance;
    fixture.detectChanges();
    flushInitialLoad();
    await new Promise((resolve) => setTimeout(resolve, 0));
    fixture.detectChanges();

    component.entryMatterId = 'm-1';
    component.entryDate = '2026-12-20';
    component.entryHours = 0.25;
    component.entryDescription = 'Drafted demand letter';

    const ratePromise = component.refreshEffectiveRate();
    const rateReq = httpMock.expectOne(
      '/api/rates/effective?matterId=m-1&asOf=2026-12-20',
    );
    rateReq.flush({
      rateCardId: 'rc-1',
      hourlyRate: 400,
      scope: 'FirmDefault',
      matterId: 'm-1',
      userId: 'u-1',
      asOfDate: '2026-12-20',
    });
    await ratePromise;
    fixture.detectChanges();

    expect(component.previewRoundedHours()).toBe(0.3);
    expect(component.previewAmount()).toBe(120);

    const savePromise = component.saveManualEntry();
    const postReq = httpMock.expectOne('/api/time-entries');
    expect(postReq.request.method).toBe('POST');
    expect(postReq.request.body.matterId).toBe('m-1');
    postReq.flush({
      id: 'te-2',
      matterId: 'm-1',
      matterCode: 'MAT-0001',
      matterTitle: 'Commercial Lease Litigation',
      userId: 'u-1',
      userFullName: 'Elena Vance',
      entryDate: '2026-12-20',
      description: 'Drafted demand letter',
      rawHours: 0.25,
      roundedHours: 0.3,
      hourlyRate: 400,
      amount: 120,
      isBillable: true,
      isRunning: false,
      timerStartedAt: null,
      timerStoppedAt: null,
      invoiceLineId: null,
      createdAt: '2026-12-20T00:00:00Z',
      updatedAt: '2026-12-20T00:00:00Z',
    });

    await new Promise((resolve) => setTimeout(resolve, 0));
    httpMock.expectOne('/api/time-entries').flush([
      {
        id: 'te-2',
        matterId: 'm-1',
        matterCode: 'MAT-0001',
        matterTitle: 'Commercial Lease Litigation',
        userId: 'u-1',
        userFullName: 'Elena Vance',
        entryDate: '2026-12-20',
        description: 'Drafted demand letter',
        rawHours: 0.25,
        roundedHours: 0.3,
        hourlyRate: 400,
        amount: 120,
        isBillable: true,
        isRunning: false,
        timerStartedAt: null,
        timerStoppedAt: null,
        invoiceLineId: null,
        createdAt: '2026-12-20T00:00:00Z',
        updatedAt: '2026-12-20T00:00:00Z',
      },
    ]);
    await savePromise;
    fixture.detectChanges();

    expect(component.entries().length).toBe(1);
    expect(fixture.nativeElement.textContent).toContain('Drafted demand letter');
  });
});
