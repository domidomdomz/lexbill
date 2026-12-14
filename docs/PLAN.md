# LexBill Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking. Tick a step only after its verification passes.

**Goal:** Build **LexBill**, a mobile-first, multi-tenant Law Firm CRM & Billing web application (Contacts, Leads, Conflict Check, Matters, Rate Cards, Time & Expenses, Immutable Invoices with PDF/Email & `/i/:token` Client View, Payments, WIP/A/R Reports, Audit Log, and Resettable Demo Sandbox) with a high `is-agentic.com` score on $0 free-tier infrastructure.

**Architecture:** Modular monolith with vertical slices on `.NET 10 LTS` (ASP.NET Core Minimal APIs, EF Core 10 + Npgsql on PostgreSQL 16, pure `Domain/Billing/` core, `FirmId` global query filters, `NetArchTest` slice guardrails). Mobile-first Angular frontend (`@angular/ssr` in `outputMode: "static"`) with build-time prerendered public showcase/developer routes on Vercel, `middleware.ts` for `Accept: text/markdown` and true HTTP 404s, and `/api/*` rewrite proxy to Koyeb for first-party `HttpOnly` cookies.

**Tech Stack:** `.NET 10 SDK` (`net10.0`), ASP.NET Core Minimal APIs, EF Core 10 + Npgsql (`pg_trgm`, `xmin`), ASP.NET Core Identity + JWT Cookies, FluentValidation, QuestPDF, Serilog, xUnit, Testcontainers (`PostgreSql`), NetArchTest; Angular (standalone + Signals + `@angular/ssr`), Tailwind CSS v4, `openapi-typescript`, Vitest, Playwright; Docker Compose (PostgreSQL 16 + Mailpit); Vercel, Koyeb/Cloud Run/Render, Neon, Cloudflare R2, Resend/Brevo, Sentry.

Spec: [`docs/SPEC.md`](SPEC.md)

## Phase Map

| Phase | Outcome | Cursor Plan | Task Granularity |
| :--- | :--- | :--- | :--- |
| 1. Foundation, Multi-Tenancy, Auth & Firm Settings | Runnable repo, Docker Postgres 16 + Mailpit, `.NET 10` API skeleton, tenant isolation, Cookie JWT Auth, Firm Sign-up & Customization, Angular mobile-first shell | [phase_1_foundation_tenancy_auth_settings.plan.md](../.cursor/plans/phase_1_foundation_tenancy_auth_settings.plan.md) | Full bite-sized steps with code (below) |
| 2. CRM, Conflict Check & Matters | Contacts, Leads pipeline + configurable stages + notes, `pg_trgm` Conflict Check, Matters & MatterParties, Lead-to-Matter conversion, mobile CRM UI | [phase_2_crm_conflicts_matters.plan.md](../.cursor/plans/phase_2_crm_conflicts_matters.plan.md) | Task-level; expand to bite-sized steps before starting |
| 3. Pure Billing Core, Rates, Time & Expenses | TDD `Domain/Billing/`, Rate Cards, Time Entries + persistent mobile timer, Expenses + `IFileStorage` (local + R2) receipt upload | [phase_3_billing_core_rates_time_expenses.plan.md](../.cursor/plans/phase_3_billing_core_rates_time_expenses.plan.md) | Task-level; expand before starting |
| 4. Invoicing, PDF, Email/Outbox & Client View | Draft/Finalize/Send/Void invoices, QuestPDF branded PDFs, `IEmailSender` (Resend/Brevo + Demo Outbox), public `/i/:token` client view | [phase_4_invoicing_pdf_email_client_view.plan.md](../.cursor/plans/phase_4_invoicing_pdf_email_client_view.plan.md) | Task-level; expand before starting |
| 5. Payments, Reports, Audit Log & Demo Sandbox | Payments & multi-invoice allocations + `IPaymentProvider`, Dashboard/WIP/A/R/Billed vs. Collected/Funnel reports, Audit Log, `/demo` one-click logins & resettable Demo Firm, `NetArchTest` | [phase_5_payments_reports_audit_demo.plan.md](../.cursor/plans/phase_5_payments_reports_audit_demo.plan.md) | Task-level; expand before starting |
| 6. Public Showcase, `is-agentic.com`, E2E & Deploy | Prerendered public pages, `middleware.ts` (`Accept: text/markdown`, real 404s), `llms.txt`, `/.well-known/api-catalog`, `/openapi.json`, Playwright E2E, CI, Koyeb + Neon + R2 + Resend + Vercel deploy | [phase_6_agentic_showcase_e2e_deploy.plan.md](../.cursor/plans/phase_6_agentic_showcase_e2e_deploy.plan.md) | Task-level; expand before starting |

Phases 2 to 6 build on types and patterns created in Phase 1. Expand each phase into bite-sized TDD steps right before executing it so code snippets match the actual codebase.

## Global Constraints

- `.NET 10 SDK` (`10.0.x`), `net10.0`, `<Nullable>enable</Nullable>`, `<ImplicitUsings>enable</ImplicitUsings>`, `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>` in `backend/Directory.Build.props`.
- Classic solution file at `backend/LexBill.sln` (`dotnet new sln --format sln`).
- Node.js `>= 22.0.0`, npm `10+`, Docker Desktop for local Postgres 16 + Mailpit.
- All money: C# `decimal`, PostgreSQL `numeric(19,4)`. Hours: `numeric(6,2)`. Timestamps: UTC `timestamptz`. Primary keys: `uuid`. Never use `float` or `double` for money or time.
- Line amount = `Math.Round(hours * rate, 2, MidpointRounding.AwayFromZero)`. Time rounds **UP** to `Firm.TimeIncrementHours` (default `0.10`).
- Tax = `Math.Round((Subtotal - DiscountAmount) * (TaxPercent / 100m), 2, MidpointRounding.AwayFromZero)`. `Total = (Subtotal - DiscountAmount) + Tax`.
- Rate resolution order: `Matter + User` → `Matter` → `User` → `Firm`. Missing rate returns `422`.
- Every tenant-owned entity implements `ITenantOwned` (`Guid FirmId`) with an EF Global Query Filter and `SaveChangesAsync` tenant stamping/guard. Cross-tenant access returns **404**, never `403`.
- Finalized invoices are immutable (void only; blocked with `409` if active payment allocations exist).
- Concurrency tokens on `Invoice` and `Payment` use PostgreSQL `xmin` (`UseXminAsConcurrencyToken()`).
- Case-insensitive search uses `EF.Functions.ILike` + `pg_trgm` similarity where specified.
- Errors follow RFC 7807 `ProblemDetails`: `400` validation, `401`, `403`, `404`, `409` conflict, `422` business rule.
- Auth uses `HttpOnly`, `SameSite=Lax`, `Secure` (in prod) JWT access + rotating refresh cookies; frontend proxies `/api/*` so cookies stay first-party.
- Production email uses HTTPS REST APIs (Resend/Brevo) behind `IEmailSender` — never outbound SMTP ports in production. Demo firms route email to `DemoEmailMessages`.
- Never write uploads or PDFs to local disk in production; always use `IFileStorage` (local disk in dev, S3/R2 in prod).
- Local dev URLs: Backend `http://localhost:5080`, Frontend `http://localhost:4200` (proxies `/api/*` to `:5080`), Postgres `localhost:5432`, Mailpit UI `http://localhost:8025`.
- Every task must pass `dotnet test backend/LexBill.sln` (and frontend typecheck/lint/test once scaffolded) before committing with a Conventional Commit message (`feat:`, `test:`, `chore:`, `docs:`, `fix:`).

---

# Phase 1: Foundation, Multi-Tenancy, Auth & Firm Settings

## Phase 1 File Structure

```text
lexbill/
  .gitignore
  .env.example
  docker-compose.yml
  README.md
  backend/
    Directory.Build.props
    LexBill.sln
    src/LexBill.Api/
      LexBill.Api.csproj
      Program.cs
      appsettings.json
      appsettings.Development.json
      Common/
        Tenancy/ITenantOwned.cs
        Tenancy/ITenantContext.cs
        Tenancy/HttpTenantContext.cs
        Time/IClock.cs
        Time/SystemClock.cs
        Errors/DomainError.cs
        Errors/Result.cs
        Errors/ProblemDetailsExtensions.cs
        Auth/AuthPolicies.cs
      Persistence/
        AppDbContext.cs
        Entities/Firm.cs
        Entities/AppUser.cs
        Entities/RefreshToken.cs
        Entities/PracticeArea.cs
        Entities/LeadStage.cs
        Configurations/FirmConfiguration.cs
        Configurations/RefreshTokenConfiguration.cs
        Configurations/PracticeAreaConfiguration.cs
        Configurations/LeadStageConfiguration.cs
        Migrations/
      Features/
        Health/HealthEndpoints.cs
        Auth/AuthEndpoints.cs
        Auth/AuthContracts.cs
        Auth/JwtTokenService.cs
        Auth/RegisterFirmValidator.cs
        Auth/LoginValidator.cs
        FirmSettings/FirmSettingsEndpoints.cs
        FirmSettings/FirmSettingsContracts.cs
        FirmSettings/UpdateFirmSettingsValidator.cs
    tests/
      LexBill.UnitTests/
        LexBill.UnitTests.csproj
        Common/ResultTests.cs
      LexBill.IntegrationTests/
        LexBill.IntegrationTests.csproj
        Infrastructure/PostgresFixture.cs
        Infrastructure/LexBillWebAppFactory.cs
        Features/HealthTests.cs
        Features/AuthTests.cs
        Features/FirmSettingsTests.cs
      LexBill.ArchTests/
        LexBill.ArchTests.csproj
        SliceBoundaryTests.cs
  frontend/
    angular.json
    package.json
    proxy.conf.json
    src/
      app/
        app.config.ts
        app.routes.ts
        app.routes.server.ts
        core/auth/auth.service.ts
        core/auth/auth.guard.ts
        core/http/api-error.ts
        workspace/layout/workspace-shell.component.ts
        workspace/auth/login.component.ts
        workspace/auth/register-firm.component.ts
        workspace/settings/firm-settings.component.ts
```

---

### Task 1.1: Repo Hygiene, Docker Compose & `.NET 10` Solution Skeleton

**Files:**
- Create: `.gitignore`, `.env.example`, `docker-compose.yml`, `backend/Directory.Build.props`, `backend/LexBill.sln`, `backend/src/LexBill.Api/`, `backend/tests/LexBill.UnitTests/`, `backend/tests/LexBill.IntegrationTests/`, `backend/tests/LexBill.ArchTests/`

**Interfaces:**
- Consumes: nothing
- Produces: runnable PostgreSQL 16 + Mailpit containers, buildable `backend/LexBill.sln` with `net10.0` + warnings-as-errors, and `GET /api/health`.

- [ ] **Step 1: Create `.gitignore`, `.env.example`, and `docker-compose.yml`**

Create `.gitignore`:
```gitignore
# .NET
bin/
obj/
*.user
*.suo
TestResults/

# Node / Angular
node_modules/
frontend/dist/
frontend/.angular/
frontend/.vercel/

# Secrets & local uploads
.env
*.local
uploads/
```

Create `.env.example`:
```env
POSTGRES_DB=lexbill
POSTGRES_USER=lexbill
POSTGRES_PASSWORD=LexBill_Dev_2026
ConnectionStrings__DefaultConnection=Host=localhost;Port=5432;Database=lexbill;Username=lexbill;Password=LexBill_Dev_2026
Jwt__Issuer=lexbill
Jwt__Audience=lexbill-web
Jwt__SigningKey=CHANGE_ME_DEV_ONLY_MIN_32_CHARS_LONG_KEY_123456
Cors__AllowedOrigins__0=http://localhost:4200
Storage__Driver=local
Storage__LocalPath=uploads
Email__Driver=smtp
Email__SmtpHost=localhost
Email__SmtpPort=1025
Email__FromAddress=billing@lexbill.local
```

Create `docker-compose.yml`:
```yaml
services:
  postgres:
    image: postgres:16-alpine
    restart: unless-stopped
    environment:
      POSTGRES_DB: ${POSTGRES_DB:-lexbill}
      POSTGRES_USER: ${POSTGRES_USER:-lexbill}
      POSTGRES_PASSWORD: ${POSTGRES_PASSWORD:-LexBill_Dev_2026}
    ports:
      - "5432:5432"
    volumes:
      - lexbill_pgdata:/var/lib/postgresql/data
    healthcheck:
      test: ["CMD-SHELL", "pg_isready -U ${POSTGRES_USER:-lexbill} -d ${POSTGRES_DB:-lexbill}"]
      interval: 5s
      timeout: 5s
      retries: 10

  mailpit:
    image: axllent/mailpit:latest
    restart: unless-stopped
    ports:
      - "1025:1025"
      - "8025:8025"

volumes:
  lexbill_pgdata:
```

- [ ] **Step 2: Create `backend/Directory.Build.props` and scaffold the `.NET 10` solution and test projects**

Create `backend/Directory.Build.props`:
```xml
<Project>
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
    <AnalysisLevel>latest</AnalysisLevel>
  </PropertyGroup>
</Project>
```

Run in PowerShell from `C:\Users\JohnDominickCiriaco\Projects\lexbill`:
```powershell
New-Item -ItemType Directory -Path backend\src, backend\tests -Force | Out-Null
dotnet new sln -n LexBill -o backend --format sln
dotnet new webapi -n LexBill.Api -o backend\src\LexBill.Api --use-minimal-apis --no-https
dotnet new xunit -n LexBill.UnitTests -o backend\tests\LexBill.UnitTests
dotnet new xunit -n LexBill.IntegrationTests -o backend\tests\LexBill.IntegrationTests
dotnet new xunit -n LexBill.ArchTests -o backend\tests\LexBill.ArchTests

dotnet sln backend\LexBill.sln add backend\src\LexBill.Api\LexBill.Api.csproj
dotnet sln backend\LexBill.sln add backend\tests\LexBill.UnitTests\LexBill.UnitTests.csproj
dotnet sln backend\LexBill.sln add backend\tests\LexBill.IntegrationTests\LexBill.IntegrationTests.csproj
dotnet sln backend\LexBill.sln add backend\tests\LexBill.ArchTests\LexBill.ArchTests.csproj

dotnet add backend\tests\LexBill.UnitTests\LexBill.UnitTests.csproj reference backend\src\LexBill.Api\LexBill.Api.csproj
dotnet add backend\tests\LexBill.IntegrationTests\LexBill.IntegrationTests.csproj reference backend\src\LexBill.Api\LexBill.Api.csproj
dotnet add backend\tests\LexBill.ArchTests\LexBill.ArchTests.csproj reference backend\src\LexBill.Api\LexBill.Api.csproj
```

- [ ] **Step 3: Install Phase 1 NuGet packages**

```powershell
dotnet add backend\src\LexBill.Api package Npgsql.EntityFrameworkCore.PostgreSQL
dotnet add backend\src\LexBill.Api package Microsoft.EntityFrameworkCore.Design
dotnet add backend\src\LexBill.Api package Microsoft.AspNetCore.Identity.EntityFrameworkCore
dotnet add backend\src\LexBill.Api package Microsoft.AspNetCore.Authentication.JwtBearer
dotnet add backend\src\LexBill.Api package FluentValidation.DependencyInjectionExtensions
dotnet add backend\src\LexBill.Api package Serilog.AspNetCore

dotnet add backend\tests\LexBill.IntegrationTests package Microsoft.AspNetCore.Mvc.Testing
dotnet add backend\tests\LexBill.IntegrationTests package Testcontainers.PostgreSql
dotnet add backend\tests\LexBill.ArchTests package NetArchTest.Rules
```

- [ ] **Step 4: Add `public partial class Program;` and `GET /api/health` + `GET /api/health/ready`, then verify build & tests**

Run:
```powershell
docker compose up -d
dotnet test backend\LexBill.sln
```
Expected: Postgres 16 + Mailpit containers healthy, solution builds with 0 warnings, default xUnit tests pass.

- [ ] **Step 5: Commit**

```powershell
git add .gitignore .env.example docker-compose.yml backend
git commit -m "chore: scaffold LexBill .NET 10 solution and Docker Postgres/Mailpit"
```

---

### Task 1.2: Common Abstractions (`ITenantContext`, `IClock`, `Result<T>`, RFC 7807 `ProblemDetails`)

**Files:**
- Create: `backend/src/LexBill.Api/Common/Tenancy/ITenantOwned.cs`, `ITenantContext.cs`, `HttpTenantContext.cs`
- Create: `backend/src/LexBill.Api/Common/Time/IClock.cs`, `SystemClock.cs`
- Create: `backend/src/LexBill.Api/Common/Errors/DomainError.cs`, `Result.cs`, `ProblemDetailsExtensions.cs`
- Create: `backend/src/LexBill.Api/Common/Auth/AuthPolicies.cs`
- Test: `backend/tests/LexBill.UnitTests/Common/ResultTests.cs`

**Interfaces:**
- Consumes: `IHttpContextAccessor`
- Produces: `ITenantOwned` (`Guid FirmId { get; set; }`), `ITenantContext` (`Guid? FirmId`, `Guid? UserId`, `string? Role`, `bool IsDemo`, `Guid RequireFirmId()`), `IClock` (`DateTimeOffset UtcNow`), `Result<T>`, `DomainError` (`Validation`, `NotFound`, `Conflict`, `Unprocessable`, `Forbidden`), `ToHttpResult()`.

- [ ] **Step 1: Write failing unit tests in `backend/tests/LexBill.UnitTests/Common/ResultTests.cs`**

```csharp
using LexBill.Api.Common.Errors;

namespace LexBill.UnitTests.Common;

public class ResultTests
{
    [Fact]
    public void Success_holds_value_and_is_marked_successful()
    {
        var result = Result<int>.Success(42);
        Assert.True(result.IsSuccess);
        Assert.Equal(42, result.Value);
        Assert.Null(result.Error);
    }

    [Fact]
    public void Failure_holds_domain_error_with_expected_status_code()
    {
        var result = Result<int>.Failure(DomainError.Conflict("invoice.void_blocked", "Invoice has active payments."));
        Assert.False(result.IsSuccess);
        Assert.Equal(409, result.Error!.StatusCode);
        Assert.Equal("invoice.void_blocked", result.Error.Code);
    }
}
```

- [ ] **Step 2: Run unit tests to verify failure**

Run: `dotnet test backend\tests\LexBill.UnitTests`
Expected: FAIL (`DomainError` and `Result<T>` do not exist yet).

- [ ] **Step 3: Implement `Common/Tenancy/*`, `Common/Time/*`, `Common/Errors/*`, and `Common/Auth/AuthPolicies.cs`**

Create `ITenantOwned.cs`:
```csharp
namespace LexBill.Api.Common.Tenancy;

public interface ITenantOwned
{
    Guid FirmId { get; set; }
}
```

Create `ITenantContext.cs`:
```csharp
namespace LexBill.Api.Common.Tenancy;

public interface ITenantContext
{
    Guid? FirmId { get; }
    Guid? UserId { get; }
    string? Role { get; }
    bool IsDemo { get; }
    Guid RequireFirmId();
    Guid RequireUserId();
}
```

Create `DomainError.cs` & `Result.cs`:
```csharp
namespace LexBill.Api.Common.Errors;

public sealed record DomainError(int StatusCode, string Code, string Message, IReadOnlyDictionary<string, string[]>? FieldErrors = null)
{
    public static DomainError Validation(string message, IReadOnlyDictionary<string, string[]>? fieldErrors = null) =>
        new(400, "validation_error", message, fieldErrors);

    public static DomainError Forbidden(string code, string message) => new(403, code, message);
    public static DomainError NotFound(string code, string message) => new(404, code, message);
    public static DomainError Conflict(string code, string message) => new(409, code, message);
    public static DomainError Unprocessable(string code, string message) => new(422, code, message);
}

public sealed class Result<T>
{
    private Result(T value) { IsSuccess = true; Value = value; }
    private Result(DomainError error) { IsSuccess = false; Error = error; }

    public bool IsSuccess { get; }
    public T? Value { get; }
    public DomainError? Error { get; }

    public static Result<T> Success(T value) => new(value);
    public static Result<T> Failure(DomainError error) => new(error);
}
```

Create `ProblemDetailsExtensions.cs` mapping `DomainError` to `Results.Problem(...)` (RFC 7807 `application/problem+json` with `extensions["code"]` and `extensions["errors"]`).
Create `AuthPolicies.cs` with constants: `AdminOnly`, `BillingAccess`, `LegalOps`, `ReportsAccess`, `AnyMember`, and role constants `FirmAdmin`, `Attorney`, `Billing`, `Staff`.

- [ ] **Step 4: Run unit tests to verify pass**

Run: `dotnet test backend\LexBill.sln`
Expected: PASS.

- [ ] **Step 5: Commit**

```powershell
git add backend\src\LexBill.Api\Common backend\tests\LexBill.UnitTests\Common
git commit -m "feat: add tenancy, clock, auth policies, and RFC 7807 Result abstractions"
```

---

### Task 1.3: `AppDbContext`, Multi-Tenant Filters, Entities & Initial Migration

**Files:**
- Create: `backend/src/LexBill.Api/Persistence/Entities/{Firm,AppUser,RefreshToken,PracticeArea,LeadStage}.cs`
- Create: `backend/src/LexBill.Api/Persistence/Configurations/{Firm,RefreshToken,PracticeArea,LeadStage}Configuration.cs`
- Create: `backend/src/LexBill.Api/Persistence/AppDbContext.cs`
- Create: `backend/tests/LexBill.IntegrationTests/Infrastructure/{PostgresFixture,LexBillWebAppFactory}.cs`
- Test: `backend/tests/LexBill.IntegrationTests/Features/HealthTests.cs`

**Interfaces:**
- Consumes: `ITenantContext`, `ITenantOwned`, `IClock`
- Produces: `AppDbContext` with EF Global Query Filters on all `ITenantOwned` entities, `SaveChangesAsync` tenant stamping & cross-tenant write rejection, `pg_trgm` extension in migration, and `GET /api/health/ready` (`SELECT 1`).

- [ ] **Step 1: Write failing integration test in `backend/tests/LexBill.IntegrationTests/Features/HealthTests.cs`**

Test both `GET /api/health` (`200 { status: "ok" }`) and `GET /api/health/ready` (`200` against Testcontainers Postgres 16), plus a test verifying that a query on `PracticeAreas` scoped to Firm B never returns Firm A's rows.

- [ ] **Step 2: Run integration tests to verify failure**

Run: `dotnet test backend\tests\LexBill.IntegrationTests`
Expected: FAIL (missing `AppDbContext`, `PostgresFixture`, and `/api/health/ready`).

- [ ] **Step 3: Implement `Firm`, `AppUser`, `RefreshToken`, `PracticeArea`, `LeadStage`, and `AppDbContext`**

Key `AppDbContext` rules:
- Inherits `IdentityDbContext<AppUser, IdentityRole<Guid>, Guid>`.
- `OnModelCreating` calls `modelBuilder.HasPostgresExtension("pg_trgm")`, applies all `IEntityTypeConfiguration<>` in assembly, and iterates all entity types implementing `ITenantOwned` to apply `HasQueryFilter(e => _tenantContext.FirmId != null && e.FirmId == _tenantContext.FirmId)`.
- `SaveChangesAsync` stamps `FirmId` on `EntityState.Added` `ITenantOwned` entries when `FirmId == Guid.Empty` and throws `InvalidOperationException` on `Modified`/`Deleted` entries where `FirmId != _tenantContext.FirmId`.

- [ ] **Step 4: Generate initial EF Core migration and run full test suite**

```powershell
dotnet ef migrations add InitialPhase1 --project backend\src\LexBill.Api --output-dir Persistence\Migrations
dotnet test backend\LexBill.sln
```
Expected: Migration created cleanly; all unit & integration tests PASS against Testcontainers Postgres 16.

- [ ] **Step 5: Commit**

```powershell
git add backend\src\LexBill.Api\Persistence backend\src\LexBill.Api\Features\Health backend\src\LexBill.Api\Program.cs backend\tests\LexBill.IntegrationTests
git commit -m "feat: add AppDbContext with tenant filters, initial migration, and health endpoints"
```

---

### Task 1.4: Cookie JWT Auth & Self-Service Firm Sign-Up (`Features/Auth`)

**Files:**
- Create: `backend/src/LexBill.Api/Features/Auth/{AuthContracts,JwtTokenService,RegisterFirmValidator,LoginValidator,AuthEndpoints}.cs`
- Test: `backend/tests/LexBill.IntegrationTests/Features/AuthTests.cs`

**Interfaces:**
- Consumes: `AppDbContext`, `UserManager<AppUser>`, `IClock`, `ITenantContext`
- Produces:
  - `POST /api/auth/register-firm` (creates `Firm` + default `PracticeAreas` + default `LeadStages` + `FirmAdmin` user; sets `HttpOnly` `lexbill_access` & `lexbill_refresh` cookies)
  - `POST /api/auth/login` (rate-limited; sets cookies)
  - `POST /api/auth/refresh` (rotates opaque refresh token in DB; revokes token family on reuse)
  - `POST /api/auth/logout` (revokes refresh token & clears cookies)
  - `GET /api/auth/me` (returns current user, role, firm summary)

- [ ] **Step 1: Write failing integration tests in `AuthTests.cs`**
  - `RegisterFirm_creates_firm_defaults_and_sets_httponly_cookies`
  - `RegisterFirm_rejects_duplicate_email_with_409`
  - `Login_returns_401_for_invalid_password`
  - `Refresh_rotates_token_and_rejects_reused_token`
  - `Me_returns_401_when_unauthenticated_and_200_when_authenticated`

- [ ] **Step 2: Run tests to verify failure**

Run: `dotnet test backend\tests\LexBill.IntegrationTests --filter AuthTests`
Expected: FAIL.

- [ ] **Step 3: Implement `Features/Auth/*`, configure JWT cookie extraction in `Program.cs` (`OnMessageReceived`), CSRF origin check middleware, and rate limiting**

- [ ] **Step 4: Run full backend test suite**

Run: `dotnet test backend\LexBill.sln`
Expected: PASS.

- [ ] **Step 5: Commit**

```powershell
git add backend\src\LexBill.Api\Features\Auth backend\src\LexBill.Api\Program.cs backend\tests\LexBill.IntegrationTests\Features\AuthTests.cs
git commit -m "feat: add cookie JWT auth, refresh rotation, and self-service firm registration"
```

---

### Task 1.5: Firm Settings, Customization & User Management (`Features/FirmSettings`)

**Files:**
- Create: `backend/src/LexBill.Api/Features/FirmSettings/{FirmSettingsContracts,UpdateFirmSettingsValidator,FirmSettingsEndpoints}.cs`
- Test: `backend/tests/LexBill.IntegrationTests/Features/FirmSettingsTests.cs`

**Interfaces:**
- Consumes: `AppDbContext`, `UserManager<AppUser>`, `ITenantContext`, `AuthPolicies.AdminOnly`
- Produces:
  - `GET /api/firm/settings` (`AnyMember`)
  - `PUT /api/firm/settings` (`AdminOnly` — branding, currency, tax label/percent, time increment `0.10`/`0.25`, invoice prefix, payment terms, payment instructions)
  - `GET/POST/PUT/DELETE /api/firm/practice-areas` (`AdminOnly` for writes)
  - `GET/POST/PUT/DELETE /api/firm/lead-stages` (`AdminOnly` for writes)
  - `GET/POST/PATCH /api/firm/users` (`AdminOnly` — list users, add user with role, deactivate/change role; blocks mutating demo accounts when `Firm.IsDemo == true`)

- [ ] **Step 1: Write failing integration tests in `FirmSettingsTests.cs`**
  - `Admin_can_update_firm_branding_and_billing_defaults`
  - `NonAdmin_receives_403_on_settings_update`
  - `FirmB_cannot_modify_or_delete_FirmA_practice_area_returns_404`
  - `Admin_can_create_firm_user_with_Attorney_role_and_login`

- [ ] **Step 2: Run tests to verify failure**

Run: `dotnet test backend\tests\LexBill.IntegrationTests --filter FirmSettingsTests`
Expected: FAIL.

- [ ] **Step 3: Implement `Features/FirmSettings/*` and register in `Program.cs`**

- [ ] **Step 4: Run full backend test suite**

Run: `dotnet test backend\LexBill.sln`
Expected: PASS.

- [ ] **Step 5: Commit**

```powershell
git add backend\src\LexBill.Api\Features\FirmSettings backend\src\LexBill.Api\Program.cs backend\tests\LexBill.IntegrationTests\Features\FirmSettingsTests.cs
git commit -m "feat: add firm settings, practice areas, lead stages, and user management"
```

---

### Task 1.6: Angular Mobile-First App Shell, Auth Flows & Firm Settings UI

**Files:**
- Create: `frontend/` via Angular CLI (`ng new frontend --ssr --style=css --routing --standalone`)
- Create: `frontend/proxy.conf.json`, `frontend/src/app/core/auth/{auth.service,auth.guard}.ts`, `frontend/src/app/core/http/api-error.ts`, `frontend/src/app/workspace/layout/workspace-shell.component.ts`, `frontend/src/app/workspace/auth/{login,register-firm}.component.ts`, `frontend/src/app/workspace/settings/firm-settings.component.ts`

**Interfaces:**
- Consumes: `/api/auth/*`, `/api/firm/*` via same-origin `/api` proxy
- Produces: Mobile-first (`390px`) bottom tab shell (**Dashboard**, **Matters**, **+ Log Time**, **Invoices**, **More**) + desktop sidebar, Login & Register Firm pages, Firm Settings customization page (with live accent color preview), and `outputMode: "static"` configured in `angular.json`.

- [ ] **Step 1: Scaffold Angular app with `@angular/ssr` and Tailwind CSS v4**

```powershell
npx -y @angular/cli new frontend --directory frontend --ssr --style=css --routing --standalone --skip-git
```
Configure `outputMode: "static"` in `frontend/angular.json` and add `frontend/proxy.conf.json` forwarding `/api` to `http://localhost:5080`.

- [ ] **Step 2: Build `AuthService` (Angular Signals), `authGuard`, RFC 7807 `parseApiError` helper, and unit tests**

- [ ] **Step 3: Build `WorkspaceShellComponent` (390px bottom nav + desktop sidebar), `LoginComponent`, `RegisterFirmComponent`, and `FirmSettingsComponent`**

- [ ] **Step 4: Run Angular build and tests**

```powershell
npm --prefix frontend run build
npm --prefix frontend test -- --watch=false
```
Expected: Static prerendered build succeeds; unit tests PASS.

- [ ] **Step 5: Commit**

```powershell
git add frontend
git commit -m "feat: scaffold Angular mobile-first workspace, auth flows, and firm settings UI"
```

---

### Task 1.7: Local Setup `README.md`

**Files:**
- Create: `README.md`

**Interfaces:**
- Consumes: `docker-compose.yml`, `.env.example`, `backend/LexBill.sln`, `frontend/package.json`
- Produces: Step-by-step local setup guide (prerequisites, Docker Postgres + Mailpit, EF migrations, running `.NET` API on `:5080` and Angular on `:4200`, running tests).

- [ ] **Step 1: Write `README.md` and verify every command locally**
- [ ] **Step 2: Commit**

```powershell
git add README.md
git commit -m "docs: add local setup README for LexBill"
```

---

# Phase 2: CRM, Conflict Check & Matters *(Expand before executing)*

- **Task 2.1 — Contacts Vertical Slice (`Features/Contacts`):** `Contact` entity (Person/Organization), CRUD + `ILike` search + pagination, FluentValidation, cross-tenant `404` tests.
- **Task 2.2 — Leads & Activity Notes (`Features/Leads`):** `Lead` & `ActivityNote` entities, stage movement across firm `LeadStages`, value/source tracking, integration & cross-tenant tests.
- **Task 2.3 — Conflict Check (`Features/Conflicts`):** `GET /api/conflicts/search?q=...` using PostgreSQL `ILike` + `pg_trgm` similarity across `Contacts` and `MatterParties`, highlighting opposing parties, writing `AuditEntry`.
- **Task 2.4 — Matters & Lead Conversion (`Features/Matters`):** `Matter` (sequential `MAT-0001` per firm, `BillingArrangement`, status) & `MatterParty`, `POST /api/leads/{id}/convert`, integration & cross-tenant tests.
- **Task 2.5 — Mobile-First CRM, Conflict Check & Matters UI:** Contacts list/detail, Leads stage-menu board (mobile-friendly), Conflict Check modal/page, Matter detail tabs (`Overview`, `Parties`, `Time`, `Expenses`, `Invoices`).

---

# Phase 3: Pure Billing Core, Rates, Time & Expenses *(Expand before executing)*

- **Task 3.1 — Pure `Domain/Billing/` Engine (TDD):** `Money`, `TimeRounding` (round UP to firm increment), `RateResolver` (4-level hierarchy), `InvoiceCalculator`, `PaymentAllocator`, `InvoiceStatusCalculator`, `AgingBuckets`, `InvoiceNumbering` — 100% unit tested with zero EF/HTTP dependencies.
- **Task 3.2 — Rate Cards (`Features/Rates`):** `RateCard` entity & CRUD (`BillingAccess`), effective rate preview endpoint, cross-tenant tests.
- **Task 3.3 — Time Entries & Live Timer (`Features/TimeEntries`):** Manual entry + `POST /api/time-entries/timer/start` & `stop` (one active timer per user), snapshots resolved rate & rounded hours, role-based edit rules (`BillingAccess` can edit others; staff edits own unbilled), cross-tenant tests.
- **Task 3.4 — Expenses & `IFileStorage` (`Features/Expenses`, `Features/Attachments`):** `IFileStorage` (`LocalDiskFileStorage` for dev + `S3FileStorage` for Cloudflare R2/S3), magic-byte validation (JPEG/PNG/WebP/PDF, max 5 MB), Expense CRUD with optional receipt attachment, cross-tenant tests.
- **Task 3.5 — Mobile Quick-Timer & Receipt Capture UI:** Persistent running timer bar across screens, `+ Log Time` mobile bottom-sheet/page, expense form with camera/gallery capture and client-side image compression.

---

# Phase 4: Invoicing, PDF, Email/Outbox & Client Invoice View *(Expand before executing)*

- **Task 4.1 — Draft Invoices (`Features/Invoices`):** `Invoice` (`xmin`), `InvoiceLine`, `InvoiceCounter`; create draft selecting unbilled `TimeEntry`/`Expense` rows in one transaction; edit draft discount/notes/due date; delete draft releasing entries.
- **Task 4.2 — Finalize, Branded QuestPDF & Void (`Features/Invoices`, `Common/Pdf`):** Atomic sequential numbering, firm/client snapshot, 32-byte `PublicToken`, `QuestPdfInvoiceGenerator` storing PDF via `IFileStorage`, `POST /api/invoices/{id}/void` (blocked `409` if allocations exist, releases entries otherwise).
- **Task 4.3 — Email Delivery & Demo Outbox (`Common/Email`, `Features/Demo`):** `IEmailSender` with `ResendEmailSender` (HTTP API), `SmtpEmailSender` (local Mailpit), and `DemoOutboxEmailSender` (`DemoEmailMessages` table when `Firm.IsDemo == true`); `POST /api/invoices/{id}/send`.
- **Task 4.4 — Public Tokenized Client Invoice View (`Features/ClientPortal`, `/i/:token`):** Rate-limited `GET /api/public/invoices/{token}` & `/pdf` (no auth, `noindex`), mobile-first branded Angular page showing firm logo/accent color, status, line items, balance due, payment instructions, and PDF download.
- **Task 4.5 — Invoicing & Demo Outbox UI:** Invoice list with status filters, draft builder (select unbilled WIP), preview/finalize/send/void actions, and in-app Demo Outbox viewer.

---

# Phase 5: Payments, Reports, Audit Log & Demo Sandbox *(Expand before executing)*

- **Task 5.1 — Payments & Multi-Invoice Allocations (`Features/Payments`, `Common/Payments`):** `Payment` (`xmin`), `PaymentAllocation`, `IPaymentProvider` seam; atomic allocation validation (`409` on over-allocation), automatic invoice status recalculation, allocation reversal.
- **Task 5.2 — Dashboard & Financial Reports (`Features/Reports`):** Dashboard KPIs, Unbilled WIP by matter/attorney, A/R Aging (`Current`, `1–30`, `31–60`, `61–90`, `90+`), Billed vs. Collected (monthly), Lead Funnel; Attorneys scoped to own matters.
- **Task 5.3 — Audit Log (`Common/Audit`, `Features/Audit`):** `IAuditWriter` wired into Invoice, Payment, Matter, TimeEntry, FirmSettings, and ConflictCheck mutations; `GET /api/audit` (`AdminOnly`) with filterable UI.
- **Task 5.4 — Seeded Demo Firm, One-Click Login & Reset (`Persistence/Seeding`, `Features/Demo`):** Idempotent *Vanguard & Reyes Law LLP* seed data, `POST /api/auth/demo-login`, `POST /api/demo/reset` (rate-limited + cron-secret support), `GET /api/public/demo-summary`.
- **Task 5.5 — Architecture Guardrails (`LexBill.ArchTests`) & OpenAPI Export:** `NetArchTest` rules blocking cross-slice internal references and enforcing `Domain/Billing/` purity; build/script step exporting `frontend/public/openapi.json` and regenerating TypeScript API types.

---

# Phase 6: Public Showcase, `is-agentic.com`, E2E & Free-Tier Deploy *(Expand before executing)*

- **Task 6.1 — Prerendered Public Showcase & Developer Portal:** Prerendered `/`, `/features`, `/demo` (with one-click role cards), `/developers` (quickstart, live public endpoints, OpenAPI link, ProblemDetails examples), `/about`, `/privacy` with semantic headings, canonical URLs, `lang="en"`, and Open Graph tags.
- **Task 6.2 — `is-agentic.com` Edge Layer & Discovery Files:** `frontend/middleware.ts` (`Accept: text/markdown` with `Vary: Accept`, `406` on unsupported types, real HTTP `404` on unknown routes), `frontend/public/llms.txt`, `frontend/public/.well-known/api-catalog` (RFC 9727), `robots.txt`, `sitemap.xml`, and unit tests for content negotiation & 404s.
- **Task 6.3 — Playwright E2E Suite (`frontend/e2e`):** Full journey at `390px` mobile and `1280px` desktop: `/demo` one-click login → Conflict Check → Lead → Convert to Matter → Start/Stop Timer & Expense Receipt → Draft/Finalize/Send Invoice → Demo Outbox → Public `/i/:token` → Record Payment → Reports.
- **Task 6.4 — GitHub Actions CI & Containerization:** `.github/workflows/ci.yml` (`dotnet test`, Angular lint/build/test, `npm audit`, OpenAPI drift check) + multi-stage `backend/Dockerfile` + Sentry wiring + cold-start banner UX.
- **Task 6.5 — Free-Tier Deployment & Real-Device + `is-agentic.com` QA:** Provision Neon PostgreSQL, Cloudflare R2, Resend/Brevo, deploy `.NET` container to Koyeb (with Cloud Run/Render docs), deploy Angular to Vercel (`vercel.json` `/api/*` proxy), run `https://is-agentic.com` scan and complete `docs/QA-CHECKLIST.md` on a physical phone.
