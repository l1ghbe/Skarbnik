# ADR-003: Pull-request workflow, CI and AI review

- Status: accepted
- Date: 2026-12-08

## Context

Skarbnik is built by one owner with AI coding agents. Agents write most of the code, so every change needs an automatic, repeatable gate before it reaches `main`, plus a second look at the diff that a solo owner cannot get from a colleague. AGENTS.md §7 already requires build, tests, lint and secret scan to pass; until now nothing enforced it.

## Decision

1. **Every change reaches `main` through a pull request.** `main` is protected by a ruleset: no direct pushes, no force pushes, no deletion; the `CI passed` check must be green; squash merge only.
2. **CI** (`.github/workflows/ci.yml`) runs on every PR and on every push to `main`:
   - backend: restore, build with warnings as errors, tests (including architecture tests), `dotnet format --verify-no-changes`, vulnerable NuGet packages;
   - frontend: `npm ci`, ESLint (type-aware), `tsc -b`, Vite build, `npm audit --audit-level=high`;
   - policy: gitleaks over the full git history, no AG Grid Enterprise imports;
   - `CI passed` aggregates the jobs into one stable check name for the ruleset.
3. **AI review** (`.github/workflows/claude-review.yml`): the official `anthropics/claude-code-action` reviews each non-draft PR against AGENTS.md and SPEC.md and posts inline comments plus a verdict. It is **advisory**: not a required check. The owner reads it and decides.
4. **Supply chain:** third-party actions are pinned to full commit SHAs; downloaded tools are checksum-verified; workflows default to read-only `contents` permission; Dependabot opens weekly update PRs for NuGet, npm and GitHub Actions.
5. **The repository is public**, which makes Actions minutes free and branch protection available on the free plan.

## Alternatives rejected

- **Push to `main` and rely on discipline.** Nothing stops a broken or unreviewed commit; agents make this more likely, not less.
- **Required human approval.** GitHub does not let an author approve their own PR, so with one owner it would block every merge.
- **AI review as a required, blocking check.** Rejected for now: false positives would block merges. Revisit once we know its signal-to-noise ratio.
- **Local-only AI review before push.** Free, but manual and leaves no trace on the PR.
- **Private repository + GitHub Pro.** Works, but costs money and limits Actions minutes; the project is a public portfolio anyway.

## Consequences

- The PR page shows CI status and the AI review together; every merge is traceable.
- The AI review needs a `CLAUDE_CODE_OAUTH_TOKEN` repository secret; without it the review job fails, while CI is unaffected.
- AI review does not replace the owner's understanding of the change (AGENTS.md §9).
