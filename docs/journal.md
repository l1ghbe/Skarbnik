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
