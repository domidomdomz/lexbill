import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { firstValueFrom } from 'rxjs';

export type MatterStatus = 'Open' | 'OnHold' | 'Closed';
export type BillingArrangement = 'Hourly' | 'FlatFee' | 'Retainer';
export type MatterPartyRole = 'Client' | 'OpposingParty' | 'OpposingCounsel' | 'Witness' | 'Other';

export interface PracticeAreaDto {
  id: string;
  name: string;
  isActive: boolean;
  sortOrder: number;
}

export interface MatterPartyDto {
  id: string;
  matterId: string;
  contactId: string | null;
  contactName: string | null;
  name: string;
  role: MatterPartyRole;
  notes: string | null;
  createdAt: string;
}

export interface MatterDto {
  id: string;
  code: string;
  title: string;
  description: string | null;
  clientContactId: string;
  clientContactName: string;
  responsibleAttorneyId: string | null;
  responsibleAttorneyName: string | null;
  practiceAreaId: string | null;
  practiceAreaName: string | null;
  status: MatterStatus;
  billingArrangement: BillingArrangement;
  flatFeeAmount: number | null;
  retainerTarget: number | null;
  openedDate: string;
  closedDate: string | null;
  partyCount: number;
  createdAt: string;
  updatedAt: string;
}

export interface MatterDetailDto {
  id: string;
  code: string;
  title: string;
  description: string | null;
  clientContactId: string;
  clientContactName: string;
  responsibleAttorneyId: string | null;
  responsibleAttorneyName: string | null;
  practiceAreaId: string | null;
  practiceAreaName: string | null;
  status: MatterStatus;
  billingArrangement: BillingArrangement;
  flatFeeAmount: number | null;
  retainerTarget: number | null;
  openedDate: string;
  closedDate: string | null;
  parties: MatterPartyDto[];
  createdAt: string;
  updatedAt: string;
}

export interface PagedMattersResponse {
  items: MatterDto[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
}

export interface UpsertMatterRequest {
  title: string;
  description: string | null;
  clientContactId: string;
  responsibleAttorneyId: string | null;
  practiceAreaId: string | null;
  status: MatterStatus | null;
  billingArrangement: BillingArrangement;
  flatFeeAmount: number | null;
  retainerTarget: number | null;
  openedDate: string | null;
  closedDate: string | null;
}

export interface UpsertMatterPartyRequest {
  contactId: string | null;
  name: string;
  role: MatterPartyRole;
  notes: string | null;
}

export interface ListMattersParams {
  q?: string;
  status?: MatterStatus | '';
  clientContactId?: string;
  page?: number;
  pageSize?: number;
}

@Injectable({ providedIn: 'root' })
export class MattersService {
  private readonly http = inject(HttpClient);

  listPracticeAreas(): Promise<PracticeAreaDto[]> {
    return firstValueFrom(
      this.http.get<PracticeAreaDto[]>('/api/firm/practice-areas', { withCredentials: true }),
    );
  }

  list(params: ListMattersParams = {}): Promise<PagedMattersResponse> {
    let httpParams = new HttpParams();
    if (params.q?.trim()) {
      httpParams = httpParams.set('q', params.q.trim());
    }
    if (params.status) {
      httpParams = httpParams.set('status', params.status);
    }
    if (params.clientContactId) {
      httpParams = httpParams.set('clientContactId', params.clientContactId);
    }
    if (params.page) {
      httpParams = httpParams.set('page', String(params.page));
    }
    if (params.pageSize) {
      httpParams = httpParams.set('pageSize', String(params.pageSize));
    }

    return firstValueFrom(
      this.http.get<PagedMattersResponse>('/api/matters', {
        params: httpParams,
        withCredentials: true,
      }),
    );
  }

  get(id: string): Promise<MatterDetailDto> {
    return firstValueFrom(
      this.http.get<MatterDetailDto>(`/api/matters/${id}`, { withCredentials: true }),
    );
  }

  create(payload: UpsertMatterRequest): Promise<MatterDetailDto> {
    return firstValueFrom(
      this.http.post<MatterDetailDto>('/api/matters', payload, { withCredentials: true }),
    );
  }

  update(id: string, payload: UpsertMatterRequest): Promise<MatterDetailDto> {
    return firstValueFrom(
      this.http.put<MatterDetailDto>(`/api/matters/${id}`, payload, { withCredentials: true }),
    );
  }

  delete(id: string): Promise<void> {
    return firstValueFrom(
      this.http.delete<void>(`/api/matters/${id}`, { withCredentials: true }),
    );
  }

  createParty(matterId: string, payload: UpsertMatterPartyRequest): Promise<MatterPartyDto> {
    return firstValueFrom(
      this.http.post<MatterPartyDto>(`/api/matters/${matterId}/parties`, payload, {
        withCredentials: true,
      }),
    );
  }

  updateParty(
    matterId: string,
    partyId: string,
    payload: UpsertMatterPartyRequest,
  ): Promise<MatterPartyDto> {
    return firstValueFrom(
      this.http.put<MatterPartyDto>(`/api/matters/${matterId}/parties/${partyId}`, payload, {
        withCredentials: true,
      }),
    );
  }

  deleteParty(matterId: string, partyId: string): Promise<void> {
    return firstValueFrom(
      this.http.delete<void>(`/api/matters/${matterId}/parties/${partyId}`, {
        withCredentials: true,
      }),
    );
  }
}
