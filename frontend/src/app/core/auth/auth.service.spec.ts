import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import { AuthService, AuthUser } from './auth.service';

const MOCK_ADMIN: AuthUser = {
  id: '00000000-0000-0000-0000-000000000001',
  email: 'admin@lexbill.test',
  fullName: 'Ada Sterling',
  role: 'FirmAdmin',
  firm: {
    id: '00000000-0000-0000-0000-000000000010',
    name: 'Sterling LLP',
    accentColorHex: '#0F766E',
    currencyCode: 'USD',
    timeIncrementHours: 0.1,
    isDemo: false,
  },
};

describe('AuthService', () => {
  let service: AuthService;
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    service = TestBed.inject(AuthService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('logs in and populates signals including isAdmin and firmAccentColor', async () => {
    const loginPromise = service.login({ email: 'admin@lexbill.test', password: 'Password123' });

    const req = httpMock.expectOne('/api/auth/login');
    expect(req.request.method).toBe('POST');
    expect(req.request.withCredentials).toBe(true);
    req.flush(MOCK_ADMIN);

    const user = await loginPromise;
    expect(user.email).toBe('admin@lexbill.test');
    expect(service.isAuthenticated()).toBe(true);
    expect(service.isAdmin()).toBe(true);
    expect(service.firmAccentColor()).toBe('#0F766E');
  });

  it('clears user signal on 401 from /api/auth/me', async () => {
    const loadPromise = service.loadCurrentUser();

    const req = httpMock.expectOne('/api/auth/me');
    req.flush({ status: 401, detail: 'Unauthorized' }, { status: 401, statusText: 'Unauthorized' });

    const user = await loadPromise;
    expect(user).toBeNull();
    expect(service.isAuthenticated()).toBe(false);
    expect(service.initialized()).toBe(true);
  });

  it('clears user signal on logout', async () => {
    const loginPromise = service.login({ email: 'admin@lexbill.test', password: 'Password123' });
    httpMock.expectOne('/api/auth/login').flush(MOCK_ADMIN);
    await loginPromise;

    const logoutPromise = service.logout();
    const req = httpMock.expectOne('/api/auth/logout');
    expect(req.request.method).toBe('POST');
    req.flush(null, { status: 204, statusText: 'No Content' });
    await logoutPromise;

    expect(service.isAuthenticated()).toBe(false);
    expect(service.user()).toBeNull();
  });
});
