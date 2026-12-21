import { isPlatformBrowser } from '@angular/common';
import { HttpInterceptorFn } from '@angular/common/http';
import { Injectable, PLATFORM_ID, inject, signal } from '@angular/core';
import { finalize } from 'rxjs';

export const COLD_START_THRESHOLD_MS = 2500;

@Injectable({ providedIn: 'root' })
export class ColdStartService {
  private readonly platformId = inject(PLATFORM_ID);
  private inFlight = 0;
  private timer: ReturnType<typeof setTimeout> | null = null;
  private dismissed = false;

  readonly isWakingUp = signal(false);

  trackStart(thresholdMs = COLD_START_THRESHOLD_MS): void {
    if (!isPlatformBrowser(this.platformId)) {
      return;
    }

    this.inFlight += 1;
    if (this.inFlight === 1 && !this.dismissed && this.timer === null) {
      this.timer = setTimeout(() => {
        this.timer = null;
        if (this.inFlight > 0 && !this.dismissed) {
          this.isWakingUp.set(true);
        }
      }, thresholdMs);
    }
  }

  trackEnd(): void {
    if (!isPlatformBrowser(this.platformId)) {
      return;
    }

    this.inFlight = Math.max(0, this.inFlight - 1);
    if (this.inFlight === 0) {
      if (this.timer !== null) {
        clearTimeout(this.timer);
        this.timer = null;
      }
      this.isWakingUp.set(false);
      this.dismissed = false;
    }
  }

  dismiss(): void {
    this.dismissed = true;
    this.isWakingUp.set(false);
  }
}

export const coldStartInterceptor: HttpInterceptorFn = (req, next) => {
  if (!req.url.startsWith('/api/')) {
    return next(req);
  }

  const coldStart = inject(ColdStartService);
  coldStart.trackStart();
  return next(req).pipe(finalize(() => coldStart.trackEnd()));
};
