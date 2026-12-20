import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import { AuthService, AuthUser } from '../../core/auth/auth.service';
import { TimerStateService } from '../time/timer-state.service';
import { WorkspaceShellComponent } from './workspace-shell.component';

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
  logout: async () => undefined,
};

describe('WorkspaceShellComponent persistent timer bar', () => {
  let httpMock: HttpTestingController;
  let timerState: TimerStateService;

  beforeEach(() => {
    TestBed.configureTestingModule({
      imports: [WorkspaceShellComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: AuthService, useValue: MOCK_AUTH },
      ],
    });
    httpMock = TestBed.inject(HttpTestingController);
    timerState = TestBed.inject(TimerStateService);
  });

  afterEach(() => {
    timerState.clear();
    httpMock.verify();
  });

  it('displays the persistent mini timer bar when an active timer is returned and stops it on click', async () => {
    const fixture = TestBed.createComponent(WorkspaceShellComponent);
    fixture.detectChanges();

    const activeReq = httpMock.expectOne('/api/time-entries/timer/active');
    activeReq.flush({
      id: 'te-1',
      matterId: 'm-1',
      matterCode: 'MAT-0001',
      matterTitle: 'Commercial Lease Litigation',
      userId: 'u-1',
      userFullName: 'Elena Vance',
      entryDate: '2026-12-20',
      description: 'Reviewing briefs',
      rawHours: 0,
      roundedHours: 0,
      hourlyRate: 0,
      amount: 0,
      isBillable: true,
      isRunning: true,
      timerStartedAt: new Date(Date.now() - 75_000).toISOString(),
      timerStoppedAt: null,
      invoiceLineId: null,
      createdAt: '2026-12-20T00:00:00Z',
      updatedAt: '2026-12-20T00:00:00Z',
    });

    await new Promise((resolve) => setTimeout(resolve, 0));
    fixture.detectChanges();

    const el = fixture.nativeElement as HTMLElement;
    expect(el.querySelector('[aria-label="Mobile active timer bar"]')).not.toBeNull();
    expect(el.querySelector('[aria-label="Active timer bar"]')).not.toBeNull();
    expect(el.textContent).toContain('MAT-0001');
    expect(el.textContent).toContain('Stop & Save');

    const stopPromise = fixture.componentInstance.onQuickStopTimer();
    const stopReq = httpMock.expectOne('/api/time-entries/timer/stop');
    expect(stopReq.request.method).toBe('POST');
    stopReq.flush({
      id: 'te-1',
      matterId: 'm-1',
      matterCode: 'MAT-0001',
      matterTitle: 'Commercial Lease Litigation',
      userId: 'u-1',
      userFullName: 'Elena Vance',
      entryDate: '2026-12-20',
      description: 'Reviewing briefs',
      rawHours: 0.02,
      roundedHours: 0.1,
      hourlyRate: 350,
      amount: 35,
      isBillable: true,
      isRunning: false,
      timerStartedAt: '2026-12-20T00:00:00Z',
      timerStoppedAt: '2026-12-20T00:01:15Z',
      invoiceLineId: null,
      createdAt: '2026-12-20T00:00:00Z',
      updatedAt: '2026-12-20T00:01:15Z',
    });

    await stopPromise;
    fixture.detectChanges();

    expect(el.querySelector('[aria-label="Mobile active timer bar"]')).toBeNull();
  });
});
