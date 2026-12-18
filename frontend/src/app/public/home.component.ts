import { Component } from '@angular/core';
import { RouterLink } from '@angular/router';

@Component({
  selector: 'app-home',
  standalone: true,
  imports: [RouterLink],
  template: `
    <main class="min-h-screen bg-slate-50 text-slate-900 flex flex-col justify-center px-4 py-12">
      <div class="max-w-2xl mx-auto text-center space-y-6">
        <p class="text-xs font-semibold uppercase tracking-widest text-[#1E3A5F]">
          LexBill · Operating Legal CRM &amp; Billing
        </p>
        <h1 class="text-3xl sm:text-5xl font-bold tracking-tight text-slate-900">
          Mobile-first CRM and billing built for modern law firms
        </h1>
        <p class="text-base sm:text-lg text-slate-600">
          Multi-tenant workspace for matters, conflict checks, rounded time capture, branded invoices, and A/R tracking.
        </p>
        <div class="flex flex-col sm:flex-row items-center justify-center gap-3 pt-2">
          <a
            routerLink="/register"
            class="w-full sm:w-auto px-6 py-3 rounded-xl bg-[#1E3A5F] text-white text-sm font-semibold shadow-sm hover:opacity-95"
          >
            Register Your Firm
          </a>
          <a
            routerLink="/login"
            class="w-full sm:w-auto px-6 py-3 rounded-xl bg-white border border-slate-300 text-slate-800 text-sm font-semibold hover:bg-slate-50"
          >
            Sign In
          </a>
        </div>
      </div>
    </main>
  `,
})
export class HomeComponent {}
