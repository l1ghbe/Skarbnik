import { cn } from '@/lib/utils'

/** The Skarbnik mark: a rising line on an indigo tile (same drawing as public/favicon.svg). */
export function Logo({ className }: { className?: string }) {
  return (
    <svg viewBox="0 0 32 32" className={cn('size-8 shrink-0', className)} aria-hidden="true">
      <defs>
        <linearGradient id="skarbnik-logo" x1="0" y1="0" x2="1" y2="1">
          <stop offset="0" stopColor="#8b7cff" />
          <stop offset="1" stopColor="#4f46e5" />
        </linearGradient>
      </defs>
      <rect width="32" height="32" rx="8" fill="url(#skarbnik-logo)" />
      <path d="M7 21.5l5.5-5.5 4 3.5L25 10.5" fill="none" stroke="#fff" strokeWidth="2.6" strokeLinecap="round" strokeLinejoin="round" />
      <circle cx="25" cy="10.5" r="2.2" fill="#fff" />
    </svg>
  )
}
