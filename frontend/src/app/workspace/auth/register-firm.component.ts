import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { AuthService } from '../../core/auth/auth.service';
import { parseApiError } from '../../core/http/api-error';

@Component({
  selector: 'app-register-firm',
  standalone: true,
  imports: [FormsModule, RouterLink],
  template: `
    <div class="min-h-screen flex items-center justify-center bg-slate-50 px-4 py-10">
      <div class="w-full max-w-md bg-white border border-slate-200 rounded-2xl shadow-sm p-6 sm:p-8">
        <div class="mb-6">
          <p class="text-xs font-semibold uppercase tracking-wider text-slate-500">LexBill</p>
          <h1 class="mt-1 text-2xl font-bold text-slate-900">Create your law firm workspace</h1>
          <p class="mt-1 text-sm text-slate-600">
            Self-service onboarding with default practice areas, lead stages, and 0.1h billing setup.
          </p>
        </div>

        @if (errorMessage()) {
          <div
            role="alert"
            class="mb-4 rounded-lg border border-red-200 bg-red-50 px-3.5 py-2.5 text-sm text-red-700"
          >
            {{ errorMessage() }}
          </div>
        }

        <form (ngSubmit)="onSubmit()" class="space-y-4">
          <div>
            <label for="firmName" class="block text-sm font-medium text-slate-700">Firm Name</label>
            <input
              id="firmName"
              name="firmName"
              type="text"
              required
              [(ngModel)]="firmName"
              class="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-sm focus:border-slate-900 focus:outline-none"
              placeholder="Vanguard & Reyes Law LLP"
            />
          </div>

          <div>
            <label for="fullName" class="block text-sm font-medium text-slate-700">Your Full Name</label>
            <input
              id="fullName"
              name="fullName"
              type="text"
              required
              [(ngModel)]="fullName"
              class="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-sm focus:border-slate-900 focus:outline-none"
              placeholder="Elena Reyes"
            />
          </div>

          <div>
            <label for="email" class="block text-sm font-medium text-slate-700">Work Email</label>
            <input
              id="email"
              name="email"
              type="email"
              required
              autocomplete="email"
              [(ngModel)]="email"
              class="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-sm focus:border-slate-900 focus:outline-none"
              placeholder="elena@vanguardreyes.law"
            />
          </div>

          <div>
            <label for="password" class="block text-sm font-medium text-slate-700">Password</label>
            <input
              id="password"
              name="password"
              type="password"
              required
              minlength="8"
              autocomplete="new-password"
              [(ngModel)]="password"
              class="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-sm focus:border-slate-900 focus:outline-none"
              placeholder="At least 8 chars, upper, lower, digit"
            />
          </div>

          <button
            type="submit"
            [disabled]="submitting()"
            class="w-full rounded-lg bg-[#1E3A5F] px-4 py-2.5 text-sm font-semibold text-white hover:opacity-95 disabled:opacity-60 cursor-pointer"
          >
            {{ submitting() ? 'Creating workspace…' : 'Create Firm Workspace' }}
          </button>
        </form>

        <p class="mt-6 text-center text-sm text-slate-600">
          Already have an account?
          <a routerLink="/login" class="font-semibold text-[#1E3A5F] hover:underline">Sign in</a>
        </p>
      </div>
    </div>
  `,
})
export class RegisterFirmComponent {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);

  firmName = '';
  fullName = '';
  email = '';
  password = '';
  readonly submitting = signal(false);
  readonly errorMessage = signal<string | null>(null);

  async onSubmit(): Promise<void> {
    this.errorMessage.set(null);
    this.submitting.set(true);

    try {
      await this.auth.registerFirm({
        firmName: this.firmName.trim(),
        fullName: this.fullName.trim(),
        email: this.email.trim(),
        password: this.password,
      });
      await this.router.navigateByUrl('/app/settings');
    } catch (err) {
      const apiErr = parseApiError(err);
      const firstFieldErr = Object.values(apiErr.fieldErrors)[0]?.[0];
      this.errorMessage.set(firstFieldErr ? `${apiErr.message} ${firstFieldErr}` : apiErr.message);
    } finally {
      this.submitting.set(false);
    }
  }
}
