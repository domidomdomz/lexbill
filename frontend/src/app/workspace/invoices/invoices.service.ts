import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { firstValueFrom } from 'rxjs';

export type InvoiceStatus =
  | 'Draft'
  | 'Finalized'
  | 'Sent'
  | 'PartiallyPaid'
  | 'Paid'
  | 'Void';

export interface ManualInvoiceLineRequest {
  description: string;
  quantity: number;
  unitPrice: number;
  entryDate?: string | null;
}

export interface CreateDraftInvoiceRequest {
  matterId: string;
  timeEntryIds?: string[];
  expenseIds?: string[];
  manualLines?: ManualInvoiceLineRequest[];
  issueDate?: string | null;
  dueDate?: string | null;
  discountAmount?: number;
  taxPercent?: number | null;
  notes?: string | null;
  paymentInstructions?: string | null;
}

export interface UpdateDraftInvoiceRequest {
  issueDate: string;
  dueDate: string;
  discountAmount: number;
  taxPercent?: number | null;
  notes?: string | null;
  paymentInstructions?: string | null;
  expectedVersion?: number | null;
}

export interface InvoiceLineDto {
  id: string;
  lineType: string;
  sortOrder: number;
  entryDate: string | null;
  description: string;
  quantity: number;
  unitPrice: number;
  amount: number;
  sourceTimeEntryId: string | null;
  sourceExpenseId: string | null;
}

export interface InvoiceListItemDto {
  id: string;
  invoiceNumber: string | null;
  status: InvoiceStatus;
  matterId: string;
  matterCode: string | null;
  matterTitle: string | null;
  clientContactId: string;
  clientName: string | null;
  issueDate: string;
  dueDate: string;
  currencyCode: string;
  subtotal: number;
  discountAmount: number;
  taxAmount: number;
  totalAmount: number;
  version: number;
  createdAt: string;
  updatedAt: string;
}

export interface InvoiceDetailDto {
  id: string;
  invoiceNumber: string | null;
  status: InvoiceStatus;
  matterId: string;
  matterCode: string | null;
  matterTitle: string | null;
  clientContactId: string;
  clientName: string | null;
  clientEmail: string | null;
  issueDate: string;
  dueDate: string;
  currencyCode: string;
  taxLabel: string;
  taxPercent: number;
  subtotal: number;
  discountAmount: number;
  taxableAmount: number;
  taxAmount: number;
  totalAmount: number;
  notes: string | null;
  paymentInstructions: string | null;
  publicToken: string | null;
  pdfAttachmentId: string | null;
  finalizedAt: string | null;
  sentAt: string | null;
  voidedAt: string | null;
  voidReason: string | null;
  version: number;
  lines: InvoiceLineDto[];
  createdAt: string;
  updatedAt: string;
}

export interface SendInvoiceRequest {
  toEmail?: string | null;
  subject?: string | null;
  message?: string | null;
}

export interface SendInvoiceResponse {
  invoice: InvoiceDetailDto;
  deliveryProvider: string;
  recipientEmail: string;
  demoMessageId: string | null;
  externalMessageId: string | null;
}

export interface VoidInvoiceRequest {
  reason?: string | null;
}

export interface ListInvoicesParams {
  matterId?: string;
  clientContactId?: string;
  status?: InvoiceStatus | '';
  from?: string;
  to?: string;
}

@Injectable({ providedIn: 'root' })
export class InvoicesService {
  private readonly http = inject(HttpClient);

  list(params: ListInvoicesParams = {}): Promise<InvoiceListItemDto[]> {
    let httpParams = new HttpParams();
    if (params.matterId) {
      httpParams = httpParams.set('matterId', params.matterId);
    }
    if (params.clientContactId) {
      httpParams = httpParams.set('clientContactId', params.clientContactId);
    }
    if (params.status) {
      httpParams = httpParams.set('status', params.status);
    }
    if (params.from) {
      httpParams = httpParams.set('from', params.from);
    }
    if (params.to) {
      httpParams = httpParams.set('to', params.to);
    }

    return firstValueFrom(
      this.http.get<InvoiceListItemDto[]>('/api/invoices', {
        params: httpParams,
        withCredentials: true,
      }),
    );
  }

  get(id: string): Promise<InvoiceDetailDto> {
    return firstValueFrom(
      this.http.get<InvoiceDetailDto>(`/api/invoices/${id}`, { withCredentials: true }),
    );
  }

  createDraft(payload: CreateDraftInvoiceRequest): Promise<InvoiceDetailDto> {
    return firstValueFrom(
      this.http.post<InvoiceDetailDto>('/api/invoices', payload, { withCredentials: true }),
    );
  }

  updateDraft(id: string, payload: UpdateDraftInvoiceRequest): Promise<InvoiceDetailDto> {
    return firstValueFrom(
      this.http.put<InvoiceDetailDto>(`/api/invoices/${id}`, payload, { withCredentials: true }),
    );
  }

  deleteDraft(id: string): Promise<void> {
    return firstValueFrom(
      this.http.delete<void>(`/api/invoices/${id}`, { withCredentials: true }),
    );
  }

  finalize(id: string): Promise<InvoiceDetailDto> {
    return firstValueFrom(
      this.http.post<InvoiceDetailDto>(`/api/invoices/${id}/finalize`, null, {
        withCredentials: true,
      }),
    );
  }

  send(id: string, payload: SendInvoiceRequest = {}): Promise<SendInvoiceResponse> {
    return firstValueFrom(
      this.http.post<SendInvoiceResponse>(`/api/invoices/${id}/send`, payload, {
        withCredentials: true,
      }),
    );
  }

  voidInvoice(id: string, payload: VoidInvoiceRequest = {}): Promise<InvoiceDetailDto> {
    return firstValueFrom(
      this.http.post<InvoiceDetailDto>(`/api/invoices/${id}/void`, payload, {
        withCredentials: true,
      }),
    );
  }

  pdfUrl(id: string): string {
    return `/api/invoices/${id}/pdf`;
  }

  publicViewPath(publicToken: string): string {
    return `/i/${encodeURIComponent(publicToken)}`;
  }
}
