---
name: Phase 6 Public Showcase, is-agentic.com, E2E & Free-Tier Deploy
overview: Build prerendered public showcase & developer portal pages, Vercel middleware for Accept text/markdown & real HTTP 404s, llms.txt & RFC 9727 api-catalog, Playwright E2E, GitHub Actions CI, and $0 free-tier deployment on Koyeb, Neon, Cloudflare R2, Resend, and Vercel.
todos:
  - id: phase6-public-prerender-pages
    content: "Task 6.1: Build statically prerendered public showcase & developer portal (/, /features, /demo, /developers, /about, /privacy) with semantic HTML, canonical URLs, and Open Graph tags"
    status: completed
  - id: phase6-agentic-edge-discovery
    content: "Task 6.2: Add frontend/middleware.ts (Accept: text/markdown, Vary: Accept, 406, real HTTP 404s), llms.txt, /.well-known/api-catalog, robots.txt, sitemap.xml, and negotiation tests"
    status: completed
  - id: phase6-playwright-e2e
    content: "Task 6.3: Add Playwright E2E covering full legal billing journey at 390px mobile and 1280px desktop viewports"
    status: completed
  - id: phase6-ci-docker-sentry
    content: "Task 6.4: Add .github/workflows/ci.yml, multi-stage backend/Dockerfile, Sentry wiring, and cold-start UX banner"
    status: completed
  - id: phase6-free-tier-deploy-qa
    content: "Task 6.5: Deploy Neon + Cloudflare R2 + Resend + Koyeb (.NET) + Vercel (Angular), scan on is-agentic.com, and complete docs/QA-CHECKLIST.md on a physical phone"
    status: in_progress
isProject: false
---

# Phase 6: Public Showcase, `is-agentic.com`, E2E & Free-Tier Deployment

> **For agentic workers:** Follow `superpowers:subagent-driven-development` or `superpowers:executing-plans`. Expand each task into bite-sized TDD steps before executing, referencing [docs/PLAN.md](docs/PLAN.md) and [docs/SPEC.md](docs/SPEC.md).

**Goal:** Ship a portfolio-grade, client-ready LexBill deployment on $0 free-tier platforms with a high `is-agentic.com` score, green CI, Playwright E2E coverage, and real-device mobile verification.

## Tasks

### Task 6.1: Prerendered Public Showcase & Developer Portal
- **Files:** `frontend/src/app/public/{home,features,demo,developers,about,privacy}/*`, `frontend/src/app/app.routes.server.ts`
- **Verify:** Build output contains full static HTML for all 6 public routes (`RenderMode.Prerender`), readable without JS or auth, with one `<h1>`, semantic `<h2>`/`<h3>`, `lang="en"`, canonical URLs, and Open Graph metadata.

### Task 6.2: `is-agentic.com` Edge Layer & Machine Discovery Files
- **Files:** `frontend/middleware.ts`, `frontend/src/lib/agent-negotiation.ts`, `frontend/src/lib/agent-negotiation.test.ts`, `frontend/public/{llms.txt,robots.txt,sitemap.xml,.well-known/api-catalog}`, `frontend/vercel.json`
- **Verify:** Unit tests pass for `Accept: text/markdown` (`Vary: Accept`), `406 Not Acceptable`, and real HTTP `404` on unknown routes; all `llms.txt` and `api-catalog` links resolve cleanly; `/api/*` rewrite proxies to backend API.

### Task 6.3: Playwright E2E Suite
- **Files:** `frontend/e2e/lexbill-journey.spec.ts`, `frontend/playwright.config.ts`
- **Verify:** E2E passes at `390x844` and `1280x800`: `/demo` login → Conflict Check → Lead → Convert to Matter → Start/Stop Timer & Receipt → Draft/Finalize/Send Invoice → Demo Outbox → `/i/:token` → Payment → Reports.

### Task 6.4: GitHub Actions CI, Dockerfile, Sentry & Cold-Start UX
- **Files:** `.github/workflows/ci.yml`, `backend/Dockerfile`, `frontend/src/app/core/http/cold-start.interceptor.ts`, `README.md` (architecture diagram + deployment guide)
- **Verify:** CI passes on push/PR (`dotnet test`, Angular build/lint/test, `npm audit`, OpenAPI drift check); Docker container builds and boots cleanly locally.

### Task 6.5: Free-Tier Production Deploy, `is-agentic.com` Scan & Real-Device QA
- **Files:** `docs/QA-CHECKLIST.md`
- **Verify:** Neon DB migrated & demo seeded, Cloudflare R2 & Resend configured, Koyeb `.NET` API (`/api/health` + `/api/health/ready` = `200`), Vercel frontend live over HTTPS, `https://is-agentic.com` scan passes Essential + Recommended checks, and all 8 flows in `docs/QA-CHECKLIST.md` pass on a physical mobile device.
