import type { VariantProps } from 'class-variance-authority'
import type { ButtonHTMLAttributes } from 'react'
import { buttonVariants } from '@/components/ui/variants'
import { cn } from '@/lib/utils'
import { useMe } from '../features/auth/auth'

type Props = ButtonHTMLAttributes<HTMLButtonElement> & VariantProps<typeof buttonVariants>

/**
 * A button that changes data. SPEC §3: the UI only hides what the server already forbids — for read-only
 * roles it is shown disabled with the reason, and the API would answer 403 anyway.
 */
export function WriteButton({ children, className, variant, size, ...props }: Props) {
  const me = useMe()
  const canWrite = me.data?.canWrite === true
  const reason = me.data?.isDemo ? 'Demo accounts are read-only.' : 'Your role cannot change data.'
  return (
    <button
      type="button"
      className={cn(buttonVariants({ variant, size }), 'disabled:pointer-events-auto disabled:cursor-not-allowed', className)}
      {...props}
      disabled={!canWrite || props.disabled}
      title={canWrite ? props.title : reason}
    >
      {children}
    </button>
  )
}
