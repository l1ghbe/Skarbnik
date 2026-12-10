import { cn } from '@/lib/utils'

export type SegmentOption<T> = readonly [label: string, value: T | undefined]

/** A row of mutually exclusive choices (a filter), shown as one pill with the chosen part raised. */
export function Segmented<T>({ label, options, value, onChange, className }: {
  label: string
  options: SegmentOption<T>[]
  value: T | undefined
  onChange: (value: T | undefined) => void
  className?: string
}) {
  return (
    <fieldset className={cn('flex min-w-0 flex-col gap-1.5', className)}>
      <legend className="mb-1.5 text-xs font-medium text-muted-foreground">{label}</legend>
      <div className="inline-flex w-fit rounded-lg border bg-muted/60 p-0.5">
        {options.map(([text, option]) => (
          <button
            key={text}
            type="button"
            aria-pressed={option === value}
            onClick={() => { onChange(option) }}
            className="h-7 cursor-pointer rounded-md px-3 text-xs font-medium text-muted-foreground transition-colors outline-none hover:text-foreground focus-visible:ring-[3px] focus-visible:ring-ring aria-pressed:bg-card aria-pressed:text-foreground aria-pressed:shadow-sm"
          >
            {text}
          </button>
        ))}
      </div>
    </fieldset>
  )
}
