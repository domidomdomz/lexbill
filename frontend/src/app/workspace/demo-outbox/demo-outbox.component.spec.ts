import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import { AuthService, AuthUser } from '../../core/auth/auth.service';
import { DemoOutboxComponent } from './demo-outbox.component';

function createAuthMock(isDemo: boolean) {
  return {
    user: signal<AuthUser | null>({
      id: 'u-1',
      email: 'demo@lexbill.test',
      fullName: 'Demo User',
      role: 'FirmAdmin',
      firm: {
        id: 'f-1',
        name: 'Sterling Demo LLP',
        accentColorHex: '#1E3A5F',
        currencyCode: 'USD',
        timeIncrementHours: 0.1,
        isDemo,
      },
    }).asReadonly(),
    isAdmin: () => true,
    canWriteContacts: () => true,
    canManageLegalOps: () => true,
    canManageBilling: () => true,
    firmAccentColor: () => '#1E3A5F',
  };
}

describe('DemoOutboxComponent', () => {
  let httpMock: HttpTestingController;

  afterEach(() => {
    httpMock.verify();
  });

  it('lists captured demo emails, previews HTML/text, and extracts the /i/:token client link', async () => {
    TestBed.configureTestingModule({
      imports: [DemoOutboxComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: AuthService, useValue: createAuthMock(true) },
        {
          provide: ActivatedRoute,
          useValue: { snapshot: { queryParamMap: convertToParamMap({ messageId: 'msg-1' }) } },
        },
      ],
    });
    httpMock = TestBed.inject(HttpTestingController);

    const fixture = TestBed.createComponent(DemoOutboxComponent);
    fixture.detectChanges();

    httpMock.expectOne('/api/demo/outbox').flush([
      {
        id: 'msg-1',
        invoiceId: 'inv-1',
        toEmail: 'billing@acme.test',
        toName: 'Acme Corp',
        fromEmail: 'noreply@lexbill.demo',
        fromName: 'Sterling Demo LLP',
        subject: 'Invoice INV-2026-0001 from Sterling Demo LLP',
        relatedEntityType: 'Invoice',
        relatedEntityId: 'inv-1',
        createdAt: '2026-12-20T11:05:00Z',
      },
    ]);

    await new Promise((resolve) => setTimeout(resolve, 0));

    httpMock.expectOne('/api/demo/outbox/msg-1').flush({
      id: 'msg-1',
      invoiceId: 'inv-1',
      toEmail: 'billing@acme.test',
      toName: 'Acme Corp',
      fromEmail: 'noreply@lexbill.demo',
      fromName: 'Sterling Demo LLP',
      subject: 'Invoice INV-2026-0001 from Sterling Demo LLP',
      htmlBody: '<p>View invoice: <a href="http://localhost:4200/i/valid_public_token_123456">Open</a></p>',
      textBody: 'View Invoice Online: http://localhost:4200/i/valid_public_token_123456',
      relatedEntityType: 'Invoice',
      relatedEntityId: 'inv-1',
      createdAt: '2026-12-20T11:05:00Z',
    });

    await new Promise((resolve) => setTimeout(resolve, 0));
    fixture.detectChanges();

    const el = fixture.nativeElement as HTMLElement;
    expect(fixture.componentInstance.clientInvoiceToken()).toBe('valid_public_token_123456');
    expect(el.textContent).toContain('Invoice INV-2026-0001 from Sterling Demo LLP');
    expect(el.textContent).toContain('Open Client Invoice');
    expect(el.querySelector('iframe[sandbox]')).not.toBeNull();

    fixture.componentInstance.viewMode.set('text');
    fixture.detectChanges();
    expect(el.querySelector('pre')?.textContent).toContain('valid_public_token_123456');
  });

  it('shows a notice and skips API calls for non-demo firms', async () => {
    TestBed.configureTestingModule({
      imports: [DemoOutboxComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: AuthService, useValue: createAuthMock(false) },
        {
          provide: ActivatedRoute,
          useValue: { snapshot: { queryParamMap: convertToParamMap({}) } },
        },
      ],
    });
    httpMock = TestBed.inject(HttpTestingController);

    const fixture = TestBed.createComponent(DemoOutboxComponent);
    fixture.detectChanges();
    await new Promise((resolve) => setTimeout(resolve, 0));

    const el = fixture.nativeElement as HTMLElement;
    expect(el.textContent).toContain('Demo Outbox is only available for demo firms.');
  });
});
