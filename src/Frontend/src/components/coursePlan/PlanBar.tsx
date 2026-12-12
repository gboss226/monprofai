import { useEffect, useRef, useState } from 'react'
import { CoursePlan, isPlanDone, PLAN_TYPE_LABELS, PlanChange, PlanStep } from '../../api/coursePlan'
import { CheckIcon } from '../icons'
import { MathMarkdown } from '../MathMarkdown'
import { StepPopover } from './StepPopover'

/** Steps the student can ask Paul to add (a normal message: Paul decides where it fits). */
const ADD_REQUESTS = [
  { label: 'Un autre exemple', message: 'Tu peux ajouter une étape au plan : un autre exemple ?' },
  { label: 'Un rappel de cours', message: 'Tu peux ajouter une étape au plan : un rappel de cours avant de continuer ?' },
  { label: 'Plus d’exercices', message: 'Tu peux ajouter une étape au plan : encore des exercices pour m’entraîner ?' },
]

/** A change to show for a moment: the step that was added, skipped or done. */
export interface PlanHighlight {
  step: string
  change: PlanChange
}

/**
 * The plan of the session across the top of the course: its kind (« Apprendre une notion »), then its steps — done
 * ones ticked in green, the current one filled, the next ones greyed. Hovering or tapping a step shows why it is
 * there; from there the student can skip it or go back to it.
 */
export function PlanBar({
  plan,
  highlight,
  busy,
  onSkip,
  onGoTo,
  onAskStep,
}: {
  plan: CoursePlan
  highlight: PlanHighlight | null
  busy: boolean
  onSkip: (step: PlanStep) => void
  onGoTo: (step: PlanStep) => void
  onAskStep: (message: string) => void
}) {
  const barRef = useRef<HTMLDivElement>(null)
  const listRef = useRef<HTMLOListElement>(null)
  const [open, setOpen] = useState<{ id: string; left: number; pinned: boolean } | null>(null)
  const [adding, setAdding] = useState(false)
  const done = isPlanDone(plan)
  const openStep = open ? plan.etapes.find((s) => s.id === open.id) : undefined

  // The current step stays in view on a narrow screen.
  const currentId = plan.etapes.find((s) => s.statut === 'en_cours')?.id
  useEffect(() => {
    const center = (behavior: ScrollBehavior) => {
      const list = listRef.current
      const chip = currentId ? list?.querySelector<HTMLElement>(`[data-step="${currentId}"]`) : null
      // Sideways only: scrollIntoView would also scroll the page.
      if (list && chip) list.scrollTo({ left: chip.offsetLeft - (list.clientWidth - chip.offsetWidth) / 2, behavior })
    }
    center('smooth')
    const onResize = () => center('auto')
    window.addEventListener('resize', onResize)
    return () => window.removeEventListener('resize', onResize)
  }, [currentId])

  // A tap elsewhere (or Escape) closes the details.
  useEffect(() => {
    if (!open?.pinned && !adding) return
    const close = (e: Event) => {
      if (e instanceof KeyboardEvent ? e.key === 'Escape' : !barRef.current?.contains(e.target as Node)) {
        setOpen(null)
        setAdding(false)
      }
    }
    document.addEventListener('pointerdown', close)
    document.addEventListener('keydown', close)
    return () => {
      document.removeEventListener('pointerdown', close)
      document.removeEventListener('keydown', close)
    }
  }, [open?.pinned, adding])

  const show = (step: PlanStep, chip: HTMLElement, pinned: boolean) => {
    const bar = barRef.current!.getBoundingClientRect()
    const rect = chip.getBoundingClientRect()
    const left = Math.max(0, Math.min(rect.left - bar.left, bar.width - 288))
    setOpen((current) => (pinned && current?.id === step.id && current.pinned ? null : { id: step.id, left, pinned }))
  }

  return (
    <div ref={barRef} className="plan-in relative flex items-center gap-3" key={plan.id}>
      <div className="hidden shrink-0 sm:block">
        <p className="text-[11px] font-semibold uppercase tracking-wide text-indigo-700">{PLAN_TYPE_LABELS[plan.type]}</p>
        {done && <p className="text-[12px] font-medium text-emerald-700">Plan terminé ✓</p>}
      </div>
      <ol ref={listRef} className="relative flex min-w-0 flex-1 items-center gap-2 overflow-x-auto py-1 [scrollbar-width:none]" aria-label={`Plan : ${PLAN_TYPE_LABELS[plan.type]}`}>
        {plan.etapes.map((step, i) => {
          const isDone = step.statut === 'faite'
          const active = step.statut === 'en_cours'
          const skipped = step.statut === 'sautee'
          const glowing = highlight?.step === step.id
          return (
            <li key={step.id} className="flex shrink-0 items-center gap-2">
              {i > 0 && <span className={`h-px w-3 ${isDone || active ? 'bg-indigo-300' : 'bg-slate-300'}`} aria-hidden />}
              <button
                type="button"
                data-step={step.id}
                aria-current={active ? 'step' : undefined}
                aria-expanded={open?.id === step.id}
                onClick={(e) => show(step, e.currentTarget, true)}
                onMouseEnter={(e) => !open?.pinned && show(step, e.currentTarget, false)}
                onMouseLeave={() => setOpen((current) => (current?.pinned ? current : null))}
                className={`inline-flex h-8 max-w-[15rem] items-center gap-1.5 whitespace-nowrap rounded-full px-3 text-[13px] font-medium transition-colors ${
                  glowing ? 'plan-glow ring-2 ring-amber-400' : ''
                } ${
                  isDone
                    ? 'bg-emerald-50 text-emerald-800 hover:bg-emerald-100'
                    : active
                      ? 'bg-indigo-600 text-white shadow-sm hover:bg-indigo-700'
                      : skipped
                        ? 'bg-slate-50 text-slate-400 line-through hover:bg-slate-100'
                        : 'bg-slate-100 text-slate-500 hover:bg-slate-200'
                }`}
              >
                {isDone ? <CheckIcon size={14} /> : <span className="tabular-nums">{i + 1}</span>}
                <span className={`truncate ${active ? '' : 'max-w-[9rem]'}`}>
                  <MathMarkdown content={step.titre} inline />
                </span>
                {step.ajoutee && !isDone && <span className="text-[10px] text-amber-500" aria-label="ajoutée pendant la séance">●</span>}
              </button>
            </li>
          )
        })}
        <li className="shrink-0">
          <button
            type="button"
            onClick={() => setAdding((a) => !a)}
            disabled={busy}
            aria-expanded={adding}
            title="Demander une étape à Paul"
            className="grid h-8 w-8 place-items-center rounded-full border border-dashed border-slate-300 text-slate-500 hover:border-indigo-300 hover:text-indigo-700 disabled:opacity-40"
          >
            +<span className="sr-only">Ajouter une étape</span>
          </button>
        </li>
      </ol>

      {openStep && (
        <StepPopover
          step={openStep}
          left={open!.left}
          busy={busy}
          onSkip={() => {
            setOpen(null)
            onSkip(openStep)
          }}
          onGoTo={() => {
            setOpen(null)
            onGoTo(openStep)
          }}
          onClose={() => setOpen(null)}
        />
      )}
      {adding && (
        <div className="plan-in absolute right-0 top-full z-30 mt-2 w-60 rounded-xl border border-slate-200 bg-white p-2 shadow-lg" role="menu">
          <p className="px-2 pb-1 pt-1 text-[12px] text-slate-500">Demander à Paul d’ajouter…</p>
          {ADD_REQUESTS.map((r) => (
            <button
              key={r.label}
              type="button"
              role="menuitem"
              onClick={() => {
                setAdding(false)
                onAskStep(r.message)
              }}
              className="block w-full rounded-lg px-2 py-2 text-left text-sm text-slate-700 hover:bg-slate-50"
            >
              {r.label}
            </button>
          ))}
        </div>
      )}
    </div>
  )
}
