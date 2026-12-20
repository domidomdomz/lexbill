import { isPlatformBrowser } from '@angular/common';
import { computed, inject, Injectable, OnDestroy, PLATFORM_ID, signal } from '@angular/core';
import { parseApiError } from '../../core/http/api-error';
import {
  StartTimerRequest,
  StopTimerRequest,
  TimeEntriesService,
  TimeEntryDto,
} from './time-entries.service';

export function formatElapsedDuration(totalSeconds: number): string {
  const clamped = Math.max(0, Math.floor(totalSeconds));
  const hours = Math.floor(clamped / 3600);
  const minutes = Math.floor((clamped % 3600) / 60);
  const seconds = clamped % 60;
  return [hours, minutes, seconds].map((n) => String(n).padStart(2, '0')).join(':');
}

export function roundUpHours(hours: number, increment: number): number {
  if (!Number.isFinite(hours) || hours <= 0) {
    return 0;
  }
  const inc = increment > 0 ? increment : 0.1;
  const steps = Math.ceil((hours - 1e-9) / inc);
  return Math.round(steps * inc * 100) / 100;
}

@Injectable({ providedIn: 'root' })
export class TimerStateService implements OnDestroy {
  private readonly timeEntries = inject(TimeEntriesService);
  private readonly platformId = inject(PLATFORM_ID);

  private readonly activeTimerSignal = signal<TimeEntryDto | null>(null);
  private readonly nowMsSignal = signal<number>(Date.now());
  private readonly busySignal = signal(false);
  private readonly errorSignal = signal<string | null>(null);
  private readonly lastStoppedSignal = signal<TimeEntryDto | null>(null);

  private tickerHandle: ReturnType<typeof setInterval> | null = null;

  readonly activeTimer = this.activeTimerSignal.asReadonly();
  readonly busy = this.busySignal.asReadonly();
  readonly errorMessage = this.errorSignal.asReadonly();
  readonly lastStoppedEntry = this.lastStoppedSignal.asReadonly();

  readonly elapsedSeconds = computed(() => {
    const active = this.activeTimerSignal();
    if (!active?.timerStartedAt) {
      return 0;
    }
    const startedMs = Date.parse(active.timerStartedAt);
    if (Number.isNaN(startedMs)) {
      return 0;
    }
    return Math.max(0, Math.floor((this.nowMsSignal() - startedMs) / 1000));
  });

  readonly formattedElapsed = computed(() => formatElapsedDuration(this.elapsedSeconds()));

  async refresh(): Promise<TimeEntryDto | null> {
    if (!isPlatformBrowser(this.platformId)) {
      return null;
    }
    this.errorSignal.set(null);
    try {
      const active = await this.timeEntries.getActiveTimer();
      this.setActiveTimer(active);
      return active;
    } catch {
      return null;
    }
  }

  async start(payload: StartTimerRequest): Promise<TimeEntryDto> {
    this.busySignal.set(true);
    this.errorSignal.set(null);
    try {
      const started = await this.timeEntries.startTimer(payload);
      this.setActiveTimer(started);
      return started;
    } catch (err) {
      this.errorSignal.set(parseApiError(err).message);
      throw err;
    } finally {
      this.busySignal.set(false);
    }
  }

  async stop(payload?: StopTimerRequest): Promise<TimeEntryDto> {
    this.busySignal.set(true);
    this.errorSignal.set(null);
    try {
      const stopped = await this.timeEntries.stopTimer(payload);
      this.setActiveTimer(null);
      this.lastStoppedSignal.set(stopped);
      return stopped;
    } catch (err) {
      this.errorSignal.set(parseApiError(err).message);
      throw err;
    } finally {
      this.busySignal.set(false);
    }
  }

  clearError(): void {
    this.errorSignal.set(null);
  }

  clear(): void {
    this.setActiveTimer(null);
    this.errorSignal.set(null);
    this.lastStoppedSignal.set(null);
  }

  ngOnDestroy(): void {
    this.stopTicker();
  }

  private setActiveTimer(entry: TimeEntryDto | null): void {
    this.activeTimerSignal.set(entry);
    this.nowMsSignal.set(Date.now());
    if (entry && isPlatformBrowser(this.platformId)) {
      this.startTicker();
    } else {
      this.stopTicker();
    }
  }

  private startTicker(): void {
    if (this.tickerHandle !== null) {
      return;
    }
    this.tickerHandle = setInterval(() => {
      this.nowMsSignal.set(Date.now());
    }, 1000);
  }

  private stopTicker(): void {
    if (this.tickerHandle !== null) {
      clearInterval(this.tickerHandle);
      this.tickerHandle = null;
    }
  }
}
