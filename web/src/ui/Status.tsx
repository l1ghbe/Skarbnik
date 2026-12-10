import { AlertTriangle } from 'lucide-react'
import { ApiError } from '../api/client'
import { Skeleton } from '@/components/ui/skeleton'
import { cn } from '@/lib/utils'

/** Loading state: placeholder bars in the content's place, and the words for screen readers. */
export function Loading({ what, className }: { what: string; className?: string }) {
  return (
    <div role="status" className={cn('space-y-3', className)}>
      <span className="sr-only">Loading {what}…</span>
      <Skeleton className="h-4 w-1/3" />
      <Skeleton className="h-4 w-full" />
      <Skeleton className="h-4 w-5/6" />
    </div>
  )
}

export function LoadError({ what, error }: { what: string; error: unknown }) {
  const detail = error instanceof ApiError ? `HTTP ${String(error.status)}` : 'network error'
  return (
    <p className="flex items-start gap-2 rounded-lg border border-destructive/30 bg-destructive/5 px-3 py-2.5 text-sm text-destructive" role="alert">
      <AlertTriangle className="mt-0.5 size-4 shrink-0" aria-hidden="true" />
      <span>Could not load {what} ({detail}). The API may be starting; try again in a moment.</span>
    </p>
  )
}

/** A form-level error under the controls. */
export function ErrorNote({ children }: { children: string }) {
  return (
    <p className="flex items-start gap-2 text-sm text-destructive" role="alert">
      <AlertTriangle className="mt-0.5 size-4 shrink-0" aria-hidden="true" />
      <span>{children}</span>
    </p>
  )
}
