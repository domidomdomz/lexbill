import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { signal } from '@angular/core';
import { AuthService } from '../../core/auth/auth.service';
import { ContactsService } from '../contacts/contacts.service';
import { PaymentsComponent } from './payments.component';
import { PaymentsService } from './payments.service';

describe('PaymentsComponent', () => {
  it('loads payments for BillingAccess roles', async () => {
    const paymentsStub = {
      list: async () => [
        {
          id: 'p1',
          clientContactId: 'c1',
          clientName: 'Acme Corp',
          paymentDate: '2026-12-20',
          amount: 500,
          allocatedAmount: 500,
          unallocatedAmount: 0,
          currencyCode: 'USD',
          method: 'BankTransfer',
          reference: 'WIRE-1',
          notes: null,
          version: 1,
          allocations: [],
          createdAt: '2026-12-20T00:00:00Z',
          updatedAt: '2026-12-20T00:00:00Z',
        },
      ],
      listOpenInvoices: async () => [],
    };
    const contactsStub = { list: async () => ({ items: [] }) };
    const authStub = {
      user: signal({ role: 'FirmAdmin' }),
      firmAccentColor: () => '#1E3A5F',
    };

    await TestBed.configureTestingModule({
      imports: [PaymentsComponent],
      providers: [
        provideRouter([]),
        { provide: PaymentsService, useValue: paymentsStub },
        { provide: ContactsService, useValue: contactsStub },
        { provide: AuthService, useValue: authStub },
      ],
    }).compileComponents();

    const fixture = TestBed.createComponent(PaymentsComponent);
    fixture.detectChanges();
    await new Promise((resolve) => setTimeout(resolve, 0));
    fixture.detectChanges();

    expect(fixture.nativeElement.textContent).toContain('Payments & Allocations');
    expect(fixture.nativeElement.textContent).toContain('Acme Corp');
  });
});
