---
name: Phase 1 Foundation, Tenancy, Auth & Firm Settings
overview: Scaffold the LexBill .NET 10 modular monolith and Angular mobile-first workspace, stand up Docker Postgres 16 + Mailpit, implement multi-tenant EF Core isolation, cookie JWT auth with self-service firm sign-up, and firm customization settings.
todos:
  - id: phase1-repo-docker-sln
    content: "Task 1.1: Initialize repo hygiene, docker-compose.yml (Postgres 16 + Mailpit), Directory.Build.props, and .NET 10 solution + test projects"
    status: pending
  - id: phase1-common-abstractions
    content: "Task 1.2: Implement ITenantOwned, ITenantContext, IClock, AuthPolicies, Result<T>, and RFC 7807 ProblemDetails mapper with unit tests"
    status: pending
  - id: phase1-dbcontext-tenancy
    content: "Task 1.3: Build AppDbContext with global tenant query filters, SaveChanges tenant guards, pg_trgm migration, Testcontainers fixture, and /api/health/ready"
    status: pending
  - id: phase1-cookie-jwt-auth
    content: "Task 1.4: Implement Features/Auth (register-firm, login, refresh rotation, logout, me) with HttpOnly SameSite=Lax cookies, CSRF origin check, and rate limiting"
    status: pending
  - id: phase1-firm-settings
    content: "Task 1.5: Implement Features/FirmSettings (branding, billing defaults, practice areas, lead stages, user management) with cross-tenant 404 tests"
    status: pending
  - id: phase1-angular-shell
    content: "Task 1.6: Scaffold Angular (@angular/ssr static mode + Tailwind v4), /api proxy, mobile-first 390px bottom nav shell, login/register, and firm settings UI"
    status: pending
  - id: phase1-local-readme
    content: "Task 1.7: Add README.md with verified step-by-step local setup instructions"
    status: pending
---

# Phase 1: Foundation, Multi-Tenancy, Auth & Firm Settings

> **For agentic workers:** Follow `superpowers:subagent-driven-development` or `superpowers:executing-plans`. Full step-by-step instructions and code for every task are in [docs/PLAN.md](docs/PLAN.md) and [docs/SPEC.md](docs/SPEC.md).

**Goal:** Stand up a runnable, tested LexBill baseline with `.NET 10` Minimal APIs, PostgreSQL 16 tenant isolation, cookie-based JWT auth with self-service firm sign-up, firm customization settings, and a mobile-first Angular app shell.

## Global Constraints
- `.NET 10 SDK`, `net10.0`, nullable enabled, warnings as errors (`backend/Directory.Build.props`).
- Every tenant-owned entity implements `ITenantOwned` (`Guid FirmId`); cross-tenant lookups return **404**, never `403`.
- Errors use RFC 7807 `ProblemDetails`. Auth uses `HttpOnly`, `SameSite=Lax`, `Secure` cookies via same-origin `/api/*` proxy.
- Verify every task with `dotnet test backend/LexBill.sln` and Angular build/tests before committing with Conventional Commits.

## Tasks

### Task 1.1: Repo Hygiene, Docker Compose & `.NET 10` Solution Skeleton
- **Files:** `.gitignore`, `.env.example`, `docker-compose.yml`, `backend/Directory.Build.props`, `backend/LexBill.sln`, `backend/src/LexBill.Api/`, `backend/tests/LexBill.{UnitTests,IntegrationTests,ArchTests}/`
- **Verify:** `docker compose up -d` healthy; `dotnet test backend/LexBill.sln` passes with 0 warnings.

### Task 1.2: Common Abstractions (`ITenantContext`, `IClock`, `Result<T>`, `ProblemDetails`)
- **Files:** `backend/src/LexBill.Api/Common/{Tenancy,Time,Errors,Auth}/*`, `backend/tests/LexBill.UnitTests/Common/ResultTests.cs`
- **Verify:** `dotnet test backend/tests/LexBill.UnitTests` passes.

### Task 1.3: `AppDbContext`, Multi-Tenant Filters & Initial Migration
- **Files:** `backend/src/LexBill.Api/Persistence/{AppDbContext.cs,Entities/*,Configurations/*,Migrations/*}`, `backend/src/LexBill.Api/Features/Health/HealthEndpoints.cs`, `backend/tests/LexBill.IntegrationTests/Infrastructure/*`, `backend/tests/LexBill.IntegrationTests/Features/HealthTests.cs`
- **Verify:** `GET /api/health` and `GET /api/health/ready` return `200`; tenant filter integration test passes against Testcontainers Postgres 16.

### Task 1.4: Cookie JWT Auth & Self-Service Firm Sign-Up (`Features/Auth`)
- **Files:** `backend/src/LexBill.Api/Features/Auth/*`, `backend/tests/LexBill.IntegrationTests/Features/AuthTests.cs`
- **Verify:** Firm registration seeds default practice areas & lead stages, sets `HttpOnly` cookies, refresh rotation & reuse detection pass integration tests.

### Task 1.5: Firm Settings, Customization & User Management (`Features/FirmSettings`)
- **Files:** `backend/src/LexBill.Api/Features/FirmSettings/*`, `backend/tests/LexBill.IntegrationTests/Features/FirmSettingsTests.cs`
- **Verify:** Admin updates branding/billing defaults/lists/users; non-admin gets `403`; cross-tenant access returns `404`.

### Task 1.6: Angular Mobile-First App Shell, Auth Flows & Firm Settings UI
- **Files:** `frontend/angular.json`, `frontend/proxy.conf.json`, `frontend/src/app/{core,workspace}/*`
- **Verify:** `npm --prefix frontend run build` and unit tests pass; 390px mobile bottom nav + desktop sidebar render cleanly.

### Task 1.7: Local Setup `README.md`
- **Files:** `README.md`
- **Verify:** A developer can start Postgres, run migrations, and launch both API (`:5080`) and Angular (`:4200`) following only `README.md`.
