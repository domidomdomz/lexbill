import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter, Router } from '@angular/router';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { AuthService, AuthUser } from '../../core/auth/auth.service';
import { InvoiceDetailComponent } from './invoice-detail.component';
import { InvoiceDetailDto } from './invoices.service';

const MOCK_AUTH = {
  user: signal<AuthUser | null>({
    id: 'u-1',
    email: 'admin@lexbill.test',
    fullName: 'Firm Admin',
    role: 'FirmAdmin',
    firm: {
      id: 'f-1',
      name: 'Sterling Demo LLP',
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

function makeInvoice(overrides: Partial<InvoiceDetailDto> = {}): InvoiceDetailDto {
  return {
    id: 'inv-1',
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
    taxLabel: 'VAT',
    taxPercent: 0,
    subtotal: 1000,
    discountAmount: 0,
    taxableAmount: 1000,
    taxAmount: 0,
    totalAmount: 1000,
    notes: 'Net 30',
    paymentInstructions: 'Wire to Sterling LLP',
    publicToken: null,
    pdfAttachmentId: null,
    finalizedAt: null,
    sentAt: null,
    voidedAt: null,
    voidReason: null,
    version: 1,
    lines: [
      {
        id: 'line-1',
        lineType: 'Time',
        sortOrder: 1,
        entryDate: '2026-12-18',
        description: 'Drafted complaint',
        quantity: 2.5,
        unitPrice: 400,
        amount: 1000,
        sourceTimeEntryId: 'te-1',
        sourceExpenseId: null,
      },
    ],
    createdAt: '2026-12-20T00:00:00Z',
    updatedAt: '2026-12-20T00:00:00Z',
    ...overrides,
  };
}

describe('InvoiceDetailComponent', () => {
  let httpMock: HttpTestingController;
  let router: Router;

  beforeEach(() => {
    TestBed.configureTestingModule({
      imports: [InvoiceDetailComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: AuthService, useValue: MOCK_AUTH },
        {
          provide: ActivatedRoute,
          useValue: { snapshot: { paramMap: convertToParamMap({ id: 'inv-1' }) } },
        },
      ],
    });
    httpMock = TestBed.inject(HttpTestingController);
    router = TestBed.inject(Router);
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('supports draft edit, finalize, send to Demo Outbox, and void lifecycle', async () => {
    const fixture = TestBed.createComponent(InvoiceDetailComponent);
    const component = fixture.componentInstance;
    fixture.detectChanges();

    httpMock.expectOne('/api/invoices/inv-1').flush(makeInvoice());
    await new Promise((resolve) => setTimeout(resolve, 0));
    fixture.detectChanges();

    const el = fixture.nativeElement as HTMLElement;
    expect(el.textContent).toContain('Draft Invoice');
    expect(el.textContent).toContain('Finalize Invoice');

    // 1. Edit Draft with expectedVersion
    component.toggleEditDraft();
    component.editDiscountAmount = 50;
    const editPromise = component.saveDraftEdits();
    const editReq = httpMock.expectOne('/api/invoices/inv-1');
    expect(editReq.request.method).toBe('PUT');
    expect(editReq.request.body.expectedVersion).toBe(1);
    expect(editReq.request.body.discountAmount).toBe(50);
    editReq.flush(
      makeInvoice({ discountAmount: 50, taxableAmount: 950, totalAmount: 950, version: 2 }),
    );
    await editPromise;
    fixture.detectChanges();
    expect(component.invoice()?.totalAmount).toBe(950);

    // 2. Finalize Draft
    const finalizePromise = component.confirmFinalize();
    const finalizeReq = httpMock.expectOne('/api/invoices/inv-1/finalize');
    expect(finalizeReq.request.method).toBe('POST');
    finalizeReq.flush(
      makeInvoice({
        invoiceNumber: 'INV-2026-0001',
        status: 'Finalized',
        discountAmount: 50,
        taxableAmount: 950,
        totalAmount: 950,
        publicToken: 'tok_abcdef1234567890_xyz',
        pdfAttachmentId: 'pdf-att-1',
        finalizedAt: '2026-12-20T11:00:00Z',
        version: 3,
      }),
    );
    await finalizePromise;
    fixture.detectChanges();

    expect(el.textContent).toContain('INV-2026-0001');
    expect(el.textContent).toContain('Download PDF');
    expect(el.textContent).toContain('Client View');
    expect(el.textContent).toContain('Send Invoice');

    // 3. Send Invoice (captured in Demo Outbox)
    component.openSendPanel();
    expect(component.sendToEmail).toBe('billing@acme.test');
    const sendPromise = component.confirmSend();
    const sendReq = httpMock.expectOne('/api/invoices/inv-1/send');
    expect(sendReq.request.method).toBe('POST');
    sendReq.flush({
      invoice: makeInvoice({
        invoiceNumber: 'INV-2026-0001',
        status: 'Sent',
        discountAmount: 50,
        taxableAmount: 950,
        totalAmount: 950,
        publicToken: 'tok_abcdef1234567890_xyz',
        pdfAttachmentId: 'pdf-att-1',
        finalizedAt: '2026-12-20T11:00:00Z',
        sentAt: '2026-12-20T11:05:00Z',
        version: 4,
      }),
      deliveryProvider: 'demo_outbox',
      recipientEmail: 'billing@acme.test',
      demoMessageId: 'demo-msg-1',
      externalMessageId: null,
    });
    await sendPromise;
    fixture.detectChanges();

    expect(component.lastDemoMessageId()).toBe('demo-msg-1');
    expect(el.textContent).toContain('Open in Demo Outbox');

    // 4. Void Invoice
    component.voidReason = 'Client requested revised split';
    const voidPromise = component.confirmVoid();
    const voidReq = httpMock.expectOne('/api/invoices/inv-1/void');
    expect(voidReq.request.method).toBe('POST');
    expect(voidReq.request.body).toEqual({ reason: 'Client requested revised split' });
    voidReq.flush(
      makeInvoice({
        invoiceNumber: 'INV-2026-0001',
        status: 'Void',
        voidedAt: '2026-12-20T12:00:00Z',
        voidReason: 'Client requested revised split',
        version: 5,
      }),
    );
    await voidPromise;
    fixture.detectChanges();

    expect(component.canVoid()).toBe(false);
    expect(el.textContent).toContain('Client requested revised split');
  });

  it('deletes a draft invoice and navigates back to /app/invoices', async () => {
    const navSpy = vi.spyOn(router, 'navigateByUrl').mockResolvedValue(true);
    const fixture = TestBed.createComponent(InvoiceDetailComponent);
    fixture.detectChanges();

    httpMock.expectOne('/api/invoices/inv-1').flush(makeInvoice());
    await new Promise((resolve) => setTimeout(resolve, 0));

    const delPromise = fixture.componentInstance.confirmDeleteDraft();
    const delReq = httpMock.expectOne('/api/invoices/inv-1');
    expect(delReq.request.method).toBe('DELETE');
    delReq.flush(null);

    await delPromise;
    expect(navSpy).toHaveBeenCalledWith('/app/invoices');
  });
});
