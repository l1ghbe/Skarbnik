// Measures the grid benchmark and the first load in headless Chrome over the DevTools protocol (no dependencies;
// Node 22's global WebSocket). See docs/perf.md.
//
//   node perf/measure.mjs grid  http://localhost:5173/perf/grid-bench.html?rows=10000&rate=50 600
//   node perf/measure.mjs load  http://localhost:8080/login            (THROTTLE=desktop for a 10 Mbit/s, 40 ms link)
//
// CHROME may point at the Chrome binary; the default is the macOS install.
import { spawn } from 'node:child_process'
import { mkdtempSync, rmSync } from 'node:fs'
import { tmpdir } from 'node:os'
import { join } from 'node:path'

const chromePath = process.env.CHROME ?? '/Applications/Google Chrome.app/Contents/MacOS/Google Chrome'
const [mode, url, secondsArg] = process.argv.slice(2)
const sleep = (ms) => new Promise((r) => setTimeout(r, ms))

async function launch() {
  const profile = mkdtempSync(join(tmpdir(), 'skarbnik-perf-'))
  const port = 9400 + Math.floor(Math.random() * 400)
  const chrome = spawn(chromePath, [
    '--headless=new', `--remote-debugging-port=${port}`, `--user-data-dir=${profile}`, '--window-size=1440,900',
    '--no-first-run', '--no-default-browser-check', '--enable-precise-memory-info', 'about:blank',
  ], { stdio: 'ignore' })
  for (let i = 0; i < 50; i++) {
    try { await fetch(`http://127.0.0.1:${port}/json/version`); break } catch { await sleep(200) }
  }
  const target = await (await fetch(`http://127.0.0.1:${port}/json/new?about:blank`, { method: 'PUT' })).json()
  const ws = new WebSocket(target.webSocketDebuggerUrl)
  await new Promise((ok, fail) => { ws.onopen = ok; ws.onerror = fail })
  let id = 0
  const pending = new Map()
  ws.onmessage = (e) => {
    const msg = JSON.parse(e.data)
    if (msg.id && pending.has(msg.id)) {
      const { ok, fail } = pending.get(msg.id)
      pending.delete(msg.id)
      msg.error ? fail(new Error(JSON.stringify(msg.error))) : ok(msg.result)
    }
  }
  const send = (method, params = {}) => new Promise((ok, fail) => {
    const i = ++id
    pending.set(i, { ok, fail })
    ws.send(JSON.stringify({ id: i, method, params }))
  })
  const evaluate = async (expression) => {
    const r = await send('Runtime.evaluate', { expression, awaitPromise: true, returnByValue: true })
    if (r.exceptionDetails) throw new Error(JSON.stringify(r.exceptionDetails))
    return r.result.value
  }
  const close = () => { ws.close(); chrome.kill(); setTimeout(() => rmSync(profile, { recursive: true, force: true }), 500) }
  return { send, evaluate, close }
}

// Installed before any page script: frames per second, long tasks (> 50 ms) and LCP.
const probe = `
  window.__perf = { frames: [], longTasks: [], lcp: 0 };
  (function tick(t) { window.__perf.frames.push(t); requestAnimationFrame(tick) })(performance.now());
  new PerformanceObserver((l) => { for (const e of l.getEntries()) window.__perf.longTasks.push({ at: e.startTime, ms: e.duration }) })
    .observe({ type: 'longtask', buffered: true });
  new PerformanceObserver((l) => { for (const e of l.getEntries()) window.__perf.lcp = e.startTime })
    .observe({ type: 'largest-contentful-paint', buffered: true });
`

async function heapMb(cdp) {
  await cdp.send('HeapProfiler.collectGarbage')
  const { usedSize } = await cdp.send('Runtime.getHeapUsage')
  return Math.round((usedSize / 1048576) * 10) / 10
}

async function grid(seconds) {
  const cdp = await launch()
  await cdp.send('Page.enable')
  await cdp.send('Page.addScriptToEvaluateOnNewDocument', { source: probe })
  await cdp.send('Page.navigate', { url })
  for (let i = 0; i < 100 && !(await cdp.evaluate('document.querySelectorAll(".ag-row").length > 0')); i++) await sleep(200)
  await sleep(3000) // first render settles; measuring starts after it
  const start = await cdp.evaluate('performance.now()')
  await cdp.evaluate('window.__perf.longTasks.length = 0; 0')
  // Proof that updates reach the screen: count cells AG Grid marks as just-changed (flashCells), sampled every 250 ms.
  await cdp.evaluate(`window.__flashes = 0; setInterval(() => { window.__flashes += document.querySelectorAll('.ag-cell-data-changed').length }, 250); 0`)
  const heap = [{ s: 0, mb: await heapMb(cdp) }]
  const step = Math.min(60, seconds)
  for (let s = step; s <= seconds; s += step) {
    await sleep(step * 1000)
    heap.push({ s, mb: await heapMb(cdp) })
  }
  const result = await cdp.evaluate(`(() => {
    const frames = window.__perf.frames.filter((t) => t >= ${start})
    const perSecond = new Map()
    for (const t of frames) { const k = Math.floor((t - ${start}) / 1000); perSecond.set(k, (perSecond.get(k) ?? 0) + 1) }
    const full = [...perSecond.entries()].filter(([k]) => k < ${seconds}).map(([, n]) => n)
    const gaps = frames.slice(1).map((t, i) => t - frames[i])
    const tasks = window.__perf.longTasks
    return {
      rowsInGrid: Number(document.querySelector('[aria-rowcount]')?.getAttribute('aria-rowcount') ?? 1) - 1, // minus the header row
      flashedCellsSampled: window.__flashes,
      updatesSent: window.bench.sent,
      updatesPerSecond: Math.round((window.bench.sent / ((performance.now() - window.bench.startedAt) / 1000)) * 10) / 10,
      fpsAvg: Math.round((full.reduce((a, b) => a + b, 0) / full.length) * 10) / 10,
      fpsMinSecond: Math.min(...full),
      secondsBelow50fps: full.filter((n) => n < 50).length,
      worstFrameMs: Math.round(Math.max(...gaps) * 10) / 10,
      longTasks: tasks.length,
      longestTaskMs: tasks.length ? Math.round(Math.max(...tasks.map((t) => t.ms))) : 0,
    }
  })()`)
  cdp.close()
  return { seconds, ...result, heapMb: heap }
}

async function load() {
  const cdp = await launch()
  await cdp.send('Page.enable')
  await cdp.send('Network.enable')
  await cdp.send('Network.setCacheDisabled', { cacheDisabled: true })
  // THROTTLE=desktop: Lighthouse's desktop profile (10 Mbit/s, 40 ms round trip), so localhost does not flatter LCP.
  if (process.env.THROTTLE === 'desktop') {
    await cdp.send('Network.emulateNetworkConditions', {
      offline: false, latency: 40, downloadThroughput: (10 * 1024 * 1024) / 8, uploadThroughput: (10 * 1024 * 1024) / 8,
    })
  }
  await cdp.send('Page.addScriptToEvaluateOnNewDocument', { source: probe })
  await cdp.send('Page.navigate', { url })
  await sleep(5000)
  const result = await cdp.evaluate(`(() => {
    const nav = performance.getEntriesByType('navigation')[0]
    const res = performance.getEntriesByType('resource')
    const js = res.filter((r) => r.name.endsWith('.js'))
    const css = res.filter((r) => r.name.endsWith('.css'))
    const kb = (list) => Math.round(list.reduce((a, r) => a + r.transferSize, 0) / 102.4) / 10
    return {
      lcpMs: Math.round(window.__perf.lcp),
      domContentLoadedMs: Math.round(nav.domContentLoadedEventEnd),
      loadMs: Math.round(nav.loadEventEnd),
      jsFiles: js.length, jsTransferKb: kb(js), cssTransferKb: kb(css),
      longTasks: window.__perf.longTasks.length,
    }
  })()`)
  cdp.close()
  return result
}

const result = mode === 'grid' ? await grid(Number(secondsArg ?? 60)) : await load()
console.log(JSON.stringify(result, null, 2))
process.exit(0)
