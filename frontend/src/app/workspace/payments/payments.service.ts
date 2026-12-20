import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';

export interface PaymentAllocationDto {
  id: string;
  paymentId: string;
  invoiceId: string;
  invoiceNumber: string | null;
  invoiceStatus: string;
  amount: number;
  allocatedAt: string;
  reversedAt: string | null;
  reversalReason: string | null;
}

export interface PaymentDto {
  id: string;
  clientContactId: string;
  clientName: string | null;
  paymentDate: string;
  amount: number;
  allocatedAmount: number;
  unallocatedAmount: number;
  currencyCode: string;
  method: string;
  reference: string | null;
  notes: string | null;
  version: number;
  allocations: PaymentAllocationDto[];
  createdAt: string;
  updatedAt: string;
}

export interface OpenInvoiceForPaymentDto {
  id: string;
  invoiceNumber: string | null;
  status: string;
  matterId: string;
  matterCode: string | null;
  matterTitle: string | null;
  issueDate: string;
  dueDate: string;
  currencyCode: string;
  totalAmount: number;
  allocatedAmount: number;
  remainingBalance: number;
}

export interface PaymentAllocationItemRequest {
  invoiceId: string;
  amount: number;
}

export interface CreatePaymentRequest {
  clientContactId: string;
  paymentDate: string;
  amount: number;
  method: string;
  reference?: string | null;
  notes?: string | null;
  allocations?: PaymentAllocationItemRequest[] | null;
}

@Injectable({ providedIn: 'root' })
export class PaymentsService {
  private readonly http = inject(HttpClient);

  list(clientContactId?: string): Promise<PaymentDto[]> {
    let params = new HttpParams();
    if (clientContactId) {
      params = params.set('clientContactId', clientContactId);
    }
    return firstValueFrom(this.http.get<PaymentDto[]>('/api/payments', { params }));
  }

  listOpenInvoices(clientContactId?: string): Promise<OpenInvoiceForPaymentDto[]> {
    let params = new HttpParams();
    if (clientContactId) {
      params = params.set('clientContactId', clientContactId);
    }
    return firstValueFrom(
      this.http.get<OpenInvoiceForPaymentDto[]>('/api/payments/open-invoices', { params }),
    );
  }

  create(request: CreatePaymentRequest): Promise<PaymentDto> {
    return firstValueFrom(this.http.post<PaymentDto>('/api/payments', request));
  }

  allocate(
    paymentId: string,
    allocations: PaymentAllocationItemRequest[],
    expectedVersion?: number,
  ): Promise<PaymentDto> {
    return firstValueFrom(
      this.http.post<PaymentDto>(`/api/payments/${paymentId}/allocations`, {
        allocations,
        expectedVersion,
      }),
    );
  }

  reverseAllocation(
    paymentId: string,
    allocationId: string,
    reason?: string | null,
    expectedPaymentVersion?: number,
  ): Promise<PaymentDto> {
    return firstValueFrom(
      this.http.post<PaymentDto>(
        `/api/payments/${paymentId}/allocations/${allocationId}/reverse`,
        {
          reason: reason ?? null,
          expectedPaymentVersion,
        },
      ),
    );
  }
}
