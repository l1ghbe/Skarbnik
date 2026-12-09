import type { ButtonHTMLAttributes } from 'react'
import { useMe } from '../features/auth/auth'

/**
 * A button that changes data. SPEC §3: the UI only hides what the server already forbids — for read-only
 * roles it is shown disabled with the reason, and the API would answer 403 anyway.
 */
export function WriteButton({ children, ...props }: ButtonHTMLAttributes<HTMLButtonElement>) {
  const me = useMe()
  const canWrite = me.data?.canWrite === true
  const reason = me.data?.isDemo ? 'Demo accounts are read-only.' : 'Your role cannot change data.'
  return (
    <button type="button" className="button" {...props} disabled={!canWrite || props.disabled} title={canWrite ? props.title : reason}>
      {children}
    </button>
  )
}
