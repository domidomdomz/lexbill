import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import {
  formatElapsedDuration,
  roundUpHours,
  TimerStateService,
} from './timer-state.service';

describe('TimerStateService & helpers', () => {
  let service: TimerStateService;
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    service = TestBed.inject(TimerStateService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    service.clear();
    httpMock.verify();
  });

  it('formats elapsed seconds as HH:MM:SS', () => {
    expect(formatElapsedDuration(0)).toBe('00:00:00');
    expect(formatElapsedDuration(65)).toBe('00:01:05');
    expect(formatElapsedDuration(3661)).toBe('01:01:01');
    expect(formatElapsedDuration(-5)).toBe('00:00:00');
  });

  it('rounds hours up to firm increment', () => {
    expect(roundUpHours(0.01, 0.1)).toBe(0.1);
    expect(roundUpHours(0.1, 0.1)).toBe(0.1);
    expect(roundUpHours(0.11, 0.1)).toBe(0.2);
    expect(roundUpHours(0.26, 0.25)).toBe(0.5);
  });

  it('starts, tracks, and stops an active timer', async () => {
    const startPromise = service.start({ matterId: 'm-1', description: 'Client call' });
    const startReq = httpMock.expectOne('/api/time-entries/timer/start');
    expect(startReq.request.method).toBe('POST');
    startReq.flush({
      id: 'te-1',
      matterId: 'm-1',
      matterCode: 'MAT-0001',
      matterTitle: 'Lease Dispute',
      userId: 'u-1',
      userFullName: 'Elena Vance',
      entryDate: '2026-12-20',
      description: 'Client call',
      rawHours: 0,
      roundedHours: 0,
      hourlyRate: 0,
      amount: 0,
      isBillable: true,
      isRunning: true,
      timerStartedAt: new Date(Date.now() - 125_000).toISOString(),
      timerStoppedAt: null,
      invoiceLineId: null,
      createdAt: '2026-12-20T00:00:00Z',
      updatedAt: '2026-12-20T00:00:00Z',
    });

    await startPromise;
    expect(service.activeTimer()?.id).toBe('te-1');
    expect(service.elapsedSeconds()).toBeGreaterThanOrEqual(120);

    const stopPromise = service.stop({ description: 'Client call completed' });
    const stopReq = httpMock.expectOne('/api/time-entries/timer/stop');
    expect(stopReq.request.method).toBe('POST');
    stopReq.flush({
      id: 'te-1',
      matterId: 'm-1',
      matterCode: 'MAT-0001',
      matterTitle: 'Lease Dispute',
      userId: 'u-1',
      userFullName: 'Elena Vance',
      entryDate: '2026-12-20',
      description: 'Client call completed',
      rawHours: 0.03,
      roundedHours: 0.1,
      hourlyRate: 350,
      amount: 35,
      isBillable: true,
      isRunning: false,
      timerStartedAt: '2026-12-20T00:00:00Z',
      timerStoppedAt: '2026-12-20T00:02:05Z',
      invoiceLineId: null,
      createdAt: '2026-12-20T00:00:00Z',
      updatedAt: '2026-12-20T00:02:05Z',
    });

    const stopped = await stopPromise;
    expect(stopped.roundedHours).toBe(0.1);
    expect(service.activeTimer()).toBeNull();
    expect(service.lastStoppedEntry()?.id).toBe('te-1');
  });

  it('handles 204 No Content when no timer is active', async () => {
    const refreshPromise = service.refresh();
    const req = httpMock.expectOne('/api/time-entries/timer/active');
    req.flush(null, { status: 204, statusText: 'No Content' });

    const active = await refreshPromise;
    expect(active).toBeNull();
    expect(service.activeTimer()).toBeNull();
  });
});
