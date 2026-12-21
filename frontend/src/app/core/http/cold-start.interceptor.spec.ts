import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';

import {
  COLD_START_THRESHOLD_MS,
  ColdStartService,
  coldStartInterceptor,
} from './cold-start.interceptor';

describe('coldStartInterceptor', () => {
  let http: HttpClient;
  let httpTesting: HttpTestingController;
  let coldStart: ColdStartService;

  beforeEach(() => {
    vi.useFakeTimers();
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([coldStartInterceptor])),
        provideHttpClientTesting(),
      ],
    });
    http = TestBed.inject(HttpClient);
    httpTesting = TestBed.inject(HttpTestingController);
    coldStart = TestBed.inject(ColdStartService);
  });

  afterEach(() => {
    httpTesting.verify();
    vi.useRealTimers();
  });

  it('does not show banner when /api/ request finishes before threshold', () => {
    http.get('/api/health').subscribe();
    vi.advanceTimersByTime(COLD_START_THRESHOLD_MS - 100);
    expect(coldStart.isWakingUp()).toBe(false);

    httpTesting.expectOne('/api/health').flush({ status: 'ok' });
    vi.advanceTimersByTime(5000);
    expect(coldStart.isWakingUp()).toBe(false);
  });

  it('shows waking-up banner when /api/ request exceeds threshold and clears on completion', () => {
    http.get('/api/matters').subscribe();
    vi.advanceTimersByTime(COLD_START_THRESHOLD_MS);
    expect(coldStart.isWakingUp()).toBe(true);

    httpTesting.expectOne('/api/matters').flush([]);
    expect(coldStart.isWakingUp()).toBe(false);
  });

  it('allows dismissing the banner while request is still in flight', () => {
    http.get('/api/matters').subscribe();
    vi.advanceTimersByTime(COLD_START_THRESHOLD_MS);
    expect(coldStart.isWakingUp()).toBe(true);

    coldStart.dismiss();
    expect(coldStart.isWakingUp()).toBe(false);

    httpTesting.expectOne('/api/matters').flush([]);
    expect(coldStart.isWakingUp()).toBe(false);
  });

  it('ignores non-API requests', () => {
    http.get('/openapi.json').subscribe();
    vi.advanceTimersByTime(COLD_START_THRESHOLD_MS + 1000);
    expect(coldStart.isWakingUp()).toBe(false);

    httpTesting.expectOne('/openapi.json').flush({});
  });
});
