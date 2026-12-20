import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { firstValueFrom } from 'rxjs';

export interface DemoEmailListItemDto {
  id: string;
  invoiceId: string | null;
  toEmail: string;
  toName: string | null;
  fromEmail: string;
  fromName: string | null;
  subject: string;
  relatedEntityType: string | null;
  relatedEntityId: string | null;
  createdAt: string;
}

export interface DemoEmailDetailDto {
  id: string;
  invoiceId: string | null;
  toEmail: string;
  toName: string | null;
  fromEmail: string;
  fromName: string | null;
  subject: string;
  htmlBody: string;
  textBody: string | null;
  relatedEntityType: string | null;
  relatedEntityId: string | null;
  createdAt: string;
}

@Injectable({ providedIn: 'root' })
export class DemoOutboxService {
  private readonly http = inject(HttpClient);

  list(): Promise<DemoEmailListItemDto[]> {
    return firstValueFrom(
      this.http.get<DemoEmailListItemDto[]>('/api/demo/outbox', { withCredentials: true }),
    );
  }

  get(id: string): Promise<DemoEmailDetailDto> {
    return firstValueFrom(
      this.http.get<DemoEmailDetailDto>(`/api/demo/outbox/${id}`, { withCredentials: true }),
    );
  }
}
