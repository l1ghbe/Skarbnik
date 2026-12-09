# Skarbnik — Product & Technical Specification

> Status: **v1.0 — MVP spec** (vertical slices, explain-every-step protocol)
> Every agent working on this repo must read `AGENTS.md` first, then this file.
>
> **Naming.** *Skarbnik* (Polish: "treasurer", keeper of the treasury) is the corporate product in this repo. *Sentinel* is the planned fund risk product (Phase 2, separate repo) built on the same Core.

---

## 0. Decisions at a glance

| Topic | Decision | Why |
|---|---|---|
| Product | Financial **risk & limits monitoring** for the executive team (C-level) of a small company | Real, everyday pain; same domain logic as fund risk tech |
| Architecture | **Modular monolith** + edge gateway. FX ingestion runs as a background worker **inside** the API in the MVP, behind an interface, and is extracted into its own service later | Right size for the target customer (<50 people); clean seams for later extraction (ADR-001) |
| Backend | **C# / .NET 10 (LTS)**, ASP.NET Core, EF Core | Mature, fast, strongly typed; matches target roles (risk tech in .NET shops) |
| Frontend | **React 19 + TypeScript (strict) + Vite**, **AG Grid Community** | Data-dense UI; Community only, so the repo stays license-clean |
| Real-time | **SignalR** (WebSockets) through the gateway | First-class in .NET, auto-fallback, Redis backplane |
| Data | **PostgreSQL** (system of record), **Redis** (cache + pub/sub + SignalR backplane) | Boring, proven |
| Gateway | **YARP** reverse proxy | Single public entrypoint: TLS, rate limiting, headers, routing |
| Auth | Cookie-based **BFF pattern** with ASP.NET Core Identity; no tokens in the browser | Strongest default for SPAs; no XSS-stealable tokens |
| FX data | **NBP public API** (Narodowy Bank Polski, table A mid rates) | Real data, free, no licensing issue |
| Delivery | GitHub repo + **live demo** (demo accounts are strictly read-only `Viewer`, data reset on restart) | A prospective customer can try it without installing anything |

---

## 1. Context

### 1.1 Target customer profile

This section describes the kind of company Skarbnik is designed for. It is a profile of the target user, not a specific company; the demo data is generated to match it.

A Warsaw-based services company, ~45 people. Invoices clients in **EUR, USD and PLN**; pays salaries, rent and most suppliers in **PLN**. Leadership (CEO, CFO/finance lead, COO) makes the financial decisions, supported by one accountant. Everything lives in Excel and the accounting system.

### 1.2 The problem

Leadership learns about financial risks **too late**:

- **Cash:** the 13-week cash forecast is a spreadsheet updated weekly by hand. Nobody sees in time that a late payment from a big customer collides with payroll.
- **FX:** a 5% EUR/PLN move silently erodes margin on EUR contracts. Exposure per currency is not tracked.
- **Customer concentration:** one customer is ~40% of revenue. There is no alarm when concentration grows.
- **Receivables:** overdue invoices are noticed when someone happens to look.
- **Budgets:** departments overspend; leadership finds out at quarter end.

### 1.3 The promise

> **Skarbnik watches the company's financial risks every day and tells leadership about a problem while it can still be fixed.**

### 1.4 Success metrics (for the customer)

- Limit breaches surface **within seconds** of the data changing, not at the next weekly review.
- The weekly manual cash-forecast spreadsheet is retired.
- 100% of breaches have an audit trail entry (who saw it, what was done).
- An executive answers "what if EUR drops 5%?" in **under 10 seconds**.

---

## 2. Goals and non-goals

**Goals (MVP)**
1. Single view of cash, receivables/payables and FX exposure.
2. Configurable limit rules with warning/breach thresholds and alerts.
3. What-if scenarios (FX shock, customer payment delay).
4. Audit trail of alerts and acknowledgements.
5. Real-time UI: changes made by one user or by imports appear for everyone instantly.

**Non-goals (MVP)**
- Accounting, bookkeeping, tax, payments execution.
- Direct bank connections (requires a licensed AIS provider) — **CSV import** instead.
- KSeF integration (roadmap, §17).
- Multi-tenant SaaS (architecture must not prevent it; see §7.4).

---

## 3. Users and roles

| Role | Can |
|---|---|
| `Executive` | Everything: manage limit rules, import data, acknowledge/resolve alerts, run scenarios |
| `Analyst` | View everything, run scenarios, acknowledge alerts; cannot change rules or import |
| `Viewer` | Read-only dashboards (used for the **public demo** accounts) |

Authorization is **policy-based on the server**. The UI only hides what the server already forbids.

**Public demo accounts are always `Viewer`.** Anything that writes (acknowledging alerts, editing rules, importing) is shown to demo visitors as disabled with a tooltip explaining why.

---

## 4. MVP functional scope

Priority: **P0** = MVP, **P1** = next iteration, **P2** = roadmap.

### F1. Dashboard — P0
- KPI tiles: cash today (PLN), 13-week minimum cash, runway (months), total overdue receivables, open alerts count.
- 13-week cash forecast chart (weekly bars + threshold line).
- **AC:** values match backend calculations to the grosz; tiles update live when data changes.

### F2. Receivables & payables grid (AG Grid) — P0
- Columns: counterparty, invoice no., direction (AR/AP), currency, amount, amount in PLN, issue date, due date, days overdue, status.
- Sorting, column filters, quick search, pinned **totals row** (computed server-side), overdue highlighting, currency formatting.
- 10 000 rows must stay smooth (see §12).
- **AC:** live updates via SignalR applied as AG Grid transactions (no full re-render); filters/sort preserved during updates.

### F3. FX exposure — P0
- Net exposure per currency = open receivables − open payables + cash balance in that currency, converted at the latest NBP mid rate.
- Grid + small bar chart. Shows the NBP table date the rates come from.
- **AC:** when new NBP rates are ingested, exposure recalculates and pushes to clients.

### F4. Limit rules & alerts — P0
Rule types:
1. `CustomerConcentration` — share of trailing-12-month revenue of a single customer > X%. **P0**
2. `MinForecastCash` — lowest point of the 13-week forecast < X PLN. **P0**
3. `NetFxExposure` — absolute net exposure in a currency > X PLN-equivalent. **P1**
4. `OverdueReceivables` — total overdue > X PLN or any invoice > N days overdue. **P1**

Each rule has a **warning** threshold (e.g. 80% of limit) and a **breach** threshold.
- Alert lifecycle: `Open → Acknowledged → Resolved` (auto-resolves when the metric returns within limit; acknowledgement requires a comment).
- **One active alert per (rule, scope key)** — e.g. per customer for concentration. A new breach of the same rule and scope updates the existing alert instead of opening a duplicate.
- **Hysteresis:** an alert resolves only when the metric is back below the threshold by a margin (default 5% of the threshold), so it does not flap open/closed on tiny moves.
- **AC:** evaluation runs on every relevant data change and on a schedule; each state change writes an audit event; alerts appear live.

### F5. What-if scenarios — P0 (FX shock), P1 (payment delay)
- FX shock: "EUR −5%, USD +3%" → recalculated exposure, forecast and limit status, shown side-by-side with baseline.
- Payment delay: "customer X pays N days later" → forecast impact.
- Scenarios are **stateless calculations**; they never modify stored data.
- **AC:** result returned in < 300 ms p95 for the demo dataset.

### F6. Data import — P1 (moved out of MVP; seed data + demo generator cover the demo)
- CSV upload for invoices and bank balances (documented template in `/docs/import-format.md`).
- Validation report: row-level errors, nothing written if the file is invalid (all-or-nothing, idempotent by invoice number + counterparty).
- **AC:** malicious/oversized files are rejected (see §11).

### F7. Audit trail — P0 (writing events), P1 (grid view)
- Append-only log: user, action, entity, before/after (where relevant), timestamp (UTC), correlation id.
- Grid view with filters (P1).

### F8. Budgets per department — P1
- Budget vs actual per department per quarter, `BudgetUtilization` limit rule.

### F9. Demo mode — P0
- Seeded realistic dataset (~45-person company, ~2 000 invoices over 18 months).
- Optional **event generator** (demo only, clearly labelled in UI) that simulates incoming payments/new invoices every few seconds so the live behaviour is visible.
- Demo data is re-seeded on application start (nightly scheduled reset is P1).

---

## 5. Domain model

### 5.1 Core (domain-agnostic — reused by the Fund module later)

```
Exposure        { key, dimension, valueMinor, currency, asOf }
LimitRule       { id, type, scope, warningThreshold, breachThreshold, enabled, version }
LimitEvaluation { ruleId, observedValue, status: Ok|Warning|Breach, evaluatedAt }
Alert           { id, ruleId, severity, status: Open|Acknowledged|Resolved, openedAt, ackBy, ackComment, resolvedAt }
Scenario        { id, kind, parameters }   // stateless input
AuditEvent      { id, actorId, action, entityType, entityId, before, after, occurredAt, correlationId }
```

### 5.2 Corporate module

```
Counterparty { id, name, type: Customer|Supplier }
Invoice      { id, counterpartyId, number, direction: AR|AP, currency, amountMinor,
               issueDate, dueDate, paidDate?, status: Open|Paid|Cancelled }
BankBalance  { accountId, currency, balanceMinor, asOf }
RecurringOutflow { name, currency, amountMinor, schedule }   // payroll, rent
Department / Budget  (P1)
FxRate       { currency, midRate, tableNo, effectiveDate }    // owned by FX service
```

### 5.3 Money and time rules (non-negotiable)
- Money is stored as **integer minor units** (`long`) + ISO 4217 currency code. Calculations in C# use `decimal`. **Never `float`/`double` for money.**
- Money crosses the API as **strings** (e.g. `"12345.67"`) with an explicit currency. The frontend **formats, it does not calculate** money.
- All timestamps UTC (`DateTimeOffset`); business dates are `DateOnly`.

---

## 6. Calculations (source of truth)

| Metric | Definition |
|---|---|
| Amount in PLN | `amount × NBP mid rate` for the most recent table on or before the valuation date |
| Net FX exposure (ccy) | `Σ open AR(ccy) − Σ open AP(ccy) + Σ cash(ccy)` |
| Customer concentration | `revenue(customer, trailing 12m) / total revenue(trailing 12m)` (invoices issued, AR, not cancelled) |
| Expected receipt date | `dueDate + customer's median historical payment delay` (0 if no history) |
| 13-week forecast | Week by week: `opening cash + expected receipts − AP due − recurring outflows` (all in PLN) |
| Runway (months) | `cash today / average monthly net outflow (trailing 3 months)`; "∞" if net inflow |
| Overdue | Open invoice with `dueDate < today` |

Every formula above gets a **unit test with hand-computed expected values** before the UI shows it.

### 6.1 Assumptions (decided — agents must not reinterpret)

| Question | Decision |
|---|---|
| Which day is "today"? | The business date in **Europe/Warsaw**. Timestamps are stored in UTC; the conversion happens in one place (`IBusinessClock`). |
| FX rate for revenue (concentration) | Rate of the NBP table valid on the **invoice issue date** (revenue is fixed when earned). |
| FX rate for open items (exposure, forecast) | **Latest** available NBP table (current value of what is still open). |
| Weekends/holidays (no NBP table) | Use the most recent table **before** that date. |
| Currencies in MVP | PLN, EUR, USD (others rejected with a validation error). |
| Rounding | Convert in `decimal`, round **once** at the end to minor units, `MidpointRounding.ToEven`. |
| Partially paid invoices | Not supported in MVP; an invoice is Open, Paid or Cancelled. |
| Forecast week boundaries | ISO weeks, Monday–Sunday, Warsaw time. Week 1 = current week. |
| Recurring outflows | Seeded (payroll on the 10th, rent on the 1st, etc.); editable UI is P1. |
| Alert scope | Concentration → per customer. MinForecastCash → company-wide (single scope). |
| Receivable past its expected receipt date | Left **out** of the forecast (conservative); it still counts in overdue receivables. |
| Payable already past due | Due **now**: falls in forecast week 1. |
| Recurring outflows in week 1 | Counted from today; earlier days of the current week are assumed paid. |
| Median payment delay | `paidDate − dueDate` in days, signed (early payment is negative), over the customer's paid receivables up to today; even count → mean of the two middle values rounded to a whole day, `ToEven`. |
| FX rate for past cash flows (runway) | Rate of the NBP table valid on the **paid date** (the day the money moved). |
| Trailing windows | Concentration: invoices issued in `(today − 12 months, today]`. Runway: cash flows in `(today − 3 months, today]` — paid AR in, paid AP and recurring outflows out; monthly net outflow = total / 3. |
| Cash today | Newest balance of each account dated today or earlier, at the latest NBP table. |
| Amount in PLN in the invoice grid | Open invoices at the latest table; paid and cancelled ones at the table of their issue date. Grid totals exclude cancelled invoices. |
| Forecast rounding | Each week's components are rounded once; closing = opening + receipts − payables − outflows, so every week reconciles to the grosz. |

---

## 7. Architecture

### 7.1 Overview

```
                ┌──────────────────────────┐
 Browser ──TLS──▶  Edge Gateway (YARP)      │  rate limiting, security headers,
 (React SPA)    │  /            → static SPA│  request size limits, routing,
                │  /api/*       → API       │  WebSocket proxying
                │  /hubs/*      → API (WS)  │
                └────────────┬─────────────┘
                             │ internal network only
              ┌──────────────▼──────────────┐        ┌───────────────────┐
              │ Skarbnik API (modular       │◀─pub/sub─│ FX Rates Service  │
              │ monolith, ASP.NET Core)     │  Redis  │ (worker, polls NBP│
              │  ├─ Core: limits, alerts,   │        │  publishes rates) │
              │  │   scenarios, audit       │        └─────────┬─────────┘
              │  ├─ Corporate: invoices,    │                  │
              │  │   cash, FX exposure      │            NBP public API
              │  ├─ Identity (BFF cookies)  │
              │  └─ SignalR hub             │
              └───────┬──────────────┬──────┘
                      │              │
                 PostgreSQL        Redis
```

**MVP deployables:** `gateway`, `api` (includes the FX ingestion worker and the demo generator as hosted background services), `postgres`, `redis`, and the static `web` build served by the gateway. The FX worker talks to the rest of the API only through `IFxRateSource` + a `FxRatesUpdated` event, so moving it into its own service later is a deployment change, not a rewrite.

### 7.2 ADR-001: Modular monolith, not microservices
- **Context:** the target customer has ~45 people, one finance team, low write volume.
- **Decision:** one deployable API with strictly separated modules; only the FX rate ingestion is a separate service (independent schedule, external dependency, failure isolation).
- **Rules that keep extraction possible:** modules talk via **public interfaces/contracts and in-process events only**; each module owns its own DB schema (`core`, `corporate`, `identity`); no cross-schema joins; architecture tests (NetArchTest) enforce this.
- **When to split:** independent scaling needs, separate teams, or the Fund module's high-frequency pricing load.

### 7.3 Real-time flow
1. Data changes (import, edit, FX update, demo generator) → domain event.
2. Affected exposures recalculated → limit evaluation → alerts.
3. API pushes **deltas** (`rowsAdded/Updated/Removed`, `kpisChanged`, `alertChanged`) over SignalR to subscribed groups.
4. Client batches deltas (≤ 1 flush per animation frame / 250 ms) into `applyTransactionAsync`.

### 7.4 Multi-tenancy readiness (not built in MVP)
- Every aggregate carries `TenantId`; MVP has a single tenant. EF Core global query filter in place from day one.

---

## 8. Tech stack

| Layer | Choice |
|---|---|
| Runtime | .NET 10 LTS, C# latest, nullable enabled, warnings as errors |
| API | ASP.NET Core Minimal APIs, FluentValidation, OpenAPI document generated at build |
| Data | EF Core + Npgsql, migrations in repo; PostgreSQL 17+ |
| Cache/bus | Redis (StackExchange.Redis), SignalR Redis backplane |
| Gateway | YARP |
| Frontend | React 19, TypeScript strict, Vite, TanStack Query (server state), AG Grid **Community**, a light chart lib (e.g. Recharts or ECharts) |
| API client | Generated from OpenAPI (no hand-written DTO drift) |
| Tests | xUnit, Testcontainers (real Postgres/Redis), Vitest + Testing Library, Playwright (e2e smoke) |
| Observability | OpenTelemetry (traces, metrics, logs), structured logging (Serilog) |
| Infra | Docker Compose (local and demo), GitHub Actions (CI/CD), GHCR images; demo on one EU VPS behind Caddy (ADR-002) |

### 8.1 AG Grid: Community only
Not available in Community: row grouping/aggregation, pivoting, master/detail, server-side row model, Excel export, range selection, integrated charts. **Do not import any `ag-grid-enterprise` package** (CI check). Replacements:
- Aggregations/totals → computed server-side, shown as **pinned bottom row**.
- Grouped views → separate summary grids or server-side grouped endpoints.
- Export → CSV export (Community) or server-side export endpoint.

---

## 9. API sketch (v1)

```
GET  /api/v1/dashboard                      → KPIs + 13-week forecast
GET  /api/v1/invoices?status=&direction=&currency=&page=   → paged list + totals
POST /api/v1/imports/invoices    (multipart, Executive)  → validation report
POST /api/v1/imports/balances    (multipart, Executive)
GET  /api/v1/fx/exposure                     → per-currency exposure + rate table date
GET  /api/v1/limits                          → rules + current evaluation
PUT  /api/v1/limits/{id}   (Executive)       → update rule (optimistic concurrency via version)
GET  /api/v1/alerts?status=
POST /api/v1/alerts/{id}/acknowledge  { comment }
POST /api/v1/scenarios/fx-shock       { shocks: { EUR: -0.05, USD: 0.03 } }
POST /api/v1/scenarios/payment-delay  { counterpartyId, days }      (P1)
GET  /api/v1/audit?entityType=&from=&to=
POST /api/v1/auth/login | /logout ; GET /api/v1/auth/me

SignalR hub /hubs/risk
  server → client: InvoicesChanged(delta), KpisChanged(kpis), ExposureChanged(rows),
                   AlertChanged(alert)
```
Errors use RFC 9457 Problem Details. All list endpoints are paged with a hard max page size.

---

## 10. Frontend

**Screens:** Login · Dashboard · Receivables & Payables · FX Exposure · Limits & Alerts · Scenarios · Audit · Import.

**Structure:** feature folders (`features/dashboard`, `features/invoices`, …), a shared `ui/` design system, and a shared `grid/` package that wraps AG Grid (column type presets for money/date/currency, streaming adapter, totals row).

**Streaming adapter (the showcase piece):**
- SignalR deltas → in-memory queue → flush once per animation frame via `applyTransactionAsync`.
- Stable `getRowId`, immutable row objects, memoized cell renderers, `valueFormatter` instead of renderers where possible.
- Visible cell flash on change; paused updates indicator when the tab is hidden (`visibilitychange`), resync on return.

**UX:** dense, keyboard-friendly, dark/light themes, numbers right-aligned in tabular figures, every number shows its currency.

---

## 11. Security requirements

Treat as acceptance criteria. "Bullet-proof" is not a real property; the goal is **secure by default, with a documented threat model** (`/docs/threat-model.md`, STRIDE).

**Identity & sessions**
- BFF: auth cookie `HttpOnly; Secure; SameSite=Strict`, short sliding expiry; no JWT/refresh tokens in JS.
- Anti-forgery token on all state-changing requests.
- Passwords: ASP.NET Core Identity hashing; lockout after repeated failures; login rate limit per IP and per account.
- Demo accounts are `Viewer` only: they cannot acknowledge alerts, change rules or import. Enforced on the server and covered by an authorization test.

**API**
- Authorization policy on every endpoint (deny by default; an architecture test fails the build if an endpoint has none).
- Input validation on every request DTO; request body size limits at gateway and API.
- Parameterized queries only (EF Core); no raw SQL string concatenation.
- Rate limiting at the gateway (global + per user), stricter on login and import.
- Problem Details without stack traces outside Development.

**Uploads**
- Max size (e.g. 5 MB), CSV MIME + extension + content sniffing; parse with a streaming CSV parser; reject formulas (`=`, `+`, `-`, `@` prefixes) to prevent CSV injection on re-export.

**Transport & browser**
- HTTPS only, HSTS; strict **Content-Security-Policy** (no inline scripts), `X-Content-Type-Options`, `Referrer-Policy`, `Permissions-Policy`, `frame-ancestors 'none'`.
- CORS: none needed (same origin via gateway) — keep it disabled.

**Secrets & supply chain**
- No secrets in the repo (gitleaks in CI + pre-commit); config via environment/secret store.
- Dependabot, `dotnet list package --vulnerable`, `npm audit`, CodeQL, container image scanning (Trivy). Pinned versions, lockfiles committed.
- Containers run as non-root, read-only filesystem where possible, minimal base images.

**Data**
- Postgres and Redis reachable only on the internal network; least-privilege DB user for the app (no DDL at runtime; migrations run as a separate step).
- Audit trail is append-only at the DB level (no UPDATE/DELETE grants on the table).

---

## 12. Performance budgets

| Metric | Budget |
|---|---|
| API read endpoints | p95 < 100 ms (demo dataset) |
| Scenario calculation | p95 < 300 ms |
| Change → visible in another browser | < 500 ms end-to-end |
| AG Grid: 10 000 rows, 50 updates/s | no dropped frames below 50 fps on a mid-range laptop; no long tasks > 50 ms from grid updates |
| Initial load | JS ≤ 300 KB gzip for first route (code-split per screen); LCP < 2.0 s on demo host |
| Memory | no growth after 10 min of streaming (verified in DevTools) |

Measure, don't guess: a `/docs/perf.md` page records how each budget was measured (k6 for API, Chrome performance profile for grid).

---

## 13. Observability
- OpenTelemetry traces across gateway → API → DB/Redis, correlation id in logs and audit events.
- Health endpoints: `/health/live`, `/health/ready` (DB, Redis, FX freshness).
- FX freshness alert if the newest NBP table is older than 2 business days.

## 14. Testing strategy
- **Unit:** every formula in §6, limit evaluation, alert state machine.
- **Integration:** API + real Postgres/Redis via Testcontainers; import validation; authorization (each role × each endpoint).
- **Architecture tests:** module boundaries, every endpoint has an auth policy, no `ag-grid-enterprise` import.
- **Frontend:** streaming adapter, money formatting, critical components.
- **E2E (Playwright smoke):** login → dashboard → grid live update → acknowledge alert.
- CI must pass before merge; no skipped tests without an issue link.

**MVP minimum:** unit tests for every §6 formula and the alert state machine; integration tests for authorization (each role × each write endpoint); the architecture test for module boundaries; frontend tests for the streaming adapter and money formatting. Testcontainers, Playwright and the full role × endpoint matrix are P1.

## 15. Repository layout

```
/AGENTS.md               rules for every agent and contributor
/SPEC.md                 this file
/docs/                   adr/, threat-model.md, perf.md, import-format.md
/src/Gateway/            YARP edge
/src/Api/                host: endpoints, SignalR hub, composition root
/src/Modules/Core/       limits, alerts, scenarios, audit (domain + application + infra)
/src/Modules/Corporate/  invoices, cash, FX exposure
/src/Modules/Identity/
/src/Modules/FxRates/    NBP ingestion (hosted worker in MVP; extractable service later)
/src/Migrator/          one-off job: applies migrations as DB owner, grants app role, seeds demo data
/tests/                  per project + Architecture.Tests + e2e
/web/                    React app (features/, grid/, ui/, api/ generated client)
/deploy/                 docker-compose.yml, Dockerfiles, demo deployment config
/.github/workflows/      ci.yml (build, test, lint, gitleaks), claude-review.yml (advisory AI review), codeql.yml
/.github/dependabot.yml  weekly dependency update PRs
/docs/journal.md         step-by-step log written by agents (see AGENTS.md §9)
```

## 16. Delivery plan — vertical slices

Each slice ends with something that **runs and can be shown**, so the last finished slice is always a working demo. Every step inside a slice follows the explain-every-step protocol (AGENTS.md §9): plan in plain words → the owner approves → implement → summary + how to verify + what to understand → journal entry.

### Slice 0 — Foundations
| Step | Result you can check |
|---|---|
| 0.1 Solution and folders per §15, .NET + Vite projects build | `dotnet build` and `npm run build` pass |
| 0.2 Docker Compose: postgres, redis, api, gateway | `docker compose up` → `/health/ready` returns healthy through the gateway |
| 0.3 CI on every PR and push to `main`: build + tests + lint + typecheck + gitleaks + vulnerable packages; advisory Claude review on PRs; `main` protected (PR + green CI required) — ADR-003 | green `CI passed` check on a PR; a direct push to `main` is rejected |
| 0.4 Choose the demo host (§18.1) | decision recorded as ADR-002 (`docs/adr/002-demo-hosting.md`) |

**Checkpoint 0:** the empty system starts with one command, CI is green, and changes reach `main` only through reviewed pull requests.

### Slice 1 — "See the money"
| Step | Result you can check |
|---|---|
| 1.1 Corporate schema + EF migrations + seed (45-person company, ~2 000 invoices, PLN/EUR/USD) | tables filled; row counts printed on start |
| 1.2 FX ingestion from NBP (hosted worker) + fallback seed rates if NBP is unreachable | latest table date visible in `/api/v1/fx/exposure` |
| 1.3 Calculations (§6, §6.1) as pure functions with hand-computed unit tests | `dotnet test` green; each formula has a test |
| 1.4 Endpoints: `/dashboard`, `/invoices` (paged + totals), `/fx/exposure` | OpenAPI document generated; responses match the tests |
| 1.5 React shell + generated API client + Dashboard tiles + Invoices grid (AG Grid Community, totals as pinned row) | open the browser: numbers on screen equal the API |

**Checkpoint 1 (minimum showable demo):** a dashboard and a grid with real calculations over realistic data.

### Slice 2 — "It watches for you"
| Step | Result you can check |
|---|---|
| 2.1 Auth: Identity + BFF cookie + anti-forgery; roles Executive/Analyst/Viewer; demo Viewer account | logging in as Viewer, write buttons are disabled and the API returns 403 |
| 2.2 Limit rules (CustomerConcentration, MinForecastCash) + alert state machine with dedupe and hysteresis + audit events | unit tests for every transition |
| 2.3 SignalR hub + demo event generator (labelled in the UI) | two browsers: change in one is visible in the other < 500 ms |
| 2.4 Streaming adapter for AG Grid (batched `applyTransactionAsync`, stable row ids, flash on change) | grid updates live without losing sort/filter |
| 2.5 Limits & Alerts screen; acknowledge with comment (Executive/Analyst only) | an alert appears live, acknowledgement lands in the audit log |

**Checkpoint 2:** live system that raises an alert by itself.

### Slice 3 — "What if" + ship
| Step | Result you can check |
|---|---|
| 3.1 FX shock scenario (endpoint + side-by-side UI) | "EUR −5%" shows changed exposure, forecast and limit status |
| 3.2 Security hardening: security headers + CSP, gateway rate limits, request size limits | headers visible in DevTools; login rate limit triggers |
| 3.3 Deploy to the Hetzner VPS (ADR-002): Caddy TLS, CD from `main` via GHCR + SSH, host hardening | public URL works from a phone |
| 3.4 README: problem, screenshots/GIF, architecture diagram, how to run, key decisions; threat model v1 | a stranger understands the project in 3 minutes |

**Checkpoint 3 = Definition of done for the demo:** a stranger opens the link, logs in as the demo Viewer, sees numbers move, sees an alert appear, runs "EUR −5%", and can read in the README why every architectural choice was made.

### Cut order if scope must shrink
Drop in this order, never touching security rules or calculation tests: 3.1 side-by-side UI (keep a simple result table) → 2.5 acknowledgement UI (keep alerts read-only) → FX exposure chart → deployment (fall back to `docker compose up` + recorded GIF).

### Moved out of the MVP (P1/P2)
CSV import, budgets, payment-delay scenario, audit grid view, NetFxExposure/OverdueReceivables rules, separate FX service process, Testcontainers, Playwright, CodeQL extras, Trivy, nightly demo reset, performance report beyond the grid.

## 17. Roadmap

**Phase 2 — Sentinel: fund risk product (separate repo)**
- Reuses Core (exposures, limits, alerts, scenarios, audit, streaming grid).
- Adds: instruments, positions per PM/book, simulated market data at high frequency, P&L, exposure by PM/sector/country, gross/net leverage, historical VaR, stress scenarios, pre-trade what-if.
- This is where the separate-service seams (pricing, risk calc) are actually exercised.

**Phase 3 — product validation (corporate)**
- Show to 5–10 executives of small companies; only continue if 2–3 would pay.
- KSeF integration (automatic AR/AP from the national e-invoice system), multi-tenancy, bank connectivity via a licensed aggregator, GDPR documentation.

## 18. Open questions
1. ~~Demo hosting~~ — decided in ADR-002: one EU VPS (Hetzner) running Docker Compose behind Caddy.
2. Chart library: Recharts (simpler) vs ECharts (faster with big series).
3. Brand check for "Skarbnik" (existing products/trademarks in Polish fintech). The repo is public since 2026-12-08; do the check before sharing the link widely.
