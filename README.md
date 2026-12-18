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
- `frontend/` — Angular standalone + Signals + `@angular/ssr` (`outputMode: "static"`) + Tailwind CSS v4
- `docs/SPEC.md` & `docs/PLAN.md` — Product specification and phased implementation plan
