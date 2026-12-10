import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { lazy, Suspense } from 'react'
import { BrowserRouter, NavLink, Navigate, Route, Routes } from 'react-router'
import { useOpenAlertCount } from './api/queries'
import { useLogout, useMe } from './features/auth/auth'
import { LoginPage } from './features/auth/LoginPage'
import { RequireAuth } from './features/auth/RequireAuth'
import { DashboardPage } from './features/dashboard/DashboardPage'
import { DemoBanner, LiveIndicator } from './live/LiveIndicators'
import { LiveProvider } from './live/LiveProvider'
import { Loading } from './ui/Status'

// The invoices screen carries AG Grid; it is loaded on demand, not with the first screen (SPEC §12).
const InvoicesPage = lazy(() => import('./features/invoices/InvoicesPage').then((m) => ({ default: m.InvoicesPage })))

const LimitsPage = lazy(() => import('./features/limits/LimitsPage').then((m) => ({ default: m.LimitsPage })))

const ScenariosPage = lazy(() => import('./features/scenarios/ScenariosPage').then((m) => ({ default: m.ScenariosPage })))

const queryClient = new QueryClient({ defaultOptions: { queries: { staleTime: 30_000, retry: 1 } } })

function UserMenu() {
  const me = useMe()
  const logout = useLogout()
  if (!me.data) {
    return null
  }
  return (
    <span className="shell__user">
      {me.data.displayName} <span className="badge">{me.data.role}</span>
      <button type="button" className="link" onClick={() => { logout.mutate() }}>Sign out</button>
    </span>
  )
}

function AlertsLink() {
  const open = useOpenAlertCount()
  return (
    <NavLink to="/limits">
      Limits &amp; alerts
      {open > 0 ? <span className="badge badge--breach" aria-label={`${String(open)} open alerts`}>{open}</span> : null}
    </NavLink>
  )
}

function Shell() {
  return (
    <LiveProvider>
    <div className="shell">
      <nav className="shell__nav" aria-label="Main">
        <span className="shell__brand">Skarbnik</span>
        <NavLink to="/" end>Dashboard</NavLink>
        <NavLink to="/invoices">Receivables &amp; payables</NavLink>
        <AlertsLink />
        <NavLink to="/scenarios">Scenarios</NavLink>
        <LiveIndicator />
        <UserMenu />
      </nav>
      <DemoBanner />
      <main className="shell__main">
        <Suspense fallback={<Loading what="the page" />}>
          <Routes>
            <Route path="/" element={<DashboardPage />} />
            <Route path="/invoices" element={<InvoicesPage />} />
            <Route path="/limits" element={<LimitsPage />} />
            <Route path="/scenarios" element={<ScenariosPage />} />
            <Route path="*" element={<Navigate to="/" replace />} />
          </Routes>
        </Suspense>
      </main>
    </div>
    </LiveProvider>
  )
}

export function App() {
  return (
    <QueryClientProvider client={queryClient}>
      <BrowserRouter>
        <Routes>
          <Route path="/login" element={<LoginPage />} />
          <Route path="*" element={<RequireAuth><Shell /></RequireAuth>} />
        </Routes>
      </BrowserRouter>
    </QueryClientProvider>
  )
}
