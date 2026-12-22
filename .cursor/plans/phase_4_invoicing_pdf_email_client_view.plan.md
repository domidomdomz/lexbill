---
name: Phase 4 Invoicing, PDF, Email/Outbox & Client Invoice View
overview: Implement Draft/Finalize/Send/Void invoices with xmin concurrency and immutable snapshots, QuestPDF branded invoice PDFs, IEmailSender (Resend/Brevo + Mailpit + Demo Outbox), and the unauthenticated mobile-first /i/:token client invoice view.
todos:
  - id: phase4-draft-invoices
    content: "Task 4.1: Implement Draft Invoices (Invoice with xmin, InvoiceLine, InvoiceCounter; transactional unbilled WIP selection & release on draft delete)"
    status: completed
  - id: phase4-finalize-pdf-void
    content: "Task 4.2: Implement Finalize (atomic sequential numbering, firm/client snapshot, 32-byte PublicToken, QuestPDF via IFileStorage) and Void (409 if paid, releases entries)"
    status: completed
  - id: phase4-email-demo-outbox
    content: "Task 4.3: Implement IEmailSender (Resend HTTP API, local Mailpit SMTP, DemoOutboxEmailSender -> DemoEmailMessages) and POST /api/invoices/{id}/send"
    status: completed
  - id: phase4-client-invoice-portal
    content: "Task 4.4: Implement Features/ClientPortal (rate-limited GET /api/public/invoices/{token} & /pdf) and branded mobile-first /i/:token Angular page (noindex)"
    status: completed
  - id: phase4-invoicing-outbox-ui
    content: "Task 4.5: Build Angular Invoices list, draft WIP builder, preview/finalize/send/void UI, and Demo Outbox drawer/page"
    status: completed
isProject: false
---

# Phase 4: Invoicing, PDF, Email/Outbox & Client Invoice View

> **For agentic workers:** Follow `superpowers:subagent-driven-development` or `superpowers:executing-plans`. Expand each task into bite-sized TDD steps before executing, referencing [docs/PLAN.md](docs/PLAN.md) and [docs/SPEC.md](docs/SPEC.md).

**Goal:** Deliver end-to-end legal invoicing — transactional draft creation, immutable finalization with branded QuestPDF generation, HTTPS email delivery (plus Demo Outbox sandboxing), and the branded public `/i/:token` client invoice page.

## Tasks

### Task 4.1: Draft Invoices (`Features/Invoices`)
- **Files:** `backend/src/LexBill.Api/Persistence/Entities/{Invoice,InvoiceLine,InvoiceCounter}.cs`, `backend/src/LexBill.Api/Features/Invoices/*`, `backend/tests/LexBill.IntegrationTests/Features/InvoicesDraftTests.cs`
- **Verify:** Unbilled time/expenses lock to draft inside one DB transaction (preventing double-billing), discount validation (`0 <= discount <= subtotal`), draft deletion releases entries, `xmin` concurrency & cross-tenant `404` tests pass.

### Task 4.2: Finalize, Branded QuestPDF & Void (`Common/Pdf`, `Features/Invoices`)
- **Files:** `backend/src/LexBill.Api/Common/Pdf/{IInvoicePdfGenerator,QuestPdfInvoiceGenerator}.cs`, `backend/src/LexBill.Api/Features/Invoices/{FinalizeInvoice,VoidInvoice}.cs`, `backend/tests/LexBill.IntegrationTests/Features/InvoicesLifecycleTests.cs`
- **Verify:** Atomic `{Prefix}{Year}-{Sequence:D4}` numbering, firm branding/client snapshot, 32-byte URL-safe `PublicToken`, valid PDF bytes saved via `IFileStorage`, finalized edits rejected (`409`), void releases entries & blocks if paid (`409`).

### Task 4.3: Email Delivery & Demo Outbox (`Common/Email`, `Features/Demo`)
- **Files:** `backend/src/LexBill.Api/Common/Email/{IEmailSender,ResendEmailSender,SmtpEmailSender,DemoOutboxEmailSender}.cs`, `backend/src/LexBill.Api/Persistence/Entities/DemoEmailMessage.cs`, `backend/src/LexBill.Api/Features/Invoices/SendInvoice.cs`, `backend/tests/LexBill.IntegrationTests/Features/InvoiceSendTests.cs`
- **Verify:** Real firms dispatch via HTTPS REST API (Resend) or Mailpit in dev; demo firms persist to `DemoEmailMessages` without external network calls; `Finalized` transitions to `Sent`.

### Task 4.4: Public Tokenized Client Invoice View (`Features/ClientPortal`, `/i/:token`)
- **Files:** `backend/src/LexBill.Api/Features/ClientPortal/*`, `backend/tests/LexBill.IntegrationTests/Features/ClientPortalTests.cs`, `frontend/src/app/portal/client-invoice.component.ts`
- **Verify:** Rate-limited unauthenticated lookup returns branded invoice + PDF stream; invalid token returns RFC 7807 `404`; Angular page renders `<meta name="robots" content="noindex, nofollow">` and looks clean at `390px`.

### Task 4.5: Invoicing & Demo Outbox UI
- **Files:** `frontend/src/app/workspace/invoices/*`, `frontend/src/app/workspace/demo-outbox/*`
- **Verify:** Full draft → preview → finalize → send → outbox → `/i/:token` → void flow works on mobile and desktop with unit tests passing.
