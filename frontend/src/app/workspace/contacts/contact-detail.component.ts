import { Component, inject, OnInit, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { AuthService } from '../../core/auth/auth.service';
import { parseApiError } from '../../core/http/api-error';
import { MatterDto, MattersService } from '../matters/matters.service';
import { ContactDto, ContactsService, ContactType } from './contacts.service';

@Component({
  selector: 'app-contact-detail',
  standalone: true,
  imports: [FormsModule, RouterLink],
  template: `
    <div class="space-y-5">
      <div class="flex flex-wrap items-center justify-between gap-2">
        <a
          routerLink="/app/contacts"
          class="text-xs font-medium text-slate-600 hover:text-slate-900"
        >
          &larr; Back to Contacts
        </a>
        @if (contact()) {
          <a
            [routerLink]="['/app/conflicts']"
            [queryParams]="{ q: contact()!.displayName }"
            class="px-3 py-1.5 rounded-lg text-xs font-semibold border border-slate-300 bg-white text-slate-700 hover:bg-slate-50"
          >
            Run Conflict Check
          </a>
        }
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

      @if (loading()) {
        <div class="bg-white border border-slate-200 rounded-2xl p-6 text-center text-sm text-slate-500">
          Loading contact…
        </div>
      } @else if (contact()) {
        <section class="bg-white border border-slate-200 rounded-2xl p-5 space-y-4">
          <div class="flex flex-col sm:flex-row sm:items-start sm:justify-between gap-3">
            <div class="min-w-0">
              <div class="flex items-center gap-2 flex-wrap">
                <h1 class="text-xl sm:text-2xl font-bold text-slate-900 break-words">
                  {{ contact()!.displayName }}
                </h1>
                <span
                  class="px-2.5 py-0.5 rounded-full text-xs font-medium"
                  [class.bg-sky-50]="contact()!.type === 'Person'"
                  [class.text-sky-700]="contact()!.type === 'Person'"
                  [class.bg-violet-50]="contact()!.type === 'Organization'"
                  [class.text-violet-700]="contact()!.type === 'Organization'"
                >
                  {{ contact()!.type }}
                </span>
              </div>
              <p class="mt-1 text-xs text-slate-500">
                {{ contact()!.email || 'No email' }} · {{ contact()!.phone || 'No phone' }}
              </p>
            </div>

            @if (auth.canWriteContacts()) {
              <div class="flex items-center gap-2 shrink-0">
                <button
                  type="button"
                  (click)="editing.set(!editing())"
                  class="px-3 py-1.5 rounded-lg text-xs font-semibold border border-slate-300 text-slate-700 hover:bg-slate-50 cursor-pointer"
                >
                  {{ editing() ? 'Cancel Edit' : 'Edit' }}
                </button>
                <button
                  type="button"
                  (click)="deleteContact()"
                  [disabled]="saving()"
                  class="px-3 py-1.5 rounded-lg text-xs font-semibold border border-red-200 text-red-600 hover:bg-red-50 cursor-pointer disabled:opacity-50"
                >
                  Delete
                </button>
              </div>
            }
          </div>

          @if (editing() && auth.canWriteContacts()) {
            <form (ngSubmit)="saveContact()" class="pt-4 border-t border-slate-100 space-y-4">
              <div class="grid grid-cols-1 sm:grid-cols-2 gap-3">
                <div>
                  <label for="editType" class="block text-xs font-medium text-slate-700">Type</label>
                  <select
                    id="editType"
                    name="type"
                    [(ngModel)]="formType"
                    class="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
                  >
                    <option value="Person">Person</option>
                    <option value="Organization">Organization</option>
                  </select>
                </div>

                @if (formType === 'Person') {
                  <div>
                    <label for="editFirstName" class="block text-xs font-medium text-slate-700">
                      First Name *
                    </label>
                    <input
                      id="editFirstName"
                      name="firstName"
                      type="text"
                      required
                      [(ngModel)]="firstName"
                      class="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
                    />
                  </div>
                  <div>
                    <label for="editLastName" class="block text-xs font-medium text-slate-700">
                      Last Name *
                    </label>
                    <input
                      id="editLastName"
                      name="lastName"
                      type="text"
                      required
                      [(ngModel)]="lastName"
                      class="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
                    />
                  </div>
                } @else {
                  <div>
                    <label for="editOrgName" class="block text-xs font-medium text-slate-700">
                      Organization Name *
                    </label>
                    <input
                      id="editOrgName"
                      name="organizationName"
                      type="text"
                      required
                      [(ngModel)]="organizationName"
                      class="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
                    />
                  </div>
                }

                <div>
                  <label for="editEmail" class="block text-xs font-medium text-slate-700">Email</label>
                  <input
                    id="editEmail"
                    name="email"
                    type="email"
                    [(ngModel)]="email"
                    class="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
                  />
                </div>

                <div>
                  <label for="editPhone" class="block text-xs font-medium text-slate-700">Phone</label>
                  <input
                    id="editPhone"
                    name="phone"
                    type="tel"
                    [(ngModel)]="phone"
                    class="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
                  />
                </div>

                <div class="sm:col-span-2">
                  <label for="editAddress" class="block text-xs font-medium text-slate-700">Address</label>
                  <input
                    id="editAddress"
                    name="address"
                    type="text"
                    [(ngModel)]="address"
                    class="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
                  />
                </div>

                <div class="sm:col-span-2">
                  <label for="editNotes" class="block text-xs font-medium text-slate-700">Notes</label>
                  <textarea
                    id="editNotes"
                    name="notes"
                    rows="3"
                    [(ngModel)]="notes"
                    class="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-sm"
                  ></textarea>
                </div>
              </div>

              <div class="flex justify-end">
                <button
                  type="submit"
                  [disabled]="saving()"
                  class="px-4 py-2 rounded-lg text-xs font-semibold text-white cursor-pointer disabled:opacity-60"
                  [style.background-color]="auth.firmAccentColor()"
                >
                  {{ saving() ? 'Saving…' : 'Save Changes' }}
                </button>
              </div>
            </form>
          } @else {
            <dl class="grid grid-cols-1 sm:grid-cols-2 gap-4 pt-3 border-t border-slate-100 text-sm">
              <div>
                <dt class="text-xs font-medium text-slate-500">Address</dt>
                <dd class="mt-0.5 text-slate-800">{{ contact()!.address || '—' }}</dd>
              </div>
              <div>
                <dt class="text-xs font-medium text-slate-500">Notes</dt>
                <dd class="mt-0.5 text-slate-800 whitespace-pre-line">{{ contact()!.notes || '—' }}</dd>
              </div>
            </dl>
          }
        </section>

        <!-- Linked Matters -->
        <section class="bg-white border border-slate-200 rounded-2xl p-5 space-y-3">
          <div class="flex items-center justify-between">
            <h2 class="text-base font-semibold text-slate-900">Matters ({{ matters().length }})</h2>
            <a routerLink="/app/matters" class="text-xs font-medium text-slate-600 hover:text-slate-900">
              All Matters &rarr;
            </a>
          </div>

          @if (matters().length === 0) {
            <p class="text-xs text-slate-500">No matters linked to this client contact yet.</p>
          } @else {
            <ul class="divide-y divide-slate-100">
              @for (matter of matters(); track matter.id) {
                <li class="py-2.5 flex items-center justify-between gap-2 text-sm">
                  <div class="min-w-0">
                    <a
                      [routerLink]="['/app/matters', matter.id]"
                      class="font-medium text-slate-900 hover:underline"
                    >
                      {{ matter.code }} · {{ matter.title }}
                    </a>
                    <p class="text-xs text-slate-500">
                      {{ matter.billingArrangement }} · {{ matter.status }}
                    </p>
                  </div>
                  <a
                    [routerLink]="['/app/matters', matter.id]"
                    class="text-xs font-medium text-slate-600 hover:text-slate-900 shrink-0"
                  >
                    Open
                  </a>
                </li>
              }
            </ul>
          }
        </section>
      }
    </div>
  `,
})
export class ContactDetailComponent implements OnInit {
  readonly auth = inject(AuthService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly contactsService = inject(ContactsService);
  private readonly mattersService = inject(MattersService);

  readonly contact = signal<ContactDto | null>(null);
  readonly matters = signal<MatterDto[]>([]);
  readonly loading = signal(false);
  readonly saving = signal(false);
  readonly editing = signal(false);
  readonly feedback = signal<string | null>(null);
  readonly errorMessage = signal<string | null>(null);

  formType: ContactType = 'Person';
  firstName = '';
  lastName = '';
  organizationName = '';
  email = '';
  phone = '';
  address = '';
  notes = '';

  async ngOnInit(): Promise<void> {
    const id = this.route.snapshot.paramMap.get('id');
    if (!id) {
      this.errorMessage.set('Missing contact ID.');
      return;
    }

    this.loading.set(true);
    this.errorMessage.set(null);
    try {
      const [contact, matterPage] = await Promise.all([
        this.contactsService.get(id),
        this.mattersService.list({ clientContactId: id, pageSize: 50 }),
      ]);
      this.setContact(contact);
      this.matters.set(matterPage.items);
    } catch (err) {
      this.errorMessage.set(parseApiError(err).message);
    } finally {
      this.loading.set(false);
    }
  }

  async saveContact(): Promise<void> {
    const current = this.contact();
    if (!current) return;

    this.saving.set(true);
    this.errorMessage.set(null);
    this.feedback.set(null);
    try {
      const updated = await this.contactsService.update(current.id, {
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
      this.setContact(updated);
      this.editing.set(false);
      this.feedback.set('Contact updated.');
    } catch (err) {
      this.errorMessage.set(parseApiError(err).message);
    } finally {
      this.saving.set(false);
    }
  }

  async deleteContact(): Promise<void> {
    const current = this.contact();
    if (!current) return;

    this.saving.set(true);
    this.errorMessage.set(null);
    try {
      await this.contactsService.delete(current.id);
      await this.router.navigateByUrl('/app/contacts');
    } catch (err) {
      this.errorMessage.set(parseApiError(err).message);
      this.saving.set(false);
    }
  }

  private setContact(contact: ContactDto): void {
    this.contact.set(contact);
    this.formType = contact.type;
    this.firstName = contact.firstName ?? '';
    this.lastName = contact.lastName ?? '';
    this.organizationName = contact.organizationName ?? '';
    this.email = contact.email ?? '';
    this.phone = contact.phone ?? '';
    this.address = contact.address ?? '';
    this.notes = contact.notes ?? '';
  }
}
