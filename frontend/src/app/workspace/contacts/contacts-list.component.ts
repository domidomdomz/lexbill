import { Component, inject, OnInit, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { AuthService } from '../../core/auth/auth.service';
import { parseApiError } from '../../core/http/api-error';
import { ContactDto, ContactsService, ContactType } from './contacts.service';

@Component({
  selector: 'app-contacts-list',
  standalone: true,
  imports: [FormsModule, RouterLink],
  template: `
    <div class="space-y-5">
      <div class="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-3">
        <div>
          <h1 class="text-2xl font-bold text-slate-900">Contacts</h1>
          <p class="text-sm text-slate-600">
            Search people and organizations across your firm.
          </p>
        </div>

        <div class="flex items-center gap-2">
          <a
            routerLink="/app/conflicts"
            class="px-3 py-2 rounded-lg text-xs font-semibold border border-slate-300 bg-white text-slate-700 hover:bg-slate-50"
          >
            Conflict Check
          </a>
          @if (auth.canWriteContacts()) {
            <button
              type="button"
              (click)="toggleCreateForm()"
              class="px-3.5 py-2 rounded-lg text-xs font-semibold text-white cursor-pointer"
              [style.background-color]="auth.firmAccentColor()"
            >
              {{ showCreateForm() ? 'Close Form' : '+ New Contact' }}
            </button>
          } @else {
            <span class="px-2.5 py-1 rounded-full text-[11px] font-medium bg-slate-100 text-slate-600">
              View-only
            </span>
          }
        </div>
      </div>

      @if (feedback()) {
        <div
          role="status"
          class="rounded-lg border border-emerald-200 bg-emerald-50 px-4 py-2.5 text-sm text-emerald-800"
        >
          {{ feedback() }}
        </div>
      }

      @if (errorMessage()) {
        <div
          role="alert"
          class="rounded-lg border border-red-200 bg-red-50 px-4 py-2.5 text-sm text-red-700"
        >
          {{ errorMessage() }}
        </div>
      }

      @if (showCreateForm() && auth.canWriteContacts()) {
        <form
          (ngSubmit)="createContact()"
          class="bg-white border border-slate-200 rounded-2xl p-4 sm:p-5 space-y-4 shadow-sm"
        >
          <div class="flex items-center justify-between border-b border-slate-100 pb-3">
            <h2 class="text-base font-semibold text-slate-900">New Contact</h2>
            <div class="inline-flex rounded-lg border border-slate-200 p-0.5 bg-slate-50">
              <button
                type="button"
                (click)="formType = 'Person'"
                class="px-3 py-1 rounded-md text-xs font-medium cursor-pointer"
                [class.bg-white]="formType === 'Person'"
                [class.shadow-xs]="formType === 'Person'"
                [class.text-slate-900]="formType === 'Person'"
                [class.text-slate-500]="formType !== 'Person'"
              >
                Person
              </button>
              <button
                type="button"
                (click)="formType = 'Organization'"
                class="px-3 py-1 rounded-md text-xs font-medium cursor-pointer"
                [class.bg-white]="formType === 'Organization'"
                [class.shadow-xs]="formType === 'Organization'"
                [class.text-slate-900]="formType === 'Organization'"
                [class.text-slate-500]="formType !== 'Organization'"
              >
                Organization
              </button>
            </div>
          </div>

          <div class="grid grid-cols-1 sm:grid-cols-2 gap-3">
            @if (formType === 'Person') {
              <div>
                <label for="contactFirstName" class="block text-xs font-medium text-slate-700">
                  First Name *
                </label>
                <input
                  id="contactFirstName"
                  name="firstName"
                  type="text"
                  required
                  [(ngModel)]="firstName"
                  class="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
                  placeholder="Elena"
                />
              </div>
              <div>
                <label for="contactLastName" class="block text-xs font-medium text-slate-700">
                  Last Name *
                </label>
                <input
                  id="contactLastName"
                  name="lastName"
                  type="text"
                  required
                  [(ngModel)]="lastName"
                  class="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
                  placeholder="Vance"
                />
              </div>
            } @else {
              <div class="sm:col-span-2">
                <label for="contactOrgName" class="block text-xs font-medium text-slate-700">
                  Organization Name *
                </label>
                <input
                  id="contactOrgName"
                  name="organizationName"
                  type="text"
                  required
                  [(ngModel)]="organizationName"
                  class="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
                  placeholder="Acme Logistics Inc."
                />
              </div>
            }

            <div>
              <label for="contactEmail" class="block text-xs font-medium text-slate-700">Email</label>
              <input
                id="contactEmail"
                name="email"
                type="email"
                [(ngModel)]="email"
                class="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
                placeholder="contact@example.com"
              />
            </div>

            <div>
              <label for="contactPhone" class="block text-xs font-medium text-slate-700">Phone</label>
              <input
                id="contactPhone"
                name="phone"
                type="tel"
                [(ngModel)]="phone"
                class="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
                placeholder="+1 (555) 234-5678"
              />
            </div>

            <div class="sm:col-span-2">
              <label for="contactAddress" class="block text-xs font-medium text-slate-700">Address</label>
              <input
                id="contactAddress"
                name="address"
                type="text"
                [(ngModel)]="address"
                class="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
                placeholder="100 Main St, Suite 400"
              />
            </div>

            <div class="sm:col-span-2">
              <label for="contactNotes" class="block text-xs font-medium text-slate-700">Notes</label>
              <textarea
                id="contactNotes"
                name="notes"
                rows="2"
                [(ngModel)]="notes"
                class="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
                placeholder="Billing preference, referral source, or intake notes"
              ></textarea>
            </div>
          </div>

          <div class="flex justify-end gap-2">
            <button
              type="button"
              (click)="showCreateForm.set(false)"
              class="px-3.5 py-2 rounded-lg text-xs font-medium border border-slate-300 text-slate-700 hover:bg-slate-50 cursor-pointer"
            >
              Cancel
            </button>
            <button
              type="submit"
              [disabled]="saving()"
              class="px-4 py-2 rounded-lg text-xs font-semibold text-white cursor-pointer disabled:opacity-60"
              [style.background-color]="auth.firmAccentColor()"
            >
              {{ saving() ? 'Saving…' : 'Create Contact' }}
            </button>
          </div>
        </form>
      }

      <!-- Search & Type Filter -->
      <section class="bg-white border border-slate-200 rounded-2xl p-4 space-y-3">
        <form (ngSubmit)="onSearch()" class="flex gap-2">
          <input
            type="search"
            name="searchQuery"
            [(ngModel)]="searchQuery"
            placeholder="Search name, email, or phone…"
            aria-label="Search contacts"
            class="flex-1 min-w-0 rounded-lg border border-slate-300 px-3 py-2 text-sm"
          />
          <button
            type="submit"
            class="px-3.5 py-2 rounded-lg text-xs font-semibold text-white shrink-0 cursor-pointer"
            [style.background-color]="auth.firmAccentColor()"
          >
            Search
          </button>
        </form>

        <div class="flex flex-wrap items-center gap-2">
          @for (option of typeFilters; track option.value) {
            <button
              type="button"
              (click)="selectTypeFilter(option.value)"
              class="px-3 py-1.5 rounded-full text-xs font-medium border transition-colors cursor-pointer"
              [class.bg-slate-900]="typeFilter() === option.value"
              [class.text-white]="typeFilter() === option.value"
              [class.border-slate-900]="typeFilter() === option.value"
              [class.bg-white]="typeFilter() !== option.value"
              [class.text-slate-600]="typeFilter() !== option.value"
              [class.border-slate-200]="typeFilter() !== option.value"
            >
              {{ option.label }}
            </button>
          }
          <span class="ml-auto text-xs text-slate-500">
            {{ totalCount() }} {{ totalCount() === 1 ? 'contact' : 'contacts' }}
          </span>
        </div>
      </section>

      <!-- Results -->
      @if (loading()) {
        <div class="bg-white border border-slate-200 rounded-2xl p-6 text-center text-sm text-slate-500">
          Loading contacts…
        </div>
      } @else if (contacts().length === 0) {
        <div class="bg-white border border-slate-200 rounded-2xl p-6 text-center space-y-2">
          <p class="text-sm font-medium text-slate-800">No contacts found.</p>
          <p class="text-xs text-slate-500">
            Try another search query or add your first client contact.
          </p>
        </div>
      } @else {
        <ul class="space-y-3" aria-label="Contacts list">
          @for (contact of contacts(); track contact.id) {
            <li class="bg-white border border-slate-200 rounded-2xl p-4 hover:border-slate-300 transition-colors">
              <div class="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-3">
                <div class="min-w-0 space-y-1">
                  <div class="flex items-center gap-2 flex-wrap">
                    <a
                      [routerLink]="['/app/contacts', contact.id]"
                      class="text-sm font-semibold text-slate-900 hover:underline truncate"
                    >
                      {{ contact.displayName }}
                    </a>
                    <span
                      class="inline-flex items-center px-2 py-0.5 rounded-full text-[11px] font-medium"
                      [class.bg-sky-50]="contact.type === 'Person'"
                      [class.text-sky-700]="contact.type === 'Person'"
                      [class.bg-violet-50]="contact.type === 'Organization'"
                      [class.text-violet-700]="contact.type === 'Organization'"
                    >
                      {{ contact.type }}
                    </span>
                  </div>
                  <div class="flex flex-wrap gap-x-3 gap-y-0.5 text-xs text-slate-500">
                    @if (contact.email) {
                      <span class="truncate">{{ contact.email }}</span>
                    }
                    @if (contact.phone) {
                      <span>{{ contact.phone }}</span>
                    }
                    @if (!contact.email && !contact.phone) {
                      <span>No email or phone on file</span>
                    }
                  </div>
                </div>

                <div class="flex items-center gap-2 shrink-0">
                  <a
                    [routerLink]="['/app/conflicts']"
                    [queryParams]="{ q: contact.displayName }"
                    class="px-2.5 py-1.5 rounded-lg text-xs font-medium border border-slate-200 text-slate-700 hover:bg-slate-50"
                  >
                    Conflict Check
                  </a>
                  <a
                    [routerLink]="['/app/contacts', contact.id]"
                    class="px-2.5 py-1.5 rounded-lg text-xs font-semibold text-white"
                    [style.background-color]="auth.firmAccentColor()"
                  >
                    View
                  </a>
                </div>
              </div>
            </li>
          }
        </ul>

        @if (totalPages() > 1) {
          <div class="flex items-center justify-between pt-2">
            <button
              type="button"
              [disabled]="page() <= 1"
              (click)="goToPage(page() - 1)"
              class="px-3 py-1.5 rounded-lg text-xs font-medium border border-slate-200 bg-white text-slate-700 disabled:opacity-40 cursor-pointer"
            >
              Previous
            </button>
            <span class="text-xs text-slate-500">Page {{ page() }} of {{ totalPages() }}</span>
            <button
              type="button"
              [disabled]="page() >= totalPages()"
              (click)="goToPage(page() + 1)"
              class="px-3 py-1.5 rounded-lg text-xs font-medium border border-slate-200 bg-white text-slate-700 disabled:opacity-40 cursor-pointer"
            >
              Next
            </button>
          </div>
        }
      }
    </div>
  `,
})
export class ContactsListComponent implements OnInit {
  readonly auth = inject(AuthService);
  private readonly contactsService = inject(ContactsService);

  readonly typeFilters: { label: string; value: ContactType | '' }[] = [
    { label: 'All', value: '' },
    { label: 'People', value: 'Person' },
    { label: 'Organizations', value: 'Organization' },
  ];

  readonly contacts = signal<ContactDto[]>([]);
  readonly loading = signal(false);
  readonly saving = signal(false);
  readonly showCreateForm = signal(false);
  readonly typeFilter = signal<ContactType | ''>('');
  readonly page = signal(1);
  readonly totalCount = signal(0);
  readonly totalPages = signal(0);
  readonly feedback = signal<string | null>(null);
  readonly errorMessage = signal<string | null>(null);

  searchQuery = '';
  formType: ContactType = 'Person';
  firstName = '';
  lastName = '';
  organizationName = '';
  email = '';
  phone = '';
  address = '';
  notes = '';

  async ngOnInit(): Promise<void> {
    await this.loadContacts();
  }

  toggleCreateForm(): void {
    this.showCreateForm.update((open) => !open);
    this.errorMessage.set(null);
  }

  async onSearch(): Promise<void> {
    this.page.set(1);
    await this.loadContacts();
  }

  async selectTypeFilter(type: ContactType | ''): Promise<void> {
    this.typeFilter.set(type);
    this.page.set(1);
    await this.loadContacts();
  }

  async goToPage(nextPage: number): Promise<void> {
    this.page.set(nextPage);
    await this.loadContacts();
  }

  async loadContacts(): Promise<void> {
    this.loading.set(true);
    this.errorMessage.set(null);
    try {
      const response = await this.contactsService.list({
        q: this.searchQuery,
        type: this.typeFilter(),
        page: this.page(),
        pageSize: 20,
      });
      this.contacts.set(response.items);
      this.totalCount.set(response.totalCount);
      this.totalPages.set(response.totalPages);
    } catch (err) {
      this.errorMessage.set(parseApiError(err).message);
    } finally {
      this.loading.set(false);
    }
  }

  async createContact(): Promise<void> {
    this.saving.set(true);
    this.errorMessage.set(null);
    this.feedback.set(null);
    try {
      const created = await this.contactsService.create({
        type: this.formType,
        firstName: this.formType === 'Person' ? this.firstName.trim() || null : null,
        lastName: this.formType === 'Person' ? this.lastName.trim() || null : null,
        organizationName:
          this.formType === 'Organization' ? this.organizationName.trim() || null : null,
        email: this.email.trim() || null,
        phone: this.phone.trim() || null,
        address: this.address.trim() || null,
        notes: this.notes.trim() || null,
      });
      this.resetForm();
      this.showCreateForm.set(false);
      this.feedback.set(`Created contact "${created.displayName}".`);
      this.page.set(1);
      await this.loadContacts();
    } catch (err) {
      this.errorMessage.set(parseApiError(err).message);
    } finally {
      this.saving.set(false);
    }
  }

  private resetForm(): void {
    this.firstName = '';
    this.lastName = '';
    this.organizationName = '';
    this.email = '';
    this.phone = '';
    this.address = '';
    this.notes = '';
  }
}
