import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { computed, inject, Injectable, PLATFORM_ID, signal } from '@angular/core';
import { isPlatformBrowser } from '@angular/common';
import { firstValueFrom } from 'rxjs';

export interface FirmSummary {
  id: string;
  name: string;
  accentColorHex: string;
  currencyCode: string;
  timeIncrementHours: number;
  isDemo: boolean;
}

export interface AuthUser {
  id: string;
  email: string;
  fullName: string;
  role: 'FirmAdmin' | 'Attorney' | 'Billing' | 'Staff';
  firm: FirmSummary;
}

export interface RegisterFirmPayload {
  firmName: string;
  fullName: string;
  email: string;
  password: string;
}

export interface LoginPayload {
  email: string;
  password: string;
}

@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly platformId = inject(PLATFORM_ID);

  private readonly userSignal = signal<AuthUser | null>(null);
  private readonly initializedSignal = signal(false);
  private inflightLoad: Promise<AuthUser | null> | null = null;

  readonly user = this.userSignal.asReadonly();
  readonly initialized = this.initializedSignal.asReadonly();
  readonly isAuthenticated = computed(() => this.userSignal() !== null);
  readonly isAdmin = computed(() => this.userSignal()?.role === 'FirmAdmin');
  readonly canWriteContacts = computed(() => {
    const role = this.userSignal()?.role;
    return role === 'FirmAdmin' || role === 'Attorney' || role === 'Staff';
  });
  readonly canManageLegalOps = computed(() => {
    const role = this.userSignal()?.role;
    return role === 'FirmAdmin' || role === 'Attorney';
  });
  readonly canManageBilling = computed(() => {
    const role = this.userSignal()?.role;
    return role === 'FirmAdmin' || role === 'Billing';
  });
  readonly firmAccentColor = computed(() => this.userSignal()?.firm.accentColorHex ?? '#1E3A5F');

  async ensureLoaded(): Promise<AuthUser | null> {
    if (!isPlatformBrowser(this.platformId)) {
      return null;
    }

    if (this.initializedSignal()) {
      return this.userSignal();
    }

    if (!this.inflightLoad) {
      this.inflightLoad = this.loadCurrentUser().finally(() => {
        this.inflightLoad = null;
      });
    }

    return this.inflightLoad;
  }

  async loadCurrentUser(): Promise<AuthUser | null> {
    try {
      const user = await firstValueFrom(
        this.http.get<AuthUser>('/api/auth/me', { withCredentials: true }),
      );
      this.userSignal.set(user);
      this.initializedSignal.set(true);
      return user;
    } catch (err) {
      if (err instanceof HttpErrorResponse && err.status === 401) {
        this.userSignal.set(null);
        this.initializedSignal.set(true);
        return null;
      }
      this.userSignal.set(null);
      this.initializedSignal.set(true);
      return null;
    }
  }

  async login(payload: LoginPayload): Promise<AuthUser> {
    const user = await firstValueFrom(
      this.http.post<AuthUser>('/api/auth/login', payload, { withCredentials: true }),
    );
    this.userSignal.set(user);
    this.initializedSignal.set(true);
    return user;
  }

  async demoLogin(role: 'FirmAdmin' | 'Attorney' | 'Billing'): Promise<AuthUser> {
    const user = await firstValueFrom(
      this.http.post<AuthUser>('/api/auth/demo-login', { role }, { withCredentials: true }),
    );
    this.userSignal.set(user);
    this.initializedSignal.set(true);
    return user;
  }

  async registerFirm(payload: RegisterFirmPayload): Promise<AuthUser> {
    const user = await firstValueFrom(
      this.http.post<AuthUser>('/api/auth/register-firm', payload, { withCredentials: true }),
    );
    this.userSignal.set(user);
    this.initializedSignal.set(true);
    return user;
  }

  async logout(): Promise<void> {
    try {
      await firstValueFrom(
        this.http.post<void>('/api/auth/logout', null, { withCredentials: true }),
      );
    } finally {
      this.userSignal.set(null);
      this.initializedSignal.set(true);
    }
  }

  updateFirmSummary(partial: Partial<FirmSummary>): void {
    const current = this.userSignal();
    if (!current) {
      return;
    }

    this.userSignal.set({
      ...current,
      firm: {
        ...current.firm,
        ...partial,
      },
    });
  }
}
