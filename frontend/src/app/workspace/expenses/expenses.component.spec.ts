import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import { AuthService, AuthUser } from '../../core/auth/auth.service';
import { ExpensesComponent } from './expenses.component';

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

describe('ExpensesComponent', () => {
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      imports: [ExpensesComponent],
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
    httpMock.expectOne('/api/expenses').flush([]);
  }

  it('renders mobile camera and gallery receipt pickers and uploads receipt before creating expense', async () => {
    const fixture = TestBed.createComponent(ExpensesComponent);
    const component = fixture.componentInstance;
    fixture.detectChanges();
    flushInitialLoad();
    await new Promise((resolve) => setTimeout(resolve, 0));
    fixture.detectChanges();

    const el = fixture.nativeElement as HTMLElement;
    const cameraInput = el.querySelector('input[capture="environment"]');
    const galleryInput = el.querySelector('input[accept*="application/pdf"]');
    expect(cameraInput).not.toBeNull();
    expect(galleryInput).not.toBeNull();

    const pdfFile = new File([new Uint8Array([0x25, 0x50, 0x44, 0x46])], 'court-fee.pdf', {
      type: 'application/pdf',
    });
    component.stagedReceipt.set({
      file: pdfFile,
      originalSize: 4,
      compressedSize: 4,
      wasCompressed: false,
      isImage: false,
    });
    component.matterId = 'm-1';
    component.expenseDate = '2026-12-20';
    component.category = 'Court Filing';
    component.description = 'Complaint filing fee';
    component.amount = 435;

    const savePromise = component.saveExpense();

    const uploadReq = httpMock.expectOne('/api/attachments');
    expect(uploadReq.request.method).toBe('POST');
    uploadReq.flush({
      id: 'att-1',
      fileName: 'court-fee.pdf',
      contentType: 'application/pdf',
      sizeBytes: 4,
      uploadedByUserId: 'u-1',
      createdAt: '2026-12-20T00:00:00Z',
    });

    await new Promise((resolve) => setTimeout(resolve, 0));
    const createReq = httpMock.expectOne('/api/expenses');
    expect(createReq.request.method).toBe('POST');
    expect(createReq.request.body.receiptAttachmentId).toBe('att-1');
    createReq.flush({
      id: 'exp-1',
      matterId: 'm-1',
      matterCode: 'MAT-0001',
      matterTitle: 'Commercial Lease Litigation',
      userId: 'u-1',
      userFullName: 'Elena Vance',
      expenseDate: '2026-12-20',
      category: 'Court Filing',
      description: 'Complaint filing fee',
      amount: 435,
      isBillable: true,
      receiptAttachmentId: 'att-1',
      receiptFileName: 'court-fee.pdf',
      receiptContentType: 'application/pdf',
      invoiceLineId: null,
      createdAt: '2026-12-20T00:00:00Z',
      updatedAt: '2026-12-20T00:00:00Z',
    });

    await new Promise((resolve) => setTimeout(resolve, 0));
    httpMock.expectOne('/api/expenses').flush([
      {
        id: 'exp-1',
        matterId: 'm-1',
        matterCode: 'MAT-0001',
        matterTitle: 'Commercial Lease Litigation',
        userId: 'u-1',
        userFullName: 'Elena Vance',
        expenseDate: '2026-12-20',
        category: 'Court Filing',
        description: 'Complaint filing fee',
        amount: 435,
        isBillable: true,
        receiptAttachmentId: 'att-1',
        receiptFileName: 'court-fee.pdf',
        receiptContentType: 'application/pdf',
        invoiceLineId: null,
        createdAt: '2026-12-20T00:00:00Z',
        updatedAt: '2026-12-20T00:00:00Z',
      },
    ]);

    await savePromise;
    fixture.detectChanges();

    expect(component.expenses().length).toBe(1);
    expect(el.textContent).toContain('court-fee.pdf');
  });
});
