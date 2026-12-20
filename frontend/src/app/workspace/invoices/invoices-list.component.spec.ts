import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import { AuthService, AuthUser } from '../../core/auth/auth.service';
import { InvoicesListComponent } from './invoices-list.component';

const MOCK_AUTH = {
  user: signal<AuthUser | null>({
    id: 'u-1',
    email: 'billing@lexbill.test',
    fullName: 'Morgan Reid',
    role: 'Billing',
    firm: {
      id: 'f-1',
      name: 'Sterling Demo LLP',
      accentColorHex: '#1E3A5F',
      currencyCode: 'USD',
      timeIncrementHours: 0.1,
      isDemo: true,
    },
  }).asReadonly(),
  isAdmin: () => false,
  canWriteContacts: () => false,
  canManageLegalOps: () => false,
  canManageBilling: () => true,
  firmAccentColor: () => '#1E3A5F',
};

describe('InvoicesListComponent', () => {
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      imports: [InvoicesListComponent],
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
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('loads invoices, calculates active total excluding Void, and filters by status', async () => {
    const fixture = TestBed.createComponent(InvoicesListComponent);
    fixture.detectChanges();

    httpMock.expectOne('/api/matters?pageSize=100').flush({
      items: [
        {
          id: 'm-1',
          code: 'MAT-0001',
          title: 'Commercial Lease Litigation',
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

    httpMock.expectOne('/api/invoices').flush([
      {
        id: 'inv-1',
        invoiceNumber: 'INV-2026-0001',
        status: 'Sent',
        matterId: 'm-1',
        matterCode: 'MAT-0001',
        matterTitle: 'Commercial Lease Litigation',
        clientContactId: 'c-1',
        clientName: 'Acme Corp',
        issueDate: '2026-12-15',
        dueDate: '2027-01-14',
        currencyCode: 'USD',
        subtotal: 1000,
        discountAmount: 0,
        taxAmount: 0,
        totalAmount: 1000,
        version: 2,
        createdAt: '2026-12-15T00:00:00Z',
        updatedAt: '2026-12-15T00:00:00Z',
      },
      {
        id: 'inv-2',
        invoiceNumber: 'INV-2026-0002',
        status: 'Void',
        matterId: 'm-1',
        matterCode: 'MAT-0001',
        matterTitle: 'Commercial Lease Litigation',
        clientContactId: 'c-1',
        clientName: 'Acme Corp',
        issueDate: '2026-12-16',
        dueDate: '2027-01-15',
        currencyCode: 'USD',
        subtotal: 500,
        discountAmount: 0,
        taxAmount: 0,
        totalAmount: 500,
        version: 3,
        createdAt: '2026-12-16T00:00:00Z',
        updatedAt: '2026-12-16T00:00:00Z',
      },
    ]);

    await new Promise((resolve) => setTimeout(resolve, 0));
    fixture.detectChanges();

    const el = fixture.nativeElement as HTMLElement;
    expect(el.textContent).toContain('INV-2026-0001');
    expect(el.textContent).toContain('Demo Outbox');
    expect(fixture.componentInstance.activeTotal()).toBe(1000);

    const filterPromise = fixture.componentInstance.selectStatus('Draft');
    const req = httpMock.expectOne('/api/invoices?status=Draft');
    expect(req.request.method).toBe('GET');
    req.flush([]);
    await filterPromise;
    fixture.detectChanges();

    expect(el.textContent).toContain('No invoices found');
  });
});
