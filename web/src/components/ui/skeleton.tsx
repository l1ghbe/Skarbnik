import type { ComponentProps } from 'react'
import { cn } from '@/lib/utils'

/** A shimmering placeholder in the shape of the content that is still loading. */
export function Skeleton({ className, ...props }: ComponentProps<'div'>) {
  return <div data-slot="skeleton" aria-hidden="true" className={cn('animate-pulse rounded-md bg-muted', className)} {...props} />
}
