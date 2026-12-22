---
name: Phase 3 Pure Billing Core, Rates, Time & Expenses
overview: Build the framework-free TDD Domain/Billing calculation engine, Rate Cards, Time Entries with server-backed live timer, Expenses with IFileStorage (local + Cloudflare R2) receipt uploads, and mobile quick-timer & camera capture UI.
todos:
  - id: phase3-pure-billing-domain
    content: "Task 3.1: TDD pure Domain/Billing/ engine (Money, TimeRounding, RateResolver, InvoiceCalculator, PaymentAllocator, InvoiceStatusCalculator, AgingBuckets, InvoiceNumbering)"
    status: completed
  - id: phase3-rate-cards
    content: "Task 3.2: Implement Features/Rates (RateCard CRUD for Firm/User/Matter/Matter+User + effective rate preview endpoint + cross-tenant tests)"
    status: completed
  - id: phase3-time-entries-timer
    content: "Task 3.3: Implement Features/TimeEntries (manual entry + timer start/stop, rate & rounded-hours snapshotting, role edit rules, cross-tenant tests)"
    status: completed
  - id: phase3-expenses-storage
    content: "Task 3.4: Implement IFileStorage (LocalDisk + S3/R2), magic-byte validation (5 MB cap), Features/Attachments, and Features/Expenses with receipt upload"
    status: completed
  - id: phase3-mobile-timer-receipt-ui
    content: "Task 3.5: Build persistent mobile mini timer bar, + Log Time quick screen, Rate Cards UI, and mobile camera/gallery compressed receipt upload"
    status: completed
isProject: false
---

# Phase 3: Pure Billing Core, Rates, Time & Expenses

> **For agentic workers:** Follow `superpowers:subagent-driven-development` or `superpowers:executing-plans`. Expand each task into bite-sized TDD steps before executing, referencing [docs/PLAN.md](docs/PLAN.md) and [docs/SPEC.md](docs/SPEC.md).

**Goal:** Implement the 100% unit-tested pure `Domain/Billing/` calculation engine and the high-frequency mobile attorney workflows (Rate Cards, live Timer, Time Entries, and Expense Receipt uploads via `IFileStorage`).

## Tasks

### Task 3.1: Pure `Domain/Billing/` Engine (Strict TDD)
- **Files:** `backend/src/LexBill.Api/Domain/Billing/{Money,TimeRounding,RateResolver,InvoiceCalculator,PaymentAllocator,InvoiceStatusCalculator,AgingBuckets,InvoiceNumbering}.cs`, `backend/tests/LexBill.UnitTests/Billing/*Tests.cs`
- **Verify:** Zero EF Core or ASP.NET references in `Domain/Billing/`; comprehensive xUnit tests covering `decimal(19,4)`, `MidpointRounding.AwayFromZero`, round-up time increments (`0.10`/`0.25`), 4-level rate hierarchy, tax after discount, over-allocation errors, and A/R aging buckets.

### Task 3.2: Rate Cards (`Features/Rates`)
- **Files:** `backend/src/LexBill.Api/Persistence/Entities/RateCard.cs`, `backend/src/LexBill.Api/Features/Rates/*`, `backend/tests/LexBill.IntegrationTests/Features/RatesTests.cs`
- **Verify:** `BillingAccess` CRUD, effective rate resolution endpoint returns `422` when no rate matches, cross-tenant `404` tests pass.

### Task 3.3: Time Entries & Live Timer (`Features/TimeEntries`)
- **Files:** `backend/src/LexBill.Api/Persistence/Entities/TimeEntry.cs`, `backend/src/LexBill.Api/Features/TimeEntries/*`, `backend/tests/LexBill.IntegrationTests/Features/TimeEntriesTests.cs`
- **Verify:** Only one running timer per user (`409` if already running), stop rounds up & snapshots rate/amount, billed entries cannot be edited (`409`), role edit rules & cross-tenant `404` tests pass.

### Task 3.4: `IFileStorage`, Attachments & Expenses (`Features/Expenses`, `Features/Attachments`)
- **Files:** `backend/src/LexBill.Api/Common/Storage/{IFileStorage,LocalDiskFileStorage,S3FileStorage,FileSignatureValidator}.cs`, `backend/src/LexBill.Api/Persistence/Entities/{Attachment,Expense}.cs`, `backend/src/LexBill.Api/Features/{Attachments,Expenses}/*`, `backend/tests/LexBill.IntegrationTests/Features/ExpensesTests.cs`
- **Verify:** Magic-byte validation accepts JPEG/PNG/WebP/PDF up to 5 MB and rejects spoofed files (`400`), local disk adapter works in dev, S3/R2 adapter configured via env vars, cross-tenant attachment download returns `404`.

### Task 3.5: Mobile Quick-Timer & Receipt Capture UI
- **Files:** `frontend/src/app/workspace/{time,expenses,rates}/*`, persistent timer bar in `workspace-shell.component.ts`
- **Verify:** Timer stays visible across routes, client-side image compression runs before upload, mobile camera/gallery capture works at `390px`.
