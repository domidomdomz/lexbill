import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import type { BillingArrangement, MatterDetailDto } from '../matters/matters.service';

export interface LeadStageDto {
  id: string;
  name: string;
  sortOrder: number;
  isWon: boolean;
  isLost: boolean;
}

export interface ActivityNoteDto {
  id: string;
  leadId: string;
  authorUserId: string;
  authorName: string;
  body: string;
  createdAt: string;
}

export interface LeadDto {
  id: string;
  title: string;
  leadStageId: string;
  leadStageName: string;
  isWonStage: boolean;
  isLostStage: boolean;
  contactId: string | null;
  contactName: string | null;
  assignedAttorneyId: string | null;
  assignedAttorneyName: string | null;
  estimatedValue: number | null;
  source: string | null;
  description: string | null;
  noteCount: number;
  createdAt: string;
  updatedAt: string;
}

export interface LeadDetailDto {
  id: string;
  title: string;
  leadStageId: string;
  leadStageName: string;
  isWonStage: boolean;
  isLostStage: boolean;
  contactId: string | null;
  contactName: string | null;
  assignedAttorneyId: string | null;
  assignedAttorneyName: string | null;
  estimatedValue: number | null;
  source: string | null;
  description: string | null;
  notes: ActivityNoteDto[];
  createdAt: string;
  updatedAt: string;
}

export interface PagedLeadsResponse {
  items: LeadDto[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
}

export interface UpsertLeadRequest {
  title: string;
  leadStageId: string;
  contactId: string | null;
  assignedAttorneyId: string | null;
  estimatedValue: number | null;
  source: string | null;
  description: string | null;
}

export interface ConvertLeadToMatterRequest {
  title?: string | null;
  description?: string | null;
  clientContactId?: string | null;
  responsibleAttorneyId?: string | null;
  practiceAreaId?: string | null;
  billingArrangement?: BillingArrangement;
  flatFeeAmount?: number | null;
  retainerTarget?: number | null;
  openedDate?: string | null;
}

export interface ListLeadsParams {
  q?: string;
  stageId?: string;
  page?: number;
  pageSize?: number;
}

@Injectable({ providedIn: 'root' })
export class LeadsService {
  private readonly http = inject(HttpClient);

  listStages(): Promise<LeadStageDto[]> {
    return firstValueFrom(
      this.http.get<LeadStageDto[]>('/api/firm/lead-stages', { withCredentials: true }),
    );
  }

  list(params: ListLeadsParams = {}): Promise<PagedLeadsResponse> {
    let httpParams = new HttpParams();
    if (params.q?.trim()) {
      httpParams = httpParams.set('q', params.q.trim());
    }
    if (params.stageId) {
      httpParams = httpParams.set('stageId', params.stageId);
    }
    if (params.page) {
      httpParams = httpParams.set('page', String(params.page));
    }
    if (params.pageSize) {
      httpParams = httpParams.set('pageSize', String(params.pageSize));
    }

    return firstValueFrom(
      this.http.get<PagedLeadsResponse>('/api/leads', {
        params: httpParams,
        withCredentials: true,
      }),
    );
  }

  get(id: string): Promise<LeadDetailDto> {
    return firstValueFrom(
      this.http.get<LeadDetailDto>(`/api/leads/${id}`, { withCredentials: true }),
    );
  }

  create(payload: UpsertLeadRequest): Promise<LeadDetailDto> {
    return firstValueFrom(
      this.http.post<LeadDetailDto>('/api/leads', payload, { withCredentials: true }),
    );
  }

  update(id: string, payload: UpsertLeadRequest): Promise<LeadDetailDto> {
    return firstValueFrom(
      this.http.put<LeadDetailDto>(`/api/leads/${id}`, payload, { withCredentials: true }),
    );
  }

  moveStage(id: string, leadStageId: string): Promise<LeadDetailDto> {
    return firstValueFrom(
      this.http.patch<LeadDetailDto>(
        `/api/leads/${id}/stage`,
        { leadStageId },
        { withCredentials: true },
      ),
    );
  }

  delete(id: string): Promise<void> {
    return firstValueFrom(
      this.http.delete<void>(`/api/leads/${id}`, { withCredentials: true }),
    );
  }

  createNote(leadId: string, body: string): Promise<ActivityNoteDto> {
    return firstValueFrom(
      this.http.post<ActivityNoteDto>(
        `/api/leads/${leadId}/notes`,
        { body },
        { withCredentials: true },
      ),
    );
  }

  deleteNote(leadId: string, noteId: string): Promise<void> {
    return firstValueFrom(
      this.http.delete<void>(`/api/leads/${leadId}/notes/${noteId}`, { withCredentials: true }),
    );
  }

  convertToMatter(leadId: string, payload: ConvertLeadToMatterRequest): Promise<MatterDetailDto> {
    return firstValueFrom(
      this.http.post<MatterDetailDto>(`/api/leads/${leadId}/convert`, payload, {
        withCredentials: true,
      }),
    );
  }
}
