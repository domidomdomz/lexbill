import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { firstValueFrom } from 'rxjs';

export type ContactType = 'Person' | 'Organization';

export interface ContactDto {
  id: string;
  type: ContactType;
  displayName: string;
  firstName: string | null;
  lastName: string | null;
  organizationName: string | null;
  email: string | null;
  phone: string | null;
  address: string | null;
  notes: string | null;
  createdAt: string;
  updatedAt: string;
}

export interface PagedContactsResponse {
  items: ContactDto[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
}

export interface UpsertContactRequest {
  type: ContactType;
  firstName: string | null;
  lastName: string | null;
  organizationName: string | null;
  email: string | null;
  phone: string | null;
  address: string | null;
  notes: string | null;
}

export interface ListContactsParams {
  q?: string;
  type?: ContactType | '';
  page?: number;
  pageSize?: number;
}

@Injectable({ providedIn: 'root' })
export class ContactsService {
  private readonly http = inject(HttpClient);

  list(params: ListContactsParams = {}): Promise<PagedContactsResponse> {
    let httpParams = new HttpParams();
    if (params.q?.trim()) {
      httpParams = httpParams.set('q', params.q.trim());
    }
    if (params.type) {
      httpParams = httpParams.set('type', params.type);
    }
    if (params.page) {
      httpParams = httpParams.set('page', String(params.page));
    }
    if (params.pageSize) {
      httpParams = httpParams.set('pageSize', String(params.pageSize));
    }

    return firstValueFrom(
      this.http.get<PagedContactsResponse>('/api/contacts', {
        params: httpParams,
        withCredentials: true,
      }),
    );
  }

  get(id: string): Promise<ContactDto> {
    return firstValueFrom(
      this.http.get<ContactDto>(`/api/contacts/${id}`, { withCredentials: true }),
    );
  }

  create(payload: UpsertContactRequest): Promise<ContactDto> {
    return firstValueFrom(
      this.http.post<ContactDto>('/api/contacts', payload, { withCredentials: true }),
    );
  }

  update(id: string, payload: UpsertContactRequest): Promise<ContactDto> {
    return firstValueFrom(
      this.http.put<ContactDto>(`/api/contacts/${id}`, payload, { withCredentials: true }),
    );
  }

  delete(id: string): Promise<void> {
    return firstValueFrom(
      this.http.delete<void>(`/api/contacts/${id}`, { withCredentials: true }),
    );
  }
}
