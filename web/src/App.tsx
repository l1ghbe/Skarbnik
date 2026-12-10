import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { lazy, Suspense } from 'react'
import { BrowserRouter, Navigate, Route, Routes } from 'react-router'
import { LoginPage } from './features/auth/LoginPage'
import { RequireAuth } from './features/auth/RequireAuth'
import { DashboardPage } from './features/dashboard/DashboardPage'
import { LiveProvider } from './live/LiveProvider'
import { AppShell } from './shell/AppShell'
import { Loading } from './ui/Status'

// The invoices screen carries AG Grid; it is loaded on demand, not with the first screen (SPEC §12).
const InvoicesPage = lazy(() => import('./features/invoices/InvoicesPage').then((m) => ({ default: m.InvoicesPage })))

const LimitsPage = lazy(() => import('./features/limits/LimitsPage').then((m) => ({ default: m.LimitsPage })))

const ScenariosPage = lazy(() => import('./features/scenarios/ScenariosPage').then((m) => ({ default: m.ScenariosPage })))

const queryClient = new QueryClient({ defaultOptions: { queries: { staleTime: 30_000, retry: 1 } } })

function Shell() {
  return (
    <LiveProvider>
      <AppShell>
        <Suspense fallback={<Loading what="the page" />}>
          <Routes>
            <Route path="/" element={<DashboardPage />} />
            <Route path="/invoices" element={<InvoicesPage />} />
            <Route path="/limits" element={<LimitsPage />} />
            <Route path="/scenarios" element={<ScenariosPage />} />
            <Route path="*" element={<Navigate to="/" replace />} />
          </Routes>
        </Suspense>
      </AppShell>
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
