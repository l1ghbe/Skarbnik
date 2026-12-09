import { ApiError } from '../api/client'

export function Loading({ what }: { what: string }) {
  return (
    <p className="status" role="status">
      Loading {what}…
    </p>
  )
}

export function LoadError({ what, error }: { what: string; error: unknown }) {
  const detail = error instanceof ApiError ? `HTTP ${String(error.status)}` : 'network error'
  return (
    <p className="status status--error" role="alert">
      Could not load {what} ({detail}). The API may be starting; try again in a moment.
    </p>
  )
}
