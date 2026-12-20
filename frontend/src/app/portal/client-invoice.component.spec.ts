import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Meta } from '@angular/platform-browser';
import { ActivatedRoute, convertToParamMap } from '@angular/router';
import { ClientInvoiceComponent, PublicInvoice } from './client-invoice.component';

const SAMPLE_INVOICE: PublicInvoice = {
  invoiceNumber: 'INV-2026-0001',
  status: 'Sent',
  issueDate: '2026-12-20',
  dueDate: '2027-01-19',
  matterCode: 'M-2026-001',
  matterTitle: 'General Counsel Retainer',
  currencyCode: 'USD',
  taxLabel: 'Tax',
  taxPercent: 0,
  subtotal: 600,
  discountAmount: 0,
  taxableAmount: 600,
  taxAmount: 0,
  totalAmount: 600,
  amountPaid: 0,
  balanceDue: 600,
  notes: 'Thank you for your business.',
  paymentInstructions: 'Wire to First Legal Bank, Acct #12345.',
  finalizedAt: '2026-12-20T00:00:00Z',
  sentAt: '2026-12-20T00:05:00Z',
  voidedAt: null,
  firm: {
    name: 'Mercer & Cole LLP',
    address: '500 Legal Plaza, Suite 900',
    taxId: '12-3456789',
    accentColorHex: '#0F4C81',
    hasLogo: false,
    logoUrl: null,
  },
  client: {
    displayName: 'Acme Holdings',
    email: 'billing@acme.example',
    phone: '+1 555-0100',
    address: '123 Client Way',
  },
  lines: [
    {
      lineType: 'Time',
      sortOrder: 1,
      entryDate: '2026-12-20',
      description: 'Contract review',
      quantity: 2,
      unitPrice: 300,
      amount: 600,
    },
  ],
  pdfDownloadUrl: '/api/public/invoices/tok-abc/pdf',
};

describe('ClientInvoiceComponent', () => {
  let httpMock: HttpTestingController;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [ClientInvoiceComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        {
          provide: ActivatedRoute,
          useValue: {
            snapshot: {
              paramMap: convertToParamMap({ token: 'tok-abc' }),
            },
          },
        },
      ],
    }).compileComponents();

    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('sets noindex robots meta tag and renders branded invoice details', () => {
    const fixture = TestBed.createComponent(ClientInvoiceComponent);
    fixture.detectChanges();

    const meta = TestBed.inject(Meta);
    const robotsTag = meta.getTag("name='robots'");
    expect(robotsTag?.content).toBe('noindex, nofollow');

    const req = httpMock.expectOne('/api/public/invoices/tok-abc');
    expect(req.request.method).toBe('GET');
    req.flush(SAMPLE_INVOICE);

    fixture.detectChanges();

    const el: HTMLElement = fixture.nativeElement;
    expect(el.textContent).toContain('Mercer & Cole LLP');
    expect(el.textContent).toContain('INV-2026-0001');
    expect(el.textContent).toContain('Acme Holdings');
    expect(el.textContent).toContain('Contract review');
    expect(el.textContent).toContain('Wire to First Legal Bank, Acct #12345.');

    const pdfLink = el.querySelector('a[download]') as HTMLAnchorElement | null;
    expect(pdfLink?.getAttribute('href')).toBe('/api/public/invoices/tok-abc/pdf');
  });

  it('renders not-found state when API returns 404', () => {
    const fixture = TestBed.createComponent(ClientInvoiceComponent);
    fixture.detectChanges();

    const req = httpMock.expectOne('/api/public/invoices/tok-abc');
    req.flush({ status: 404, code: 'invoice.not_found' }, { status: 404, statusText: 'Not Found' });

    fixture.detectChanges();

    const el: HTMLElement = fixture.nativeElement;
    expect(el.textContent).toContain("We couldn't find this invoice");
  });
});
