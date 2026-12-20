import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { firstValueFrom } from 'rxjs';

export interface AuditEntryDto {
  id: string;
  actorUserId: string | null;
  actorName: string | null;
  actorEmail: string | null;
  actorRole: string | null;
  action: string;
  entityType: string;
  entityId: string | null;
  metadataJson: string | null;
  occurredAt: string;
}

export interface PagedAuditEntriesResponse {
  items: AuditEntryDto[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
}

export interface AuditFilterParams {
  q?: string;
  entityType?: string;
  action?: string;
  entityId?: string;
  actorUserId?: string;
  from?: string;
  to?: string;
  page?: number;
  pageSize?: number;
}

@Injectable({ providedIn: 'root' })
export class AuditService {
  private readonly http = inject(HttpClient);

  list(filters: AuditFilterParams = {}): Promise<PagedAuditEntriesResponse> {
    let params = new HttpParams();

    if (filters.q?.trim()) {
      params = params.set('q', filters.q.trim());
    }
    if (filters.entityType?.trim()) {
      params = params.set('entityType', filters.entityType.trim());
    }
    if (filters.action?.trim()) {
      params = params.set('action', filters.action.trim());
    }
    if (filters.entityId?.trim()) {
      params = params.set('entityId', filters.entityId.trim());
    }
    if (filters.actorUserId?.trim()) {
      params = params.set('actorUserId', filters.actorUserId.trim());
    }
    if (filters.from?.trim()) {
      params = params.set('from', filters.from.trim());
    }
    if (filters.to?.trim()) {
      params = params.set('to', filters.to.trim());
    }
    if (filters.page) {
      params = params.set('page', String(filters.page));
    }
    if (filters.pageSize) {
      params = params.set('pageSize', String(filters.pageSize));
    }

    return firstValueFrom(
      this.http.get<PagedAuditEntriesResponse>('/api/audit', {
        params,
        withCredentials: true,
      }),
    );
  }
}
