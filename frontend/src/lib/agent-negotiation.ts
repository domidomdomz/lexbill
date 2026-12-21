export const SITE_ORIGIN = 'https://lexbill-one.vercel.app';

export type NegotiatedFormat = 'markdown' | 'html' | 'not-acceptable';

export interface MarkdownDocument {
  path: string;
  title: string;
  body: string;
}

const PUBLIC_MARKDOWN_DOCS: Record<string, MarkdownDocument> = {
  '/': {
    path: '/',
    title: 'LexBill — Mobile-First Law Firm CRM & Billing',
    body: `# LexBill — Mobile-First Law Firm CRM & Billing

LexBill is a multi-tenant legal practice CRM and billing platform built for solo attorneys and boutique law firms.

## Core Capabilities

- **CRM & Conflict Checks:** Manage contacts, leads, and adverse-party conflict checks before opening matters.
- **Matters & Rate Cards:** Track hourly, flat-fee, and contingency matters with firm, attorney, and matter-level rate overrides.
- **Time & Expense Capture:** Run mobile-friendly timers, capture receipts, and review unbilled WIP.
- **Immutable Invoices & Client Portal:** Finalize sequential invoices with PDF generation, email delivery, and tokenized \`/i/:token\` client views.
- **Payments, Aging & Audit Log:** Record partial/full payments, monitor WIP and A/R aging buckets, and inspect firm-wide audit trails.

## Key Links

- [Features](${SITE_ORIGIN}/features)
- [Interactive Demo](${SITE_ORIGIN}/demo)
- [Developers & API](${SITE_ORIGIN}/developers)
- [About](${SITE_ORIGIN}/about)
- [Privacy](${SITE_ORIGIN}/privacy)
- [LLM Discovery Guide](${SITE_ORIGIN}/llms.txt)
- [OpenAPI 3.1 Specification](${SITE_ORIGIN}/openapi.json)
- [RFC 9727 API Catalog](${SITE_ORIGIN}/.well-known/api-catalog)
`,
  },
  '/features': {
    path: '/features',
    title: 'Features — LexBill',
    body: `# LexBill Features

## CRM & Intake
- Contacts and organization records with matter relationships
- Lead pipeline with one-click conversion to active matters
- Adverse-party conflict checking across contacts and matters

## Billing & Invoicing
- Hierarchical rate cards (firm default, user override, matter override)
- Live timer and manual time/expense entry with receipt uploads
- Draft-to-final immutable invoice workflow with PDF rendering
- Tokenized client invoice portal at \`/i/:token\`

## Financials & Governance
- Partial and full payment recording with balance reconciliation
- WIP and A/R aging reports (Current, 1–30, 31–60, 61–90, 90+ days)
- Multi-tenant firm isolation and immutable audit log

## Links
- [Home](${SITE_ORIGIN}/)
- [Interactive Demo](${SITE_ORIGIN}/demo)
- [Developers & API](${SITE_ORIGIN}/developers)
`,
  },
  '/demo': {
    path: '/demo',
    title: 'Interactive Demo — LexBill',
    body: `# LexBill Interactive Demo

Explore a pre-seeded law firm workspace with sample contacts, leads, matters, time entries, invoices, payments, and a safe Demo Outbox.

## Demo Access
- Visit [\`/demo\`](${SITE_ORIGIN}/demo) in a browser and click **Launch Demo Workspace** to sign in via \`POST /api/auth/demo-login\`.
- Reset the sandbox at any time via \`POST /api/demo/reset\`.
- Outbound invoice emails are captured in the in-app **Demo Outbox** (\`/app/demo-outbox\`).

## Links
- [Home](${SITE_ORIGIN}/)
- [Features](${SITE_ORIGIN}/features)
- [Developers & API](${SITE_ORIGIN}/developers)
`,
  },
  '/developers': {
    path: '/developers',
    title: 'Developers & API — LexBill',
    body: `# LexBill Developers & API

LexBill exposes a RESTful JSON API built on ASP.NET Core (.NET 10) with OpenAPI 3.1 documentation and first-party cookie authentication.

## Machine Discovery
- **OpenAPI 3.1 Spec:** [${SITE_ORIGIN}/openapi.json](${SITE_ORIGIN}/openapi.json)
- **RFC 9727 API Catalog:** [${SITE_ORIGIN}/.well-known/api-catalog](${SITE_ORIGIN}/.well-known/api-catalog)
- **LLM Guide:** [${SITE_ORIGIN}/llms.txt](${SITE_ORIGIN}/llms.txt)
- **Health Check:** \`GET ${SITE_ORIGIN}/api/health\`

## Key API Areas
- \`/api/auth/*\` — Firm registration, login, demo login, session inspection
- \`/api/contacts\`, \`/api/leads\`, \`/api/conflicts/check\` — CRM & conflict checks
- \`/api/matters\`, \`/api/time-entries\`, \`/api/expenses\`, \`/api/rate-cards\` — Billing core
- \`/api/invoices\`, \`/api/payments\`, \`/api/reports/*\` — Invoicing, payments, and WIP/A/R reporting
- \`/api/public/invoices/{token}\` — Public client invoice view
`,
  },
  '/about': {
    path: '/about',
    title: 'About — LexBill',
    body: `# About LexBill

LexBill is a portfolio-grade, mobile-first Law Firm CRM & Billing application designed to demonstrate clean modular monolith architecture, strict multi-tenant isolation, and agent-friendly web standards.

## Architecture
- **Backend:** .NET 10 Minimal APIs, EF Core 10, PostgreSQL 16, pure billing domain core
- **Frontend:** Angular 21 with build-time prerendered public routes and mobile-first Tailwind CSS
- **Agent Readiness:** \`Accept: text/markdown\` content negotiation, real HTTP 404s, \`/llms.txt\`, RFC 9727 \`/.well-known/api-catalog\`, and OpenAPI 3.1

## Links
- [Home](${SITE_ORIGIN}/)
- [Developers & API](${SITE_ORIGIN}/developers)
- [Privacy](${SITE_ORIGIN}/privacy)
`,
  },
  '/contact': {
    path: '/contact',
    title: 'Contact — LexBill',
    body: `# Contact LexBill

## Support & General Inquiries
- **Email:** support@lexbill.dev
- **GitHub:** https://github.com/domidomdomz/lexbill
- **Address:** 548 Market St, San Francisco, CA 94104, US

## Links
- [Home](${SITE_ORIGIN}/)
- [About](${SITE_ORIGIN}/about)
- [Developers & API](${SITE_ORIGIN}/developers)
`,
  },
  '/privacy': {
    path: '/privacy',
    title: 'Privacy Policy — LexBill',
    body: `# LexBill Privacy Policy

## Data Handling
- Firm data is strictly isolated per tenant (\`FirmId\`) at the database query layer.
- Session cookies use \`HttpOnly\`, \`SameSite=Lax\`, and \`Secure\` attributes over HTTPS.
- The public demo environment uses synthetic sample data and can be reset at any time.

## Links
- [Home](${SITE_ORIGIN}/)
- [About](${SITE_ORIGIN}/about)
`,
  },
};

const KNOWN_EXACT_HTML_ROUTES = new Set(['/login', '/register']);

const PASSTHROUGH_EXACT_PATHS = new Set([
  '/llms.txt',
  '/robots.txt',
  '/sitemap.xml',
  '/openapi.json',
  '/favicon.ico',
]);

const STATIC_ASSET_REGEX =
  /\.(?:js|mjs|cjs|css|ico|png|jpg|jpeg|gif|svg|webp|woff|woff2|ttf|eot|json|xml|txt|map|pdf|webmanifest)$/i;

export function normalizePathname(pathname: string): string {
  if (!pathname || pathname === '/') {
    return '/';
  }
  const trimmed = pathname.replace(/\/+$/, '');
  return trimmed.startsWith('/') ? trimmed : `/${trimmed}`;
}

export function isPublicMarkdownRoute(pathname: string): boolean {
  const normalized = normalizePathname(pathname);
  return Object.prototype.hasOwnProperty.call(PUBLIC_MARKDOWN_DOCS, normalized);
}

export function isKnownSpaOrPassthroughRoute(pathname: string): boolean {
  const normalized = normalizePathname(pathname);

  if (PASSTHROUGH_EXACT_PATHS.has(normalized)) {
    return true;
  }

  if (
    normalized === '/api' ||
    normalized.startsWith('/api/') ||
    normalized === '/.well-known' ||
    normalized.startsWith('/.well-known/') ||
    normalized === '/app' ||
    normalized.startsWith('/app/') ||
    normalized.startsWith('/i/')
  ) {
    return true;
  }

  if (KNOWN_EXACT_HTML_ROUTES.has(normalized)) {
    return true;
  }

  if (STATIC_ASSET_REGEX.test(normalized)) {
    return true;
  }

  return false;
}

interface MediaRange {
  type: string;
  subtype: string;
  q: number;
  specificity: number;
}

function parseAcceptHeader(acceptHeader: string): MediaRange[] {
  return acceptHeader
    .split(',')
    .map((part) => part.trim())
    .filter(Boolean)
    .map((part) => {
      const [rawType, ...params] = part.split(';').map((s) => s.trim());
      const [type = '*', subtype = '*'] = rawType.toLowerCase().split('/');
      let q = 1;
      for (const param of params) {
        const [key, value] = param.split('=').map((s) => s.trim().toLowerCase());
        if (key === 'q' && value !== undefined) {
          const parsed = Number.parseFloat(value);
          if (!Number.isNaN(parsed)) {
            q = Math.max(0, Math.min(1, parsed));
          }
        }
      }
      const specificity = type === '*' ? 0 : subtype === '*' ? 1 : 2;
      return { type, subtype, q, specificity };
    });
}

function scoreMediaType(ranges: MediaRange[], targetType: string, targetSubtype: string): number {
  let bestSpecificity = -1;
  let bestQ = 0;

  for (const range of ranges) {
    const typeMatches = range.type === '*' || range.type === targetType;
    const subtypeMatches = range.subtype === '*' || range.subtype === targetSubtype;
    if (!typeMatches || !subtypeMatches) {
      continue;
    }

    if (range.specificity > bestSpecificity || (range.specificity === bestSpecificity && range.q > bestQ)) {
      bestSpecificity = range.specificity;
      bestQ = range.q;
    }
  }

  return bestSpecificity === -1 ? 0 : bestQ;
}

export function negotiateFormat(acceptHeader: string | null): NegotiatedFormat {
  if (!acceptHeader || !acceptHeader.trim()) {
    return 'html';
  }

  const ranges = parseAcceptHeader(acceptHeader);
  if (ranges.length === 0) {
    return 'html';
  }

  const markdownQ = scoreMediaType(ranges, 'text', 'markdown');
  const htmlQ = scoreMediaType(ranges, 'text', 'html');

  if (markdownQ === 0 && htmlQ === 0) {
    return 'not-acceptable';
  }

  const explicitMarkdown = ranges.some(
    (r) => r.type === 'text' && r.subtype === 'markdown' && r.q > 0,
  );
  const explicitHtml = ranges.some(
    (r) => r.type === 'text' && r.subtype === 'html' && r.q > 0,
  );

  if (markdownQ > htmlQ) {
    return 'markdown';
  }

  if (markdownQ === htmlQ && explicitMarkdown && !explicitHtml) {
    return 'markdown';
  }

  return 'html';
}

export function getMarkdownDocument(pathname: string): MarkdownDocument | null {
  const normalized = normalizePathname(pathname);
  return PUBLIC_MARKDOWN_DOCS[normalized] ?? null;
}

function buildNotFoundResponse(pathname: string, format: NegotiatedFormat): Response {
  if (format === 'markdown') {
    const body = `# 404 Not Found

The requested route \`${pathname}\` does not exist on LexBill.

## Helpful Links

- [Home](${SITE_ORIGIN}/)
- [Features](${SITE_ORIGIN}/features)
- [Interactive Demo](${SITE_ORIGIN}/demo)
- [Developers & API](${SITE_ORIGIN}/developers)
- [LLM Discovery Guide](${SITE_ORIGIN}/llms.txt)
- [RFC 9727 API Catalog](${SITE_ORIGIN}/.well-known/api-catalog)
`;
    return new Response(body, {
      status: 404,
      headers: {
        'Content-Type': 'text/markdown; charset=utf-8',
        Vary: 'Accept',
        'Cache-Control': 'no-store',
      },
    });
  }

  const html = `<!doctype html>
<html lang="en">
<head>
  <meta charset="utf-8">
  <meta name="viewport" content="width=device-width, initial-scale=1">
  <title>404 Not Found — LexBill</title>
</head>
<body>
  <main>
    <h1>404 — Page Not Found</h1>
    <p>The requested route <code>${escapeHtml(pathname)}</code> does not exist on LexBill.</p>
    <nav aria-label="Helpful links">
      <ul>
        <li><a href="/">Home</a></li>
        <li><a href="/features">Features</a></li>
        <li><a href="/demo">Interactive Demo</a></li>
        <li><a href="/developers">Developers &amp; API</a></li>
        <li><a href="/llms.txt">llms.txt</a></li>
      </ul>
    </nav>
  </main>
</body>
</html>`;

  return new Response(html, {
    status: 404,
    headers: {
      'Content-Type': 'text/html; charset=utf-8',
      Vary: 'Accept',
      'Cache-Control': 'no-store',
    },
  });
}

function escapeHtml(input: string): string {
  return input
    .replaceAll('&', '&amp;')
    .replaceAll('<', '&lt;')
    .replaceAll('>', '&gt;')
    .replaceAll('"', '&quot;')
    .replaceAll("'", '&#39;');
}

export function handleAgentRequest(request: Request): Response | null {
  const url = new URL(request.url);
  const pathname = normalizePathname(url.pathname);

  if (isKnownSpaOrPassthroughRoute(pathname)) {
    return null;
  }

  const acceptHeader = request.headers.get('accept');
  const format = negotiateFormat(acceptHeader);

  if (isPublicMarkdownRoute(pathname)) {
    if (format === 'not-acceptable') {
      return new Response(
        '406 Not Acceptable: Supported media types for this resource are text/html and text/markdown.',
        {
          status: 406,
          headers: {
            'Content-Type': 'text/plain; charset=utf-8',
            Vary: 'Accept',
          },
        },
      );
    }

    if (format === 'markdown') {
      const doc = getMarkdownDocument(pathname);
      if (doc) {
        return new Response(doc.body, {
          status: 200,
          headers: {
            'Content-Type': 'text/markdown; charset=utf-8',
            Vary: 'Accept',
            'Cache-Control': 'public, max-age=0, s-maxage=300, stale-while-revalidate=600',
          },
        });
      }
    }

    return null;
  }

  return buildNotFoundResponse(pathname, format);
}
