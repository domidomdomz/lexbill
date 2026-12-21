# LexBill

Mobile-first, multi-tenant **Law Firm CRM & Operating Legal Billing** web application built with **.NET 10 Minimal APIs**, **PostgreSQL 16 (EF Core 10 + Npgsql)**, and **Angular (`@angular/ssr` static mode + Tailwind CSS v4)**.

> **Scope note:** LexBill v1 is an operating legal CRM & billing platform and is **not** an IOLTA client trust ledger.

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) (`10.0.x`)
- [Node.js 22+](https://nodejs.org/) and `npm 10+`
- [Docker Desktop](https://www.docker.com/products/docker-desktop/) (for local PostgreSQL 16 & Mailpit)
- EF Core CLI tool (for running migrations locally):
  ```powershell
  dotnet tool install --global dotnet-ef
  ```

## Local Setup

### 1. Start PostgreSQL 16 & Mailpit

```powershell
docker compose up -d
```

This starts:
- **PostgreSQL 16** on `localhost:5432` (`db=lexbill`, `user=lexbill`, `password=LexBill_Dev_2026`)
- **Mailpit** SMTP on `localhost:1025` and Web UI on `http://localhost:8025`

Optional: copy `.env.example` to `.env` if you want to customize local credentials or environment variables. `backend/src/LexBill.Api/appsettings.Development.json` already ships with working defaults matching `docker-compose.yml`.

> **Port 5432 already in use?** If you have a local PostgreSQL service listening on `5432`, stop it or remap `postgres` in `docker-compose.yml` (e.g., `"5433:5432"`) and update `Port=5433` in `ConnectionStrings__DefaultConnection`.

### 2. Apply EF Core Migrations

```powershell
dotnet ef database update --project backend/src/LexBill.Api
```

### 3. Run the Backend API (`http://localhost:5080`)

```powershell
dotnet run --project backend/src/LexBill.Api
```

Verify health endpoints:
- Liveness: `GET http://localhost:5080/api/health`
- Database readiness: `GET http://localhost:5080/api/health/ready`
- OpenAPI 3.1 (Development): `GET http://localhost:5080/openapi/v1.json`

### 4. Install & Run the Angular Frontend (`http://localhost:4200`)

In a second terminal:

```powershell
cd frontend
npm install --legacy-peer-deps
npm start
```

The Angular dev server runs on `http://localhost:4200` and proxies `/api/*` requests to `http://localhost:5080` via `frontend/proxy.conf.json` so `HttpOnly` auth cookies remain strictly first-party.

Open `http://localhost:4200/register` to create your first law firm workspace, or `http://localhost:4200/login` to sign in.

## Running Tests & Builds

### Backend (Unit, Integration with Testcontainers Postgres 16, and Architecture Tests)

```powershell
dotnet test backend/LexBill.sln
```

### Frontend (Static SSR Prerender Build & Vitest Unit Tests)

```powershell
npm --prefix frontend run build
npm --prefix frontend test -- --watch=false
```

## Project Structure

- `backend/src/LexBill.Api` — `.NET 10` Minimal API modular monolith (`Common/`, `Persistence/`, `Features/`)
- `backend/tests/` — `LexBill.UnitTests`, `LexBill.IntegrationTests` (Testcontainers), `LexBill.ArchTests`
- `backend/Dockerfile` — Multi-stage Linux container for Koyeb / Cloud Run / Render
- `frontend/` — Angular standalone + Signals + `@angular/ssr` (`outputMode: "static"`) + Tailwind CSS v4
- `.github/workflows/ci.yml` — GitHub Actions CI (`dotnet test`, Angular SSR build & Vitest, `npm audit`, OpenAPI drift check, Docker build)
- `docs/SPEC.md` & `docs/PLAN.md` — Product specification and phased implementation plan

## Architecture

```mermaid
flowchart LR
  User["Browser / Mobile / AI Agent"] --> Edge["Vercel Edge (Static SSR + middleware.ts)"]
  Edge -->|"/, /features, /demo, /developers, /llms.txt"| Static["Prerendered HTML / Markdown"]
  Edge -->|"/api/* rewrite (same-origin cookies)"| API[".NET 10 Minimal API (Koyeb / Cloud Run)"]
  API --> DB[("Neon PostgreSQL 16 (EF Core + pg_trgm)")]
  API --> R2["Cloudflare R2 (Receipts & Invoice PDFs)"]
  API --> Email["Resend / SMTP / Demo Outbox"]
  API -.-> Sentry["Sentry (Optional Error Tracking)"]
  Edge -.-> Sentry
```

## Free-Tier Production Deployment Guide

LexBill is designed to run on **$0 free-tier platforms**:

1. **Database (Neon PostgreSQL 16)**
   - Create a Neon project and copy the pooled connection string (`sslmode=require`).
   - Apply EF Core migrations against Neon:
     ```powershell
     $env:ConnectionStrings__DefaultConnection = "<NEON_CONNECTION_STRING>"
     dotnet ef database update --project backend/src/LexBill.Api
     ```

2. **Object Storage (Cloudflare R2)**
   - Create an R2 bucket (e.g. `lexbill-uploads`) and an S3-compatible API token.
   - Configure `Storage__Provider=S3`, `Storage__S3Endpoint`, `Storage__S3Bucket`, `Storage__S3Region=auto`, `Storage__S3AccessKeyId`, `Storage__S3SecretAccessKey`, and `Storage__S3ForcePathStyle=true`.

3. **Email Delivery (Resend)**
   - Verify a sender domain (or use Resend's sandbox for testing) and set `Email__Provider=Resend`, `Email__Resend__ApiKey`, `Email__FromEmail`, `Email__FromName`, and `Email__PublicBaseUrl` (your Vercel HTTPS URL, used for `/i/:token` invoice links).
   - The public Demo Firm always routes emails to the in-app **Demo Outbox** instead of sending external emails.

4. **Backend API (Koyeb / Cloud Run / Render)**
   - Deploy directly from `backend/Dockerfile` (build context: `backend/`).
   - Set environment variables:
     - `ConnectionStrings__DefaultConnection` (Neon pooled PostgreSQL connection string with `SSL Mode=Require`)
     - `Jwt__Issuer`, `Jwt__Audience`, `Jwt__SigningKey` (32+ char random secret)
     - `Cors__AllowedOrigins__0` (your exact Vercel HTTPS origin, e.g. `https://lexbill.vercel.app`, required by `CsrfOriginMiddleware` for proxied mutating requests)
     - `Storage__*` and `Email__*` (exact keys listed above)
     - `Demo__ResetSecret` (optional, for scheduled demo resets)
     - `Sentry__Dsn` (optional; enables `Sentry.AspNetCore` when set)
   - Verify `GET /api/health` and `GET /api/health/ready` return `200 OK`.

5. **Frontend (Vercel)**
   - Connect the repository with Root Directory set to `frontend`.
   - Update `frontend/vercel.json` `/api/:path*` destination to your deployed backend URL (if your frontend URL changes, update `SITE_ORIGIN` in `frontend/src/lib/agent-negotiation.ts` and `frontend/src/app/public/shared/public-meta.service.ts`, plus the URLs in `frontend/public/{llms.txt,sitemap.xml,robots.txt,.well-known/api-catalog}` and `public-pages.spec.ts`).
   - Optionally add `<meta name="sentry-dsn" content="https://..." />` in `frontend/src/index.html` to enable frontend Sentry error reporting.
   - Free-tier cold starts are handled gracefully by `coldStartInterceptor`, which shows a non-intrusive waking-up banner whenever `/api/*` requests take longer than 2.5 seconds.
