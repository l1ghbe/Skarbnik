// API latency against the running stack, through the gateway (SPEC §12: reads p95 < 100 ms, scenario p95 < 300 ms).
//
//   docker run --rm -i -e BASE_URL=http://host.docker.internal:8080 grafana/k6:1.4.2 run - < tests/perf/k6/api.js
//
// The load stays under the gateway's own limits (600 requests/min per IP, 300/min per session, 10 sign-ins/min per
// IP), so what is measured is latency, not the rate limiter: 8 demo sessions, 8 requests/s in total, 60 s.
import http from 'k6/http'
import { check, fail } from 'k6'

const BASE = __ENV.BASE_URL || 'http://localhost:8080'

const requests = [
  { name: 'dashboard', path: '/api/v1/dashboard' },
  { name: 'invoices-grid-1000', path: '/api/v1/invoices?page=1&pageSize=1000' },
  { name: 'invoices-filtered-100', path: '/api/v1/invoices?status=Open&direction=AR&pageSize=100' },
  { name: 'fx-exposure', path: '/api/v1/fx/exposure' },
  { name: 'limits', path: '/api/v1/limits' },
  { name: 'alerts', path: '/api/v1/alerts' },
  { name: 'fx-shock', path: '/api/v1/scenarios/fx-shock', body: { shocks: { EUR: -0.05, USD: 0.03 } } },
]

export const options = {
  scenarios: {
    api: {
      executor: 'constant-arrival-rate',
      rate: 8,
      timeUnit: '1s',
      duration: '60s',
      preAllocatedVUs: 8,
      maxVUs: 8,
    },
  },
  noCookiesReset: true, // one demo session per VU for the whole run, like a browser tab
  summaryTrendStats: ['avg', 'med', 'p(95)', 'p(99)', 'max'],
  thresholds: {
    checks: ['rate==1'],
    'http_req_duration{kind:read}': ['p(95)<100'],
    'http_req_duration{kind:scenario}': ['p(95)<300'],
    ...Object.fromEntries(requests.map((r) => [`http_req_duration{name:${r.name}}`, ['p(95)>=0']])), // per-endpoint rows in the summary
  },
}

let signedIn = false

function xsrf() {
  const token = http.cookieJar().cookiesForURL(BASE)['XSRF-TOKEN']
  return token ? token[0] : ''
}

function signIn() {
  const tags = { name: 'sign-in', kind: 'setup' }
  http.get(`${BASE}/api/v1/auth/antiforgery`, { tags })
  const res = http.post(`${BASE}/api/v1/auth/demo`, null, { headers: { 'X-XSRF-TOKEN': xsrf() }, tags })
  if (res.status !== 200) fail(`demo sign-in answered ${res.status}`)
  signedIn = true
}

export default function () {
  if (!signedIn) signIn()
  const r = requests[__ITER % requests.length]
  const res = r.body
    ? http.post(`${BASE}${r.path}`, JSON.stringify(r.body), {
        headers: { 'Content-Type': 'application/json', 'X-XSRF-TOKEN': xsrf() },
        tags: { name: r.name, kind: 'scenario' },
      })
    : http.get(`${BASE}${r.path}`, { tags: { name: r.name, kind: 'read' } })
  check(res, { [`${r.name} 200`]: (x) => x.status === 200 })
}
