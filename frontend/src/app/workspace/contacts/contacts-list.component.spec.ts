import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import { AuthService, AuthUser } from '../../core/auth/auth.service';
import { ContactsListComponent } from './contacts-list.component';

function createMockAuth(role: AuthUser['role'] = 'Attorney') {
  const user = signal<AuthUser | null>({
    id: '00000000-0000-0000-0000-000000000001',
    email: 'attorney@lexbill.test',
    fullName: 'Elena Vance',
    role,
    firm: {
      id: '00000000-0000-0000-0000-000000000010',
      name: 'Vanguard Law LLP',
      accentColorHex: '#1E3A5F',
      currencyCode: 'USD',
      timeIncrementHours: 0.1,
      isDemo: false,
    },
  });

  return {
    user: user.asReadonly(),
    isAdmin: () => user()?.role === 'FirmAdmin',
    canWriteContacts: () => {
      const r = user()?.role;
      return r === 'FirmAdmin' || r === 'Attorney' || r === 'Staff';
    },
    canManageLegalOps: () => {
      const r = user()?.role;
      return r === 'FirmAdmin' || r === 'Attorney';
    },
    firmAccentColor: () => '#1E3A5F',
  };
}

describe('ContactsListComponent', () => {
  let httpMock: HttpTestingController;

  afterEach(() => {
    httpMock.verify();
  });

  it('loads and renders contacts and supports searching', async () => {
    TestBed.configureTestingModule({
      imports: [ContactsListComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: AuthService, useValue: createMockAuth('Attorney') },
      ],
    });
    httpMock = TestBed.inject(HttpTestingController);

    const fixture = TestBed.createComponent(ContactsListComponent);
    const component = fixture.componentInstance;
    fixture.detectChanges();

    const listReq = httpMock.expectOne('/api/contacts?page=1&pageSize=20');
    expect(listReq.request.method).toBe('GET');
    listReq.flush({
      items: [
        {
          id: 'c-1',
          type: 'Person',
          displayName: 'Marcus Holloway',
          firstName: 'Marcus',
          lastName: 'Holloway',
          organizationName: null,
          email: 'marcus@example.com',
          phone: '555-0100',
          address: null,
          notes: null,
          createdAt: '2026-01-01T00:00:00Z',
          updatedAt: '2026-01-01T00:00:00Z',
        },
      ],
      page: 1,
      pageSize: 20,
      totalCount: 1,
      totalPages: 1,
    });

    await fixture.whenStable();
    fixture.detectChanges();

    expect(fixture.nativeElement.textContent).toContain('Marcus Holloway');
    expect(fixture.nativeElement.textContent).toContain('+ New Contact');

    component.searchQuery = 'Acme';
    const searchPromise = component.onSearch();
    const searchReq = httpMock.expectOne('/api/contacts?q=Acme&page=1&pageSize=20');
    searchReq.flush({ items: [], page: 1, pageSize: 20, totalCount: 0, totalPages: 0 });
    await searchPromise;
    fixture.detectChanges();

    expect(fixture.nativeElement.textContent).toContain('No contacts found.');
  });

  it('hides create button for Billing role (view-only)', async () => {
    TestBed.configureTestingModule({
      imports: [ContactsListComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: AuthService, useValue: createMockAuth('Billing') },
      ],
    });
    httpMock = TestBed.inject(HttpTestingController);

    const fixture = TestBed.createComponent(ContactsListComponent);
    fixture.detectChanges();
    httpMock
      .expectOne('/api/contacts?page=1&pageSize=20')
      .flush({ items: [], page: 1, pageSize: 20, totalCount: 0, totalPages: 0 });

    await fixture.whenStable();
    fixture.detectChanges();

    expect(fixture.nativeElement.textContent).toContain('View-only');
    expect(fixture.nativeElement.textContent).not.toContain('+ New Contact');
  });
});
