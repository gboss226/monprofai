import { PlanStep } from '../../api/coursePlan'
import { MathMarkdown } from '../MathMarkdown'

const STATUS_LABELS: Record<PlanStep['statut'], string> = {
  a_faire: 'À venir',
  en_cours: 'En cours',
  faite: 'Faite',
  sautee: 'Sautée',
}

/**
 * The details of a step, under its chip: why it is in the plan (or why it was skipped), and what the student can do
 * with it — skip it, or go back to it.
 */
export function StepPopover({
  step,
  left,
  busy,
  onSkip,
  onGoTo,
  onClose,
}: {
  step: PlanStep
  /** Horizontal position in the bar, in pixels. */
  left: number
  busy: boolean
  onSkip: () => void
  onGoTo: () => void
  onClose: () => void
}) {
  const canSkip = step.statut === 'a_faire' || step.statut === 'en_cours'
  const canGoBack = step.statut === 'faite' || step.statut === 'sautee'
  const skippedReason = step.statut === 'sautee' && step.resultat ? step.resultat : null
  const outcome = step.statut === 'faite' && step.resultat ? step.resultat : null

  return (
    <div
      role="dialog"
      aria-label={`Étape : ${step.titre}`}
      className="plan-in absolute top-full z-30 mt-2 w-72 max-w-[calc(100vw-1.5rem)] rounded-xl border border-slate-200 bg-white p-4 text-left shadow-lg"
      style={{ left }}
      onKeyDown={(e) => e.key === 'Escape' && onClose()}
    >
      <div className="flex items-start gap-2">
        <p className="flex-1 font-semibold leading-snug text-slate-900">
          <MathMarkdown content={step.titre} inline />
        </p>
        <span
          className={`shrink-0 rounded-full px-2 py-0.5 text-[11px] font-medium ${
            step.statut === 'faite'
              ? 'bg-emerald-50 text-emerald-800'
              : step.statut === 'en_cours'
                ? 'bg-indigo-50 text-indigo-800'
                : 'bg-slate-100 text-slate-600'
          }`}
        >
          {STATUS_LABELS[step.statut]}
        </span>
      </div>
      <p className="mt-2 text-[13px] leading-snug text-slate-600">
        <span className="font-medium text-slate-700">Pourquoi : </span>
        <MathMarkdown content={skippedReason ?? step.raison} inline />
      </p>
      {outcome && (
        <p className="mt-1 text-[13px] leading-snug text-slate-600">
          <span className="font-medium text-slate-700">Bilan : </span>
          <MathMarkdown content={outcome} inline />
        </p>
      )}
      {step.ajoutee && <p className="mt-1 text-[12px] text-amber-700">Ajoutée par Paul pendant la séance</p>}
      {(canSkip || canGoBack) && (
        <div className="mt-3 flex gap-2">
          {canSkip && (
            <button
              type="button"
              onClick={onSkip}
              disabled={busy}
              className="h-9 rounded-lg border border-slate-200 px-3 text-sm font-medium text-slate-700 hover:bg-slate-50 disabled:opacity-40"
            >
              Sauter cette étape
            </button>
          )}
          {canGoBack && (
            <button
              type="button"
              onClick={onGoTo}
              disabled={busy}
              className="h-9 rounded-lg border border-indigo-200 px-3 text-sm font-medium text-indigo-700 hover:bg-indigo-50 disabled:opacity-40"
            >
              Revenir à cette étape
            </button>
          )}
        </div>
      )}
    </div>
  )
}
