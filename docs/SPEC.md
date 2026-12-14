# LexBill — Law Firm CRM & Billing Product & Technical Specification (v1)

Date: 2026-12-14
Status: Ready for review

## 1. Goals

1. Provide a **mobile-first, multi-tenant Law Firm CRM & Billing web application** built as a modular monolith with vertical slices (`.NET 10 LTS` + PostgreSQL 16 + Angular).
2. Support **self-service firm onboarding** (`/register`) and **zero-friction public demo access** (`/demo`) with one-click role logins, resettable demo data, and firm-level customization so prospective law firms and recruiters can test the full workflow immediately.
3. Deliver complete **operating legal billing** workflows: Contacts, Leads pipeline, Conflict Check, Matters, Rate Cards, Mobile Timer & Expenses (with receipt uploads), Immutable Invoices (PDF + email/outbox + branded public `/i/:token` client view), Manual Payments & Allocations, WIP/A/R Reports, and Audit Logging.
4. Run entirely on **$0 free-tier cloud platforms** (Vercel, Koyeb/Cloud Run/Render, Neon PostgreSQL, Cloudflare R2, Resend/Brevo, Sentry) while remaining 100% runnable locally via Docker Compose.
5. Achieve a **high `is-agentic.com` score** via build-time prerendered public pages, `Accept: text/markdown` content negotiation, real HTTP 404s, `/llms.txt`, RFC 9727 `/.well-known/api-catalog`, OpenAPI 3.1 (`/openapi.json`), and a public developer portal (`/developers`).

---

## 2. Out of Scope for v1 (Documented Extension Seams)

- **Trust / IOLTA Accounting:** Legally regulated client trust ledgers are excluded from v1. `Matter.BillingArrangement` supports `Hourly`, `FlatFee`, and `Retainer` tracking for operating billing only, with a clear UI disclaimer that LexBill v1 is not an IOLTA trust ledger.
- **Live Online Card Checkout:** Payments in v1 are manually recorded; `IPaymentProvider` defines the seam for future Stripe/PayMongo integration on `/i/:token`.
- **Subdomain-per-Tenant Routing:** v1 uses single-domain JWT-scoped multi-tenancy so free `*.vercel.app` deployments work with zero custom DNS cost.
- **Document Management (DMS), E-Signature, Court Calendaring/Deadlines, and LEDES E-Billing:** Deferred to v2+.

---

## 3. User Roles & Permission Matrix

| Capability | `FirmAdmin` | `Attorney` | `Billing` | `Staff` |
| :--- | :---: | :---: | :---: | :---: |
| Manage firm branding, billing settings, practice areas, lead stages | Yes | No | No | No |
| Invite/manage firm users & roles | Yes | No | No | No |
| Manage Rate Cards | Yes | No | Yes | No |
| Contacts (create/edit/view) | Yes | Yes | View | Yes |
| Leads & Activity Notes (create/edit/move stage) | Yes | Yes | View | View |
| Run Conflict Check | Yes | Yes | Yes | Yes |
| Matters & Matter Parties (create/edit/convert from lead) | Yes | Yes | View | View |
| Log & edit own unbilled Time Entries and Expenses | Yes | Yes | Yes | Yes |
| Edit any user's unbilled Time Entries and Expenses | Yes | No | Yes | No |
| Create, finalize, send, and void Invoices | Yes | No | Yes | No |
| Record & reverse Payments / Allocations | Yes | No | Yes | No |
| View Dashboard & Financial Reports (WIP, A/R, Billed vs. Collected) | Yes | Own matters | Yes | No |
| View Audit Log | Yes | No | No | No |
| View Demo Outbox (when `Firm.IsDemo == true`) | Yes | Yes | Yes | Yes |

Authorization policies:
- `AdminOnly` (`FirmAdmin`)
- `BillingAccess` (`FirmAdmin`, `Billing`)
- `LegalOps` (`FirmAdmin`, `Attorney`)
- `ReportsAccess` (`FirmAdmin`, `Billing`, `Attorney`)
- `AnyMember` (`FirmAdmin`, `Attorney`, `Billing`, `Staff`)

---

## 4. Architecture & Repository Layout

```text
lexbill/
  .gitignore
  .env.example
  docker-compose.yml                # PostgreSQL 16 (+ Mailpit for local email preview)
  README.md
  docs/
    SPEC.md                         # This specification
    PLAN.md                         # Phased implementation master plan
    QA-CHECKLIST.md                 # Mobile, multi-tenant, agentic & deploy QA
  .cursor/
    plans/
      phase_1_...plan.md            # One Cursor plan file per phase
  .github/
    workflows/ci.yml
  backend/
    Directory.Build.props           # net10.0, nullable enable, WarningsAsErrors
    LexBill.sln
    Dockerfile                      # Multi-stage Linux container for Koyeb/Render/Cloud Run
    src/LexBill.Api/
      Program.cs
      Domain/Billing/               # Pure C# billing math (zero EF, zero ASP.NET)
      Common/
        Tenancy/                    # ITenantContext, ITenantOwned
        Errors/                     # Result<T>, DomainError, ProblemDetails mapper
        Time/                       # IClock
        Storage/                    # IFileStorage (LocalDisk + S3/R2)
        Email/                      # IEmailSender (Resend/Brevo + DemoOutbox + Smtp/Console dev)
        Pdf/                        # IInvoicePdfGenerator (QuestPDF)
        Payments/                   # IPaymentProvider seam
        Audit/                      # IAuditWriter
      Persistence/
        AppDbContext.cs             # Global query filters + SaveChanges tenant guards
        Configurations/
        Migrations/
        Seeding/                    # Idempotent Demo Firm seeder & resetter
      Features/
        Auth/                       # Register firm, login, refresh, logout, demo login, me
        FirmSettings/               # Branding, logo upload, billing config, practice areas, lead stages, users
        Contacts/
        Leads/
        Conflicts/
        Matters/
        Rates/
        TimeEntries/
        Expenses/
        Attachments/
        Invoices/
        ClientPortal/               # Public GET /api/public/invoices/{token} & PDF download
        Payments/
        Reports/
        Audit/
        Demo/                       # Demo summary, outbox viewer, reset demo data
    tests/
      LexBill.UnitTests/            # xUnit TDD tests for Domain/Billing & validators
      LexBill.IntegrationTests/     # Testcontainers Postgres 16 + cross-tenant tests per slice
      LexBill.ArchTests/            # NetArchTest vertical-slice boundary rules
  frontend/
    angular.json                    # @angular/ssr with outputMode: "static"
    package.json
    vercel.json                     # /api/* rewrite proxy + cache headers
    middleware.ts                   # Accept: text/markdown negotiation & real HTTP 404s
    public/
      llms.txt
      robots.txt
      sitemap.xml
      openapi.json                  # Exported from backend OpenAPI 3.1
      .well-known/api-catalog       # RFC 9727 linkset
    src/
      app/
        core/                       # Auth state, HTTP interceptors, cold-start detector, generated API types
        public/                     # Prerendered showcase: /, /features, /demo, /developers, /about, /privacy
        portal/                     # Client Invoice View: /i/:token (noindex)
        workspace/                  # Mobile-first authenticated CRM & Billing app: /app/**
    e2e/                            # Playwright E2E (mobile 390px + desktop 1280px)
```

### Architectural Guardrails
1. **Pure Billing Core:** All financial and time math lives exclusively in `Domain/Billing/` with zero dependency on EF Core or ASP.NET Core.
2. **Vertical Slice Isolation:** A feature under `Features/<SliceA>/` must never directly reference types inside `Features/<SliceB>/`. Shared cross-slice lookups use narrow interfaces in `Common/`. Enforced in CI by `LexBill.ArchTests` (`NetArchTest`).
3. **Database Access:** Single `AppDbContext` with PostgreSQL `Npgsql`, `xmin` optimistic concurrency tokens (`UseXminAsConcurrencyToken()`), and `pg_trgm` enabled for fuzzy search & conflict checks.
4. **OpenAPI Contract:** The `.NET` API generates an OpenAPI 3.1 document exported to `frontend/public/openapi.json` and used to generate TypeScript types (`openapi-typescript`) for Angular.

---

## 5. Multi-Tenancy, Auth & Demo Sandbox

### Tenant Isolation Rules
- Every tenant-owned table has a non-null `FirmId` (`uuid`, indexed) implementing `ITenantOwned`.
- `ITenantContext` derives `FirmId`, `UserId`, `Role`, and `IsDemo` strictly from the verified JWT cookie claims — never from client headers, route params, or request bodies.
- `AppDbContext` applies an EF Core Global Query Filter (`e.FirmId == _tenantContext.FirmId`) on every `ITenantOwned` entity.
- `AppDbContext.SaveChangesAsync` stamps `FirmId` on added entities and throws an exception if any modified/deleted entity has a mismatched `FirmId`.
- Any cross-tenant lookup returns **HTTP 404 Not Found** (never `403`), preventing tenant ID enumeration.

### Authentication & Sessions
- ASP.NET Core Identity password hashing with JWT access tokens (15 min TTL) and rotating opaque refresh tokens (7 day TTL, hashed in DB) stored in **`HttpOnly`, `SameSite=Lax`, `Secure`** cookies.
- Frontend proxies `/api/*` through Vercel (`vercel.json`) so cookies are strictly first-party on the same origin.
- State-changing requests (`POST`/`PUT`/`PATCH`/`DELETE`) verify `Origin`/`Referer` matches allowed origins.
- Self-service `POST /api/auth/register-firm` creates a new `Firm` (with default practice areas, default lead stages, `0.1h` increment, `USD` currency, `INV-` prefix) and its `FirmAdmin` user in one transaction.

### Firm Customization
- Stored on `Firm` + `PracticeArea` + `LeadStage` tables:
  - Branding: `Name`, `Address`, `TaxId`, `LogoAttachmentId`, `AccentColorHex` (validated `#RRGGBB`).
  - Billing defaults: `CurrencyCode` (ISO 4217), `TaxLabel`, `TaxPercent` (`decimal(5,2)`), `TimeIncrementHours` (`0.10` or `0.25`), `InvoicePrefix`, `PaymentTermsDays` (default `30`), `PaymentInstructions`.
  - Configurable lists: `PracticeArea` (name, active flag, sort order) and `LeadStage` (name, sort order, `IsWon`, `IsLost`).

### Public Demo Firm Guardrails (`Firm.IsDemo == true`)
- Pre-seeded firm: **Vanguard & Reyes Law LLP** with realistic fictional contacts, leads, matters, rate cards, time entries, expenses, finalized/draft/paid/overdue invoices, and payments.
- One-click login endpoints (`POST /api/auth/demo-login` with `{ "role": "FirmAdmin" | "Attorney" | "Billing" }`) available from `/demo`.
- Demo accounts block password changes, email changes, and account deletion (`403`).
- Outbound emails for demo firms are persisted to `DemoEmailMessages` instead of calling Resend/Brevo, and viewable inside `/app/demo-outbox`.
- `POST /api/demo/reset` (rate-limited to 1 call per 2 minutes per IP, or authorized via `X-Demo-Reset-Secret` for scheduled daily cron) restores the demo firm to its clean seed snapshot.

---

## 6. Core User Flows & Business Rules

### Flow A: CRM, Conflict Check & Matters
1. **Contacts:** Create/search Person or Organization contacts (`ILike` search on name/email/phone).
2. **Leads Pipeline:** Track prospects across firm-configured `LeadStage`s with estimated value, source, assigned attorney, and timestamped `ActivityNote` entries.
3. **Conflict Check:** Before opening a matter, staff run `GET /api/conflicts/search?q=<name>`. The API searches `Contacts` and `MatterParties` using `ILike` + `pg_trgm` similarity (`>= 0.3`), highlighting opposing-party matches and recording an `AuditEntry`.
4. **Matters:** Create directly or convert from a Lead (`POST /api/leads/{id}/convert`). Tracks client `ContactId`, responsible attorney, `PracticeAreaId`, sequential per-firm matter code (`MAT-0001`), status (`Open`, `OnHold`, `Closed`), `BillingArrangement` (`Hourly`, `FlatFee`, `Retainer`), optional `FlatFeeAmount`/`RetainerTarget`, and `MatterParty` links (`Client`, `OpposingParty`, `OpposingCounsel`, `Witness`, `Other`).

### Flow B: Rates, Mobile Timer, Time Entries & Expenses
1. **Rate Resolution (`Domain/Billing/RateResolver`):**
   - Precedence: `Matter + User` override → `Matter` default → `User` default → `Firm` default.
   - Missing rate returns `422 Unprocessable Entity` with actionable message.
2. **Time Entries:**
   - Supports manual entry or live server-backed timer (`Start` / `Stop`, one active timer per user at a time).
   - Duration rounds **up** to `Firm.TimeIncrementHours` (e.g., 7 minutes at `0.1h` increment = `0.20h`).
   - Resolved hourly rate and rounded billable amount (`Math.Round(hours * rate, 2, MidpointRounding.AwayFromZero)`) are snapshotted onto `TimeEntry` at creation/stop time.
3. **Expenses:**
   - Logged against a Matter with date, category, `Amount` (`decimal(19,4)`), `IsBillable`, description, and optional receipt attachment (`IFileStorage`, max 5 MB, JPEG/PNG/WebP/PDF validated by magic bytes).

### Flow C: Invoicing, PDF, Email & Branded Client View (`/i/:token`)
1. **Create Draft (`POST /api/invoices`):** Selects unbilled billable `TimeEntry` and `Expense` rows for a Matter (plus optional manual/flat-fee lines), snapshots descriptions/quantities/rates into `InvoiceLine`s, and links source entries to the draft inside one transaction so entries cannot be double-billed.
2. **Invoice Math (`Domain/Billing/InvoiceCalculator`):**
   - `Subtotal = Sum(InvoiceLine.Amount)`
   - `DiscountAmount`: optional invoice-level amount (`0 <= DiscountAmount <= Subtotal`)
   - `TaxAmount = Math.Round((Subtotal - DiscountAmount) * (TaxPercent / 100m), 2, MidpointRounding.AwayFromZero)`
   - `TotalAmount = (Subtotal - DiscountAmount) + TaxAmount`
3. **Finalize (`POST /api/invoices/{id}/finalize`):**
   - Atomically increments the firm's sequential invoice counter row (`{Prefix}{Year}-{Sequence:D4}`, e.g. `INV-2026-0001`).
   - Snapshots firm branding/address/tax info and client billing details onto the invoice.
   - Mints a 32-byte URL-safe cryptographic `PublicToken`.
   - Generates a branded PDF via `IInvoicePdfGenerator` (QuestPDF) and saves it via `IFileStorage`.
   - Transitions status to `Finalized` (immutable from this point forward).
4. **Send (`POST /api/invoices/{id}/send`):**
   - Sends a branded email with summary, due date, `/i/:token` link, and PDF download link via `IEmailSender` (Resend/Brevo for real firms; Demo Outbox for demo firms). Transitions `Finalized` → `Sent`.
5. **Public Client Invoice View (`/i/:token`):**
   - Unauthenticated, `noindex`, mobile-first page backed by `GET /api/public/invoices/{token}` and `GET /api/public/invoices/{token}/pdf`.
   - Displays firm logo & accent color, invoice number, status badge (`Sent`, `Partially Paid`, `Paid`, `Void`), itemized time/expense lines, totals, balance due, payment instructions, and one-tap PDF download.
6. **Void (`POST /api/invoices/{id}/void`):**
   - Blocked with `409 Conflict` if active payment allocations exist.
   - Releases linked `TimeEntry` and `Expense` rows back to unbilled (`InvoiceLineId = null`), marks invoice `Void`, and writes an `AuditEntry`.

### Flow D: Payments, Reports & Audit Log
1. **Payments & Allocations:** Record a payment for a client contact (`BankTransfer`, `Check`, `Card`, `Cash`, `Other`) and allocate amounts across one or more open invoices in a single transaction with `xmin` optimistic concurrency. Allocations exceeding remaining payment or invoice balance fail with `409 Conflict`. Invoice status recalculates automatically (`Sent` ↔ `PartiallyPaid` ↔ `Paid`). Reversing an allocation restores balance and status.
2. **Reports:**
   - **Dashboard KPIs:** Unbilled WIP total, Outstanding A/R total, Collected MTD, Active Matters, Active Leads.
   - **WIP Report:** Unbilled time & expenses grouped by Matter and Attorney.
   - **A/R Aging:** Open invoice balances bucketed by days past due (`Current`, `1–30`, `31–60`, `61–90`, `90+`).
   - **Billed vs. Collected:** Monthly totals over trailing 6/12 months.
   - **Lead Funnel:** Lead count and estimated value per `LeadStage`.
3. **Audit Log:** Append-only `AuditEntries` table capturing actor, role, action, entity type/id, UTC timestamp, and structured JSON diff/summary.

---

## 7. Data Model Summary (PostgreSQL 16 + EF Core 10)

All monetary columns use `numeric(19,4)`, hours use `numeric(6,2)`, timestamps use `timestamptz` (UTC), and primary keys use `uuid`.

- **Tenancy & Auth:** `Firms`, `Users` (Identity), `RefreshTokens`, `PracticeAreas`, `LeadStages`, `InvoiceCounters`
- **CRM & Matters:** `Contacts`, `Leads`, `ActivityNotes`, `Matters`, `MatterParties`
- **Billing & Operations:** `RateCards`, `TimeEntries`, `Expenses`, `Attachments`, `Invoices` (`xmin`), `InvoiceLines`, `Payments` (`xmin`), `PaymentAllocations`
- **Observability & Demo:** `AuditEntries`, `DemoEmailMessages`

---

## 8. Mobile-First UX & `is-agentic.com` Readiness

### Mobile-First Workspace (`/app/**`)
- Designed at `390px` viewport first, scaling cleanly to desktop (`>= 1024px`).
- **Mobile navigation:** Bottom tab bar (**Dashboard**, **Matters**, **+ Log Time**, **Invoices**, **More**). Desktop switches to a collapsible sidebar + multi-column tables.
- **Persistent running timer strip:** Visible across screens while a timer is active, with one-tap stop & save.
- **Mobile receipt capture:** Native camera/gallery picker with client-side JPEG/WebP compression before upload.
- **Cold-start UX:** Displays a non-blocking *"Waking demo server…"* status banner if initial API calls exceed 2 seconds during container wake-up.

### `is-agentic.com` Readiness Checklist
- **Public HTML without JS or login:** `/`, `/features`, `/demo`, `/developers`, `/about`, `/privacy` statically prerendered via `@angular/ssr` (`outputMode: "static"`), each with a single `<h1>`, semantic `<h2>`/`<h3>`, `<html lang="en">`, canonical URL, meta description, and Open Graph tags.
- **Markdown content negotiation:** `frontend/middleware.ts` checks `Accept` on public routes; serves `text/markdown; charset=utf-8` with `Vary: Accept` when requested, `text/html` for browsers, and `406 Not Acceptable` for unsupported types.
- **Agent-friendly 404s:** Unknown routes outside known Angular paths return real **HTTP 404** (Markdown or HTML with helpful links to `/`, `/demo`, `/developers`, `/llms.txt`).
- **Machine-readable discovery:**
  - `/llms.txt` — concise guide explaining LexBill, public pages, demo access, and API endpoints.
  - `/.well-known/api-catalog` — RFC 9727 `application/linkset+json` pointing to `/openapi.json` and `/developers`.
  - `/openapi.json` — valid OpenAPI 3.1.0 specification describing public & authenticated endpoints and RFC 7807 `ProblemDetails` error schemas.
  - `/robots.txt` (allowing AI agent user-agents on public routes, disallowing `/app/` and `/i/`) and `/sitemap.xml`.

---

## 9. Error Handling, Security & Observability

- **ProblemDetails (RFC 7807):** Every API error returns `application/problem+json` with consistent status codes: `400` validation (with per-field `errors` map), `401` unauthenticated, `403` forbidden, `404` not found or cross-tenant, `409` concurrency/allocation conflict, `422` domain rule violation.
- **Security:**
  - Security headers (`X-Content-Type-Options`, `X-Frame-Options`, `Referrer-Policy`, CSP on Vercel).
  - Rate limiting (ASP.NET Core built-in rate limiter) on `/api/auth/login`, `/api/auth/register-firm`, `/api/auth/demo-login`, `/api/demo/reset`, and `/api/public/invoices/{token}`.
  - Magic-byte file inspection + 5 MB upload cap; no local disk writes in production.
  - All external email calls use HTTPS REST APIs (never outbound SMTP in production).
- **Health & Logging:**
  - `GET /api/health` (liveness: `200 { "status": "ok" }`).
  - `GET /api/health/ready` (DB readiness: runs `SELECT 1`, returns `200` or `503`).
  - Serilog structured JSON logs with redaction for `Authorization`, `Cookie`, passwords, and tokens.
  - Sentry (free tier) wired on both Angular and `.NET` when DSN env vars are configured.

---

## 10. Free-Tier Infrastructure & Local Development

- **Local Development:**
  - Prerequisites: `.NET 10 SDK` (`10.0.x`), `Node.js 22+` / `npm 10+`, `Docker Desktop`.
  - `docker compose up -d` starts PostgreSQL 16 (port `5432`) and Mailpit (SMTP `1025`, Web UI `8025`) for zero-config local email inspection.
- **Production Free-Tier Stack ($0/mo):**
  - **Frontend:** Vercel (Hobby — Free) hosting static prerendered Angular + `middleware.ts` + `/api/*` rewrite proxy.
  - **Backend API:** Koyeb (Free — 512 MB RAM, Docker, 1-hour idle sleep, card verification) with Google Cloud Run and Render documented as drop-in Docker alternatives.
  - **PostgreSQL:** Neon (Free — permanent, 0.5 GB storage, 10 branches, auto-wake, no card required).
  - **Object Storage:** Cloudflare R2 (Free — 10 GB storage, $0 egress, S3-compatible via `AWSSDK.S3`; Supabase Storage / Backblaze B2 work behind `IFileStorage`).
  - **Transactional Email:** Resend (Free — 3,000 emails/mo, 100/day via REST API; Brevo 300/day supported behind `IEmailSender`).
  - **PDF Generation:** QuestPDF behind `IInvoicePdfGenerator` *(Note: QuestPDF Community license is free under $1M USD annual gross revenue; firms above that threshold require a QuestPDF commercial license or swapping the `IInvoicePdfGenerator` adapter).*

---

## 11. Delivery Phases & Verification

- **Phase 1 — Foundation, Multi-Tenancy, Auth & Firm Settings:** Repo/Docker setup, `.NET 10` API skeleton, `AppDbContext` + tenant filters, Cookie JWT auth, Firm Sign-up, Firm Settings & Customization, Angular mobile-first shell, `README.md`.
- **Phase 2 — CRM, Conflict Check & Matters:** Contacts, Leads pipeline + configurable stages + notes, `pg_trgm` Conflict Check, Matters & MatterParties, Lead-to-Matter conversion, mobile-first CRM & Matter UI.
- **Phase 3 — Pure Billing Core, Rates, Time & Expenses:** TDD `Domain/Billing/`, Rate Cards, Time Entries + persistent mobile timer, Expenses + `IFileStorage` (local + R2) receipt upload.
- **Phase 4 — Invoicing, PDF, Email/Outbox & Client Invoice View:** Draft/Finalize/Send/Void invoices, QuestPDF branded PDFs, `IEmailSender` (Resend/Brevo + Demo Outbox), public `/i/:token` client invoice page.
- **Phase 5 — Payments, Reports, Audit Log & Demo Sandbox:** Payments & multi-invoice allocations + `IPaymentProvider` seam, Dashboard/WIP/A/R Aging/Billed vs. Collected/Lead Funnel reports, Audit Log, `/demo` one-click role logins + resettable seeded Demo Firm, `NetArchTest` guardrails.
- **Phase 6 — Public Showcase, `is-agentic.com`, E2E & Free-Tier Deploy:** Prerendered public pages, `middleware.ts` (`Accept: text/markdown`, real `404`s), `llms.txt`, `/.well-known/api-catalog`, `/openapi.json`, Playwright E2E, GitHub Actions CI, Koyeb + Neon + R2 + Resend + Vercel deploy, `docs/QA-CHECKLIST.md`.

Every phase must pass `dotnet test backend/LexBill.sln`, Angular typecheck/lint/unit tests, and commit with Conventional Commits before moving on.
