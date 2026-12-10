# Performance

How each budget in SPEC §12 was measured, what came out, and how to measure it again. Measure, don't guess.

**Measured on 2026-12-10**, on one machine: Apple M3 (8 cores), 16 GB, macOS 26.3, Docker Desktop 29.10, Chrome 158
(headless), Node 22.24, k6 1.4.2. Data: the seeded demo company (2 224 invoices) plus the live demo generator; the
grid benchmark uses 10 000 synthetic rows. The stack is the normal local `docker compose` stack and every request
goes through the gateway, as a browser's would.

## Results

| Budget (SPEC §12) | Target | Result | Status |
|---|---|---|---|
| API read endpoints | p95 < 100 ms | **p95 29 ms** (all reads), worst endpoint p95 36 ms | ✅ |
| Scenario calculation (FX shock) | p95 < 300 ms | **p95 28 ms** | ✅ |
| Change → visible in another browser | < 500 ms | **p95 26 ms**, max 27 ms (commit → arrival at both clients) | ✅ |
| Grid: 10 000 rows, 50 updates/s | ≥ 50 fps, no long tasks > 50 ms | **60 fps** on average, worst second 59 fps, **0 long tasks** in 10 min | ✅ |
| Initial load: JS for the first route | ≤ 300 KB gzip | **167 KB gzip** JS + 10 KB gzip CSS; **139 KB** on the wire (Brotli) | ✅ |
| Initial load: LCP | < 2.0 s | **0.30 s** on an emulated 10 Mbit/s, 40 ms link (0.66 s before compression); 0.11 s on localhost | ✅ |
| Memory | no growth over 10 min of streaming | JS heap **11.2 → 12.2 MB** after GC, flat from minute 1 (11.7–12.2 MB) | ✅ |

## Findings

- **The gateway served JavaScript uncompressed — fixed.** The first measurement showed 527 KB of JS on the wire
  for a 167 KB gzip bundle: `UseStaticFiles` sent files as they are. The image build now writes `.br` and `.gz`
  next to every compressible file (`web/scripts/precompress.mjs`, best levels, Node's zlib) and the gateway serves
  the best one the browser accepts (`src/Gateway/StaticAssets.cs`). Hashed `/assets/*` are cached for a year
  (`immutable`), `index.html` is revalidated on every load. JS on the wire: 527 → **139 KB**; LCP on 10 Mbit/s:
  0.66 → **0.30 s**. API answers are deliberately not compressed (BREACH: they carry the anti-forgery token).
- **The grid has headroom.** At 179 updates/s (3.6× the budget; `setInterval` cannot go faster) it still renders
  60 fps with no long tasks. Batching changes for 100 ms into one `applyTransactionAsync` is what keeps this flat:
  the cost is per batch, not per update.
- **Pushes are fast enough to leave room for a real network.** ~19 ms median from commit to both clients on
  localhost; the 500 ms budget is about 25× that. How those 19 ms split (snapshot load, Redis, WebSocket) was not
  measured.

## How each number was measured

### API latency — k6

[`tests/perf/k6/api.js`](../tests/perf/k6/api.js): 8 demo sessions (one per virtual user, cookies kept for the
whole run like a browser tab), 8 requests/s in total for 60 s, round-robin over dashboard, the grid's 1 000-row load,
a filtered invoice page, FX exposure, limits, alerts and the FX shock scenario (a POST with the anti-forgery token).
The rate stays under the gateway's own limits (600/min per IP, 300/min per session), so latency is measured, not the
rate limiter. Thresholds fail the run if reads exceed p95 100 ms or the scenario p95 300 ms.

| Endpoint | p50 | p95 | p99 |
|---|---|---|---|
| `GET /dashboard` | 17.6 ms | 24.0 ms | 25.8 ms |
| `GET /invoices` (1 000 rows, the grid's load) | 25.3 ms | 35.7 ms | 47.1 ms |
| `GET /invoices` (filtered, 100 rows) | 17.8 ms | 25.0 ms | 66.0 ms |
| `GET /fx/exposure` | 17.4 ms | 20.7 ms | 25.8 ms |
| `GET /limits` | 18.9 ms | 26.9 ms | 31.5 ms |
| `GET /alerts` | 10.8 ms | 15.3 ms | 17.5 ms |
| `POST /scenarios/fx-shock` | 22.2 ms | 27.9 ms | 33.4 ms |

481 requests, 0 failed.

```bash
docker run --rm -i -e BASE_URL=http://host.docker.internal:8080 grafana/k6:1.4.2 run - < tests/perf/k6/api.js
```

### Change → another browser — two SignalR clients

[`tests/perf/push-latency.mjs`](../tests/perf/push-latency.mjs): two demo sessions connect to the hub through the
gateway over WebSocket (raw SignalR JSON protocol, no dependencies). The demo generator commits a real change every
4 s and stamps it with `occurredAt`; each client records arrival − `occurredAt`. 13 events, 26 deliveries: median
19 ms, p95 26 ms, min 17 ms, max 27 ms. The API stamps with the Docker VM's clock, which Docker Desktop keeps in sync
with the host (error of a few ms). Rendering the change adds at most one frame (~17 ms) on top.

```bash
node tests/perf/push-latency.mjs http://localhost:8080 15
```

The same budget is also asserted on every pull request by `LiveTests › A_change_reaches_two_browsers_within_500_ms`.

### Grid — benchmark page and Chrome DevTools protocol

[`web/perf/gridBench.tsx`](../web/perf/gridBench.tsx) renders the real invoices grid: the same `DataGrid`, columns,
theme and live path (`GridStream` → 100 ms batches → `applyTransactionAsync` → `flashCells`), with 10 000 synthetic,
deterministic rows and one row update every 20 ms (amount, status and overdue days change, as a payment would). It is
built in production mode with its own Vite config ([`web/perf/vite.config.ts`](../web/perf/vite.config.ts)) and is
not part of the app build.

[`web/perf/measure.mjs`](../web/perf/measure.mjs) starts headless Chrome at 1440×900, waits for the first render to
settle, then measures for the whole run:

- **fps:** `requestAnimationFrame` timestamps, counted per second;
- **long tasks:** a `PerformanceObserver` for `longtask` (any task > 50 ms on the main thread);
- **memory:** JS heap after a forced garbage collection, every 60 s;
- **proof it works:** the grid's `aria-rowcount` (10 000 rows) and the number of flashed cells sampled every 250 ms
  (1 656 over 10 minutes; only rows on screen flash, ~20 of 10 000).

10-minute run, 50 updates/s, 30 163 updates: fps average 60, worst second 59, 0 seconds below 50 fps, worst frame
16.8 ms, 0 long tasks. Heap by minute (MB): 11.2, 11.7, 11.8, 11.8, 12.1, 11.6, 11.7, 11.8, 11.8, 11.8, 12.2.

```bash
cd web
npx vite build --config perf/vite.config.ts
npx vite preview --config perf/vite.config.ts --port 5199 &
node perf/measure.mjs grid "http://127.0.0.1:5199/perf/grid-bench.html?rows=10000&rate=50" 600
```

### First load — build output and Chrome

The JS size is the build's gzip figure for the first route (`npm run build`: `index-*.js` 167.2 KB gzip; AG Grid,
recharts and the command palette load only on the screens that need them). LCP comes from `measure.mjs load`: a cold
load of `/login` through the gateway with the cache disabled, LCP from a `largest-contentful-paint` observer.
Three runs each, with precompressed files (139.2 KB JS, 8.6 KB CSS on the wire): 108–228 ms on localhost; 292–304 ms
with the network emulated at 10 Mbit/s and 40 ms round trip (Lighthouse's desktop profile). 0 long tasks. Before
compression (527 KB JS on the wire): 108–200 ms and 652–668 ms.

```bash
node web/perf/measure.mjs load http://localhost:8080/login
THROTTLE=desktop node web/perf/measure.mjs load http://localhost:8080/login
```

## Limits of these numbers

- One machine, one run per measurement, on localhost: no real network, no TLS. The 10 Mbit/s emulation covers
  bandwidth and latency, not packet loss.
- The API was idle apart from the measured load and the demo generator. A demo host with a few visitors is the
  intended scale; this is not a capacity test.
- Headless Chrome on an M3 is faster than a "mid-range laptop". The grid stays at 60 fps with 3.6× the target
  update rate, which suggests margin, but it was not measured on slower hardware.
- The memory check covers the JS heap, not DOM nodes or GPU memory.
- None of this runs in CI except the < 500 ms push test; a CI performance gate was deliberately left out (noisy
  shared runners).
