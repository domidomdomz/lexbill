import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter, Router } from '@angular/router';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { AuthService, AuthUser } from '../../core/auth/auth.service';
import { InvoiceDraftBuilderComponent } from './invoice-draft-builder.component';

const MOCK_AUTH = {
  user: signal<AuthUser | null>({
    id: 'u-1',
    email: 'admin@lexbill.test',
    fullName: 'Firm Admin',
    role: 'FirmAdmin',
    firm: {
      id: 'f-1',
      name: 'Sterling LLP',
      accentColorHex: '#1E3A5F',
      currencyCode: 'USD',
      timeIncrementHours: 0.1,
      isDemo: true,
    },
  }).asReadonly(),
  isAdmin: () => true,
  canWriteContacts: () => true,
  canManageLegalOps: () => true,
  canManageBilling: () => true,
  firmAccentColor: () => '#1E3A5F',
};

describe('InvoiceDraftBuilderComponent', () => {
  let httpMock: HttpTestingController;
  let router: Router;

  beforeEach(() => {
    TestBed.configureTestingModule({
      imports: [InvoiceDraftBuilderComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: AuthService, useValue: MOCK_AUTH },
        {
          provide: ActivatedRoute,
          useValue: { snapshot: { queryParamMap: convertToParamMap({ matterId: 'm-1' }) } },
        },
      ],
    });
    httpMock = TestBed.inject(HttpTestingController);
    router = TestBed.inject(Router);
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('loads unbilled WIP for preselected matter, skips running timers, validates discount, and creates draft', async () => {
    const navSpy = vi.spyOn(router, 'navigate').mockResolvedValue(true);
    const fixture = TestBed.createComponent(InvoiceDraftBuilderComponent);
    const component = fixture.componentInstance;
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

    await new Promise((resolve) => setTimeout(resolve, 0));

    httpMock
      .expectOne('/api/time-entries?matterId=m-1&billableOnly=true&unbilledOnly=true')
      .flush([
        {
          id: 'te-1',
          matterId: 'm-1',
          matterCode: 'MAT-0001',
          matterTitle: 'Commercial Lease Litigation',
          userId: 'u-1',
          userFullName: 'Elena Vance',
          entryDate: '2026-12-18',
          description: 'Drafted complaint',
          rawHours: 1.4,
          roundedHours: 1.5,
          hourlyRate: 400,
          amount: 600,
          isBillable: true,
          isRunning: false,
          timerStartedAt: null,
          timerStoppedAt: null,
          invoiceLineId: null,
          createdAt: '2026-12-18T00:00:00Z',
          updatedAt: '2026-12-18T00:00:00Z',
        },
        {
          id: 'te-running',
          matterId: 'm-1',
          matterCode: 'MAT-0001',
          matterTitle: 'Commercial Lease Litigation',
          userId: 'u-1',
          userFullName: 'Elena Vance',
          entryDate: '2026-12-20',
          description: 'Active call',
          rawHours: 0,
          roundedHours: 0,
          hourlyRate: 400,
          amount: 0,
          isBillable: true,
          isRunning: true,
          timerStartedAt: '2026-12-20T10:00:00Z',
          timerStoppedAt: null,
          invoiceLineId: null,
          createdAt: '2026-12-20T10:00:00Z',
          updatedAt: '2026-12-20T10:00:00Z',
        },
      ]);

    httpMock
      .expectOne('/api/expenses?matterId=m-1&billableOnly=true&unbilledOnly=true')
      .flush([
        {
          id: 'exp-1',
          matterId: 'm-1',
          matterCode: 'MAT-0001',
          matterTitle: 'Commercial Lease Litigation',
          userId: 'u-1',
          userFullName: 'Elena Vance',
          expenseDate: '2026-12-19',
          category: 'Court Filing',
          description: 'Filing fee',
          amount: 400,
          isBillable: true,
          receiptAttachmentId: null,
          receiptFileName: null,
          receiptContentType: null,
          invoiceLineId: null,
          createdAt: '2026-12-19T00:00:00Z',
          updatedAt: '2026-12-19T00:00:00Z',
        },
      ]);

    await new Promise((resolve) => setTimeout(resolve, 0));
    fixture.detectChanges();

    // Non-running time entry and expense are preselected; running timer is excluded
    expect(component.isTimeSelected('te-1')).toBe(true);
    expect(component.isTimeSelected('te-running')).toBe(false);
    expect(component.isExpenseSelected('exp-1')).toBe(true);
    expect(component.subtotal()).toBe(1000);

    // Discount exceeding subtotal blocks submission
    component.discountAmount.set(1200);
    expect(component.discountInvalid()).toBe(true);
    expect(component.canSubmit()).toBe(false);

    // Valid discount + manual line
    component.discountAmount.set(100);
    component.addManualLine();
    const addedId = component.manualLines()[0].localId;
    component.updateManualLine(addedId, 'description', 'Flat fee consultation');
    component.updateManualLine(addedId, 'quantity', 1);
    component.updateManualLine(addedId, 'unitPrice', 250);
    expect(component.subtotal()).toBe(1250);
    expect(component.canSubmit()).toBe(true);

    const submitPromise = component.submitDraft();
    const createReq = httpMock.expectOne('/api/invoices');
    expect(createReq.request.method).toBe('POST');
    expect(createReq.request.body.matterId).toBe('m-1');
    expect(createReq.request.body.timeEntryIds).toEqual(['te-1']);
    expect(createReq.request.body.expenseIds).toEqual(['exp-1']);
    expect(createReq.request.body.manualLines).toHaveLength(1);
    expect(createReq.request.body.discountAmount).toBe(100);

    createReq.flush({
      id: 'inv-new-1',
      invoiceNumber: null,
      status: 'Draft',
      matterId: 'm-1',
      matterCode: 'MAT-0001',
      matterTitle: 'Commercial Lease Litigation',
      clientContactId: 'c-1',
      clientName: 'Acme Corp',
      clientEmail: 'billing@acme.test',
      issueDate: '2026-12-20',
      dueDate: '2027-01-19',
      currencyCode: 'USD',
      taxLabel: 'Tax',
      taxPercent: 0,
      subtotal: 1250,
      discountAmount: 100,
      taxableAmount: 1150,
      taxAmount: 0,
      totalAmount: 1150,
      notes: null,
      paymentInstructions: null,
      publicToken: null,
      pdfAttachmentId: null,
      finalizedAt: null,
      sentAt: null,
      voidedAt: null,
      voidReason: null,
      version: 1,
      lines: [],
      createdAt: '2026-12-20T00:00:00Z',
      updatedAt: '2026-12-20T00:00:00Z',
    });

    await submitPromise;
    expect(navSpy).toHaveBeenCalledWith(['/app/invoices', 'inv-new-1']);
  });
});
