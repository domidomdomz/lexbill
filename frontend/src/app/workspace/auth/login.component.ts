import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { AuthService } from '../../core/auth/auth.service';
import { parseApiError } from '../../core/http/api-error';

@Component({
  selector: 'app-login',
  standalone: true,
  imports: [FormsModule, RouterLink],
  template: `
    <div class="min-h-screen flex items-center justify-center bg-slate-50 px-4 py-10">
      <div class="w-full max-w-md bg-white border border-slate-200 rounded-2xl shadow-sm p-6 sm:p-8">
        <div class="mb-6">
          <p class="text-xs font-semibold uppercase tracking-wider text-slate-500">LexBill</p>
          <h1 class="mt-1 text-2xl font-bold text-slate-900">Sign in to your firm</h1>
          <p class="mt-1 text-sm text-slate-600">
            Access your matters, time entries, and operating legal billing workspace.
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
            <label for="email" class="block text-sm font-medium text-slate-700">Work Email</label>
            <input
              id="email"
              name="email"
              type="email"
              required
              autocomplete="email"
              [(ngModel)]="email"
              class="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-sm focus:border-slate-900 focus:outline-none"
              placeholder="counsel@firm.com"
            />
          </div>

          <div>
            <label for="password" class="block text-sm font-medium text-slate-700">Password</label>
            <input
              id="password"
              name="password"
              type="password"
              required
              autocomplete="current-password"
              [(ngModel)]="password"
              class="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-sm focus:border-slate-900 focus:outline-none"
              placeholder="••••••••"
            />
          </div>

          <button
            type="submit"
            [disabled]="submitting()"
            class="w-full rounded-lg bg-[#1E3A5F] px-4 py-2.5 text-sm font-semibold text-white hover:opacity-95 disabled:opacity-60 cursor-pointer"
          >
            {{ submitting() ? 'Signing in…' : 'Sign In' }}
          </button>
        </form>

        <p class="mt-6 text-center text-sm text-slate-600">
          New to LexBill?
          <a routerLink="/register" class="font-semibold text-[#1E3A5F] hover:underline">
            Register your law firm
          </a>
        </p>
      </div>
    </div>
  `,
})
export class LoginComponent {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);

  email = '';
  password = '';
  readonly submitting = signal(false);
  readonly errorMessage = signal<string | null>(null);

  async onSubmit(): Promise<void> {
    this.errorMessage.set(null);
    this.submitting.set(true);

    try {
      await this.auth.login({
        email: this.email.trim(),
        password: this.password,
      });
      const returnUrl = this.route.snapshot.queryParamMap.get('returnUrl') || '/app/dashboard';
      await this.router.navigateByUrl(returnUrl);
    } catch (err) {
      this.errorMessage.set(parseApiError(err).message);
    } finally {
      this.submitting.set(false);
    }
  }
}
