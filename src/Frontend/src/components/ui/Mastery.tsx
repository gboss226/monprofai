import { PILL_TONES, PillTone } from './Pill'

/** The two thresholds of a mastery, everywhere on the site (and in the tutor's prompt): fragile, then being learnt, then mastered. */
export const FRAGILE_BELOW = 0.4
export const MASTERED_FROM = 0.75

export interface MasteryTone {
  label: string
  tone: PillTone
  /** Tailwind classes: the bar's fill, the text of the percentage, the pill. */
  bar: string
  text: string
  pill: string
}

/** Label and colours of a mastery from 0 to 1, or of a notion never worked on (null). */
export function masteryTone(mastery: number | null | undefined, notStarted = 'Pas commencé'): MasteryTone {
  const make = (label: string, tone: PillTone, bar: string, text: string) => ({ label, tone, bar, text, pill: PILL_TONES[tone] })
  if (mastery === null || mastery === undefined) return make(notStarted, 'slate', 'bg-slate-300', 'text-slate-500')
  if (mastery >= MASTERED_FROM) return make('Maîtrisé', 'emerald', 'bg-emerald-500', 'text-emerald-700')
  if (mastery >= FRAGILE_BELOW) return make('En cours', 'blue', 'bg-blue-600', 'text-blue-700')
  return make('Fragile', 'amber', 'bg-amber-500', 'text-amber-700')
}

/** The bar of a mastery and its percentage, or « pas commencé ». */
export function MasteryBar({
  value,
  className = '',
  width = 'w-24',
  showValue = true,
}: {
  value: number | null | undefined
  className?: string
  /** Tailwind width of the bar. */
  width?: string
  showValue?: boolean
}) {
  if (value === null || value === undefined) return <span className={`text-note text-slate-500 ${className}`}>pas commencé</span>
  const pct = Math.round(value * 100)
  return (
    <span className={`flex items-center gap-2 ${className}`}>
      <span className={`h-1.5 ${width} overflow-hidden rounded-full bg-slate-100`} aria-hidden>
        <span className={`block h-full rounded-full ${masteryTone(value).bar}`} style={{ width: `${pct}%` }} />
      </span>
      {showValue && <span className="w-11 text-right text-sm tabular-nums text-slate-800">{pct} %</span>}
    </span>
  )
}

/** The pill of a mastery: « Fragile », « En cours », « Maîtrisé ». */
export function MasteryPill({ value, notStarted, className = '' }: { value: number | null | undefined; notStarted?: string; className?: string }) {
  const tone = masteryTone(value, notStarted)
  return <span className={`inline-flex shrink-0 rounded-full px-2 py-0.5 text-xs font-medium ${tone.pill} ${className}`}>{tone.label}</span>
}
