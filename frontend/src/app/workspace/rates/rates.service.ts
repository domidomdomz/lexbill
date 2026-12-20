import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { firstValueFrom } from 'rxjs';

export type RateScope =
  | 'FirmDefault'
  | 'UserDefault'
  | 'MatterDefault'
  | 'MatterUserOverride';

export interface RateCardDto {
  id: string;
  scope: RateScope;
  matterId: string | null;
  matterCode: string | null;
  matterTitle: string | null;
  userId: string | null;
  userDisplayName: string | null;
  hourlyRate: number;
  effectiveFrom: string;
  effectiveTo: string | null;
  notes: string | null;
  createdAt: string;
  updatedAt: string;
}

export interface UpsertRateCardRequest {
  matterId: string | null;
  userId: string | null;
  hourlyRate: number;
  effectiveFrom: string;
  effectiveTo: string | null;
  notes: string | null;
}

export interface EffectiveRateResponse {
  rateCardId: string;
  hourlyRate: number;
  scope: RateScope;
  matterId: string;
  userId: string;
  asOfDate: string;
}

export interface ListRateCardsParams {
  matterId?: string;
  userId?: string;
  scope?: RateScope | '';
  activeOn?: string;
}

@Injectable({ providedIn: 'root' })
export class RatesService {
  private readonly http = inject(HttpClient);

  list(params: ListRateCardsParams = {}): Promise<RateCardDto[]> {
    let httpParams = new HttpParams();
    if (params.matterId) {
      httpParams = httpParams.set('matterId', params.matterId);
    }
    if (params.userId) {
      httpParams = httpParams.set('userId', params.userId);
    }
    if (params.scope) {
      httpParams = httpParams.set('scope', params.scope);
    }
    if (params.activeOn) {
      httpParams = httpParams.set('activeOn', params.activeOn);
    }

    return firstValueFrom(
      this.http.get<RateCardDto[]>('/api/rates', {
        params: httpParams,
        withCredentials: true,
      }),
    );
  }

  get(id: string): Promise<RateCardDto> {
    return firstValueFrom(
      this.http.get<RateCardDto>(`/api/rates/${id}`, { withCredentials: true }),
    );
  }

  create(payload: UpsertRateCardRequest): Promise<RateCardDto> {
    return firstValueFrom(
      this.http.post<RateCardDto>('/api/rates', payload, { withCredentials: true }),
    );
  }

  update(id: string, payload: UpsertRateCardRequest): Promise<RateCardDto> {
    return firstValueFrom(
      this.http.put<RateCardDto>(`/api/rates/${id}`, payload, { withCredentials: true }),
    );
  }

  delete(id: string): Promise<void> {
    return firstValueFrom(
      this.http.delete<void>(`/api/rates/${id}`, { withCredentials: true }),
    );
  }

  resolveEffective(
    matterId: string,
    userId?: string,
    asOf?: string,
  ): Promise<EffectiveRateResponse> {
    let httpParams = new HttpParams().set('matterId', matterId);
    if (userId) {
      httpParams = httpParams.set('userId', userId);
    }
    if (asOf) {
      httpParams = httpParams.set('asOf', asOf);
    }

    return firstValueFrom(
      this.http.get<EffectiveRateResponse>('/api/rates/effective', {
        params: httpParams,
        withCredentials: true,
      }),
    );
  }
}
