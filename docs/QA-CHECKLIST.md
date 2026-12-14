# LexBill — Real-Device Mobile, Multi-Tenant & Agentic QA Checklist

Use this checklist to verify the deployed application over HTTPS on a physical mobile device (plus desktop browser and `is-agentic.com`) before marking Phase 6 complete.

## Test Session Metadata

| Field | Value |
| :--- | :--- |
| **Date** | `YYYY-MM-DD` |
| **Tester** | |
| **Client URL (HTTPS)** | `https://...` |
| **API URL (HTTPS)** | `https://...` |
| **Device & OS** | e.g. iPhone (iOS) / Android |
| **Browser** | e.g. Safari / Chrome Mobile |
| **`is-agentic.com` Score** | `___ / 100` |

## Pre-Flight Checks

- [ ] `GET <CLIENT_URL>/api/health` returns `200 { "status": "ok" }` (via Vercel `/api/*` proxy)
- [ ] `GET <CLIENT_URL>/api/health/ready` returns `200 OK` (Neon PostgreSQL reachable)
- [ ] Valid HTTPS certificate on client and API; no uncaught console errors on initial load
- [ ] Cold-start UX verified: when backend wakes from sleep, the *"Waking demo server…"* banner appears cleanly and recovers without reload

---

## Flow 1: Public Showcase & `is-agentic.com` Readiness

1. Visit `/`, `/features`, `/demo`, `/developers`, `/about`, `/privacy` with JavaScript disabled (or via `curl -s`). Confirm full semantic HTML renders (`<h1>`, `<h2>`, canonical URL, Open Graph tags).
2. Run `curl -i -H "Accept: text/markdown" <CLIENT_URL>/` — confirm `200 OK`, `Content-Type: text/markdown`, and `Vary: Accept`.
3. Run `curl -i -H "Accept: text/markdown" <CLIENT_URL>/does-not-exist` — confirm HTTP **404** with Markdown guidance links.
4. Verify `/llms.txt`, `/.well-known/api-catalog`, `/openapi.json`, `/robots.txt`, and `/sitemap.xml` all return `200` with valid content and live links.
5. Run a live scan on `https://is-agentic.com` and record the score above.

- **Status:** `[ ] Pass` / `[ ] Fail`
- **Notes:**

---

## Flow 2: One-Click Demo Login & Multi-Tenant Isolation

1. On a physical phone, open `/demo` and tap **Sign in as Managing Partner (`FirmAdmin`)**.
2. Confirm first-party session cookie persists across page reloads on mobile Safari/Chrome.
3. Open a private/incognito window, register a brand-new firm at `/register`, and verify the new firm sees zero records from the demo firm.
4. Attempt to fetch a known demo Matter/Invoice ID from the new firm's session — confirm HTTP **404** (never `403`).

- **Status:** `[ ] Pass` / `[ ] Fail`
- **Notes:**

---

## Flow 3: Conflict Check, Lead Pipeline & Matter Conversion

1. Navigate to **More → Conflict Check** on mobile and search an opposing party name seeded in the demo firm. Confirm potential conflict warning appears.
2. Create a new Contact and Lead, add an Activity Note, move the Lead stage using the mobile stage menu, and tap **Convert to Matter**.
3. Confirm the new Matter receives a sequential `MAT-...` code and displays properly on mobile.

- **Status:** `[ ] Pass` / `[ ] Fail`
- **Notes:**

---

## Flow 4: Mobile Live Timer & Receipt Photo Upload

1. Tap **+ Log Time** in the mobile bottom bar, select a Matter, and start the live timer.
2. Navigate to **Dashboard** and **Matters**; verify the persistent mini timer bar stays visible and ticking.
3. Stop and save the timer; confirm duration rounds up to the firm increment and snapshots the resolved hourly rate.
4. Log an Expense on the same Matter and upload a receipt photo using the phone's camera or photo gallery. Confirm upload succeeds to Cloudflare R2 and previews/downloads cleanly.

- **Status:** `[ ] Pass` / `[ ] Fail`
- **Notes:**

---

## Flow 5: Draft → Finalize → Branded PDF → Send (Demo Outbox)

1. Create a Draft Invoice for the Matter from Flow 4, selecting the unbilled time entry and expense.
2. Apply an optional discount, verify subtotal/tax/total math, and tap **Finalize**.
3. Confirm sequential invoice number (`INV-YYYY-XXXX`), immutability (edit controls disabled), and download the generated branded PDF.
4. Tap **Send Invoice**; open **More → Demo Outbox** and confirm the HTML email was captured without sending an external email.

- **Status:** `[ ] Pass` / `[ ] Fail`
- **Notes:**

---

## Flow 6: Public Tokenized Client Invoice View (`/i/:token`)

1. Copy or tap the `/i/:token` link from the Demo Outbox email and open it in a private/incognito mobile browser (no login).
2. Confirm the firm's logo, accent color, invoice status, itemized lines, balance due, payment instructions, and PDF download button render cleanly at `390px` with no horizontal overflow.
3. Open an invalid token `/i/invalid-token` and confirm a clean not-found view backed by RFC 7807 `404` JSON.

- **Status:** `[ ] Pass` / `[ ] Fail`
- **Notes:**

---

## Flow 7: Payment Recording, Void Guardrails & Reports

1. Return to the authenticated Billing/Admin session and record a partial payment on the finalized invoice.
2. Confirm invoice status updates to `PartiallyPaid`, `/i/:token` reflects the updated balance due, and attempting to **Void** the invoice returns a clear conflict error (`409`).
3. Record the remaining balance to transition the invoice to `Paid`.
4. Open **Dashboard** and **Reports** (WIP, A/R Aging, Billed vs. Collected, Lead Funnel) and verify figures match.

- **Status:** `[ ] Pass` / `[ ] Fail`
- **Notes:**

---

## Flow 8: Firm Customization, Audit Log & Demo Reset

1. Update the firm's accent color and tax label in **Settings**, confirm the UI header updates immediately, and confirm **Audit Log** recorded the key mutations from Flows 3–8.
2. Trigger **Reset Demo Data** and confirm the demo firm returns cleanly to its baseline seed state.

- **Status:** `[ ] Pass` / `[ ] Fail`
- **Notes:**
