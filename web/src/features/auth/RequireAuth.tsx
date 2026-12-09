import { useEffect, type ReactNode } from 'react'
import { Navigate, useLocation } from 'react-router'
import { unauthorizedEvent } from '../../api/client'
import { LoadError, Loading } from '../../ui/Status'
import { useMe, useSignedOut } from './auth'

/** Shows its children only to a signed-in user; anyone else goes to /login and comes back afterwards. */
export function RequireAuth({ children }: { children: ReactNode }) {
  const me = useMe()
  const location = useLocation()
  const signedOut = useSignedOut()

  // Any 401 elsewhere (session expired, signed out in another tab) ends the session here too.
  useEffect(() => {
    globalThis.addEventListener(unauthorizedEvent, signedOut)
    return () => {
      globalThis.removeEventListener(unauthorizedEvent, signedOut)
    }
  }, [signedOut])

  if (me.isPending) {
    return <Loading what="your session" />
  }
  if (me.isError) {
    return <LoadError what="your session" error={me.error} />
  }
  if (me.data === null) {
    return <Navigate to="/login" replace state={{ from: location.pathname }} />
  }
  return children
}
