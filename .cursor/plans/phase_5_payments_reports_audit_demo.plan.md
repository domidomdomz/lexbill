---
name: Phase 5 Payments, Reports, Audit Log & Demo Sandbox
overview: Implement manual Payments & multi-invoice allocations with IPaymentProvider seam, Dashboard & Financial Reports (WIP, A/R Aging, Billed vs. Collected, Lead Funnel), Audit Log, resettable Demo Firm with one-click role logins, and NetArchTest + OpenAPI export guardrails.
todos:
  - id: phase5-payments-allocations
    content: "Task 5.1: Implement Features/Payments (Payment with xmin, PaymentAllocation, reversal, IPaymentProvider seam, 409 over-allocation & void-block tests)"
    status: completed
  - id: phase5-reports-dashboard
    content: "Task 5.2: Implement Features/Reports (Dashboard KPIs, WIP, A/R Aging buckets, Billed vs. Collected, Lead Funnel; Attorney scoped to own matters)"
    status: completed
  - id: phase5-audit-log
    content: "Task 5.3: Implement IAuditWriter and Features/Audit (wired into Invoice, Payment, Matter, TimeEntry, FirmSettings, ConflictCheck + AdminOnly UI)"
    status: completed
  - id: phase5-demo-sandbox
    content: "Task 5.4: Implement idempotent Demo Firm seeder (Vanguard & Reyes Law LLP), POST /api/auth/demo-login, POST /api/demo/reset, and GET /api/public/demo-summary"
    status: completed
  - id: phase5-arch-tests-openapi
    content: "Task 5.5: Enforce NetArchTest vertical-slice boundaries in LexBill.ArchTests and wire OpenAPI 3.1 export -> openapi-typescript client generation"
    status: completed
isProject: false
---

# Phase 5: Payments, Reports, Audit Log & Demo Sandbox

> **For agentic workers:** Follow `superpowers:subagent-driven-development` or `superpowers:executing-plans`. Expand each task into bite-sized TDD steps before executing, referencing [docs/PLAN.md](docs/PLAN.md) and [docs/SPEC.md](docs/SPEC.md).

**Goal:** Complete the financial loop (payments, allocations, reports, audit trail), build the portfolio-ready resettable Demo Firm experience, and lock in architectural & OpenAPI contract guardrails.

## Tasks

### Task 5.1: Payments & Multi-Invoice Allocations (`Features/Payments`, `Common/Payments`)
- **Files:** `backend/src/LexBill.Api/Common/Payments/IPaymentProvider.cs`, `backend/src/LexBill.Api/Persistence/Entities/{Payment,PaymentAllocation}.cs`, `backend/src/LexBill.Api/Features/Payments/*`, `backend/tests/LexBill.IntegrationTests/Features/PaymentsTests.cs`, `frontend/src/app/workspace/payments/*`
- **Verify:** Multi-invoice allocation updates invoice statuses (`Sent` ↔ `PartiallyPaid` ↔ `Paid`) atomically with `xmin`, over-allocation returns `409`, reversal restores balance, cross-tenant `404` tests pass.

### Task 5.2: Dashboard & Financial Reports (`Features/Reports`)
- **Files:** `backend/src/LexBill.Api/Features/Reports/*`, `backend/tests/LexBill.IntegrationTests/Features/ReportsTests.cs`, `frontend/src/app/workspace/{dashboard,reports}/*`
- **Verify:** Accurate KPIs, WIP, A/R Aging (`Current`, `1–30`, `31–60`, `61–90`, `90+`), Billed vs. Collected, and Lead Funnel; Attorney sees only own matters; Staff receives `403`.

### Task 5.3: Audit Log (`Common/Audit`, `Features/Audit`)
- **Files:** `backend/src/LexBill.Api/Common/Audit/IAuditWriter.cs`, `backend/src/LexBill.Api/Persistence/Entities/AuditEntry.cs`, `backend/src/LexBill.Api/Features/Audit/*`, `backend/tests/LexBill.IntegrationTests/Features/AuditTests.cs`, `frontend/src/app/workspace/audit/*`
- **Verify:** Key state changes write structured `AuditEntries`; `GET /api/audit` is `AdminOnly` and tenant-scoped.

### Task 5.4: Seeded Demo Firm, One-Click Login & Reset (`Persistence/Seeding`, `Features/Demo`)
- **Files:** `backend/src/LexBill.Api/Persistence/Seeding/DemoFirmSeeder.cs`, `backend/src/LexBill.Api/Features/Demo/*`, `backend/tests/LexBill.IntegrationTests/Features/DemoTests.cs`
- **Verify:** Idempotent seed populates realistic fictional data (*Vanguard & Reyes Law LLP*); `/api/auth/demo-login` signs into `FirmAdmin`/`Attorney`/`Billing`; demo accounts block password/email changes (`403`); `/api/demo/reset` restores clean state cleanly.

### Task 5.5: Architecture Guardrails (`LexBill.ArchTests`) & OpenAPI Export
- **Files:** `backend/tests/LexBill.ArchTests/SliceBoundaryTests.cs`, `frontend/public/openapi.json`, `frontend/src/app/core/api/schema.d.ts`
- **Verify:** `NetArchTest` fails build if any `Features.<A>` depends on `Features.<B>` or if `Domain.Billing` references EF/ASP.NET; OpenAPI 3.1 document exports cleanly and generates Angular TypeScript types.
