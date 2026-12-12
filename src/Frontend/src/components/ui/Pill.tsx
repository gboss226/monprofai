import { HTMLAttributes } from 'react'

export type PillTone = 'slate' | 'blue' | 'emerald' | 'amber' | 'red' | 'orange' | 'violet'

export const PILL_TONES: Record<PillTone, string> = {
  slate: 'bg-slate-100 text-slate-600',
  blue: 'bg-blue-50 text-blue-700',
  emerald: 'bg-emerald-50 text-emerald-700',
  amber: 'bg-amber-50 text-amber-800',
  red: 'bg-red-50 text-red-700',
  orange: 'bg-orange-100 text-orange-700',
  violet: 'bg-violet-50 text-violet-700',
}

/** A small rounded label: « En cours », « Terminée », a chapter's name. */
export function Pill({ tone = 'slate', className = '', ...rest }: HTMLAttributes<HTMLSpanElement> & { tone?: PillTone }) {
  return <span className={`inline-flex shrink-0 items-center gap-1 rounded-full px-2 py-0.5 text-xs font-medium ${PILL_TONES[tone]} ${className}`} {...rest} />
}
