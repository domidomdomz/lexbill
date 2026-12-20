import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import { AuthService, AuthUser } from '../../core/auth/auth.service';
import { ConflictCheckComponent } from './conflict-check.component';

const MOCK_AUTH = {
  user: signal<AuthUser | null>({
    id: 'u-1',
    email: 'staff@lexbill.test',
    fullName: 'Sam Rivera',
    role: 'Staff',
    firm: {
      id: 'f-1',
      name: 'Sterling LLP',
      accentColorHex: '#1E3A5F',
      currencyCode: 'USD',
      timeIncrementHours: 0.1,
      isDemo: false,
    },
  }).asReadonly(),
  firmAccentColor: () => '#1E3A5F',
};

describe('ConflictCheckComponent', () => {
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      imports: [ConflictCheckComponent],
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

  it('validates minimum query length before calling API', async () => {
    const fixture = TestBed.createComponent(ConflictCheckComponent);
    const component = fixture.componentInstance;
    component.query = 'A';
    await component.runSearch();
    fixture.detectChanges();

    expect(component.errorMessage()).toContain('at least 2 characters');
    httpMock.expectNone('/api/conflicts/search');
  });

  it('highlights opposing party matches prominently', async () => {
    const fixture = TestBed.createComponent(ConflictCheckComponent);
    const component = fixture.componentInstance;
    component.query = 'Horizon Holdings';

    const searchPromise = component.runSearch();
    const req = httpMock.expectOne('/api/conflicts/search?q=Horizon%20Holdings');
    expect(req.request.method).toBe('GET');
    req.flush({
      query: 'Horizon Holdings',
      hasPotentialConflict: true,
      totalMatches: 1,
      opposingPartyMatchCount: 1,
      matches: [
        {
          source: 'MatterParty',
          entityId: 'mp-1',
          displayName: 'Horizon Holdings LLC',
          contactType: null,
          email: null,
          matterId: 'm-1',
          matterCode: 'MAT-0001',
          matterTitle: 'Commercial Lease Litigation',
          partyRole: 'OpposingParty',
          isOpposingParty: true,
          similarityScore: 0.84,
        },
      ],
    });

    await searchPromise;
    fixture.detectChanges();

    const text = fixture.nativeElement.textContent;
    expect(text).toContain('Potential Opposing Party Conflict Detected (1)');
    expect(text).toContain('Horizon Holdings LLC');
    expect(text).toContain('Opposing Party');
    expect(text).toContain('MAT-0001');
    expect(text).toContain('84% match');
  });

  it('renders clear no-conflicts banner when zero matches returned', async () => {
    const fixture = TestBed.createComponent(ConflictCheckComponent);
    const component = fixture.componentInstance;
    component.query = 'Unique New Client';

    const searchPromise = component.runSearch();
    httpMock.expectOne('/api/conflicts/search?q=Unique%20New%20Client').flush({
      query: 'Unique New Client',
      hasPotentialConflict: false,
      totalMatches: 0,
      opposingPartyMatchCount: 0,
      matches: [],
    });

    await searchPromise;
    fixture.detectChanges();

    expect(fixture.nativeElement.textContent).toContain('No Conflicts Found');
  });
});
