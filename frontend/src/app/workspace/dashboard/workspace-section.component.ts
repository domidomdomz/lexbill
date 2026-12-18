import { Component, inject } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { AuthService } from '../../core/auth/auth.service';

@Component({
  selector: 'app-workspace-section',
  standalone: true,
  imports: [RouterLink],
  template: `
    <section class="space-y-4">
      <div class="bg-white border border-slate-200 rounded-2xl p-5 sm:p-6">
        <p class="text-xs font-semibold uppercase tracking-wider text-slate-500">
          {{ auth.user()?.firm?.name }}
        </p>
        <h1 class="mt-1 text-xl sm:text-2xl font-bold text-slate-900">{{ title }}</h1>
        <p class="mt-2 text-sm text-slate-600">
          Signed in as <span class="font-medium text-slate-900">{{ auth.user()?.fullName }}</span>
          ({{ auth.user()?.role }}). Billing defaults:
          <span class="font-medium">{{ auth.user()?.firm?.currencyCode }}</span> ·
          <span class="font-medium">{{ auth.user()?.firm?.timeIncrementHours }}h</span> increment.
        </p>

        <div class="mt-5 flex flex-wrap gap-3">
          <a
            routerLink="/app/settings"
            class="inline-flex items-center px-4 py-2 rounded-lg text-sm font-semibold text-white"
            [style.background-color]="auth.firmAccentColor()"
          >
            Open Firm Settings
          </a>
        </div>
      </div>

      <div class="bg-amber-50 border border-amber-200 rounded-xl p-4 text-xs text-amber-900">
        LexBill v1 is an operating legal CRM &amp; billing workspace and is not an IOLTA client trust ledger.
      </div>
    </section>
  `,
})
export class WorkspaceSectionComponent {
  readonly auth = inject(AuthService);
  private readonly route = inject(ActivatedRoute);
  readonly title = (this.route.snapshot.data['title'] as string | undefined) ?? 'Dashboard';
}
