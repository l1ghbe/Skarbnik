import { useState, type SubmitEvent } from 'react'
import { Navigate, useLocation, useNavigate } from 'react-router'
import { ApiError } from '../../api/client'
import { useDemoLogin, useLogin, useMe } from './auth'

function errorText(error: unknown): string {
  if (error instanceof ApiError && error.status === 401) {
    return 'Invalid email or password.'
  }
  return 'Sign-in failed. Please try again in a moment.'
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
    <div className="login">
      <h1>Skarbnik</h1>
      <p className="login__lead">Risk and limits monitoring for the leadership team.</p>
      <button
        type="button"
        className="button button--primary"
        disabled={busy}
        onClick={() => {
          demo.mutate(undefined, { onSuccess: () => void navigate(from, { replace: true }) })
        }}
      >
        Enter as demo viewer
      </button>
      <p className="login__hint">Read-only: the demo account can look at everything but change nothing.</p>
      <form className="login__form" onSubmit={onSubmit}>
        <h2>Staff sign-in</h2>
        <label>
          Email
          <input type="email" autoComplete="username" required value={email} onChange={(e) => { setEmail(e.target.value) }} />
        </label>
        <label>
          Password
          <input type="password" autoComplete="current-password" required value={password} onChange={(e) => { setPassword(e.target.value) }} />
        </label>
        <button type="submit" className="button" disabled={busy}>Sign in</button>
      </form>
      {error ? <p className="status status--error" role="alert">{errorText(error)}</p> : null}
    </div>
  )
}
