import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import { AuthService, AuthUser } from '../../core/auth/auth.service';
import { MatterDetailComponent } from './matter-detail.component';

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

describe('MatterDetailComponent', () => {
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      imports: [MatterDetailComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: AuthService, useValue: MOCK_AUTH },
        {
          provide: ActivatedRoute,
          useValue: { snapshot: { paramMap: convertToParamMap({ id: 'm-1' }) } },
        },
      ],
    });
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
  });

  function flushInitialLoad() {
    httpMock.expectOne('/api/matters/m-1').flush({
      id: 'm-1',
      code: 'MAT-0001',
      title: 'Commercial Lease Litigation',
      description: 'Tenant dispute over CAM charges.',
      clientContactId: 'c-1',
      clientContactName: 'Acme Corp',
      responsibleAttorneyId: 'u-1',
      responsibleAttorneyName: 'Elena Vance',
      practiceAreaId: 'pa-1',
      practiceAreaName: 'Litigation',
      status: 'Open',
      billingArrangement: 'Retainer',
      flatFeeAmount: null,
      retainerTarget: 10000,
      openedDate: '2026-12-01',
      closedDate: null,
      parties: [
        {
          id: 'p-1',
          matterId: 'm-1',
          contactId: null,
          contactName: null,
          name: 'Horizon Holdings LLC',
          role: 'OpposingParty',
          notes: 'Landlord',
          createdAt: '2026-12-01T00:00:00Z',
        },
      ],
      createdAt: '2026-12-01T00:00:00Z',
      updatedAt: '2026-12-01T00:00:00Z',
    });
    httpMock.expectOne('/api/contacts?pageSize=100').flush({
      items: [],
      page: 1,
      pageSize: 100,
      totalCount: 0,
      totalPages: 0,
    });
    httpMock.expectOne('/api/firm/practice-areas').flush([
      { id: 'pa-1', name: 'Litigation', isActive: true, sortOrder: 1 },
    ]);
  }

  it('renders all 5 tabs (Overview, Parties, Time, Expenses, Invoices) and switches between them', async () => {
    const fixture = TestBed.createComponent(MatterDetailComponent);
    const component = fixture.componentInstance;
    fixture.detectChanges();
    flushInitialLoad();
    await new Promise((resolve) => setTimeout(resolve, 0));
    fixture.detectChanges();

    const text = fixture.nativeElement.textContent;
    expect(text).toContain('MAT-0001');
    expect(text).toContain('Commercial Lease Litigation');
    expect(text).toContain('Overview');
    expect(text).toContain('Parties');
    expect(text).toContain('Time');
    expect(text).toContain('Expenses');
    expect(text).toContain('Invoices');
    expect(text).toContain('not provide an IOLTA');

    component.activeTab.set('parties');
    fixture.detectChanges();
    expect(fixture.nativeElement.textContent).toContain('Horizon Holdings LLC');
    expect(fixture.nativeElement.textContent).toContain('OpposingParty');

    component.activeTab.set('time');
    fixture.detectChanges();
    expect(fixture.nativeElement.textContent).toContain('Time Entries');

    component.activeTab.set('expenses');
    fixture.detectChanges();
    expect(fixture.nativeElement.textContent).toContain('Expenses & Receipts');

    component.activeTab.set('invoices');
    fixture.detectChanges();
    expect(fixture.nativeElement.textContent).toContain('Invoices');
  });

  it('adds and removes a matter party on the Parties tab', async () => {
    const fixture = TestBed.createComponent(MatterDetailComponent);
    const component = fixture.componentInstance;
    fixture.detectChanges();
    flushInitialLoad();
    await new Promise((resolve) => setTimeout(resolve, 0));
    component.activeTab.set('parties');
    fixture.detectChanges();

    component.newPartyName = 'Jane Witness';
    component.newPartyRole = 'Witness';
    const addPromise = component.addParty();

    const postReq = httpMock.expectOne('/api/matters/m-1/parties');
    expect(postReq.request.method).toBe('POST');
    expect(postReq.request.body.name).toBe('Jane Witness');
    postReq.flush({
      id: 'p-2',
      matterId: 'm-1',
      contactId: null,
      contactName: null,
      name: 'Jane Witness',
      role: 'Witness',
      notes: null,
      createdAt: '2026-12-20T00:00:00Z',
    });
    await addPromise;
    fixture.detectChanges();

    expect(component.matter()?.parties.length).toBe(2);
    expect(fixture.nativeElement.textContent).toContain('Jane Witness');

    const delPromise = component.deleteParty('p-2');
    const delReq = httpMock.expectOne('/api/matters/m-1/parties/p-2');
    expect(delReq.request.method).toBe('DELETE');
    delReq.flush(null, { status: 204, statusText: 'No Content' });
    await delPromise;
    fixture.detectChanges();

    expect(component.matter()?.parties.length).toBe(1);
  });
});
