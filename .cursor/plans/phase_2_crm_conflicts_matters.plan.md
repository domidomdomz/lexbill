---
name: Phase 2 CRM, Conflict Check & Matters
overview: Build the Contacts, Leads pipeline, pg_trgm Conflict Check, and Matters/MatterParties vertical slices with lead-to-matter conversion and mobile-first Angular CRM screens.
todos:
  - id: phase2-contacts-slice
    content: "Task 2.1: Implement Features/Contacts (Person/Organization CRUD, ILike search, pagination, cross-tenant 404 tests)"
    status: completed
  - id: phase2-leads-slice
    content: "Task 2.2: Implement Features/Leads (Lead + ActivityNote CRUD, stage transitions across firm LeadStages, integration & cross-tenant tests)"
    status: completed
  - id: phase2-conflict-check
    content: "Task 2.3: Implement Features/Conflicts (GET /api/conflicts/search using ILike + pg_trgm similarity across Contacts and MatterParties + audit hook)"
    status: completed
  - id: phase2-matters-slice
    content: "Task 2.4: Implement Features/Matters (Matter with sequential MAT-xxxx numbering, MatterParty, POST /api/leads/{id}/convert, cross-tenant tests)"
    status: completed
  - id: phase2-crm-matters-ui
    content: "Task 2.5: Build mobile-first Angular Contacts, Leads (stage-menu board), Conflict Check, and Matter detail tabs UI"
    status: completed
isProject: false
---

# Phase 2: CRM, Conflict Check & Matters

> **For agentic workers:** Follow `superpowers:subagent-driven-development` or `superpowers:executing-plans`. Expand each task into bite-sized TDD steps before executing, referencing [docs/PLAN.md](docs/PLAN.md) and [docs/SPEC.md](docs/SPEC.md).

**Goal:** Deliver the complete legal intake & case-management core — Contacts, Leads pipeline, fuzzy Conflict Check, and Matters with Lead-to-Matter conversion — across backend vertical slices and mobile-first Angular screens.

## Tasks

### Task 2.1: Contacts Vertical Slice (`Features/Contacts`)
- **Files:** `backend/src/LexBill.Api/Persistence/Entities/Contact.cs`, `backend/src/LexBill.Api/Features/Contacts/*`, `backend/tests/LexBill.IntegrationTests/Features/ContactsTests.cs`
- **Verify:** CRUD, `EF.Functions.ILike` search, role permissions (`Billing` view-only), and cross-tenant `404` tests pass.

### Task 2.2: Leads Pipeline & Activity Notes (`Features/Leads`)
- **Files:** `backend/src/LexBill.Api/Persistence/Entities/{Lead,ActivityNote}.cs`, `backend/src/LexBill.Api/Features/Leads/*`, `backend/tests/LexBill.IntegrationTests/Features/LeadsTests.cs`
- **Verify:** Create/update leads, move between firm-configured `LeadStages`, log timestamped notes, cross-tenant `404` tests pass.

### Task 2.3: Conflict Check (`Features/Conflicts`)
- **Files:** `backend/src/LexBill.Api/Features/Conflicts/*`, `backend/tests/LexBill.IntegrationTests/Features/ConflictsTests.cs`
- **Verify:** `GET /api/conflicts/search?q=...` finds fuzzy matches (`pg_trgm >= 0.3` + `ILike`) across `Contacts` and `MatterParties`, flags `OpposingParty` relationships, and isolates strictly to current firm.

### Task 2.4: Matters, Matter Parties & Lead Conversion (`Features/Matters`)
- **Files:** `backend/src/LexBill.Api/Persistence/Entities/{Matter,MatterParty}.cs`, `backend/src/LexBill.Api/Features/Matters/*`, `backend/tests/LexBill.IntegrationTests/Features/MattersTests.cs`
- **Verify:** Sequential per-firm `MAT-0001` numbering, `BillingArrangement` (`Hourly`/`FlatFee`/`Retainer`), `MatterParty` CRUD, transactional `POST /api/leads/{id}/convert`, cross-tenant `404` tests pass.

### Task 2.5: Mobile-First CRM, Conflict Check & Matters UI
- **Files:** `frontend/src/app/workspace/{contacts,leads,conflicts,matters}/*`
- **Verify:** Contacts search/detail, mobile stage-menu Leads view, Conflict Check workflow, and Matter detail tabs (`Overview`, `Parties`, `Time`, `Expenses`, `Invoices`) pass Angular tests and work cleanly at `390px`.
