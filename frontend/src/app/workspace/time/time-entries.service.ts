import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { firstValueFrom } from 'rxjs';

export interface TimeEntryDto {
  id: string;
  matterId: string;
  matterCode: string | null;
  matterTitle: string | null;
  userId: string;
  userFullName: string | null;
  entryDate: string;
  description: string;
  rawHours: number;
  roundedHours: number;
  hourlyRate: number;
  amount: number;
  isBillable: boolean;
  isRunning: boolean;
  timerStartedAt: string | null;
  timerStoppedAt: string | null;
  invoiceLineId: string | null;
  createdAt: string;
  updatedAt: string;
}

export interface CreateTimeEntryRequest {
  matterId: string;
  userId?: string | null;
  entryDate: string;
  hours: number;
  description: string;
  isBillable: boolean;
}

export interface UpdateTimeEntryRequest {
  matterId: string;
  entryDate: string;
  hours: number;
  description: string;
  isBillable: boolean;
}

export interface StartTimerRequest {
  matterId: string;
  description?: string | null;
  isBillable?: boolean;
}

export interface StopTimerRequest {
  description?: string | null;
  isBillable?: boolean | null;
  matterId?: string | null;
}

export interface ListTimeEntriesParams {
  matterId?: string;
  userId?: string;
  billableOnly?: boolean;
  unbilledOnly?: boolean;
  from?: string;
  to?: string;
}

@Injectable({ providedIn: 'root' })
export class TimeEntriesService {
  private readonly http = inject(HttpClient);

  list(params: ListTimeEntriesParams = {}): Promise<TimeEntryDto[]> {
    let httpParams = new HttpParams();
    if (params.matterId) {
      httpParams = httpParams.set('matterId', params.matterId);
    }
    if (params.userId) {
      httpParams = httpParams.set('userId', params.userId);
    }
    if (params.billableOnly) {
      httpParams = httpParams.set('billableOnly', 'true');
    }
    if (params.unbilledOnly) {
      httpParams = httpParams.set('unbilledOnly', 'true');
    }
    if (params.from) {
      httpParams = httpParams.set('from', params.from);
    }
    if (params.to) {
      httpParams = httpParams.set('to', params.to);
    }

    return firstValueFrom(
      this.http.get<TimeEntryDto[]>('/api/time-entries', {
        params: httpParams,
        withCredentials: true,
      }),
    );
  }

  get(id: string): Promise<TimeEntryDto> {
    return firstValueFrom(
      this.http.get<TimeEntryDto>(`/api/time-entries/${id}`, { withCredentials: true }),
    );
  }

  create(payload: CreateTimeEntryRequest): Promise<TimeEntryDto> {
    return firstValueFrom(
      this.http.post<TimeEntryDto>('/api/time-entries', payload, { withCredentials: true }),
    );
  }

  update(id: string, payload: UpdateTimeEntryRequest): Promise<TimeEntryDto> {
    return firstValueFrom(
      this.http.put<TimeEntryDto>(`/api/time-entries/${id}`, payload, { withCredentials: true }),
    );
  }

  delete(id: string): Promise<void> {
    return firstValueFrom(
      this.http.delete<void>(`/api/time-entries/${id}`, { withCredentials: true }),
    );
  }

  async getActiveTimer(): Promise<TimeEntryDto | null> {
    const res = await firstValueFrom(
      this.http.get<TimeEntryDto | null>('/api/time-entries/timer/active', {
        withCredentials: true,
        observe: 'response',
      }),
    );
    return res.status === 204 ? null : (res.body ?? null);
  }

  startTimer(payload: StartTimerRequest): Promise<TimeEntryDto> {
    return firstValueFrom(
      this.http.post<TimeEntryDto>('/api/time-entries/timer/start', payload, {
        withCredentials: true,
      }),
    );
  }

  stopTimer(payload?: StopTimerRequest): Promise<TimeEntryDto> {
    return firstValueFrom(
      this.http.post<TimeEntryDto>('/api/time-entries/timer/stop', payload ?? {}, {
        withCredentials: true,
      }),
    );
  }
}
