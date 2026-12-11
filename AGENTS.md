# AGENTS.md — rules for every agent and contributor

This file is the constitution of the Skarbnik repo. Read it fully before any change, then read `SPEC.md`. If a task conflicts with these rules, stop and ask; do not work around them.

## 1. Prime directives

1. **The spec is the source of truth.** Build what `SPEC.md` says. If the spec is wrong or silent, propose a spec change (and an ADR in `/docs/adr/` for architectural choices) before writing code.
2. **Secure by default.** Every endpoint is denied unless a policy allows it. Every input is validated. No secret ever enters the repo.
3. **Correct money, always.** Money is integer minor units + currency in storage, `decimal` in C#, strings over the wire. Never `float`/`double`. The frontend formats money; it never calculates it.
4. **Measured performance.** Claims about speed need a measurement recorded in `/docs/perf.md`. Respect the budgets in SPEC §12.
5. **Tests are part of the change.** No feature, fix or formula without tests. A change that lowers coverage of business logic is incomplete.
6. **Small, reviewable steps.** One concern per PR/commit. Leave the build green.
7. **The owner understands every step.** Follow the explain-every-step protocol in §9. Code the owner cannot explain is not done.

## 2. Architecture rules

- Modular monolith (ADR-001). Modules (`Core`, `Corporate`, `Identity`) communicate **only** through public contracts and in-process events. No reaching into another module's internals or DB schema. Architecture tests enforce this; never disable them.
- `Core` stays domain-agnostic: no invoices, currencies-as-business-logic or corporate concepts inside it. Limits, alerts, scenarios and audit work on generic measurements, so the risk logic does not depend on the corporate data model.
- Every aggregate carries `TenantId`; keep the EF Core global filter. Two exceptions: NBP FX rates (`fx.fx_rates`) are public reference data shared by all tenants and have no `TenantId` (step 1.2); identity users carry `TenantId` but no query filter, because sign-in looks them up before any tenant is known — the tenant comes from the signed-in user (step 2.1).
- API contracts first: change the endpoint/DTO, regenerate the OpenAPI document and the TypeScript client, then implement. Never hand-write DTOs on the frontend.
- Errors are RFC 9457 Problem Details. List endpoints are paged with a hard max page size.
- Timestamps are UTC `DateTimeOffset`; business dates are `DateOnly`.

## 3. Security rules (non-negotiable)

- Auth is the BFF cookie pattern (`HttpOnly`, `Secure`, `SameSite=Strict`) plus anti-forgery on state-changing requests. Do not introduce tokens in browser storage.
- Every endpoint declares an authorization policy. Demo roles (`Viewer`, `Analyst`) must never gain write access to rules or imports.
- Only parameterized data access (EF Core / parameterized SQL). No string-built SQL.
- Uploads: size limit, type and content checks, streaming parse, CSV-injection guard.
- Keep the strict CSP. No inline scripts, no `dangerouslySetInnerHTML` without a reviewed sanitizer and a written reason.
- Do not log secrets, passwords, cookies, or full financial documents. Log ids and correlation ids.
- New dependencies need a one-line justification in the PR/commit message; prefer well-maintained packages; keep lockfiles committed. Never add a package that phones home or ships telemetry by default.
- Never weaken a security check, test, or CI step to make something pass.

## 4. Frontend rules

- React + TypeScript `strict`. No `any` without a comment explaining why.
- Server state lives in TanStack Query; local UI state stays local. No global store unless the spec calls for it.
- **AG Grid Community only.** Never import `ag-grid-enterprise` or any `@ag-grid-enterprise/*` package. Totals come from the server as a pinned row; grouping is done server-side.
- Grids go through the shared `web/src/grid` wrapper: stable `getRowId`, immutable rows, batched `applyTransactionAsync` for live updates, `valueFormatter` over cell renderers where possible.
- Accessibility: keyboard reachable, labelled controls, sufficient contrast in both themes.
- Every number shown carries its currency or unit.

## 5. Backend rules

- .NET 10, nullable enabled, warnings as errors. Minimal APIs, FluentValidation for request DTOs.
- Business calculations live in the domain/application layer as pure, unit-tested functions — not in endpoints, not in SQL views, not in the UI.
- Migrations are committed and run as a separate step; the app's DB user has no DDL rights.
- The audit table is append-only. Every state change of limits and alerts writes an audit event.
- Background work (FX ingestion, demo generator, scheduled evaluation) must be idempotent and safe to restart.

## 6. Workflow

- Branch per change; Conventional Commits (`feat:`, `fix:`, `test:`, `docs:`, `chore:`, `refactor:`).
- Every change reaches `main` through a pull request (ADR-003); direct pushes to `main` are blocked. Merge (squash) only when the `CI passed` check is green.
- The Claude review on a PR is advisory. Fix or explicitly answer every `[blocking]` comment before merging; it never replaces the owner's understanding of the change.
- Before declaring a task done, run: backend tests, frontend tests, lint, type-check, and the architecture tests. Report what you ran and the result. If something could not be run, say so plainly.
- Do not mark work done with failing or skipped tests.
- Update docs touched by the change (`SPEC.md`, `/docs/*`, README) in the same change.
- When unsure about scope, prefer the smaller change and leave a clearly labelled `TODO(spec):` with the open question.

## 7. Definition of done

A change is done when it: matches the spec, has tests that pass, passes CI (build, tests, lint, CodeQL, secret scan), respects the security and performance rules above, and leaves documentation accurate.

## 8. Honesty

Demo data is generated and is labelled as demo data in the UI. Never present simulated data as real, and never claim a security or performance property that has not been verified.

## 9. Explain-every-step protocol (mandatory)

The repo owner must understand and be able to explain every part of this code. Work in small steps (one row of a slice table in SPEC §16 is one step, or smaller) and for **each** step:

**Before — plan (then wait for "ok"):**
- What I am about to do, in plain words (2–5 sentences, no jargon without a one-line explanation).
- Why this step exists and how it connects to the spec section it implements.
- Files I will create or change.
- Risks or choices: if there is more than one reasonable way, list the options with one line each and recommend one. The owner decides.

Do not write code until the owner approves the plan. Small mechanical follow-ups inside an approved step (fixing a typo, a failing import) do not need a new approval.

**After — summary:**
- What changed (files, in one line each).
- How to verify it yourself: exact commands to run and what you should see.
- What you need to understand: 2–3 key ideas from this step, the kind of thing a senior reviewer would ask (e.g. "why `applyTransactionAsync` instead of replacing `rowData`").
- Anything left undone or uncertain, stated plainly.

**Journal:** append a short entry to `docs/journal.md` for every step:

```
## <date> — <slice.step> <title>
What: …
Why: …
Decision: … (and the alternative we rejected)
Verify: …
Learned: …
```

**Never silently:** change the spec, add a dependency, change architecture, weaken a test or security rule, or skip a step of the plan. Each of these needs the owner's explicit approval.

**Checkpoints:** at the end of each slice, stop, summarize the slice, show how to run the demo at that point, and wait before starting the next slice.

**Language:** code, commits and docs in English. Explanations in the chat follow the owner's language (Russian if the owner writes in Russian).
