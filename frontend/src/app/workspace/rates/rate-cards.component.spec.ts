import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import { AuthService, AuthUser } from '../../core/auth/auth.service';
import { RateCardsComponent } from './rate-cards.component';

const MOCK_ADMIN_AUTH = {
  user: signal<AuthUser | null>({
    id: 'u-1',
    email: 'admin@lexbill.test',
    fullName: 'Morgan Vance',
    role: 'FirmAdmin',
    firm: {
      id: 'f-1',
      name: 'Sterling LLP',
      accentColorHex: '#1E3A5F',
      currencyCode: 'USD',
      timeIncrementHours: 0.1,
      isDemo: false,
    },
  }).asReadonly(),
  isAdmin: () => true,
  canWriteContacts: () => true,
  canManageLegalOps: () => true,
  canManageBilling: () => true,
  firmAccentColor: () => '#1E3A5F',
};

describe('RateCardsComponent', () => {
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      imports: [RateCardsComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: AuthService, useValue: MOCK_ADMIN_AUTH },
      ],
    });
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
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
          responsibleAttorneyName: 'Morgan Vance',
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
    httpMock.expectOne('/api/rates').flush([]);
    httpMock.expectOne('/api/firm/users').flush([
      {
        id: 'u-1',
        fullName: 'Morgan Vance',
        email: 'admin@lexbill.test',
        role: 'FirmAdmin',
        isActive: true,
      },
    ]);
  }

  it('creates a Firm Default rate card and resolves effective rate preview', async () => {
    const fixture = TestBed.createComponent(RateCardsComponent);
    const component = fixture.componentInstance;
    fixture.detectChanges();
    flushInitialLoad();
    await new Promise((resolve) => setTimeout(resolve, 0));
    fixture.detectChanges();

    component.formScope = 'FirmDefault';
    component.hourlyRate = 325;
    component.effectiveFrom = '2026-01-01';
    component.notes = 'Standard 2026 firm rate';

    const savePromise = component.saveRateCard();
    const postReq = httpMock.expectOne('/api/rates');
    expect(postReq.request.method).toBe('POST');
    expect(postReq.request.body.hourlyRate).toBe(325);
    expect(postReq.request.body.matterId).toBeNull();
    expect(postReq.request.body.userId).toBeNull();
    postReq.flush({
      id: 'rc-1',
      scope: 'FirmDefault',
      matterId: null,
      matterCode: null,
      matterTitle: null,
      userId: null,
      userDisplayName: null,
      hourlyRate: 325,
      effectiveFrom: '2026-01-01',
      effectiveTo: null,
      notes: 'Standard 2026 firm rate',
      createdAt: '2026-12-20T00:00:00Z',
      updatedAt: '2026-12-20T00:00:00Z',
    });

    await new Promise((resolve) => setTimeout(resolve, 0));
    httpMock.expectOne('/api/rates').flush([
      {
        id: 'rc-1',
        scope: 'FirmDefault',
        matterId: null,
        matterCode: null,
        matterTitle: null,
        userId: null,
        userDisplayName: null,
        hourlyRate: 325,
        effectiveFrom: '2026-01-01',
        effectiveTo: null,
        notes: 'Standard 2026 firm rate',
        createdAt: '2026-12-20T00:00:00Z',
        updatedAt: '2026-12-20T00:00:00Z',
      },
    ]);
    await savePromise;
    fixture.detectChanges();

    expect(component.rateCards().length).toBe(1);
    expect(fixture.nativeElement.textContent).toContain('$325.00/hr');

    component.previewMatterId = 'm-1';
    component.previewAsOf = '2026-12-20';
    const previewPromise = component.resolvePreview();
    const previewReq = httpMock.expectOne(
      '/api/rates/effective?matterId=m-1&asOf=2026-12-20',
    );
    previewReq.flush({
      rateCardId: 'rc-1',
      hourlyRate: 325,
      scope: 'FirmDefault',
      matterId: 'm-1',
      userId: 'u-1',
      asOfDate: '2026-12-20',
    });
    await previewPromise;
    fixture.detectChanges();

    expect(component.previewResult()?.hourlyRate).toBe(325);
  });
});
