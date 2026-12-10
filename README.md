<div align="center">

# Skarbnik

**Real-time financial risk & limits monitoring for the leadership of a small company.**

*Skarbnik* is Polish for "treasurer" — the keeper of the treasury.

[![CI](https://github.com/l1ghbe/Skarbnik/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/l1ghbe/Skarbnik/actions/workflows/ci.yml)
![.NET 10](https://img.shields.io/badge/.NET-10-512BD4)
![React 19](https://img.shields.io/badge/React-19-149ECA)
![TypeScript strict](https://img.shields.io/badge/TypeScript-strict-3178C6)
![PostgreSQL](https://img.shields.io/badge/PostgreSQL-18-336791)

</div>

![Dashboard: cash, receivables, payables, 13-week cash forecast and FX exposure](docs/images/dashboard.png)

## The problem

A 45-person services company in Warsaw invoices in EUR, USD and PLN, pays salaries and rent in PLN, and keeps its
finances in Excel. Leadership learns about risks **too late**:

- a late payment from a big customer collides with payroll, and nobody sees it in the weekly cash spreadsheet;
- a 5% EUR/PLN move quietly eats the margin on EUR contracts;
- one customer slowly grows to 40% of revenue, and there is no alarm.

**Skarbnik watches these risks continuously and tells leadership about a problem while it can still be fixed** —
within seconds of the data changing, not at the next weekly review.

## What it does

| | |
|---|---|
| **Dashboard** | Cash today, 13-week cash forecast, runway, overdue receivables, net FX exposure — every number from one set of pure, unit-tested calculations. |
| **Live receivables & payables** | An AG Grid that updates in place over SignalR: rows are added, changed and removed as batched transactions, sort and filter stay put, changed rows flash. |
| **Limits & alerts** | Customer concentration and minimum forecast cash rules with warning/breach levels, hysteresis (no flapping), one active alert per scope, and acknowledgement with a mandatory comment. |
| **What-if: FX shock** | "EUR −5%" recalculates exposure, forecast and limit status next to the baseline in ~35 ms. Stateless: nothing is stored. |
| **Audit trail** | Every alert change is written to an append-only log (the app's database role cannot UPDATE or DELETE it). |
| **Real FX rates** | Daily mid rates from the National Bank of Poland (NBP) API, with a bundled fallback snapshot. |
| **Demo mode** | A read-only demo account and a clearly labelled generator that makes real, consistent changes (payments, new invoices) while someone is watching. |

### Live grid

New invoices and payments from the demo generator arrive over SignalR and land in place, without losing the sort, filter or scroll position.

![Receivables and payables updating live](docs/images/live-grid.gif)

<table>
  <tr>
    <td width="50%"><img src="docs/images/limits.png" alt="Limits and alerts with acknowledgement"><br><sub><b>Limits &amp; alerts.</b> Rules with live values, open alerts, an acknowledgement written to the audit log.</sub></td>
    <td width="50%"><img src="docs/images/scenario.png" alt="FX shock scenario side by side"><br><sub><b>FX shock.</b> EUR −20%: exposure, forecast and limits side by side with the baseline; one limit moves to Breach.</sub></td>
  </tr>
  <tr>
    <td colspan="2"><img src="docs/images/invoices.png" alt="Receivables and payables grid"><br><sub><b>Receivables &amp; payables.</b> AG Grid Community, server-side totals pinned at the bottom.</sub></td>
  </tr>
</table>

## Architecture

A **modular monolith** behind a reverse proxy: the right size for a customer of fewer than 50 people, with seams that
let parts be extracted later ([why not microservices](SPEC.md#72-adr-001-modular-monolith-not-microservices)).

```mermaid
flowchart LR
    browser["Browser<br/>React 19 · TypeScript · AG Grid · TanStack Query"]
    gateway["Gateway<br/>YARP reverse proxy"]
    nbp[("NBP API<br/>FX rates")]

    subgraph api["API — ASP.NET Core, one process"]
        direction TB
        identity["Identity<br/>BFF cookies, roles"]
        corporate["Corporate<br/>invoices, cash, forecast"]
        fxrates["FxRates<br/>NBP worker"]
        core["Core<br/>limits, alerts, audit, scenarios"]
        hub["SignalR hub /hubs/risk"]
        corporate -- "events" --> core
        fxrates -- "rates" --> core
        core -- "alert changes" --> hub
        corporate -- "invoice & KPI changes" --> hub
    end

    postgres[("PostgreSQL<br/>schema per module")]
    redis[("Redis<br/>SignalR backplane")]

    browser -- "HTTPS + WebSocket" --> gateway --> api
    fxrates --> nbp
    api --> postgres
    api --> redis
```

**How a change reaches the screen:** a payment is committed → the invoice module publishes an in-process event →
limits are re-evaluated (an alert may open, with an audit entry in the same transaction) → the hub pushes the changed
rows, the recalculated KPIs and the alert to everyone in that tenant → the grid applies a transaction and the alert
badge updates. The architecture tests fail the build if a module reaches into another module's internals.

## Engineering decisions worth a look

| Decision | Why |
|---|---|
| **Money is never a float.** Integer minor units in the database and calculations, decimal strings on the wire; the frontend only formats. Even "change vs baseline" is computed with `BigInt`. | `0.1 + 0.2` must never reach a CFO. |
| **One calculation, many uses.** Dashboard, live pushes, limit evaluation and the FX scenario call the same pure functions of `(data, rates, today)`. | A scenario is just the same code with a different rate table, so it cannot drift from what the dashboard shows. |
| **BFF cookie auth, no tokens in the browser.** HttpOnly `__Host-` cookie, anti-forgery header on every write, deny-by-default authorization. | The strongest default for an SPA; nothing for XSS to steal. |
| **The server decides, the UI explains.** Read-only roles see write buttons disabled with the reason; the API answers 403 anyway, integration tests check the roles, and an architecture test makes every write require an anti-forgery token. | Authorization that lives only in the UI is not authorization. |
| **Alerts that don't cry wolf.** Hysteresis of 5% of the threshold, one active alert per rule and scope (enforced by a partial unique index), optimistic concurrency on acknowledgement. | An alert people learn to ignore is worse than none. |
| **Live data without losing your place.** Changes are routed through the grid's filters on the client, batched into `applyTransactionAsync`, and held while the tab is hidden. | A grid that resets its sort every 4 seconds is unusable. |
| **AG Grid Community only.** A CI policy check fails the build on any Enterprise import. | The repository stays license-clean. |
| **Hardened at the edge.** Strict CSP (scripts only from our own origin), security headers on every response, rate limits per IP, per session and on sign-in, 1 MB request bodies. | Defence in depth: the browser and the gateway stop what the API should never see. |

The full reasoning lives in the [specification](SPEC.md), the [architecture decision records](docs/adr), the
[threat model](docs/threat-model.md) (STRIDE, with the test that proves each control and an honest list of gaps) and a
[step-by-step engineering journal](docs/journal.md).

## Quality gates

Every pull request must pass, before it can be merged:

- **Backend:** build with warnings as errors, unit + integration + architecture tests, format check, vulnerable package scan.
- **Frontend:** ESLint (strict type-aware rules), `tsc` strict, unit tests, production build, `npm audit`, and a check that the TypeScript API types match the committed OpenAPI document.
- **Policy:** secret scanning of the full history (gitleaks) and the AG Grid Community check.
- **Compose smoke test:** the whole stack is built and started in CI, then checked through the gateway on the real database — sign-in and roles, an alert raised by the system itself, acknowledgement landing in the audit log that the app cannot edit, live updates over SignalR, the FX scenario on real data, security headers, and the sign-in rate limit.

## Run it locally

You need [Docker](https://docs.docker.com/get-docker/) with Compose. Nothing else.

```bash
git clone https://github.com/l1ghbe/Skarbnik.git
cd Skarbnik
cp deploy/.env.example deploy/.env
```

Fill in the three passwords in `deploy/.env` with random values (`openssl rand -hex 24` prints one), then:

```bash
docker compose -f deploy/docker-compose.yml up --build
```

Open <http://localhost:8080> and choose **Enter as demo viewer**. Within a few seconds the demo generator starts
posting payments and new invoices; open the app in a second window to watch both update together.

To try acknowledging alerts, set `EXECUTIVE_PASSWORD` or `ANALYST_PASSWORD` in `deploy/.env` before starting and sign in
as `executive@skarbnik.local` or `analyst@skarbnik.local`.

To see traces, logs and metrics (OpenTelemetry), add the observability overlay and open <http://127.0.0.1:18888>:

```bash
docker compose -f deploy/docker-compose.yml -f deploy/docker-compose.observability.yml up --build
```

Every request is one trace from the gateway through the API to each SQL command, and its trace id is also the
`correlation_id` of any audit event it wrote; the browser gets the id back in the `traceresponse` header.

## Tech stack

**Backend:** C# · .NET 10 · ASP.NET Core (minimal APIs) · EF Core 10 · SignalR · ASP.NET Core Identity · YARP · xUnit v3
**Frontend:** React 19 · TypeScript (strict) · Vite · TanStack Query · AG Grid Community · Recharts · openapi-fetch · Vitest
**Data & infrastructure:** PostgreSQL · Redis · Docker Compose · GitHub Actions · OpenTelemetry · Aspire Dashboard

## How it was built

Skarbnik is built **with an AI pair programmer (Claude Code), under a process I designed and own**:

- I wrote the product [specification](SPEC.md) and the [working rules](AGENTS.md) before any code: architecture
  boundaries, security requirements, the definition of done for every step.
- The work is split into 20 small vertical slices. Before each step the assistant proposes a plan with options; I
  choose. After each step it reports what changed and how to verify it, and the step is recorded in the
  [engineering journal](docs/journal.md).
- Nothing reaches `main` without a pull request that I review and merge, and without the CI gates above. The
  assistant never merges and may not weaken a test or a security check.

The result is a codebase whose decisions are written down and checked by machines, not just a pile of generated code.

## Status

Slices 1 and 2 (data and calculations, live system with alerts) are complete. From slice 3, the FX scenario, security
hardening, the threat model, [performance measurements](docs/perf.md) and OpenTelemetry tracing are done; deployment
is deferred. There is no hosted demo yet — the project runs locally with one command (see above).

## Author

**Ivan Talkachou** — frontend engineer growing into full-stack and financial technology.

[![LinkedIn](https://img.shields.io/badge/LinkedIn-Ivan%20Talkachou-0A66C2?logo=linkedin&logoColor=white)](https://www.linkedin.com/in/ivan-talkachou/)
[![GitHub](https://img.shields.io/badge/GitHub-l1ghbe-181717?logo=github)](https://github.com/l1ghbe)

Questions, ideas or a job offer that involves real-time financial data — write to me on LinkedIn.
