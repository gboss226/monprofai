import { useEffect, useState } from 'react'
import { CheckIcon, TimerIcon } from './icons'

/** The four moments of a course, in order. */
export const COURSE_STEPS = ['Rappel', 'Exemple guidé', 'Exercice', 'Flashcards'] as const

/**
 * Where the course is, from what happened in it: the review at the start, then the tutor writes on the board (the
 * guided example), then an exercise, and the summary with the flashcards at the end.
 */
export function courseStep({ hasBoard, exercises, finished }: { hasBoard: boolean; exercises: number; finished: boolean }) {
  if (finished) return 3
  if (exercises > 0) return 2
  if (hasBoard) return 1
  return 0
}

/** The steps of the course across the header: done ones ticked, the current one filled. */
export function CourseSteps({ current, className = '' }: { current: number; className?: string }) {
  return (
    <ol className={`flex items-center gap-2 ${className}`} aria-label="Étapes du cours">
      {COURSE_STEPS.map((label, i) => {
        const done = i < current
        const active = i === current
        return (
          <li key={label} className="flex items-center gap-2" title={label}>
            {i > 0 && <span className={`h-px w-4 ${done || active ? 'bg-indigo-300' : 'bg-slate-300'}`} aria-hidden />}
            <span
              aria-current={active ? 'step' : undefined}
              className={`inline-flex h-7 items-center gap-1.5 whitespace-nowrap rounded-full px-3 text-[13px] font-medium ${
                done
                  ? 'bg-emerald-50 text-emerald-800'
                  : active
                    ? 'bg-indigo-600 text-white shadow-sm'
                    : 'bg-slate-100 text-slate-500'
              }`}
            >
              {done ? <CheckIcon size={14} /> : <span className="tabular-nums">{i + 1}{active ? ' ·' : ''}</span>}
              {/* On medium screens only the current step keeps its name. */}
              <span className={active ? '' : 'sr-only xl:not-sr-only'}>{label}</span>
            </span>
          </li>
        )
      })}
    </ol>
  )
}

const clock = (ms: number) => {
  const s = Math.floor(ms / 1000)
  const h = Math.floor(s / 3600)
  const mm = String(Math.floor((s % 3600) / 60)).padStart(h ? 2 : 1, '0')
  const ss = String(s % 60).padStart(2, '0')
  return h ? `${h}:${mm}:${ss}` : `${mm}:${ss}`
}

/** Time spent since `since` (an ISO date; the moment it is shown when absent). */
export function SessionClock({ since, label = 'Durée de la séance', className = '' }: { since?: string; label?: string; className?: string }) {
  const [start] = useState(() => {
    const at = since ? Date.parse(since) : NaN
    return Number.isNaN(at) || at > Date.now() ? Date.now() : at
  })
  const [now, setNow] = useState(() => Date.now())
  useEffect(() => {
    const id = window.setInterval(() => setNow(Date.now()), 1000)
    return () => window.clearInterval(id)
  }, [])
  return (
    <span className={`inline-flex items-center gap-2 tabular-nums ${className}`} title={label}>
      <TimerIcon size={17} />
      {clock(now - start)}
      <span className="sr-only">{label}</span>
    </span>
  )
}
