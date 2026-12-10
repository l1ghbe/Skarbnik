// Change → another browser (SPEC §12: < 500 ms end to end), measured on the running stack.
// Two demo sessions (two "browsers") listen on the SignalR hub through the gateway; the demo generator commits a
// real change every 4 s and stamps it (occurredAt). Latency = arrival at each client − occurredAt.
//
//   node tests/perf/push-latency.mjs http://localhost:8080 15      # base URL, number of events to collect
//
// No dependencies: raw SignalR JSON protocol over Node 22's WebSocket. The API runs in Docker and stamps with its
// clock; Docker Desktop keeps the VM clock synced with the host, so the error is a few milliseconds.
const [base = 'http://localhost:8080', countArg = '15'] = process.argv.slice(2)
const wanted = Number(countArg)
const RS = '\x1e'

async function session() {
  const jar = new Map()
  const keep = (res) => {
    for (const c of res.headers.getSetCookie()) {
      const [pair] = c.split(';')
      const i = pair.indexOf('=')
      jar.set(pair.slice(0, i), pair.slice(i + 1))
    }
  }
  const cookie = () => [...jar].map(([k, v]) => `${k}=${v}`).join('; ')
  keep(await fetch(`${base}/api/v1/auth/antiforgery`))
  const demo = await fetch(`${base}/api/v1/auth/demo`, { method: 'POST', headers: { cookie: cookie(), 'X-XSRF-TOKEN': jar.get('XSRF-TOKEN') } })
  if (demo.status !== 200) throw new Error(`demo sign-in answered ${demo.status}`)
  keep(demo)
  return cookie()
}

function listen(name, cookie, onChange) {
  return new Promise(async (ready, fail) => {
    const neg = await fetch(`${base}/hubs/risk/negotiate?negotiateVersion=1`, { method: 'POST', headers: { cookie } })
    if (neg.status !== 200) return fail(new Error(`negotiate answered ${neg.status}`))
    const { connectionToken } = await neg.json()
    const ws = new WebSocket(`${base.replace(/^http/, 'ws')}/hubs/risk?id=${connectionToken}`, { headers: { cookie } })
    ws.onopen = () => ws.send(JSON.stringify({ protocol: 'json', version: 1 }) + RS)
    ws.onerror = (e) => fail(e)
    ws.onmessage = (e) => {
      const arrived = Date.now()
      for (const frame of String(e.data).split(RS).filter(Boolean)) {
        const msg = JSON.parse(frame)
        if (Object.keys(msg).length === 0) ready(ws) // handshake answer
        if (msg.type === 6) ws.send(JSON.stringify({ type: 6 }) + RS) // ping
        if (msg.type === 1 && msg.target === 'InvoicesChanged') {
          const { occurredAt, description } = msg.arguments[0]
          onChange(name, occurredAt, arrived - Date.parse(occurredAt), description)
        }
      }
    }
  })
}

const byEvent = new Map()
let done
const finished = new Promise((r) => (done = r))
const record = (client, occurredAt, ms, description) => {
  const e = byEvent.get(occurredAt) ?? { description, ms: {} }
  e.ms[client] = ms
  byEvent.set(occurredAt, e)
  const complete = [...byEvent.values()].filter((x) => Object.keys(x.ms).length === 2)
  if (complete.length >= wanted) done()
}

const sockets = [await listen('A', await session(), record), await listen('B', await session(), record)]
const timeout = setTimeout(done, (wanted * 4 + 30) * 1000)
await finished
clearTimeout(timeout)
for (const s of sockets) s.close()

const all = [...byEvent.values()].filter((x) => Object.keys(x.ms).length === 2).flatMap((x) => Object.values(x.ms)).sort((a, b) => a - b)
const pct = (p) => all[Math.min(all.length - 1, Math.ceil((p / 100) * all.length) - 1)]
console.log(JSON.stringify({
  events: all.length / 2,
  deliveries: all.length,
  medianMs: pct(50), p95Ms: pct(95), maxMs: all[all.length - 1], minMs: all[0],
  sample: [...byEvent.values()].slice(0, 3),
}, null, 2))
process.exit(0)
