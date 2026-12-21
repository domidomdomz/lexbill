import { Component } from '@angular/core';
import { RouterLink, RouterLinkActive } from '@angular/router';

@Component({
  selector: 'app-public-shell',
  standalone: true,
  imports: [RouterLink, RouterLinkActive],
  template: `
    <div class="min-h-screen flex flex-col bg-slate-50 text-slate-900">
      <header class="sticky top-0 z-30 border-b border-slate-200 bg-white/95 backdrop-blur">
        <div class="max-w-6xl mx-auto px-4 sm:px-6 h-16 flex items-center justify-between gap-4">
          <a routerLink="/" class="flex items-center gap-2 font-bold text-slate-900 tracking-tight">
            <span
              class="inline-flex h-8 w-8 items-center justify-center rounded-lg bg-[#1E3A5F] text-white text-sm font-bold"
              aria-hidden="true"
            >
              LB
            </span>
            <span class="text-lg">LexBill</span>
          </a>

          <nav aria-label="Primary" class="hidden md:flex items-center gap-6 text-sm font-medium text-slate-600">
            <a routerLink="/features" routerLinkActive="text-[#1E3A5F] font-semibold" class="hover:text-slate-900">
              Features
            </a>
            <a routerLink="/demo" routerLinkActive="text-[#1E3A5F] font-semibold" class="hover:text-slate-900">
              Live Demo
            </a>
            <a routerLink="/developers" routerLinkActive="text-[#1E3A5F] font-semibold" class="hover:text-slate-900">
              Developers
            </a>
            <a routerLink="/about" routerLinkActive="text-[#1E3A5F] font-semibold" class="hover:text-slate-900">
              About
            </a>
            <a routerLink="/privacy" routerLinkActive="text-[#1E3A5F] font-semibold" class="hover:text-slate-900">
              Privacy
            </a>
          </nav>

          <div class="flex items-center gap-2">
            <a
              routerLink="/login"
              class="px-3.5 py-2 rounded-lg text-sm font-medium text-slate-700 hover:bg-slate-100"
            >
              Sign In
            </a>
            <a
              routerLink="/register"
              class="px-3.5 py-2 rounded-lg bg-[#1E3A5F] text-white text-sm font-semibold shadow-sm hover:opacity-95"
            >
              Register Firm
            </a>
          </div>
        </div>

        <nav
          aria-label="Mobile"
          class="md:hidden border-t border-slate-100 px-4 py-2 flex items-center gap-4 overflow-x-auto text-xs font-medium text-slate-600"
        >
          <a routerLink="/features" routerLinkActive="text-[#1E3A5F] font-semibold" class="shrink-0">Features</a>
          <a routerLink="/demo" routerLinkActive="text-[#1E3A5F] font-semibold" class="shrink-0">Live Demo</a>
          <a routerLink="/developers" routerLinkActive="text-[#1E3A5F] font-semibold" class="shrink-0">Developers</a>
          <a routerLink="/about" routerLinkActive="text-[#1E3A5F] font-semibold" class="shrink-0">About</a>
          <a routerLink="/privacy" routerLinkActive="text-[#1E3A5F] font-semibold" class="shrink-0">Privacy</a>
        </nav>
      </header>

      <main class="flex-1">
        <ng-content />
      </main>

      <footer class="border-t border-slate-200 bg-white mt-16">
        <div class="max-w-6xl mx-auto px-4 sm:px-6 py-10 grid grid-cols-1 sm:grid-cols-3 gap-8 text-sm">
          <div class="space-y-2">
            <p class="font-bold text-slate-900">LexBill</p>
            <p class="text-slate-600">
              Mobile-first, multi-tenant Law Firm CRM and operating legal billing platform.
            </p>
          </div>

          <div class="space-y-2">
            <p class="font-semibold text-slate-900">Product</p>
            <ul class="space-y-1.5 text-slate-600">
              <li><a routerLink="/" class="hover:text-slate-900">Home</a></li>
              <li><a routerLink="/features" class="hover:text-slate-900">Features</a></li>
              <li><a routerLink="/demo" class="hover:text-slate-900">Live Demo Sandbox</a></li>
              <li><a routerLink="/about" class="hover:text-slate-900">About</a></li>
              <li><a routerLink="/contact" class="hover:text-slate-900">Contact</a></li>
              <li><a routerLink="/privacy" class="hover:text-slate-900">Privacy Policy</a></li>
            </ul>
          </div>

          <div class="space-y-2">
            <p class="font-semibold text-slate-900">Developers &amp; Agents</p>
            <ul class="space-y-1.5 text-slate-600">
              <li><a routerLink="/developers" class="hover:text-slate-900">Developer Portal</a></li>
              <li><a href="/openapi.json" class="hover:text-slate-900">OpenAPI 3.1 Spec</a></li>
              <li><a href="/llms.txt" class="hover:text-slate-900">llms.txt</a></li>
              <li><a href="/.well-known/api-catalog" class="hover:text-slate-900">RFC 9727 API Catalog</a></li>
              <li>
                <a
                  href="https://github.com/domidomdomz/lexbill"
                  target="_blank"
                  rel="noopener noreferrer"
                  class="hover:text-slate-900"
                >
                  GitHub Repository
                </a>
              </li>
            </ul>
          </div>
        </div>
        <div class="border-t border-slate-100 py-4 px-4 sm:px-6 text-center text-xs text-slate-500">
          LexBill Operating Legal CRM &amp; Billing · Built with Angular &amp; .NET 10
        </div>
      </footer>
    </div>
  `,
})
export class PublicShellComponent {}
