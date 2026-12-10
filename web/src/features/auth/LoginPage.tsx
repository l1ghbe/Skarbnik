import { ArrowRight, Eye, Radio, ShieldCheck } from 'lucide-react'
import { useState, type SubmitEvent } from 'react'
import { Navigate, useLocation, useNavigate } from 'react-router'
import { Button } from '@/components/ui/button'
import { Input, Label } from '@/components/ui/input'
import { Logo } from '@/shell/Logo'
import { ApiError } from '../../api/client'
import { ErrorNote } from '../../ui/Status'
import { useDemoLogin, useLogin, useMe } from './auth'

function errorText(error: unknown): string {
  if (error instanceof ApiError && error.status === 401) {
    return 'Invalid email or password.'
  }
  return 'Sign-in failed. Please try again in a moment.'
}

const highlights = [
  { icon: Radio, title: 'Live, not overnight', text: 'Payments and invoices reach every open screen in under a second.' },
  { icon: ShieldCheck, title: 'Limits that explain themselves', text: 'Breaches raise alerts; every acknowledgement is audited.' },
  { icon: Eye, title: 'What-if in milliseconds', text: 'Shock EUR or USD and see cash, exposure and limits move.' },
]

/** A decorative preview of the product for the brand panel; not real data. */
function PreviewArt() {
  const bars = [62, 70, 58, 74, 66, 80, 72, 88, 76, 92, 84, 96, 90]
  return (
    <div aria-hidden="true" className="rounded-xl border border-white/15 bg-white/[0.07] p-4 shadow-2xl backdrop-blur">
      <div className="mb-3 flex items-center justify-between">
        <span className="h-2 w-24 rounded-full bg-white/40" />
        <span className="flex items-center gap-1.5 text-[11px] font-medium text-white/80">
          <span className="size-1.5 rounded-full bg-emerald-300" /> Live
        </span>
      </div>
      <div className="mb-4 grid grid-cols-3 gap-2">
        {[0, 1, 2].map((i) => (
          <div key={i} className="rounded-lg bg-white/10 p-2.5">
            <span className="block h-1.5 w-10 rounded-full bg-white/30" />
            <span className="mt-2 block h-3 w-16 rounded-full bg-white/70" />
          </div>
        ))}
      </div>
      <div className="flex h-24 items-end gap-1.5">
        {bars.map((h, i) => (
          <span key={i} className="flex-1 rounded-t bg-gradient-to-t from-white/25 to-white/70" style={{ height: `${String(h)}%` }} />
        ))}
      </div>
    </div>
  )
}

/** Login (SPEC §10). Visitors use the read-only demo account; staff sign in with email and password. */
export function LoginPage() {
  const me = useMe()
  const login = useLogin()
  const demo = useDemoLogin()
  const navigate = useNavigate()
  const location = useLocation()
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')

  const from = (location.state as { from?: string } | null)?.from ?? '/'
  if (me.data) {
    return <Navigate to={from} replace />
  }

  const onSubmit = (event: SubmitEvent<HTMLFormElement>) => {
    event.preventDefault()
    login.mutate({ email, password }, { onSuccess: () => void navigate(from, { replace: true }) })
  }
  const busy = login.isPending || demo.isPending
  const error = login.error ?? demo.error

  return (
    <div className="grid min-h-screen lg:grid-cols-[1.1fr_1fr]">
      <aside className="relative hidden overflow-hidden bg-[linear-gradient(135deg,#4338ca_0%,#5b4fe0_45%,#7c5cf5_100%)] p-12 text-white lg:flex lg:flex-col lg:justify-between">
        <div aria-hidden="true" className="pointer-events-none absolute -top-40 -right-40 size-[32rem] rounded-full bg-white/10 blur-3xl" />
        <div aria-hidden="true" className="pointer-events-none absolute inset-0 bg-[radial-gradient(circle_at_1px_1px,rgba(255,255,255,0.12)_1px,transparent_0)] [background-size:22px_22px]" />
        <div className="relative flex items-center gap-3">
          <Logo className="size-9 ring-1 ring-white/30" />
          <span className="text-lg font-semibold tracking-tight">Skarbnik</span>
        </div>
        <div className="relative max-w-md space-y-8">
          <div className="space-y-3">
            <h2 className="text-3xl leading-tight font-semibold tracking-tight">Cash, FX and limits — one live view for the leadership team.</h2>
            <p className="text-white/75">Built for a 45-person company in Warsaw that wants to see risk the day it appears, not at month-end.</p>
          </div>
          <PreviewArt />
        </div>
        <ul className="relative grid gap-5 xl:grid-cols-3">
          {highlights.map(({ icon: Icon, title, text }) => (
            <li key={title} className="space-y-1.5">
              <Icon className="size-5 text-white/90" aria-hidden="true" />
              <p className="text-sm font-medium">{title}</p>
              <p className="text-xs leading-relaxed text-white/65">{text}</p>
            </li>
          ))}
        </ul>
      </aside>

      <main className="flex items-center justify-center p-6 sm:p-12">
        <div className="w-full max-w-sm animate-in space-y-8 duration-500 fade-in slide-in-from-bottom-2">
          <div className="space-y-2">
            <Logo className="size-10 lg:hidden" />
            <h1 className="text-2xl font-semibold tracking-tight">Welcome to Skarbnik</h1>
            <p className="text-sm text-muted-foreground">Risk and limits monitoring for the leadership team.</p>
          </div>

          <div className="space-y-2">
            <Button
              size="lg"
              className="group h-11 w-full text-[15px] shadow-md shadow-primary/25"
              disabled={busy}
              onClick={() => {
                demo.mutate(undefined, { onSuccess: () => void navigate(from, { replace: true }) })
              }}
            >
              Enter as demo viewer
              <ArrowRight className="transition-transform group-hover:translate-x-0.5" aria-hidden="true" />
            </Button>
            <p className="text-center text-xs text-muted-foreground">Read-only: the demo account can look at everything but change nothing.</p>
          </div>

          <div className="flex items-center gap-3 text-xs text-muted-foreground">
            <span className="h-px flex-1 bg-border" />
            or staff sign-in
            <span className="h-px flex-1 bg-border" />
          </div>

          <form className="space-y-4" onSubmit={onSubmit}>
            <h2 className="sr-only">Staff sign-in</h2>
            <div className="space-y-1.5">
              <Label htmlFor="login-email">Email</Label>
              <Input id="login-email" type="email" autoComplete="username" required value={email} onChange={(e) => { setEmail(e.target.value) }} />
            </div>
            <div className="space-y-1.5">
              <Label htmlFor="login-password">Password</Label>
              <Input id="login-password" type="password" autoComplete="current-password" required value={password} onChange={(e) => { setPassword(e.target.value) }} />
            </div>
            <Button type="submit" variant="outline" className="w-full" disabled={busy}>Sign in</Button>
          </form>
          {error ? <ErrorNote>{errorText(error)}</ErrorNote> : null}
        </div>
      </main>
    </div>
  )
}
