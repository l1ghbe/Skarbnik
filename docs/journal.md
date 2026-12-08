# Journal

Step-by-step log of the build (AGENTS.md §9). Newest entries at the bottom.

## 2026-12-08 — 0.1 Solution and folders

What: Created the .NET solution (`Skarbnik.slnx`) with `Api`, `Gateway` and four module projects (`Core`, `Corporate`, `Identity`, `FxRates`), shared build settings (`Directory.Build.props`), central package versions (`Directory.Packages.props`), a pinned SDK (`global.json`), and the React + TypeScript app in `web/` scaffolded with create-vite 9.4.
Why: SPEC §15 layout and §16 step 0.1 — every later step (Docker, CI, features) needs a skeleton that builds.
Decision: `.slnx` over `.sln` (shorter, readable XML, native in .NET 10); one project per module with internal folders instead of three projects per module (fewer projects, boundaries enforced by architecture tests later); Central Package Management so versions live in one file; npm over pnpm (already installed). The Vite template ships oxlint and TypeScript 7; we replaced oxlint with ESLint + typescript-eslint (`strictTypeChecked`) for type-aware rules, which forced TypeScript down to 6.0.3 because typescript-eslint does not yet support TS 7 (rejected: ESLint without type info — little gain over oxlint; two TS versions side by side).
Verify: `dotnet build Skarbnik.slnx` → Build succeeded, 0 warnings (checked with SDK 10.0.404; a nullable dereference probe fails the build as error CS8602); `cd web && npm ci && npm run lint && npm run typecheck && npm run build`.
Learned: `Directory.Build.props` is imported automatically by every project below it, so `Nullable`, `TreatWarningsAsErrors` and the target framework are set once. `tsc -b` type-checks via project references; Vite itself only strips types and does not type-check. Type-aware lint rules (e.g. `no-floating-promises`) need the TypeScript compiler API, which is why the linter pins the TypeScript version.
