import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { firstValueFrom } from 'rxjs';

export interface AttachmentDto {
  id: string;
  fileName: string;
  contentType: string;
  sizeBytes: number;
  uploadedByUserId: string;
  createdAt: string;
}

export interface ExpenseDto {
  id: string;
  matterId: string;
  matterCode: string | null;
  matterTitle: string | null;
  userId: string;
  userFullName: string | null;
  expenseDate: string;
  category: string;
  description: string;
  amount: number;
  isBillable: boolean;
  receiptAttachmentId: string | null;
  receiptFileName: string | null;
  receiptContentType: string | null;
  invoiceLineId: string | null;
  createdAt: string;
  updatedAt: string;
}

export interface CreateExpenseRequest {
  matterId: string;
  expenseDate: string;
  category: string;
  description: string;
  amount: number;
  isBillable: boolean;
  receiptAttachmentId?: string | null;
  userId?: string | null;
}

export interface UpdateExpenseRequest {
  matterId: string;
  expenseDate: string;
  category: string;
  description: string;
  amount: number;
  isBillable: boolean;
  receiptAttachmentId?: string | null;
}

export interface ListExpensesParams {
  matterId?: string;
  userId?: string;
  billableOnly?: boolean;
  unbilledOnly?: boolean;
  from?: string;
  to?: string;
}

@Injectable({ providedIn: 'root' })
export class ExpensesService {
  private readonly http = inject(HttpClient);

  list(params: ListExpensesParams = {}): Promise<ExpenseDto[]> {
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
      this.http.get<ExpenseDto[]>('/api/expenses', {
        params: httpParams,
        withCredentials: true,
      }),
    );
  }

  get(id: string): Promise<ExpenseDto> {
    return firstValueFrom(
      this.http.get<ExpenseDto>(`/api/expenses/${id}`, { withCredentials: true }),
    );
  }

  create(payload: CreateExpenseRequest): Promise<ExpenseDto> {
    return firstValueFrom(
      this.http.post<ExpenseDto>('/api/expenses', payload, { withCredentials: true }),
    );
  }

  update(id: string, payload: UpdateExpenseRequest): Promise<ExpenseDto> {
    return firstValueFrom(
      this.http.put<ExpenseDto>(`/api/expenses/${id}`, payload, { withCredentials: true }),
    );
  }

  delete(id: string): Promise<void> {
    return firstValueFrom(
      this.http.delete<void>(`/api/expenses/${id}`, { withCredentials: true }),
    );
  }

  uploadAttachment(file: File): Promise<AttachmentDto> {
    const formData = new FormData();
    formData.append('file', file, file.name);
    return firstValueFrom(
      this.http.post<AttachmentDto>('/api/attachments', formData, { withCredentials: true }),
    );
  }

  uploadExpenseReceipt(expenseId: string, file: File): Promise<ExpenseDto> {
    const formData = new FormData();
    formData.append('file', file, file.name);
    return firstValueFrom(
      this.http.post<ExpenseDto>(`/api/expenses/${expenseId}/receipt`, formData, {
        withCredentials: true,
      }),
    );
  }

  downloadUrl(attachmentId: string): string {
    return `/api/attachments/${attachmentId}/download`;
  }
}
