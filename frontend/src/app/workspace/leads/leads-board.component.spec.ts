import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { AuthService, AuthUser } from '../../core/auth/auth.service';
import { LeadsBoardComponent } from './leads-board.component';

const MOCK_AUTH = {
  user: signal<AuthUser | null>({
    id: 'u-1',
    email: 'admin@lexbill.test',
    fullName: 'Ada Sterling',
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
  firmAccentColor: () => '#1E3A5F',
};

describe('LeadsBoardComponent', () => {
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      imports: [LeadsBoardComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: AuthService, useValue: MOCK_AUTH },
      ],
    });
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
  });

  function flushInitialLoad() {
    httpMock.expectOne('/api/firm/lead-stages').flush([
      { id: 's-new', name: 'New', sortOrder: 1, isWon: false, isLost: false },
      { id: 's-consult', name: 'Consultation', sortOrder: 2, isWon: false, isLost: false },
      { id: 's-won', name: 'Won', sortOrder: 3, isWon: true, isLost: false },
    ]);
    httpMock.expectOne('/api/leads?pageSize=100').flush({
      items: [
        {
          id: 'l-1',
          title: 'Series A Financing',
          leadStageId: 's-new',
          leadStageName: 'New',
          isWonStage: false,
          isLostStage: false,
          contactId: 'c-1',
          contactName: 'Acme Corp',
          assignedAttorneyId: null,
          assignedAttorneyName: null,
          estimatedValue: 25000,
          source: 'Referral',
          description: 'Initial intake call completed.',
          noteCount: 1,
          createdAt: '2026-01-01T00:00:00Z',
          updatedAt: '2026-01-01T00:00:00Z',
        },
      ],
      page: 1,
      pageSize: 100,
      totalCount: 1,
      totalPages: 1,
    });
    httpMock.expectOne('/api/contacts?pageSize=100').flush({
      items: [
        {
          id: 'c-1',
          type: 'Organization',
          displayName: 'Acme Corp',
          firstName: null,
          lastName: null,
          organizationName: 'Acme Corp',
          email: 'legal@acme.test',
          phone: null,
          address: null,
          notes: null,
          createdAt: '2026-01-01T00:00:00Z',
          updatedAt: '2026-01-01T00:00:00Z',
        },
      ],
      page: 1,
      pageSize: 100,
      totalCount: 1,
      totalPages: 1,
    });
    httpMock.expectOne('/api/firm/practice-areas').flush([
      { id: 'pa-1', name: 'Corporate', isActive: true, sortOrder: 1 },
    ]);
  }

  it('filters by stage and moves a lead via mobile stage menu', async () => {
    const fixture = TestBed.createComponent(LeadsBoardComponent);
    const component = fixture.componentInstance;
    fixture.detectChanges();
    flushInitialLoad();
    await new Promise((resolve) => setTimeout(resolve, 0));
    fixture.detectChanges();

    expect(fixture.nativeElement.textContent).toContain('Series A Financing');
    expect(component.stageCount('s-new')).toBe(1);
    expect(component.stageCount('s-consult')).toBe(0);

    const lead = component.allLeads()[0];
    const movePromise = component.moveStage(lead, 's-consult');
    const patchReq = httpMock.expectOne('/api/leads/l-1/stage');
    expect(patchReq.request.method).toBe('PATCH');
    expect(patchReq.request.body).toEqual({ leadStageId: 's-consult' });
    patchReq.flush({
      ...lead,
      leadStageId: 's-consult',
      leadStageName: 'Consultation',
      notes: [],
    });
    await movePromise;
    fixture.detectChanges();

    expect(component.stageCount('s-new')).toBe(0);
    expect(component.stageCount('s-consult')).toBe(1);
    expect(fixture.nativeElement.textContent).toContain('Moved "Series A Financing" to Consultation.');
  });

  it('converts a lead to a matter and navigates to the new matter detail', async () => {
    const router = TestBed.inject(Router);
    const navigateSpy = vi.spyOn(router, 'navigate').mockResolvedValue(true);

    const fixture = TestBed.createComponent(LeadsBoardComponent);
    const component = fixture.componentInstance;
    fixture.detectChanges();
    flushInitialLoad();
    await new Promise((resolve) => setTimeout(resolve, 0));
    fixture.detectChanges();

    const lead = component.allLeads()[0];
    component.openConvertPanel(lead);
    const convertPromise = component.convertLead(lead);

    const req = httpMock.expectOne('/api/leads/l-1/convert');
    expect(req.request.method).toBe('POST');
    expect(req.request.body.clientContactId).toBe('c-1');
    req.flush({
      id: 'm-99',
      code: 'MAT-0001',
      title: 'Series A Financing',
      description: null,
      clientContactId: 'c-1',
      clientContactName: 'Acme Corp',
      responsibleAttorneyId: null,
      responsibleAttorneyName: null,
      practiceAreaId: null,
      practiceAreaName: null,
      status: 'Open',
      billingArrangement: 'Hourly',
      flatFeeAmount: null,
      retainerTarget: null,
      openedDate: '2026-12-20',
      closedDate: null,
      parties: [],
      createdAt: '2026-12-20T00:00:00Z',
      updatedAt: '2026-12-20T00:00:00Z',
    });
    await convertPromise;

    expect(navigateSpy).toHaveBeenCalledWith(['/app/matters', 'm-99']);
  });
});
