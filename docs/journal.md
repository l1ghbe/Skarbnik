# Journal

Step-by-step log of the build (AGENTS.md §9). Newest entries at the bottom.

## 2026-12-08 — 0.1 Solution and folders

What: Created the .NET solution (`Skarbnik.slnx`) with `Api`, `Gateway` and four module projects (`Core`, `Corporate`, `Identity`, `FxRates`), shared build settings (`Directory.Build.props`), central package versions (`Directory.Packages.props`), a pinned SDK (`global.json`), and the React + TypeScript app in `web/` scaffolded with create-vite 9.4.
Why: SPEC §15 layout and §16 step 0.1 — every later step (Docker, CI, features) needs a skeleton that builds.
Decision: `.slnx` over `.sln` (shorter, readable XML, native in .NET 10); one project per module with internal folders instead of three projects per module (fewer projects, boundaries enforced by architecture tests later); Central Package Management so versions live in one file; npm over pnpm (already installed). The Vite template ships oxlint and TypeScript 7; we replaced oxlint with ESLint + typescript-eslint (`strictTypeChecked`) for type-aware rules, which forced TypeScript down to 6.0.3 because typescript-eslint does not yet support TS 7 (rejected: ESLint without type info — little gain over oxlint; two TS versions side by side).
Verify: `dotnet build Skarbnik.slnx` → Build succeeded, 0 warnings (checked with SDK 10.0.404; a nullable dereference probe fails the build as error CS8602); `cd web && npm ci && npm run lint && npm run typecheck && npm run build`.
Learned: `Directory.Build.props` is imported automatically by every project below it, so `Nullable`, `TreatWarningsAsErrors` and the target framework are set once. `tsc -b` type-checks via project references; Vite itself only strips types and does not type-check. Type-aware lint rules (e.g. `no-floating-promises`) need the TypeScript compiler API, which is why the linter pins the TypeScript version.

## 2026-12-08 — 0.3 CI, pull-request workflow and AI review

What: `ci.yml` (backend build/test/format/vulnerable packages, frontend lint/typecheck/build/audit, gitleaks over full history, AG Grid Enterprise ban, aggregated `CI passed` check), `claude-review.yml` (advisory review by `anthropics/claude-code-action`), `dependabot.yml`, first test project `tests/Architecture.Tests` (module boundaries per ADR-001), ADR-003, SPEC §15/§16 and AGENTS §6 updated.
Why: SPEC §16 step 0.3 and AGENTS §7 — the definition of done needs an automatic gate; the owner asked for a full PR flow with an AI reviewer.
Decision: PR-only `main` with green CI required; AI review advisory, not blocking (rejected: required human approval — impossible for a solo author; blocking AI review — false positives). Public repo instead of GitHub Pro. Actions pinned by commit SHA; gitleaks installed from a checksum-verified release instead of gitleaks-action. Tests run on Microsoft.Testing.Platform (`global.json` `test.runner`), which .NET 10 requires for `dotnet test`; that made `Microsoft.NET.Test.Sdk` and `xunit.runner.visualstudio` unnecessary.
Verify: `dotnet test --solution Skarbnik.slnx` → 4 passed; adding a Corporate reference to Identity makes the boundary test fail with "Skarbnik.Identity must not reference: Skarbnik.Corporate". On GitHub: a PR shows `CI passed` and a Claude review comment.
Learned: the boundary test uses `Assembly.GetReferencedAssemblies()`, which lists only assemblies the compiled code actually uses — an unused `ProjectReference` is not a violation, real usage is. A tag like `@v7` can be moved by its owner; a commit SHA cannot.

## 2026-12-08 — 0.4 Demo hosting

What: ADR-002 — the demo runs on one Hetzner Cloud VPS (EU) with the same Docker Compose file as local, Caddy in front for TLS, CD from `main` via GHCR + SSH. SPEC §8, §16 (3.3) and §18 updated.
Why: SPEC §16 step 0.4 — the host shapes the deployment files written in step 0.2, so it must be known before them.
Decision: VPS + Compose (≈€6/month, always on, internal-only DB network) over Fly.io (fallback; 3-machine free plan, separate config), Railway (less predictable bill), Render (free tier sleeps, free Postgres expires) and Azure Container Apps (always-on cost ~$40+).
Verify: read `docs/adr/002-demo-hosting.md`; prices were checked on 2026-12-08 and must be re-checked at purchase.
Learned: "free tier" platforms usually save money by stopping idle containers — exactly what breaks a live, push-based demo. TLS at Caddy and routing at YARP are separate jobs: Caddy only gets certificates and forwards bytes.

## 2026-12-08 — 0.2 Docker Compose: postgres, redis, api, gateway

What: `/health/live` and `/health/ready` (PostgreSQL `SELECT 1`, Redis `PING`, 3 s timeout each) in the API; YARP routes `/api`, `/hubs`, `/health` to the API and the gateway serves the built SPA with an `index.html` fallback; `deploy/api.Dockerfile`, `deploy/gateway.Dockerfile` (multi-stage, chiseled non-root runtime); `deploy/docker-compose.yml` with an internal-only `backend` network for Postgres and Redis, read-only containers, dropped capabilities; Postgres init script creating the least-privilege `skarbnik_app` role; CI job `compose` that builds the stack and checks readiness through the gateway.
Why: SPEC §16 step 0.2 and §11 (internal network, non-root, least privilege), §13 (health endpoints); ADR-002 runs the same compose file on the demo host.
Decision: hand-written health checks on Npgsql and StackExchange.Redis (both needed later anyway) instead of the AspNetCore.HealthChecks.* packages — fewer dependencies for ~20 lines each. No container healthchecks for api/gateway: chiseled images have no shell or curl; readiness is checked from outside. Docker is not installed on the owner's machine yet, so the stack is verified in CI.
Verify: `cp deploy/.env.example deploy/.env` (fill passwords) → `docker compose -f deploy/docker-compose.yml up -d --build` → `curl http://127.0.0.1:8080/health/ready` prints `Healthy`. Without Docker: run the API with unreachable connection strings → `/health/live` 200, `/health/ready` 503, same through the gateway.
Learned: liveness answers "should the process be restarted?", readiness answers "can it serve traffic now?" — a database outage must fail readiness, not liveness, or the orchestrator restarts a healthy process in a loop. `internal: true` on a Docker network removes its route to the outside world, so the API sits on two networks: one to reach the databases, one to reach the gateway and NBP.
TODO(spec): ASP.NET Data Protection keys need persistent storage (Redis or Postgres) before cookies/anti-forgery arrive in step 2.1 — the containers are read-only.

## 2026-12-09 — 1.1a Corporate schema, migrations and migrator

What: Corporate entities `Counterparty`, `Invoice`, `BankBalance`, `RecurringOutflow` (SPEC §5.2) with `TenantId` and a tenant query filter; `CorporateDbContext` owning the `corporate` schema with snake_case names; check constraints in the database (positive amounts, due ≥ issue, supported currencies, paid date ⇔ Paid status); first migration `InitialCorporateSchema`; `src/Migrator` — a one-off job that applies migrations as the database owner, grants `skarbnik_app` SELECT/INSERT/UPDATE/DELETE (no DDL, no access to the migrations history) and prints row counts; compose runs it before the API; model tests (`tests/Corporate.Tests`).
Why: SPEC §16 step 1.1, AGENTS §2 (tenant filter, own schema) and §5 (migrations as a separate step, app user without DDL).
Decision: migrator console job over running migrations in the API (would need DDL rights) and over an EF migration bundle (less control over grants and seeding). EF Core 10.0.x, not 11: EF Core 11 targets .NET 11 and we stay on the .NET 10 LTS line; Npgsql went from 11.0.0 back to 10.0.4 because the EF provider pins it; Dependabot ignores their major versions. `Guid` v7 ids, enums stored as strings. Generated migration files are marked `generated_code` in `.editorconfig` so style rules do not fail the build on code we do not write.
Verify: `dotnet test --solution Skarbnik.slnx` → 9 passed (every entity tenant-filtered, all tables in `corporate`, no floating-point columns, money columns are `long`, migrations match the model). CI compose job: migrator log shows the migration and row counts; `skarbnik_app` can read `corporate.invoices` but cannot create a table or read the migrations history.
Learned: `HasPendingModelChanges()` compares the model with the migration snapshot without a database, so a forgotten migration fails a unit test instead of production. The check constraints duplicate domain rules on purpose: a bug in code or a manual SQL fix still cannot store a negative invoice.
Note: the Claude review workflow is disabled in the repo settings until the `CLAUDE_CODE_OAUTH_TOKEN` secret exists (`gh workflow enable "Claude review"` turns it back on).

## 2026-12-09 — 1.1b Demo data

What: `DemoDataGenerator` (Corporate module) builds the demo company in memory: 22 customers and 14 suppliers with invented names, ~2 000 invoices over 18 months in PLN/EUR/USD, one customer at ~40% of trailing-12-month revenue, a customer that stopped paying (long-overdue receivables), ~1% cancelled invoices, today's balances on three bank accounts, payroll (10th), social security (15th), rent (1st) and car leasing (20th). `WarsawBusinessClock` in Core decides "today" (SPEC §6.1). The migrator re-seeds the demo tenant in one transaction when `Seed__DemoData=true` (set in compose); the migrator image moved to the `-extra` chiseled variant, which ships the time-zone database.
Why: SPEC §16 step 1.1 ("tables filled; row counts printed on start") and F9; every calculation in step 1.3 needs data that looks like the target customer.
Decision: generated in code with a fixed seed instead of CSV fixtures — reproducible, testable, and always relative to today, so "overdue" and "next 13 weeks" stay meaningful. Ids come from the seeded random generator (not `Guid.CreateVersion7`) so the whole set is reproducible.
Verify: `dotnet test --solution Skarbnik.slnx` → 23 passed. With seed 20261208 and today 2026-12-09: 1 968 invoices (1 437 AR, 531 AP), top customer 39.5% of revenue (approximate rates, test-only), revenue ≈ 1.26 M PLN/month vs. costs ≈ 1.28 M PLN/month, 23 overdue receivables ≈ 251 k PLN. CI compose job: migrator log shows the counts; `skarbnik_app` sees 1 800–2 200 invoices.
Learned: a seeded `Random` makes "random" data a pure function of its inputs; that is what lets a unit test assert "about 40%" and lets two people see the same demo. The business date needs a real time-zone database: chiseled images without "-extra" have none, and `FindSystemTimeZoneById("Europe/Warsaw")` would fail at runtime, not at build time.

## 2026-12-09 — 1.2 FX rates from NBP

What: FxRates module with its own `fx` schema: `FxRate` (currency, effective date, mid rate as `numeric(12,6)`, NBP table number), keyed by (currency, date). `NbpFxRateSource` reads table A from `api.nbp.pl` in chunks of 90 days (NBP rejects periods over 93 days) straight into `decimal`; `FxRatesSync` loads every table after the newest stored one (19 months back when empty); `FxRatesWorker` runs it in the API on start and every 3 hours; `/health/ready` reports stale rates (newest table older than 2 business days) as Degraded. The migrator applies the `fx` migration, grants the app role, and loads a committed snapshot of real NBP rates (EUR/USD, 2025-05-02 … 2026-12-08, 812 rows) when the table is empty. The API image moved to the `-extra` chiseled variant (time-zone database for `WarsawBusinessClock`); the migrator now uses the aspnet base image because the module uses the ASP.NET Core shared framework. Dependabot ignores major versions of the .NET/Node images and of Postgres/Redis.
Why: SPEC §16 step 1.2, §6/§6.1 (NBP mid rates, last table on or before the date), §13 (FX freshness in readiness); step 1.3 converts every amount to PLN with these rates.
Decision: no `TenantId` on rates — public reference data; documented as the single exception in AGENTS §2. Fallback = real NBP snapshot, not invented rates (AGENTS §8). Retries, timeouts and circuit breaker via `Microsoft.Extensions.Http.Resilience` 10.11.1 (new dependency, approved). Stale rates degrade readiness instead of failing it: the app keeps working with the last known rates and says so. Polish public holidays are not modelled yet, so a long holiday weekend can briefly show "stale".
Verify: `dotnet test --solution Skarbnik.slnx` → 37 passed (NBP parsing into exact decimals, 90-day chunks without gaps, weekend → previous table, business-day freshness, idempotent ingestion, sync window, model has no tenant and no floats, migrations match the model, snapshot covers the demo period). CI compose job: migrator log shows the fallback rates; `skarbnik_app` sees ≥ 800 rows in `fx.fx_rates`; readiness is `Healthy` or `Degraded`. The `/api/v1/fx/exposure` endpoint from SPEC arrives in step 1.4.
Learned: an exchange rate is a decimal number published with four places — reading it through `double` would store 4.4381999… and break reconciliation to the grosz. A composite key (currency, date) makes "insert if missing" idempotent by construction, so a crashed or repeated worker run is harmless.

## 2026-12-09 — 1.3 Calculations

What: every SPEC §6 formula as a pure function in `Corporate/Application/Calculations` — amount in PLN, overdue, net FX exposure, customer concentration, median payment delay and expected receipt date, 13-week cash forecast, runway — taking data, rates and "today" as arguments (no database, no clock, no network). Core gained `MinorUnits` (one rounding step, `ToEven`; invariant wire format) and `FxRateTable` (immutable rates, "table on or before the date" by binary search); the FxRates module's duplicate lookup was removed. SPEC §6.1 gained the decisions below.
Why: SPEC §16 step 1.3 and §6: "every formula gets a unit test with hand-computed expected values before the UI shows it"; step 1.4 exposes these results through the API.
Decision: rates are passed in as data (`FxRateTable` in Core) because Corporate may not reference FxRates (ADR-001). Conservative forecast: a receivable past its expected receipt date is left out (it shows as overdue), an overdue payable is due now. Median delay is signed, even counts round to even. Past cash flows (runway) use the paid-date rate. Amounts are summed unrounded and rounded once; forecast weeks round their components so each week reconciles to the grosz.
Verify: `dotnet test --solution Skarbnik.slnx` → 65 passed, each formula with the arithmetic in comments (e.g. 0.01 EUR + 0.01 EUR at 4.40 = 9 grosze, not 8; runway 300 000 / 6 916.67 = 43.37 months). On the demo company with real NBP rates for 2026-12-09: cash 2 532 910.20 PLN, overdue receivables 258 938.75 PLN, top customer 40.0% of revenue, 13-week minimum 1 258 812.02 PLN (week 13), runway 82.34 months, net exposure EUR 432 735.33 (1 920 565.94 PLN) and USD 121 309.33 (496 312.86 PLN), table 238/A/NBP/2026.
Learned: rounding is not associative — rounding each item and then summing drifts from rounding the sum, which is why the rule is "round once, at the end". Keeping calculations pure (inputs in, numbers out) is what makes hand-computed tests possible at all. The forecast only sees invoices that exist today, so cash drifts down over 13 weeks as future sales are not yet invoiced — expected for this formula.

## 2026-12-09 — 1.4 Read endpoints

What: `GET /api/v1/dashboard` (cash today, 13-week minimum, runway, overdue receivables, forecast weeks), `GET /api/v1/invoices` (filters `status`/`direction`/`currency`, `page`/`pageSize` up to 1 000, totals over the whole filtered set) and `GET /api/v1/fx/exposure` (net position per currency with the NBP table number and date) as minimal APIs in the Corporate module, built on the step 1.3 calculations. Money is `{ "amount": "12345.67", "currency": "PLN" }`, enums are names, errors are RFC 9457 Problem Details. Core gained `IFxRateTableProvider` (implemented by FxRates from the database) and the policy name `RiskRead`; Corporate reads its data through `ICorporateReadModel`. The OpenAPI document is committed at `src/Api/openapi/v1.json`; `/openapi/v1.json` is served only in Development. CI's compose job now calls the three endpoints through the gateway against the real database. Dependabot ignores major versions of `Microsoft.AspNetCore.*` / `Microsoft.Extensions.*`; PR #11 (Http.Resilience 11) was closed.
Why: SPEC §16 step 1.4, §9 (API sketch), §5.3 (money as strings), §11 (policy on every endpoint, input validation, Problem Details).
Decision: the `RiskRead` policy is **temporarily open** (`RequireAssertion(_ => true)`, marked `TODO(spec)`) until sign-in arrives in step 2.1 — nothing is deployed publicly before step 3.3, and the endpoints already name the policy, so 2.1 changes only its definition. No fallback "deny" policy yet: without an authentication scheme it would turn every 404 into a 500; it arrives with the cookie scheme in 2.1. The OpenAPI document is checked by a test instead of build-time generation (`Microsoft.Extensions.ApiDescription.Server` would run the host at build time without connection strings) — one dependency fewer than planned. Query values are validated by hand: only enum names (case-insensitive) are accepted, never numbers. In the grid, open invoices use the latest rate and closed ones their issue-date rate (added to SPEC §6.1).
Verify: `dotnet test --solution Skarbnik.slnx` → 78 passed: every endpoint's JSON equals hand-computed values (e.g. cash 10 443.82 PLN = 10 000.00 + 100.00 EUR × 4.4382), totals cover the filtered set not the page, bad `pageSize`/`currency`/`status` → 400 Problem Details, every endpoint has an authorization policy, the committed OpenAPI file matches the code (regenerate with `UPDATE_OPENAPI=1 dotnet test --solution Skarbnik.slnx`). CI compose job prints the exposure with its NBP table date (2026-12-08 or newer).
Learned: hosting the real API in memory with `WebApplicationFactory` and swapping only the data sources tests routing, binding, serialization and validation together — the parts a pure unit test never touches. A committed, test-checked API document turns "the frontend and backend drifted apart" into a red build.

## 2026-12-09 — 1.5 Web: shell, API client, dashboard, invoices grid

What: React shell with routing (`react-router`), server state (`@tanstack/react-query`) and light/dark themes following the OS. A typed API client: `openapi-typescript` turns the committed `src/Api/openapi/v1.json` into `web/src/api/schema.d.ts` and `openapi-fetch` (~2 KB) calls the API with those types; CI fails if the generated file is stale (`npm run api:check`). Dashboard (SPEC F1): five KPI tiles (cash today, 13-week minimum, runway with ∞, overdue receivables, net FX exposure with the NBP table) and a 13-week forecast bar chart (Recharts). Receivables & payables (SPEC F2): AG Grid Community grid with money/date column presets, quick search, overdue highlighting and server totals as pinned bottom rows; direction/status/currency filters are sent to the server so the totals always match them. `web/src/ui/format.ts` formats money from its string without converting it to a number. Vitest + Testing Library tests run in CI (`npm test`). The API now serialises numbers strictly, so OpenAPI describes integers as `integer` instead of `number | string`.
Why: SPEC §16 step 1.5, §10 (feature folders, shared `ui/` and `grid/`, every number shows its currency), §5.3 (the frontend formats, it does not calculate), §8.1 (AG Grid Community, totals server-side), §12 (code-split screens).
Decision: generated types + a tiny fetch wrapper over a generated SDK (orval/NSwag) — less generated code and fewer dependencies; `openapi-typescript` declares TypeScript 5 as a peer, so `package.json` overrides it to our TypeScript 6 (generation verified). Toolbar filters on the server rather than AG Grid column filters, because column filters would make the server totals disagree with the visible rows; quick search stays client-side and the page says the totals ignore it. Polish number format (`10 443,82 PLN`) in an English UI. The invoices screen (AG Grid) and the chart are lazy-loaded chunks. The chart converts amounts to numbers only for bar heights; every number a person reads is formatted from the original string. jsdom 31 needs Node ≥ 22.22, so `engines` says so (CI uses the latest Node 22).
Verify: `cd web && npm test` → 20 passed (money formatting incl. amounts beyond 2^53, numeric sorting of decimal strings, all invoice pages loaded with the filters, API errors surface, totals rows pass server values through unchanged, dashboard shows API numbers formatted and ∞ for a null runway). Build sizes (gzip): first route 95.9 KB JS + 1.0 KB CSS (budget 300 KB); lazy chunks — forecast chart 119.7 KB, invoices screen with AG Grid 218.6 KB. Full stack: `docker compose -f deploy/docker-compose.yml up -d --build` → `http://127.0.0.1:8080` (or `npm run dev` in `web/` with the stack running).
Learned: generating client types from a committed OpenAPI file turns an API change into a compile error in the frontend instead of a blank tile in production. Sorting money in a grid needs a comparator on the decimal strings — the default string sort puts "100.00" before "9.99". Locally, tools that load thousands of small files from `node_modules` were very slow on this machine (about a second per file), which looked like hangs; CI is the reference run.

## 2026-12-09 — 2.1 Sign-in, roles and anti-forgery

What: Identity module with ASP.NET Core Identity in the `identity` schema (users carry `TenantId`; roles Executive/Analyst/Viewer) and the Data Protection key ring in the same schema. BFF cookie `__Host-skarbnik` (HttpOnly, Secure, SameSite=Strict, 20-minute sliding session, security stamp re-checked every 5 minutes); API answers 401/403 instead of redirects. Endpoints `/api/v1/auth/antiforgery|login|demo|logout|me`. Anti-forgery: the SPA echoes the readable `XSRF-TOKEN` cookie in `X-XSRF-TOKEN` on every write; `RequireAntiforgeryToken()` (Core) enforces it and an architecture test fails if a write endpoint lacks it. Policies `RiskRead` (any role), `AlertsAcknowledge` (Executive, Analyst), `LimitsManage` and `Import` (Executive); a fallback policy denies anything unnamed. The tenant now comes from the signed-in user. The migrator creates roles, the password-less demo Viewer and — only when `Seed__ExecutivePassword` / `Seed__AnalystPassword` are set — staff accounts. Web: login page with "Enter as demo viewer", route guard, user menu with sign-out, anti-forgery middleware in the API client, `WriteButton` disabled with a reason for read-only roles.
Why: SPEC §16 step 2.1, §3 (roles; demo is Viewer only), §11 (cookie, anti-forgery, lockout, deny by default), AGENTS §6; closes the `TODO(spec)` on Data Protection keys from step 0.2 and the temporarily open `RiskRead` from step 1.4.
Decision: demo sign-in through its own endpoint with no password at all, so no public credential exists to leak or trip secret scanners; the endpoint refuses unless the account is exactly a Viewer. Staff passwords only from the environment. Password policy is length-based (≥ 12 characters, no composition rules, NIST SP 800-63B). Data Protection keys in Postgres (durable) rather than Redis; they are not encrypted at rest — noted for the threat model (step 3.4). Login rate limiting per IP/account stays in step 3.2 (gateway); account lock-out (5 failures → 15 minutes) is in place now. Users are the documented second exception to the tenant query filter (AGENTS §2). Viewer → 403 is checked by a role × policy matrix now and on real write endpoints in steps 2.2/2.5.
Verify: `dotnet test --solution Skarbnik.slnx` → 96 passed (401 without a session incl. unknown routes, cookie flags, `/me` per role, demo is always Viewer and cannot use a password, same answer for wrong password and unknown user, lock-out after 5 failures, writes without the header → 400, logout ends the session, role × policy matrix, every write has anti-forgery, every endpoint has a policy). `cd web && npm test` (route guard, CSRF header on writes only, token fetched when missing, 401 handling, `WriteButton`). CI compose job: 401 without a session, demo sign-in → Viewer, executive sign-in with a generated password, read endpoints with the demo cookie.
Fix (CI compose job): with `SecurePolicy = Always` ASP.NET Core anti-forgery refuses any non-HTTPS request (500), and the compose stack has no TLS. Chosen with the owner: an explicit `Auth__AllowInsecureHttp` (default off, set only in `deploy/docker-compose.yml`, warning logged at start) makes cookies Secure only on HTTPS and drops the `__Host-` prefix, which browsers reject without Secure; anti-forgery itself stays on. The API now honours `X-Forwarded-Proto/For` from private networks, so behind Caddy (step 3.3) it sees HTTPS and keeps the strict default; the production overlay must not set the flag. Tests cover both modes (99 passed).
Learned: anti-forgery tokens are bound to the user, so a token fetched before sign-in is useless afterwards — the server issues a fresh pair on sign-in and sign-out. SameSite=Strict already stops most cross-site requests; the token is the second, independent layer SPEC asks for.

## 2026-12-09 — 2.2 Limit rules, alert state machine, audit events

What: Core module now owns limits, alerts and the audit log in the `core` schema. `LimitRule` (types CustomerConcentration and MinForecastCash; unit and direction follow from the type; integer thresholds — basis points or grosze), `LimitEvaluator` (strictly beyond a threshold; hysteresis: a level is left only 5% of that threshold past it), `Alert` state machine (Open → Acknowledged → Resolved; escalation re-opens an acknowledged alert; acknowledgement needs a comment; Resolved is final), `AuditEvent` (actor, action, entity, before/after JSON, UTC time, correlation id). `LimitEngine` measures through `ILimitMetricSource` — implemented by Corporate with the dashboard calculations — and writes every transition to the audit log in the same transaction. `LimitsWorker` evaluates on start, every 5 minutes and when signalled (the FX worker signals after new NBP rates). Background jobs set the tenant through `TenantOverride`. Migrator: migration, grants, audit table append-only for the app role, demo rules (`DemoLimitRules`).
Why: SPEC §16 step 2.2, F4 (rules, dedupe, hysteresis, audited state changes), F7 (append-only audit), §5.1, §6.1 (scopes).
Decision (owner): thresholds as `long` with a unit; Warning → Breach re-opens an acknowledged alert; evaluation on start + schedule + after FX updates (data-change events arrive with step 2.3); audit immutability enforced by the database (REVOKE UPDATE, DELETE, TRUNCATE); no HTTP endpoints yet (step 2.5). Also: one active alert per (tenant, rule, scope) is a partial unique index, so the database rejects duplicates even if two evaluations race; `xmin` is the concurrency token for rules and alerts. A value change at the same severity updates the alert but is not audited (otherwise every 5-minute run would write events). Demo thresholds: concentration 25% / 35%, forecast cash 1.5 M / 1.0 M PLN.
Verify: `dotnet test --solution Skarbnik.slnx` → 152 passed (status boundaries in both directions, hysteresis tables, every alert transition allowed and refused, rule validation, engine on EF in memory: dedupe, full lifecycle with one audit event per transition, scope disappearing, rule disabled, tenant isolation; Corporate metrics equal the dashboard numbers and the demo rules give a concentration breach and a cash warning). CI compose job: alerts on the real database, `AlertOpened` audit rows, and the app role cannot UPDATE/DELETE/TRUNCATE `core.audit_events`.
Learned: UUIDv7 ids created within the same millisecond are not ordered, so the audit log is ordered by `occurred_at`, not by id.

## 2026-12-09 — 2.3 SignalR hub and demo event generator

What: In-process event bus in Core (`IEventPublisher`, `IEventHandler<T>`; handlers run in the publisher's scope after commit, a failing handler is logged and never undoes the change). Corporate publishes `InvoicesChanged`; the limit engine publishes `AlertsChanged`. Hub `/hubs/risk` in the API (policy `RiskRead`, read-only, one group per tenant) pushes `InvoicesChanged` (rows in the `GET /invoices` shape), `KpisChanged` (the full dashboard) and `AlertChanged`; Redis backplane. REST and pushes share `CorporateViews`, so a pushed row equals a reloaded one. Demo generator (hosted service, `Demo__GeneratorEnabled`, on in compose): every 4 s, while at least one client is connected, one event in the real tables in one transaction — a customer pays (invoice paid, account in its currency grows), we pay a supplier (account shrinks), or a new `LIVE/…` invoice to an existing counterparty; then the change is published and limits re-evaluated. Capped at 5 000 generated invoices. `GET /api/v1/demo` tells the UI whether events are simulated. Web: one SignalR connection per tab with automatic reconnect (refetch everything after a gap), Live/Reconnecting/Offline indicator, demo banner with the latest event, pushed KPIs replace the dashboard cache, invoice deltas refetch the grid (step 2.4 turns them into grid transactions).
Why: SPEC §16 step 2.3, §7.3 real-time flow, F9 demo mode, §12 "change → visible in another browser < 500 ms".
Decision (owner): the generator changes real data; it runs only while someone watches and is capped; Redis backplane now; no Origin allowlist — the hub is read-only and the SameSite=Strict cookie keeps other sites out (to the threat model, step 3.4). Also: "one committed change = one push" replaces the planned 250 ms KPI coalescing timer (the generator commits one event at a time); `ExposureChanged` waits for an FX exposure screen; SignalR negotiate (a POST that changes no data) is the one documented exception in the anti-forgery architecture test. New packages: `Microsoft.AspNetCore.SignalR.StackExchangeRedis`, `Microsoft.AspNetCore.SignalR.Client` (tests), `@microsoft/signalr` 11.0.0 (first screen 113.7 KB gzip, budget 300 KB).
Verify: `dotnet test --solution Skarbnik.slnx` → 166 passed (two hub clients receive a change within 500 ms; KPIs follow every invoice change; alerts are pushed; another tenant receives nothing; anonymous negotiate → 401; connections are counted; generator: payments move cash by exactly the invoice amount, new invoices leave cash alone, the cap holds, a new day gets its own balance row, 60 random steps keep cash equal to the payments). Web: typecheck, lint, build pass locally; vitest still cannot start workers on this machine, so `events.test.ts` runs first in CI. CI compose: negotiate without a session → 401; a curl long-polling client through the gateway receives `InvoicesChanged` from `demo-generator` and `KpisChanged`.
Learned: SignalR long polling is plain HTTP, so curl can be a real hub client in CI (handshake record ends with 0x1E).

## 2026-12-09 — 2.4 Streaming adapter for AG Grid
What: Pushed invoice changes now reach the invoices grid as AG Grid transactions instead of refetching the list. `routeDelta` runs each pushed row through the toolbar filters exactly as the API does (a row paid while the grid shows open invoices leaves the grid; one that starts matching joins it). `GridStream` (in `grid/stream.ts`, framework-free) keeps only the latest change per row id, batches changes for 100 ms into one `applyTransactionAsync`, and turns them into add/update/remove against what the grid holds now, so a push that repeats what a reload already showed is harmless. Changed and new rows flash (`HighlightChangesModule`, Community). While the tab is hidden, changes wait and are applied once on return; more than 500 pending rows mean "reload on return" instead. Totals stay server-computed: after each change the page re-asks them with a one-row request (`pageSize=1`; the API computes totals over the whole filtered set). The full list reloads only on a filter change, after a reconnect, on a hidden-tab backlog, or when the window regains focus after changes (the cached list is marked stale, not refetched, on each push). Pushes reach screens through a small in-tab feed (`InvoiceFeedContext`) next to the live status.
Why: SPEC §16 step 2.4, §8.1 grid, §7.3 real-time flow — the grid updates live without losing sort, filter or scroll.
Decision (owner): option A — transactions with stable row ids, totals re-asked from the server, pause while hidden. No backend change, no new packages.
Verify: unit tests for routing through filters (match, leave, join, currency, removal), the change buffer, transaction building (no duplicate adds, removals only of held rows) and the stream (bursts → one transaction, hidden tab → applied on return, large backlog → reload). Web typecheck, lint and build locally; vitest runs in CI. Visual check (sort by amount, watch new rows land in place and flash) waits for Docker.
Learned: a transaction must be computed against the grid's current rows, including transactions still queued by `applyTransactionAsync` — `flushAsyncTransactions()` before the lookup prevents a duplicate add when two pushes for one row arrive close together.

## 2026-12-10 — 2.5 Limits & Alerts screen, acknowledgement
What: Core endpoints:
- `GET /api/v1/limits` — rules with the current value and status of their five worst scopes. Measured on request with the same `LimitEvaluator`; changes nothing.
- `GET /api/v1/alerts?status=` — active alerts by default, `Resolved` for history; paged, max 200.
- `POST /api/v1/alerts/{id}/acknowledge { comment }` — policy `AlertsAcknowledge` (Executive, Analyst), anti-forgery token required. The state change and its audit event commit in one `SaveChanges`, then `AlertChanged` is pushed. Errors: 400 for a missing or too long comment; 404 for an unknown alert or another tenant's; 409 when the alert is not open or changed meanwhile (xmin).

Web: "Limits & alerts" screen (lazy-loaded, 1.8 KB gzip):
- rules table in human units — basis points as %, grosze as PLN, integer maths only;
- active alerts with an inline acknowledge form (comment required, `WriteButton` disabled with the reason for read-only roles) and recently resolved alerts;
- navigation badge with the number of open alerts;
- `AlertChanged` and `InvoicesChanged` also refresh the limits, so the screen follows the live data.

The hub's alert message type is now the generated `AlertDto` instead of a hand-written copy.

CI compose (checkpoint 2), on the real database:
- the system raised the concentration Breach and the forecast-cash Warning by itself;
- the demo Viewer gets 403 on acknowledge, the Executive gets 200, a second acknowledgement gets 409;
- the audit log holds the `AlertAcknowledged` event with the actor and the comment.

Why: SPEC §16 step 2.5, F4, §9, §3 roles; checkpoint 2 "live system that raises an alert by itself".
Decision (owner): option A — view and acknowledge only; editing rules (`PUT /limits/{id}`, Executive) is a separate small step later. No manual "resolve": alerts resolve themselves when the metric is back within the limit (SPEC F4).
Verify:
- `dotnet test --solution Skarbnik.slnx` → 183 passed. New:
  - Executive and Analyst acknowledge and the change is audited with actor, before and after;
  - Viewer and demo get 403;
  - comment required and at most 1000 characters;
  - acknowledged or resolved → 409;
  - another tenant's alert → 404;
  - no anti-forgery → 400;
  - the acknowledgement is pushed to another viewer;
  - active list vs history;
  - bad queries → 400;
  - limits ordered worst first.
- Web: typecheck, lint, build, `api:check` locally; vitest (page and formatter tests) in CI.
Learned: SignalR answers the client's handshake before the server's `OnConnectedAsync` finishes, so state set there can lag `StartAsync` a little (fixed a flaky audience test in step 2.4).

## 2026-12-10 — 3.1 FX shock scenario
What: `POST /api/v1/scenarios/fx-shock { shocks: { EUR: -0.05, USD: 0.03 } }` returns `{ shocks, baseline, scenario }`. Each side holds the dashboard (KPIs and 13-week forecast), FX exposure rows and limit statuses, in the same shapes as `/dashboard`, `/fx/exposure` and `/limits`; the baseline is identical to those endpoints.

Pieces:
- **Core** (`FxRateTable.WithShock`): a shock adds a rate point dated today — the latest NBP rate × (1 + shock), table number marked "(scenario)". Valuations today and later move; earlier dates do not.
- **Core** (`LimitPreview`): compares measurements with the rules without touching alerts. `GET /limits` now uses it too, so there is one code path.
- **Corporate**: `CorporateLimitMetrics.Measure` and `CorporateViews.Exposure` are now pure functions shared by the live endpoints and the scenario.

Access: every role may run a scenario, the demo Viewer included, because it changes nothing. It is a POST, so it carries the anti-forgery token like every other POST. Validation: EUR or USD only, at least one shock, each within ±0.5 with at most 4 decimals.

Web: "Scenarios" screen (lazy, 2.2 KB gzip + 5.5 KB chart):
- inputs in percent and presets EUR −5% / USD +3%;
- baseline vs scenario tables for key figures, exposure and limits; changes are computed exactly on minor units with BigInt, and a limit whose status moves is highlighted;
- 13-week bars for both sides.
Why: SPEC §16 step 3.1, F5 (stateless what-if, p95 < 300 ms), checkpoint 3 ("runs EUR −5%" as the demo Viewer).
Decision (owner): option A — the shock moves rates from today on. Revenue already booked keeps the rate of its day, so customer concentration barely changes. The screen says so.
Verify:
- `dotnet test --solution Skarbnik.slnx` → 200 passed. New:
  - shock unit tests: today and later use latest × (1 + shock), history and other currencies stay, a real table published today is replaced;
  - API: baseline equals `/dashboard` and `/fx/exposure`; EUR −5% gives exactly 0.95 × the rate and net × the new rate rounded once, with USD unchanged; cash today moves; limits on both sides; no alert or audit row written; bad shocks → 400; anonymous → 401; no token → 400.
- Web: typecheck, lint, build and `api:check` locally; page and formatter tests in CI.
- CI compose: EUR −5% on the real demo data changes EUR exposure and the forecast minimum; the time of 10 calls is printed, with a generous 1 s check for noisy runners (actual figure below).
Measured (CI compose, demo data, through the gateway): 10 calls 30–37 ms, p90 36 ms (target p95 < 300 ms). EUR −5%: EUR net exposure 438 609.93 EUR is worth 1 952 384.38 → 1 854 765.16 PLN (rate 4.4513 → 4.228735); cash today 2 535 621.70 → 2 494 447.18 PLN; 13-week minimum 1 298 847.43 → 1 205 145.58 PLN. Both limit statuses stay (Breach, Warning): −5% is not enough to push the forecast minimum below the 1 000 000 PLN breach level.
Learned: a scenario is cheap when the calculations are pure functions of (data, rates, today) — the what-if is the same code called with a different rate table.

## 2026-12-10 — Fix: invoices grid invisible, live transactions refused
What: The first look at the running app (Docker now installed locally) showed two bugs that tests and CI had not caught.
1. **The invoices grid was invisible.** AG Grid 36 wraps its root in `display: contents` elements, so `height: 100%` no longer reached it and the grid collapsed to 2 px. Fixed by stretching it with flex (`.grid` → AgGridReact's div → `.ag-root-wrapper`).
2. **Live transactions failed.** `applyTransactionAsync`, `flushAsyncTransactions` and `getRowNode` need `ClientSideRowModelApiModule` and `RowApiModule`. Neither was registered, so every pushed change logged "AG Grid error #200" and was dropped; the grid only caught up on reload.
`ValidationModule` is now registered in development builds only, so such errors are spelled out there; production drops it. The invoices chunk grew by 1.5 KB, the two API modules.
Why: step 1.5 and 2.4 deliverables ("grid updates live without losing sort/filter"); SPEC §8.1.
Verify:
- New `DataGrid.test.tsx` renders the real AG Grid in jsdom, pushes a row and expects it on screen with no AG Grid error. It fails without the modules.
- In the running app (compose, built-in browser): the grid shows 1440×900 with totals pinned. With status "All" and sorted by Issued, descending, 7 generator events in 25 s brought new rows to the top with the change flash and no console errors.
Learned: unit tests with a fake grid target proved the stream logic, not the wiring to the real grid. A component test against the real library and one look at the running app would have caught both bugs on day one.

## 2026-12-10 — UI redesign, part 1: design system and app shell
What:
- **Design system.** Tailwind CSS v4 with OKLCH design tokens for light and dark. Primitives in the shadcn/ui style are copied into `web/src/components/ui` (button, badge, kbd, tooltip, dialog, dropdown menu, command), on Radix primitives and cmdk. Lucide icons. Geist fonts are served from our own origin (ready for the CSP in step 3.2).
- **Theme.** `ui/theme.ts`: light, dark or follow the system, remembered in localStorage and applied before the first render. AG Grid and the charts read the same tokens, so one class on `<html>` restyles everything; `usePrefersDark` is gone.
- **Shell.** A sidebar with icons, an active marker and an open-alerts count; it shows icons only below 1024 px. A top bar with search (⌘K), the live status pill and a theme toggle. A user menu with role, theme and sign-out. A slimmer demo notice whose latest event fades in.
- **Command palette (⌘K / Ctrl+K).** Go to any screen, switch theme, sign out. Loaded on first open. Matching is by word prefix: cmdk's fuzzy default ranked "Dashboard" first for "dark".
- **Screens.** The existing screen styles are moved onto the tokens. The screens themselves are redesigned in part 2.
Why: the project is the owner's main portfolio piece; the UI should look like a current fintech product (decided with the owner: Tailwind + shadcn/ui, two PRs).
Size: first screen 161.6 KB gzip (was 114.7 KB; budget 300 KB). Most of the growth is Radix (tooltip, dropdown) and Tailwind's CSS (8.5 KB gzip).
Verify: in the running stack, 1440, 1280 and 900 px wide, light and dark. Checked the theme toggle, the palette (navigate, theme), the user menu, the collapsed sidebar and the alert count; no new console errors. New unit tests: theme store and palette matching.

## 2026-12-10 — UI redesign, part 2: screens
What:
- **New primitives** in `components/ui`: card, skeleton, input/textarea/label, slider (Radix), segmented filter. Shared `PageHeader`, `LimitStatusBadge` (one colour per status everywhere), skeleton loading and error notes; `WriteButton` uses the button variants.
- **Login.** Split screen: a brand panel with a decorative product preview and three highlights, and the form with a prominent "Enter as demo viewer".
- **Dashboard.** Four KPI cards with icons; the two cash cards carry a sparkline of the 13-week forecast and the change to week 13 (an honest forecast delta: the API keeps no history, so no "vs last week"). The forecast is an area chart with the minimum-cash breach line from the limit rule and a tooltip with the week's breakdown. FX exposure as bars and the active alerts sit beside it.
- **Invoices.** Summary cards from the server totals, a segmented toolbar, search with an icon, direction arrows and status badges (open and overdue → "Overdue"), overdue days in amber. Columns flex with minimum widths, so nothing is cut off at 1280 px; a totals row's label spans the text columns.
- **Limits.** One card per rule with a gauge (value against the warning and breach marks), alert cards with a coloured edge, acknowledgement in a dialog with a character counter.
- **Scenarios.** Sliders (±20%) next to exact inputs, preset chips, an empty state, comparison cards (scenario value, baseline struck through, coloured change), the limit move "Warning → Breach" per rule, a restyled bar chart.
- Light entrance animation; the existing reduced-motion rule turns it off.
- The legacy screen CSS is removed. The grid wrapper class is renamed `.grid` → `.data-grid`: it collided with Tailwind's `grid` utility and stretched any CSS grid on the page.
- README screenshots and the live-grid GIF are retaken.
Why: part 2 of the redesign agreed with the owner (variant A: frontend only, existing data).
Size: first screen JS 167.2 KB gzip + CSS 9.9 KB (budget 300 KB); charts and the grid stay in lazy chunks.
Verify: every screen in the running stack at 1440, 1280 and 900 px, light and dark; the scenario run with EUR −5%/USD +3% and EUR −20%. Screen tests keep their checks; only selectors changed where the markup did (dashboard exposure value, routed fetch stubs), plus a ResizeObserver stub for the Radix slider in jsdom and a test for the slider position.
Found, not fixed here: after the session expires, the leftover `XSRF-TOKEN` cookie is bound to the old user, so the next sign-in answers 400 until the browser drops the cookie. A separate fix.

## 2026-12-10 — Fix: signing in again after the session expired
What: after the idle timeout the session cookie is gone but the readable `XSRF-TOKEN` stays. Anti-forgery tokens are bound to the user, so the next sign-in sent the old user's token as an anonymous caller and got 400 ("Sign-in failed") until the browser dropped the cookie. Found during the redesign check in the running app.
Fix: `GET /auth/me` is now reachable anonymously only to answer 401 as before, together with a fresh anonymous token pair. The login page always asks `/me` first, so the token is fresh by the time the button is pressed. Signed-in callers are checked against the `RiskRead` policy inside the handler, as the endpoint policy did; nothing about any user is returned to an anonymous caller. No frontend change.
Why: SPEC §11 sessions; a visitor coming back after a break must be able to sign in.
Verify:
- New integration test: demo sign-in, then the session cookie is dropped and the old token kept. A sign-in with it gets 400 (the bug); `/me` answers 401 with a new token and no user data; the sign-in with the new token succeeds.
- Deny-by-default and anti-forgery architecture tests unchanged and green; 201 backend tests pass.
- Running app (headless Chrome over CDP): sign in as demo, delete the session cookie, open /login, sign in again → dashboard, no error.
Learned: a token bound to an identity has to be reissued whenever the identity changes — including when it silently expires, not only on sign-in and sign-out.

## 2026-12-10 — Step 3.2: security hardening at the edge
What:
- **Security headers on every gateway response** (SPA, proxied API, 404): a strict CSP (`script-src 'self'`, `connect-src 'self'`, `object-src 'none'`, `base-uri 'none'`, `frame-ancestors 'none'`), `X-Content-Type-Options: nosniff`, `Referrer-Policy: no-referrer`, `Permissions-Policy` (sensors, camera, mic, payment off), `Cross-Origin-Opener-Policy: same-origin`, `X-Frame-Options: DENY`. HSTS (1 year) on HTTPS requests only; the local stack runs plain HTTP. No `Server` header: off in both Kestrels, and the gateway also strips it from proxied answers (the first CI run caught `Server: Kestrel` coming through YARP from the API).
- **Rate limits (ASP.NET rate limiter, no new packages):** 600 requests/min per IP and 300/min per session (a hash of the session cookie: sessions are told apart without decrypting the cookie). Sign-in (`POST /auth/login`, `/auth/demo`) has its own YARP route with 10/min per IP. Rejections are 429 with `Retry-After: 60`; the login page says "Too many sign-in attempts". Per account, Identity's lockout after 5 wrong passwords already applies (the gateway cannot see the email).
- **Request bodies:** 1 MB at the gateway (refused with 413 before the API) and in the API's Kestrel. A CSV import route will get its own limit when it exists.
- **Forwarded headers in the gateway:** behind Caddy (step 3.3) limits must count the browser's address, not Caddy's; only private-network peers are trusted.
Decision: `style-src 'self' 'unsafe-inline'`, agreed with the owner (variant A). AG Grid's theming API and Radix inject styles at runtime; injected CSS cannot execute code, and scripts stay strictly `'self'`. A nonce-based style policy would need the gateway to rewrite index.html per request; possible later.
Why: SPEC §11 (transport & browser, API rate limits, body limits), step 3.2.
Verify:
- New `tests/Gateway.Tests` (9): headers on the SPA, a client route, a proxied path and a 404; `script-src` is exactly `'self'`; the 4th sign-in with a limit of 3 gets 429 + Retry-After; pages do not count against sign-in; a session hits its own limit; a body over 1 MB gets 413.
- CI compose: curl sees the headers through the real gateway, 413 on a 1.1 MB body, and a burst of 12 sign-ins ends in 429 with Retry-After (run last).
- Running app: every screen, the grid, charts, the ⌘K palette and the live WebSocket work with the CSP; no violations in the console.

## 2026-12-10 — Step 3.4 (part 2): threat model v1
What: `docs/threat-model.md` — assets, attackers, a data-flow diagram with five trust boundaries (browser → gateway, gateway → API, API → Postgres/Redis, API → NBP, supply chain) and a STRIDE table per boundary: threat → control → evidence → residual risk. README links it and says what the edge hardening and the compose job cover.
Decision (owner, variant A): documentation only. A threat counts as handled only when a test, a CI check or a file shows it; everything else is a known gap with a plan, not a fix in this PR.
Known gaps found while checking §11 against the code: Data Protection keys unencrypted at rest; no TLS/HSTS in practice and no host hardening (deploy deferred); no CodeQL; gitleaks only in CI (no pre-commit hook); no image scanning (Trivy, P1) and base images pinned by tag; `style-src 'unsafe-inline'`; in-memory rate limits; no tracing (SPEC §13).
Why: SPEC §11 (documented STRIDE threat model) and step 3.4.
Verify: a script checked that every path and test named in the document exists (15 paths, 23 tests); claims about 409, audit authorship, the AG Grid policy and FX freshness were read in the code and CI; the Mermaid diagram renders on GitHub.

## 2026-12-10 — Performance measurements (SPEC §12)
What: `docs/perf.md` with every budget measured on the local stack through the gateway, and the tools to repeat it:
- `tests/perf/k6/api.js` (k6 via the `grafana/k6` image, nothing installed): 8 demo sessions, 8 req/s, 60 s; reads p95 29 ms (budget 100), FX shock p95 28 ms (budget 300).
- `tests/perf/push-latency.mjs`: two SignalR clients, generator commit → arrival; p95 26 ms (budget 500).
- `web/perf/` grid benchmark: the real invoices grid (columns moved to `invoiceColumns.ts` so the page and the benchmark share them) with 10 000 rows and 50 updates/s, production build via its own Vite config, measured in headless Chrome over the DevTools protocol: 60 fps, worst second 59, 0 long tasks, JS heap 11.2 → 12.2 MB over 10 minutes. 179 updates/s still 60 fps.
- First load: 167 KB gzip JS; LCP 0.66 s on an emulated 10 Mbit/s, 40 ms link.
Decision (owner, variant A): measure without changing the product and without a CI gate.
Finding: the gateway serves static files uncompressed (527 KB of JS on the wire instead of 167 KB gzip). Within budget today; fix proposed as a separate step.
Local environment note: this machine reads files under ~/Desktop slowly (iCloud Drive syncing), which is what stalled `tsc`, vitest and Vite locally. Typecheck, lint and both builds were run in a `node:22-alpine` container on a copy of `web/` instead; CI is unaffected.
Verify: numbers and commands in `docs/perf.md`; CI runs typecheck and lint over `web/perf` (now in `tsconfig.app.json`).

## 2026-12-10 — Precompressed static files and cache headers at the gateway
What:
- `web/scripts/precompress.mjs` (Node's built-in zlib, no dependency) runs after `vite build` in the gateway image and writes `.br` (quality 11) and `.gz` (level 9) next to every JS, CSS, HTML, SVG and JSON file over 1 KB; a variant that is not smaller is skipped. Fonts (woff2) are already compressed.
- `src/Gateway/StaticAssets.cs`: before `UseStaticFiles`, a GET/HEAD for a web-root file with variants is rewritten to the best one the browser accepts (br, then gzip; `q=0` respected), with `Content-Encoding` and `Vary: Accept-Encoding`; the content type is the original file's. Hashed `/assets/*` get `Cache-Control: public, max-age=31536000, immutable`; `index.html` and the SPA fallback get `no-cache`, so a release reaches users on the next load.
Decision (owner, variant A): compress once at build time, not per request. API and hub answers are not compressed: they carry the anti-forgery token next to request-echoed data (BREACH), and the JSON is small.
Why: the performance measurement found 527 KB of JS on the wire for a 167 KB gzip bundle (docs/perf.md).
Verify:
- `tests/Gateway.Tests/StaticAssetsTests.cs` (14): br/gzip chosen by Accept-Encoding and decoded back to the original; plain file without an accepted encoding, still with `Vary`; no variant → served as is; cache headers on hashed assets, `/`, `/index.html` and a client route; security headers on compressed answers; API answers not compressed.
- CI compose: through the real gateway the main bundle comes back as `br`, `text/javascript`, immutable and under half the plain size; `/` is `no-cache`; an API answer has no `Content-Encoding`.
- Local stack: main bundle 538 837 B plain, 165 304 B gzip, 142 258 B br. Cold load of `/login` (3 runs each): 139 KB JS on the wire; LCP 292–304 ms on 10 Mbit/s, 40 ms (was 652–668 ms). Demo sign-in, dashboard, grid and live updates work; no new console errors.

## 2026-12-10 — OpenTelemetry tracing (SPEC §13)
What:
- **Gateway and API** record traces, metrics and logs with OpenTelemetry (`src/Gateway/Telemetry.cs`, `src/Api/Telemetry.cs`; packages `OpenTelemetry.Extensions.Hosting`, `.Instrumentation.AspNetCore`, `.Instrumentation.Http`, `.Exporter.OpenTelemetryProtocol` 1.21.0, approved by the owner). One request is one trace: gateway → YARP → API → every Npgsql command; SignalR and NBP calls too. Health probes are not traced. Console log lines carry `TraceId`/`SpanId`.
- **Background jobs** (limit evaluation, demo events, FX sync) start their own trace per run (`Skarbnik.Core.Diagnostics.Tracing`).
- **Audit correlation id = W3C trace id** (32 hex) for acknowledgements and limit evaluations, instead of `ack-…`/`limits-…` random ids; a random id of the same shape when nothing traces.
- **Trust boundary:** the gateway ignores a browser's `traceparent` (both ASP.NET's propagator and OpenTelemetry's own extraction are disabled for incoming requests; a test caught the second one) and returns its trace id in `traceresponse`. The API joins the gateway's trace.
- **Export only when asked:** `deploy/docker-compose.observability.yml` adds the Aspire dashboard (UI on `127.0.0.1:18888`, OTLP on the internal network) and sets `OTEL_EXPORTER_OTLP_ENDPOINT`; without it nothing leaves the process.
Decision (owner, variant A): Aspire dashboard rather than Jaeger (traces, structured logs and metrics in one UI). An overlay file instead of a compose profile: no conditional variables in the main file. Redis is not traced per command: its OpenTelemetry instrumentation is pre-release.
Why: SPEC §13; closes the "no request tracing" gap in the threat model.
Verify:
- Tests: `LimitsTests › The_acknowledgement_is_audited_with_the_trace_id_of_the_request`; `LimitEngineTests › Audit_events_carry_before_after_and_the_trace_id_of_the_run`, `› Without_tracing_the_correlation_id_is_still_a_trace_shaped_id`; `EdgeSecurityTests › Every_request_starts_its_own_trace_and_says_which`.
- CI compose: the acknowledgement is sent with a fixed browser `traceparent`; the answer's `traceresponse` has a different id, and the audit row's `correlation_id` equals it.
- Local stack with the overlay: an acknowledgement shows in the dashboard as gateway → proxy → API → 3 SQL spans (29.6 ms), and its trace id is in the audit row; `limits.evaluate` and `fxrates.sync` runs appear as their own traces, the evaluation's id matching its `AlertOpened` audit row.


## 2026-12-11 — Demo: a cash warning on every date
What: the demo generator sets the opening balance of the PLN operating account so that the lowest week of the 13-week forecast lands at 1.25 M PLN, the middle of the demo rule's warning band (1.0–1.5 M). Opening cash is in every forecast week, so the shift is exact; the generator uses fixed rates close to NBP table A (EUR 4.40, USD 4.05) to stay pure and offline, rounded to whole 1 000 PLN.
Why: the demo is generated from the day it starts and the forecast minimum followed the payroll calendar: across Nov 2026–Feb 2027 it was above 1.5 M (no cash alert) on 23 of 120 days, mostly the 11th–20th. CI compose failed on 2026-12-11 for that reason (on every branch), and a visitor on such a day saw one alert instead of two.
Decision (owner, variant A): calibrate the demo story instead of loosening the check. Like the ~40% anchor customer, the cash warning is a deliberate part of the demo.
Verify: `DemoLimitRulesTests › Every_day_of_the_year_the_demo_shows_a_concentration_breach_and_a_cash_warning` (365 dates with the real NBP snapshot); Corporate tests 45/45; local stack re-seeded for 2026-12-11: concentration Breach (39.65%), cash Warning (1.29 M PLN), both alerts open.
## 2026-12-11 — Docs: Skarbnik stands on its own
What: removed the mentions of a follow-up product and of reusing Core for it (SPEC naming note, decision table, §5.1 heading, ADR-001 split criteria, roadmap Phase 2; AGENTS module rule). The roadmap now goes straight to product validation. The `Core` rule keeps its reason in plain terms: risk logic works on generic measurements and does not depend on the corporate data model.
Why: owner decision; future plans are not part of this product.
Verify: no code changes; `grep -i sentinel` finds nothing.
