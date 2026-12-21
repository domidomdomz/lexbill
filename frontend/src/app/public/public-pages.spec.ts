import { DOCUMENT } from '@angular/common';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { Type } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { describe, expect, it } from 'vitest';
import { routes } from '../app.routes';
import { AboutComponent } from './about/about.component';
import { ContactComponent } from './contact/contact.component';
import { DemoComponent } from './demo/demo.component';
import { DevelopersComponent } from './developers/developers.component';
import { FeaturesComponent } from './features/features.component';
import { HomeComponent } from './home/home.component';
import { PrivacyComponent } from './privacy/privacy.component';

interface PublicPageCase {
  name: string;
  component: Type<unknown>;
  expectedCanonical: string;
}

const PUBLIC_PAGES: PublicPageCase[] = [
  { name: 'Home (/)', component: HomeComponent, expectedCanonical: 'https://lexbill-one.vercel.app/' },
  { name: 'Features (/features)', component: FeaturesComponent, expectedCanonical: 'https://lexbill-one.vercel.app/features' },
  { name: 'Demo (/demo)', component: DemoComponent, expectedCanonical: 'https://lexbill-one.vercel.app/demo' },
  {
    name: 'Developers (/developers)',
    component: DevelopersComponent,
    expectedCanonical: 'https://lexbill-one.vercel.app/developers',
  },
  { name: 'About (/about)', component: AboutComponent, expectedCanonical: 'https://lexbill-one.vercel.app/about' },
  { name: 'Contact (/contact)', component: ContactComponent, expectedCanonical: 'https://lexbill-one.vercel.app/contact' },
  { name: 'Privacy (/privacy)', component: PrivacyComponent, expectedCanonical: 'https://lexbill-one.vercel.app/privacy' },
];

describe('Public prerendered showcase pages', () => {
  for (const page of PUBLIC_PAGES) {
    it(`${page.name} renders one <h1>, semantic <h2>, canonical URL, and Open Graph tags`, async () => {
      await TestBed.configureTestingModule({
        imports: [page.component],
        providers: [provideRouter(routes), provideHttpClient(), provideHttpClientTesting()],
      }).compileComponents();

      const fixture = TestBed.createComponent(page.component);
      fixture.detectChanges();

      const el: HTMLElement = fixture.nativeElement;
      const h1s = el.querySelectorAll('h1');
      const h2s = el.querySelectorAll('h2');

      expect(h1s.length).toBe(1);
      expect(h1s[0].textContent?.trim().length).toBeGreaterThan(0);
      expect(h2s.length).toBeGreaterThan(0);

      const doc = TestBed.inject(DOCUMENT);
      const canonical = doc.querySelector<HTMLLinkElement>('link[rel="canonical"]');
      expect(canonical?.getAttribute('href')).toBe(page.expectedCanonical);

      const ogTitle = doc.querySelector<HTMLMetaElement>('meta[property="og:title"]');
      const ogDesc = doc.querySelector<HTMLMetaElement>('meta[property="og:description"]');
      const ogUrl = doc.querySelector<HTMLMetaElement>('meta[property="og:url"]');
      expect(ogTitle?.getAttribute('content')).toContain('LexBill');
      expect(ogDesc?.getAttribute('content')?.length).toBeGreaterThan(20);
      expect(ogUrl?.getAttribute('content')).toBe(page.expectedCanonical);
    });
  }
});
