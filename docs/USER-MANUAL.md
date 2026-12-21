# LexBill User Manual

| | |
|---|---|
| **Document version** | `1.0.0` |
| **Product** | LexBill (Law Firm CRM & Operating Legal Billing) |
| **Audience** | Law firm partners and firm administrators (`FirmAdmin`), with role notes for Billing, Attorney, and Staff |
| **Last updated** | 2026-12-21 |
| **Related** | [`SPEC.md`](./SPEC.md), [`PLAN.md`](./PLAN.md), [`QA-CHECKLIST.md`](./QA-CHECKLIST.md) |

## Changelog

| Version | Date | Notes |
|---|---|---|
| `1.0.0` | 2026-12-21 | Initial full handbook for partners and firm admins |

> **How to revise this manual:** Bump the document version in the header table, add a row to the Changelog, and edit sections in place. Prefer semantic versioning: patch for typos/clarity, minor for new workflows or screens, major for restructuring or product-breaking scope changes.

---

## Table of contents

1. [Welcome & scope](#1-welcome--scope)
2. [Getting started](#2-getting-started)
3. [Roles & permissions](#3-roles--permissions)
4. [Firm setup](#4-firm-setup)
5. [CRM — contacts, leads & conflict check](#5-crm--contacts-leads--conflict-check)
6. [Matters](#6-matters)
7. [Rates, time & expenses](#7-rates-time--expenses)
8. [Invoicing](#8-invoicing)
9. [Client invoice link](#9-client-invoice-link)
10. [Payments & allocations](#10-payments--allocations)
11. [Dashboard & reports](#11-dashboard--reports)
12. [Audit log](#12-audit-log)
13. [Demo firm extras](#13-demo-firm-extras)
14. [Mobile workspace tips](#14-mobile-workspace-tips)
15. [Troubleshooting](#15-troubleshooting)

---

## 1. Welcome & scope

LexBill is a **mobile-first** web app for law firms to run CRM and **operating** legal billing in one place: contacts and leads, conflict checks, matters, rate cards, time and expenses, immutable invoices (PDF + email), manual payments, financial reports, and an audit trail.

### Who this manual is for

- **Partners and firm admins** who configure the firm, manage users, oversee billing, and review financials
- Secondary readers: **Billing**, **Attorney**, and **Staff** users — each section notes who can perform the action

### What LexBill v1 does *not* include

| Out of scope | What that means for your firm |
|---|---|
| **IOLTA / client trust accounting** | LexBill tracks operating billing only (hourly, flat fee, retainer *targets*). It is **not** a regulated trust ledger. The UI shows a clear disclaimer. |
| **Live card checkout** | Clients view invoices and download PDFs via a secure link. Payments are **recorded manually** by your firm (bank transfer, check, card, cash, other). |
| **Document management, e-signature, court calendaring, LEDES** | Deferred to later versions. |

---

## 2. Getting started

### 2.1 Register your firm

1. Open `/register`.
2. Enter firm and FirmAdmin account details.
3. On success you are signed in as **FirmAdmin** with defaults:
   - Default practice areas and lead stages
   - Time increment `0.1` hours
   - Currency `USD`
   - Invoice prefix `INV-`
   - Payment terms `30` days

**Who can do this:** Anyone creating a new firm (self-service). After registration, only your firm’s members can sign in to that workspace.

### 2.2 Sign in

1. Open `/login`.
2. Enter email and password.
3. You land on **Dashboard** at `/app/dashboard`.

Sessions use secure HttpOnly cookies. Stay on the same site origin (do not mix custom domains and raw API hosts in the browser).

### 2.3 Try the public demo (optional)

For evaluation without creating a firm:

1. Open `/demo`.
2. Choose a one-click role login (**FirmAdmin**, **Attorney**, or **Billing**).
3. Explore the seeded firm **Vanguard & Reyes Law LLP**.

See [§13 Demo firm extras](#13-demo-firm-extras) for reset and outbox behavior.

### 2.4 Cold-start banner

On free-tier hosts the API may sleep when idle. If the first requests take longer than about two seconds, LexBill may show a non-blocking **“Waking demo server…”** (or similar) banner. Wait for it to clear; you do not need to refresh aggressively.

---

## 3. Roles & permissions

LexBill has four roles. Partners and admins typically use **FirmAdmin**; assign others to match how your firm works.

### Permission matrix

| Capability | FirmAdmin | Attorney | Billing | Staff |
|---|:---:|:---:|:---:|:---:|
| Manage firm branding, billing settings, practice areas, lead stages | Yes | No | No | No |
| Invite / manage firm users & roles | Yes | No | No | No |
| Manage rate cards | Yes | No | Yes | No |
| Contacts (create / edit / view) | Yes | Yes | View | Yes |
| Leads & activity notes (create / edit / move stage) | Yes | Yes | View | View |
| Run conflict check | Yes | Yes | Yes | Yes |
| Matters & matter parties (create / edit / convert from lead) | Yes | Yes | View | View |
| Log & edit **own** unbilled time & expenses | Yes | Yes | Yes | Yes |
| Edit **any user’s** unbilled time & expenses | Yes | No | Yes | No |
| Create, finalize, send, and void invoices | Yes | No | Yes | No |
| Record & reverse payments / allocations | Yes | No | Yes | No |
| Dashboard & financial reports | Yes | Own matters | Yes | No |
| View audit log | Yes | No | No | No |
| View demo outbox (demo firm only) | Yes | Yes | Yes | Yes |

### Partner / admin guidance

- Keep **FirmAdmin** limited to partners and operations leads who should change branding, users, and audit visibility.
- Use **Billing** for day-to-day invoicing and collections without full admin rights.
- Use **Attorney** for matter ownership, CRM, and timekeeping with report visibility limited to **own matters**.
- Use **Staff** for contacts, conflict checks, and logging their own time/expenses.

---

## 4. Firm setup

**Path:** `/app/settings`  
**Who can edit:** FirmAdmin only (others see read-only)

Complete setup before heavy billing so invoices and rates inherit the right defaults.

### 4.1 Branding

Configure:

- Firm **name**, **address**, **tax ID**
- **Logo** upload
- **Accent color** (`#RRGGBB`) — used in the workspace and on client-facing invoice pages

Branding is **snapshotted onto finalized invoices**, so change branding carefully if you have already issued invoices you care about matching future PDFs.

### 4.2 Billing defaults

| Setting | Purpose |
|---|---|
| **Currency** (ISO 4217) | Firm-wide currency for billing |
| **Tax label** & **tax percent** | Applied on invoices (e.g. VAT, GST) |
| **Time increment** | `0.10` or `0.25` hours — durations round **up** to this increment |
| **Invoice prefix** | Used in numbers like `INV-2026-0001` |
| **Payment terms (days)** | Default due date offset (often `30`) |
| **Payment instructions** | Shown to clients on the public invoice page |

### 4.3 Practice areas

Maintain the list of practice areas (name, active flag, sort order). Matters link to a practice area for organization and reporting.

### 4.4 Lead stages

Configure pipeline stages with sort order and flags:

- **IsWon** — stage that represents a won / converted lead
- **IsLost** — stage that represents a lost lead

These drive the leads board and the lead funnel report.

### 4.5 Users & roles

Invite and manage firm users: full name, email, role (`FirmAdmin`, `Attorney`, `Billing`, `Staff`), and active status.

**Who can do this:** FirmAdmin only.

---

## 5. CRM — contacts, leads & conflict check

### 5.1 Contacts

**Path:** `/app/contacts`  
**Who:** FirmAdmin, Attorney, Staff (create/edit); Billing (view)

1. Create a **Person** or **Organization** contact.
2. Search by name, email, or phone.
3. Open a contact to review related activity and links into matters as needed.

Use contacts as the client (and other parties) for matters and payments.

### 5.2 Leads pipeline

**Path:** `/app/leads`  
**Who:** FirmAdmin, Attorney (create/edit/move); Billing & Staff (view)

Track prospects across your firm’s lead stages with:

- Estimated value
- Source
- Assigned attorney
- Timestamped **activity notes**

Move leads through stages as conversations progress. When ready, convert a won lead into a matter (see [§6](#6-matters)).

### 5.3 Conflict check

**Path:** `/app/conflicts`  
**Who:** Any firm member

**Before opening a matter**, search for a name:

1. Enter the party name.
2. Review matches against contacts and matter parties (fuzzy / similarity search).
3. Pay special attention to **opposing party** highlights.
4. A search is recorded in the audit log for accountability.

If a conflict (or potential conflict) appears, resolve it under your firm’s professional rules **before** creating or converting the matter.

---

## 6. Matters

**Path:** `/app/matters`  
**Who:** FirmAdmin, Attorney (create/edit); Billing & Staff (view)

### 6.1 Create a matter

Create directly, or **convert from a lead**.

Each matter tracks:

- Client contact
- Responsible attorney
- Practice area
- Sequential firm code (e.g. `MAT-0001`)
- Status: **Open**, **OnHold**, **Closed**
- Billing arrangement: **Hourly**, **FlatFee**, or **Retainer** (operating tracking only — not IOLTA)
- Optional flat fee amount or retainer target
- **Matter parties:** Client, Opposing Party, Opposing Counsel, Witness, Other

### 6.2 Convert lead → matter

From a lead that is ready to open as work:

1. Run conflict check if not already done.
2. Convert the lead — LexBill creates the matter and links the client context.
3. Confirm parties, billing arrangement, and responsible attorney.

### 6.3 Working a matter

Open `/app/matters/:id` to manage parties, jump into time/expenses for that matter, and follow billing status. Keep status accurate (On Hold / Closed) so WIP and dashboard KPIs stay meaningful.

---

## 7. Rates, time & expenses

### 7.1 Rate cards

**Path:** `/app/rates`  
**Who:** FirmAdmin, Billing

Rates resolve in this order (most specific wins):

1. Matter + user override  
2. Matter default  
3. User default  
4. Firm default  

If no rate can be resolved when logging time, LexBill returns an actionable error — fix the rate card before the entry can be saved.

### 7.2 Time entries & live timer

**Path:** `/app/time` (mobile bottom nav: **+ Log Time**)  
**Who:** All members can log/edit **own** unbilled entries; FirmAdmin and Billing can edit **any** user’s unbilled entries

**Manual entry**

1. Choose matter, date, description.
2. Enter duration (or use the timer — below).
3. Save. Hours round **up** to the firm time increment. Rate and billable amount are snapshotted on the entry.

**Live timer**

1. Start the timer on a matter.
2. Only **one active timer per user** at a time.
3. A persistent **running timer strip** stays visible across screens.
4. Stop & save when finished — duration is rounded and snapshotted like a manual entry.

Billed entries are locked to their invoice; edit unbilled work before it is drafted onto an invoice.

### 7.3 Expenses & receipts

**Path:** `/app/expenses`  
**Who:** Same rules as time (own vs any-user edit)

Log expenses against a matter:

- Date, category, amount, billable flag, description
- Optional **receipt** (JPEG, PNG, WebP, or PDF; max 5 MB)

On mobile, use the camera or gallery; the app may compress images before upload.

---

## 8. Invoicing

**Path:** `/app/invoices`  
**Who:** FirmAdmin, Billing

Invoices become **immutable** after finalize. Plan line selection carefully.

### 8.1 Create a draft

1. Go to **Invoices** → create new (`/app/invoices/new`).
2. Select a matter and the unbilled billable **time** and **expense** rows to include (plus any manual / flat-fee lines).
3. Save the draft. Selected source entries are linked so they cannot be double-billed.

Optional invoice-level **discount** must be between `0` and the subtotal.

### 8.2 How totals are calculated

- **Subtotal** = sum of line amounts  
- **Tax** = `(Subtotal − Discount) × TaxPercent / 100` (rounded)  
- **Total** = Subtotal − Discount + Tax  

### 8.3 Finalize

Finalize assigns:

- Sequential invoice number (`{Prefix}{Year}-{Sequence}`, e.g. `INV-2026-0001`)
- Snapshots of firm branding and client billing details
- A secure public token for the client link
- A branded **PDF** stored for download

Status becomes **Finalized**. Content is locked from this point.

### 8.4 Send

Send emails the client a branded message with summary, due date, public link `/i/:token`, and PDF access.

- Real firms: email goes through the configured provider.
- Demo firms: messages go to the **Demo Outbox** instead of live email.

Status moves **Finalized → Sent**.

### 8.5 Void

Void only when there are **no active payment allocations**.

Voiding:

- Marks the invoice **Void**
- Releases linked time and expenses back to unbilled
- Writes an audit entry

If allocations exist, reverse them first (see [§10](#10-payments--allocations)), then void.

---

## 9. Client invoice link

**Path (public):** `/i/:token`  
**Auth:** None (secure token in the URL)  
**Indexing:** `noindex` — not meant for search engines

When you send an invoice, give clients this link (or rely on the email). They can:

- See firm logo and accent branding
- Read invoice number, status (**Sent**, **Partially Paid**, **Paid**, **Void**), itemized lines, totals, and balance due
- Read your **payment instructions**
- Download the PDF in one tap

**Partner note:** There is no live card checkout in v1. Instruct clients how to pay (transfer, check, etc.); your Billing user records the payment in LexBill afterward.

---

## 10. Payments & allocations

**Path:** `/app/payments`  
**Who:** FirmAdmin, Billing

### 10.1 Record a payment

1. Choose the **client contact**.
2. Enter amount, date, and method: **BankTransfer**, **Check**, **Card**, **Cash**, or **Other**.
3. Allocate the payment across one or more open invoices in the same save.

Rules:

- Allocations cannot exceed remaining payment amount or remaining invoice balance.
- Invoice status updates automatically: **Sent** ↔ **Partially Paid** ↔ **Paid**.
- Concurrent edits are protected; if someone else saved first, you may need to retry.

### 10.2 Reverse an allocation

Reverse an allocation to restore invoice balance and status (for example before voiding an invoice, or correcting a misallocation).

---

## 11. Dashboard & reports

### 11.1 Dashboard

**Path:** `/app/dashboard`  
**Who:** FirmAdmin, Billing; Attorney (own matters)

Typical KPIs:

- Unbilled **WIP** total  
- Outstanding **A/R** total  
- **Collected MTD**  
- Active matters  
- Active leads  

### 11.2 Reports

**Path:** `/app/reports`

| Report | What it shows |
|---|---|
| **WIP** | Unbilled time & expenses by matter and attorney |
| **A/R aging** | Open balances by days past due: Current, 1–30, 31–60, 61–90, 90+ |
| **Billed vs collected** | Monthly totals over trailing 6 or 12 months |
| **Lead funnel** | Lead count and estimated value per lead stage |

Use WIP before month-end billing, aging for collections follow-up, and funnel for business development.

---

## 12. Audit log

**Path:** `/app/audit`  
**Who:** FirmAdmin only

The audit log is **append-only**. Entries typically include:

- Actor and role  
- Action  
- Entity type and id  
- UTC timestamp  
- Structured summary / diff  

Examples of audited activity include conflict searches, invoice voids, and other sensitive firm actions. Use it for internal review and accountability — do not expect to “edit history.”

---

## 13. Demo firm extras

Applies only when `Firm.IsDemo` is true (public demo sandbox).

### 13.1 One-click role logins

From `/demo`, sign in as FirmAdmin, Attorney, or Billing against the seeded **Vanguard & Reyes Law LLP** data (contacts, leads, matters, rates, time, expenses, invoices, payments).

Demo accounts **block** password changes, email changes, and account deletion.

### 13.2 Demo outbox

**Path:** `/app/demo-outbox`  
**Who:** Any demo firm member

Outbound emails are stored here instead of being sent to real inboxes. Open the outbox to verify invoice email content during demos.

### 13.3 Reset demo data

Reset restores the demo firm to its clean seed snapshot. Reset is rate-limited (about once per two minutes per IP) so the shared sandbox stays usable.

---

## 14. Mobile workspace tips

LexBill is designed at phone width first (~390px), then scales to desktop.

| Surface | Behavior |
|---|---|
| **Mobile nav** | Bottom tabs: Dashboard, Matters, + Log Time, Invoices, More |
| **Desktop** | Collapsible sidebar + wider tables |
| **Timer strip** | Stays visible while a timer runs; one-tap stop & save |
| **Receipts** | Camera / gallery with client-side compression when possible |
| **Cold start** | Non-blocking wake banner if the API is slow to respond |

Partners reviewing on a phone can approve WIP and send invoices without waiting for a desktop session.

---

## 15. Troubleshooting

| Symptom | Likely cause | What to do |
|---|---|---|
| Cannot save time — rate error | No resolvable rate for matter/user | FirmAdmin or Billing: add rate card (matter+user → matter → user → firm) |
| Cannot void invoice | Active payment allocations | Reverse allocations on Payments, then void |
| Allocation / save conflict | Concurrent update or over-allocation | Refresh balances; ensure allocation ≤ remaining payment and invoice balance |
| Client cannot open invoice link | Wrong/expired token or mistyped URL | Resend from Invoices; copy `/i/:token` carefully |
| Email not arriving (real firm) | Provider limits or config | Check provider dashboard; confirm payment instructions still visible on `/i/:token` |
| Email not arriving (demo) | Expected — demo does not send live mail | Open **Demo Outbox** |
| “Waking server…” banner | Free-tier API cold start | Wait; retry once if needed |
| User cannot edit settings / audit | Role is not FirmAdmin | Sign in as FirmAdmin or ask an admin to change the role |
| Cross-firm data “missing” | Tenant isolation | Each login only sees that firm’s data; cross-tenant lookups appear as not found |

---

## Appendix A — Suggested operating checklist (partners / admins)

1. Register firm and complete **Firm Settings** (branding, tax, increments, payment instructions).  
2. Invite users with correct roles.  
3. Confirm **rate cards** for common matter/user combinations.  
4. Train staff: contacts → conflict check → matter → time/expenses.  
5. Billing cycle: draft → finalize → send → record payments → review A/R aging.  
6. Spot-check **Audit** after voids, conflict searches, and user changes.  

## Appendix B — Document maintenance

When updating this manual:

1. Edit `docs/USER-MANUAL.md` in place.  
2. Bump **Document version** (`MAJOR.MINOR.PATCH`).  
3. Add a **Changelog** row with date and a one-line note.  
4. Keep language operator-facing; point engineers to `SPEC.md` for technical detail.  

---

*End of LexBill User Manual `1.0.0`*
