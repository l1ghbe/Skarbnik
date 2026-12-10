# Threat model v1

Skarbnik shows a company's cash, receivables, payables and FX exposure, and records who did what about a limit breach.
This document lists what can go wrong, what stops it, and where the proof is (SPEC §11, STRIDE).

**Rule of this document:** a threat is marked as handled only when a test, a CI check or a file in this repository
shows it. Everything else is listed under [Known gaps](#known-gaps).

**Scope:** the system as it runs today, locally with `docker compose` (ADR-002 hosting is deferred). Things that only
exist once it is deployed (TLS, the host) are in the gaps list.

## 1. What we protect

| Asset | Why it matters |
|---|---|
| Financial data: balances, invoices, forecasts, FX exposure | Confidential business data of the company (tenant). |
| Alert decisions and the audit trail | The audit trail is the proof of who saw a breach and what was done (SPEC §1.4). It must not be editable. |
| Accounts and sessions | A stolen session acts as that person. |
| Data Protection keys | They sign session and anti-forgery cookies. Whoever holds them can forge a session. |
| Availability of the live view | Breaches are useful only if they are seen within seconds. |
| The build and its dependencies | A poisoned package runs with the app's rights. |

## 2. Who might attack

| Actor | What they have |
|---|---|
| Anonymous visitor | Network access to the gateway. |
| Demo visitor | A real session as the read-only demo `Viewer`. |
| Signed-in employee | A session with `Viewer`, `Analyst` or `Executive` role, trying to do more than the role allows. |
| Another site in the victim's browser | Can make the browser send requests (CSRF), frame the app, or inject script if it gets a foothold (XSS). |
| Another tenant | A legitimate session in a different company, trying to see this one's data. |
| Compromised dependency or CI input | Code that runs at build or run time. |

## 3. Data flow and trust boundaries

```mermaid
flowchart LR
    B["Browser<br/>(SPA)"]
    subgraph edge["edge network"]
        G["Gateway<br/>YARP · headers · rate limits"]
    end
    subgraph backend["backend network (internal: no route out of the host)"]
        A["API<br/>modules · SignalR hub"]
        P[("PostgreSQL")]
        R[("Redis")]
    end
    N["NBP API<br/>(api.nbp.pl)"]
    CI["CI and dependencies<br/>GitHub Actions · NuGet · npm"]

    B -- "TB1: HTTP(S), cookies, WebSocket" --> G
    G -- "TB2: proxied requests" --> A
    A -- "TB3: least-privilege SQL" --> P
    A -- "TB3: password" --> R
    A -- "TB4: HTTPS, outbound" --> N
    CI -. "TB5: build and images" .-> A
```

- **TB1, browser → gateway:** the only published port (`127.0.0.1:8080` locally). Everything from here is untrusted.
- **TB2, gateway → API:** the API is not published; it is reachable only from the gateway.
- **TB3, API → data stores:** Postgres and Redis sit on an `internal: true` Docker network with no published ports.
- **TB4, API → NBP:** the one outbound call. Its answers are external input.
- **TB5, supply chain:** packages, base images and CI.

## 4. STRIDE by boundary

Paths are relative to the repository root. Tests are named `File › Test`.

### TB1 — Browser → gateway

| | Threat | Control | Evidence | Residual risk |
|---|---|---|---|---|
| **S** | Guessing or stuffing passwords | Identity hashing; ≥ 12 characters (NIST SP 800-63B, no composition rules); lockout after 5 failures for 15 min; sign-in limited to 10/min per IP at the gateway | `AuthTests › Five_failures_lock_the_account_even_for_the_right_password`; `EdgeSecurityTests › Sign_in_is_rate_limited_per_address_with_retry_after`; CI compose step "Security headers and edge limits" | Lockout can be used to lock a known user out for 15 min (accepted: no public staff accounts). |
| **S** | Finding out which emails exist | Wrong password and unknown user get the same answer | `AuthTests › Wrong_password_and_unknown_user_get_the_same_answer` | Timing differences are not measured. |
| **S** | Using the demo account to get more than read access | Demo sign-in has its own endpoint with no password and refuses unless the account is exactly a `Viewer`; the demo account cannot use the password endpoint | `AuthTests › Demo_login_is_always_a_read_only_viewer`, `› Demo_account_cannot_sign_in_with_a_password` | — |
| **S** | Session theft by script | BFF: session cookie `HttpOnly`, `Secure`, `SameSite=Strict`, `__Host-` prefix; no tokens in JavaScript; 20 min sliding idle timeout; security stamp re-checked every 5 min (password change or lockout ends sessions) | `AuthTests › Login_sets_a_hardened_session_cookie_and_me_returns_the_role`; `src/Modules/Identity/IdentityModule.cs` | Locally (plain HTTP) cookies drop `Secure` and the prefix; this mode needs an explicit flag (`Auth__AllowInsecureHttp`) and is covered by `InsecureHttpTests`. |
| **T** | Cross-site request forgery | `SameSite=Strict` cookies plus an anti-forgery token on every state-changing request; the token is bound to the user and re-issued when the user changes (sign-in, sign-out, expired session) | `ApiContractTests › Every_state_changing_endpoint_requires_an_antiforgery_token` (fails the build for a new unprotected write); `AuthTests › Writes_without_the_antiforgery_header_are_rejected`; `AuthTests › After_the_session_expires_me_issues_a_fresh_token_so_signing_in_again_works` | SignalR negotiate is the one documented exception: a POST that changes no data. |
| **T** | Script injection (XSS) | React escapes output; CSP `script-src 'self'`, `object-src 'none'`, `base-uri 'none'`; no inline scripts in `index.html` | `EdgeSecurityTests › Scripts_are_never_allowed_inline`, `› Every_response_carries_the_security_headers` | `style-src` allows `'unsafe-inline'` (AG Grid and Radix inject styles). Injected CSS cannot run code but can restyle the page. |
| **T** | Clickjacking | CSP `frame-ancestors 'none'` and `X-Frame-Options: DENY` | `EdgeSecurityTests › Every_response_carries_the_security_headers` | — |
| **I** | Leaking data to other origins | Same origin through the gateway, no CORS; `Referrer-Policy: no-referrer`; `connect-src 'self'`; `Permissions-Policy` turns off sensors, camera, microphone, payment | `EdgeSecurityTests › Every_response_carries_the_security_headers` | — |
| **I** | Server fingerprinting | No `Server` header from either Kestrel; the gateway also strips it from proxied answers | `EdgeSecurityTests › Every_response_carries_the_security_headers`; CI compose step | `/health/ready` answers anonymously with `Healthy`/`Unhealthy` (no details). |
| **D** | Flooding the site or one session | 600 requests/min per IP, 300/min per session (hash of the session cookie), 429 with `Retry-After` | `EdgeSecurityTests › A_session_is_limited_on_its_own`, `› Reading_pages_does_not_count_against_sign_in` | In-memory limits: they reset on restart and are per gateway instance. Not a defence against a distributed attack. |
| **D** | Huge request bodies | 1 MB at the gateway (413 before the API) and in the API's Kestrel | `EdgeSecurityTests › Bodies_over_one_megabyte_are_refused_before_the_api`; CI compose step | — |
| **E** | Reaching an endpoint without a session | Deny by default: every endpoint names a policy or is explicitly anonymous | `ApiContractTests › Every_endpoint_has_an_authorization_policy` | — |

### TB2 — Gateway → API, and inside the API

| | Threat | Control | Evidence | Residual risk |
|---|---|---|---|---|
| **S** | Calling the API directly, around the gateway's limits | The API has no published port; only the gateway reaches it | `deploy/docker-compose.yml` | Forwarded headers are trusted from private networks only, so a container on the same network could claim another client IP. |
| **T** | Choosing the trace id that becomes an audit event's correlation id | The gateway ignores a browser's `traceparent` and starts its own trace for every request; only the gateway's trace reaches the API, which trusts it (the API is reachable from the gateway only). The trace id goes back in `traceresponse` | `EdgeSecurityTests › Every_request_starts_its_own_trace_and_says_which`; CI compose sends a fixed `traceparent` and checks the audit row has the gateway's id instead | — |
| **I** | Telemetry leaking data | Spans carry SQL text but never parameter values; request and response bodies are not recorded; nothing leaves the process unless `OTEL_EXPORTER_OTLP_ENDPOINT` is set (the observability overlay). The dashboard UI is published on `127.0.0.1` only and its OTLP receiver only on the internal Docker network | `src/Api/Telemetry.cs`, `src/Gateway/Telemetry.cs`, `deploy/docker-compose.observability.yml` | The dashboard has no sign-in (see Known gaps). |
| **T** | Bad input changing state | Request validation on every write (comment length, shock range and precision, page size); EF Core parameterized queries only, the one raw SQL runs in the migrator with fixed statements | `LimitsTests › A_too_long_comment_is_refused`; `ScenarioTests`; CI compose check of `pageSize=5000`; `src/Migrator/DatabaseGrants.cs` | — |
| **T** | Lost updates on an alert | Optimistic concurrency (Postgres `xmin`): a changed alert answers 409 | CI compose step (second acknowledgement → 409); `src/Modules/Core/Limits/Api/LimitsEndpoints.cs` | — |
| **R** | "I never acknowledged that" | The acknowledgement and its audit event (who, when, comment) commit in one transaction | `LimitsTests`, `› The_acknowledgement_is_audited_with_the_trace_id_of_the_request`; CI compose checks the `AlertAcknowledged` event, its author and that its `correlation_id` is the gateway's trace id | — |
| **I** | Seeing another company's data | Tenant comes from the signed-in user; EF Core query filters on every tenant table; another tenant's alert answers 404, not 403; the hub uses one group per tenant | `LimitsTests › Another_tenants_alert_is_not_found`; `LiveTests › Another_tenant_receives_nothing`; `src/Modules/Corporate/Infrastructure/Persistence/CorporateDbContext.cs` | Users are the documented exception to the query filter (AGENTS §2). Only one tenant exists in the MVP. |
| **I** | Stack traces in error answers | Problem Details through the exception handler, without exception details outside Development; the OpenAPI endpoint is mapped only in Development | `src/Api/Program.cs` | — |
| **D** | The demo generator filling the database | It runs only while someone is connected, one event every 4 s, and stops creating invoices at 5 000 | `LiveTests › Connections_are_counted_for_the_demo_generator`; `src/Modules/Corporate/DemoData/LiveDemoStep.cs` | — |
| **D** | Expensive scenario requests | Pure calculation in memory, ~35 ms on demo data; limited by the per-session rate limit | CI compose timing; `ScenarioTests` | — |
| **E** | A viewer or the demo acting as an analyst | Role × policy matrix; demo and `Viewer` get 403 on acknowledge; the UI only explains, the server decides | `AuthTests › Each_role_gets_exactly_its_permissions`; `LimitsTests › Viewer_and_demo_cannot_acknowledge`; CI compose (demo → 403) | — |
| **E** | Unauthenticated live stream | Hub negotiate needs a session; the hub is read-only | `LiveTests › Anonymous_clients_cannot_negotiate` | No Origin allowlist on the hub; `SameSite=Strict` keeps other sites' requests unauthenticated. |

### TB3 — API → PostgreSQL and Redis

| | Threat | Control | Evidence | Residual risk |
|---|---|---|---|---|
| **S** | Connecting to the stores from outside | `internal: true` network, no published ports; Redis requires a password; secrets only from the git-ignored `deploy/.env` | `deploy/docker-compose.yml`; `.gitignore` | Traffic inside the Docker network is not encrypted. |
| **T** | The app changing the schema or the audit trail | The app connects as `skarbnik_app`: no DDL; `UPDATE`, `DELETE`, `TRUNCATE` revoked on `core.audit_events`; migrations run as a separate one-shot container with the owner role | CI compose step runs `UPDATE`/`DELETE`/`TRUNCATE` as the app role and fails if any succeeds; `src/Migrator/DatabaseGrants.cs` | The owner role (used by the migrator) can still change the audit trail. |
| **I** | Reading keys or data from the database | Least-privilege app role | — | **Data Protection keys are stored in Postgres unencrypted** (see gaps). Data at rest is not encrypted by the app. |
| **D** | Losing Redis | Redis holds no state of record (no persistence); Postgres is the source of truth and clients refetch after reconnecting | `deploy/docker-compose.yml`; `web/src/live/` | Live updates pause while Redis is down. |

### TB4 — API → NBP

| | Threat | Control | Evidence | Residual risk |
|---|---|---|---|---|
| **S/T** | Wrong or tampered rates | HTTPS to a fixed base address; strict parsing and domain rules for the table | `NbpParsingTests`; `DomainRulesTests`; `src/Modules/FxRates/Infrastructure/Nbp/NbpFxRateSource.cs` | A plausible but wrong rate from NBP itself would be accepted. |
| **D** | NBP slow or down | Retries with backoff, timeouts and a circuit breaker; the last known table keeps working; readiness reports stale rates (older than 2 business days) | `src/Modules/FxRates/FxRatesModule.cs`; `src/Modules/FxRates/Application/FxFreshnessHealthCheck.cs` | — |

### TB5 — Supply chain and CI

| | Threat | Control | Evidence | Residual risk |
|---|---|---|---|---|
| **T** | A vulnerable or malicious package | Central, pinned package versions; lockfile committed; `dotnet list package --vulnerable` and `npm audit --audit-level=high` fail CI; Dependabot | `.github/workflows/ci.yml`; `.github/dependabot.yml`; `Directory.Packages.props` | No CodeQL, no image scanning (see gaps). Base images are pinned by tag, not digest. |
| **T** | A licence-breaking grid package | CI fails on any `ag-grid-enterprise` reference | `.github/workflows/ci.yml` (Policy job) | — |
| **I** | Secrets committed to git | gitleaks (checksum-verified) in CI; `.env` git-ignored; no demo password exists | `.github/workflows/ci.yml` | gitleaks runs only in CI, not before a commit (see gaps). |
| **E** | A container escape giving host rights | Non-root users in all images; read-only root filesystem, all capabilities dropped, `no-new-privileges` | `deploy/*.Dockerfile` (`USER $APP_UID`); `deploy/docker-compose.yml` | — |

## Known gaps

What SPEC §11 asks for and the system does not do yet, most important first.

| Gap | Risk | Plan |
|---|---|---|
| **Data Protection keys unencrypted at rest** (in Postgres) | Whoever reads the database (a backup, the owner role) can forge sessions and anti-forgery tokens. | Encrypt the key ring with a certificate or a key from the secret store when the app is deployed (step 3.3). |
| **No TLS, no HSTS in practice** | Locally everything is plain HTTP on `127.0.0.1`. HSTS is configured but sent only over HTTPS. | Caddy with TLS in front of the gateway (ADR-002, step 3.3), then strict cookies (`Auth__AllowInsecureHttp` off). |
| **Host hardening** | Only applies once there is a host. | SSH keys only, firewall, unattended updates (ADR-002, step 3.3). |
| **No CodeQL** | Code-level bugs (for example an unsafe API use) are found only by review and tests. | Add the CodeQL workflow for C# and TypeScript. |
| **gitleaks only in CI** | A secret can reach a local commit or a pushed branch before CI flags it. | Pre-commit hook with gitleaks. |
| **No container image scanning (Trivy)** | A vulnerable OS package in a base image goes unnoticed. P1 in SPEC. | Trivy in CI on the built images; pin base images by digest. |
| **`style-src 'unsafe-inline'`** | Injected CSS could restyle the page (no code execution). | Nonce-based styles: the gateway rewrites `index.html` per request and passes the nonce to AG Grid (`styleNonce`). |
| **In-memory rate limits** | Reset on restart; per instance. | Fine for one gateway; move to Redis-backed limits if the gateway scales out. |
| **Telemetry dashboard without sign-in** | Anyone who can open `127.0.0.1:18888` on the machine sees traces and logs (SQL text, user ids). Local only. | Before any shared host: browser-token auth on the dashboard (or no dashboard), and an OTLP API key. |
| **Redis commands not traced one by one** | Redis shows up through the spans that use it (SignalR, jobs), not per command. The OpenTelemetry Redis instrumentation is still pre-release. | Add it when a stable release exists. |
| **CSV import controls** | Not applicable yet: import is out of the MVP (F6). | When import is built: 5 MB limit on its own route, MIME + extension + content sniffing, streaming parser, formula-prefix rejection. |

## Review

Update this document when a boundary, a role, a write endpoint or a gap changes. Next review: with step 3.3 (deploy).
