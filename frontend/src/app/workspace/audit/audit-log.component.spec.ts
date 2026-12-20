import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { afterEach, describe, expect, it } from 'vitest';
import { AuthService, AuthUser } from '../../core/auth/auth.service';
import { AuditLogComponent } from './audit-log.component';

function createAuthMock(role: AuthUser['role']) {
  return {
    user: signal<AuthUser | null>({
      id: 'u-1',
      email: 'admin@lexbill.test',
      fullName: 'Ada Admin',
      role,
      firm: {
        id: 'f-1',
        name: 'Vanguard & Reyes Law LLP',
        accentColorHex: '#1E3A5F',
        currencyCode: 'USD',
        timeIncrementHours: 0.1,
        isDemo: false,
      },
    }).asReadonly(),
    isAdmin: () => role === 'FirmAdmin',
    firmAccentColor: () => '#1E3A5F',
  };
}

describe('AuditLogComponent', () => {
  let httpMock: HttpTestingController;

  afterEach(() => {
    httpMock.verify();
  });

  it('loads audit entries for FirmAdmin, supports filtering, and expands structured JSON details', async () => {
    TestBed.configureTestingModule({
      imports: [AuditLogComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: AuthService, useValue: createAuthMock('FirmAdmin') },
      ],
    });
    httpMock = TestBed.inject(HttpTestingController);

    const fixture = TestBed.createComponent(AuditLogComponent);
    fixture.detectChanges();

    const initialReq = httpMock.expectOne('/api/audit?page=1&pageSize=25');
    expect(initialReq.request.method).toBe('GET');
    initialReq.flush({
      items: [
        {
          id: 'aud-1',
          actorUserId: 'u-1',
          actorName: 'Ada Admin',
          actorEmail: 'admin@lexbill.test',
          actorRole: 'FirmAdmin',
          action: 'invoice.finalized',
          entityType: 'Invoice',
          entityId: '11111111-2222-3333-4444-555555555555',
          metadataJson: '{"invoiceNumber":"INV-2026-0001","totalAmount":500}',
          occurredAt: '2026-12-20T15:30:00Z',
        },
      ],
      page: 1,
      pageSize: 25,
      totalCount: 1,
      totalPages: 1,
    });

    await new Promise((resolve) => setTimeout(resolve, 0));
    fixture.detectChanges();

    const el = fixture.nativeElement as HTMLElement;
    expect(el.textContent).toContain('invoice.finalized');
    expect(el.textContent).toContain('Ada Admin');

    fixture.componentInstance.toggleExpanded('aud-1');
    fixture.detectChanges();
    expect(el.textContent).toContain('INV-2026-0001');

    // Apply entityType + q filters
    fixture.componentInstance.entityType = 'Payment';
    fixture.componentInstance.q = 'WIRE';
    fixture.componentInstance.applyFilters();

    const filteredReq = httpMock.expectOne(
      '/api/audit?q=WIRE&entityType=Payment&page=1&pageSize=25',
    );
    expect(filteredReq.request.method).toBe('GET');
    filteredReq.flush({
      items: [],
      page: 1,
      pageSize: 25,
      totalCount: 0,
      totalPages: 0,
    });

    await new Promise((resolve) => setTimeout(resolve, 0));
    fixture.detectChanges();
    expect(el.textContent).toContain('No audit entries match the current filters.');
  });

  it('shows AdminOnly notice and skips API calls for non-admin users', async () => {
    TestBed.configureTestingModule({
      imports: [AuditLogComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: AuthService, useValue: createAuthMock('Attorney') },
      ],
    });
    httpMock = TestBed.inject(HttpTestingController);

    const fixture = TestBed.createComponent(AuditLogComponent);
    fixture.detectChanges();
    await new Promise((resolve) => setTimeout(resolve, 0));

    const el = fixture.nativeElement as HTMLElement;
    expect(el.textContent).toContain('Administrator access required');
  });
});
