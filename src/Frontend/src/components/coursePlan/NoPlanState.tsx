import { CourseSuggestion } from '../../api/coursePlan'
import { MathMarkdown } from '../MathMarkdown'

/** Before the plan: an invitation to say what to do, and three ideas from the student's progression. */
export function NoPlanState({
  suggestions,
  disabled,
  onPick,
}: {
  suggestions: CourseSuggestion[]
  disabled: boolean
  onPick: (suggestion: CourseSuggestion) => void
}) {
  return (
    <div className="plan-in flex items-center gap-3 overflow-x-auto [scrollbar-width:none]" aria-label="Pas encore de plan">
      <p className="shrink-0 text-[13px] text-slate-500">
        <span className="font-medium text-slate-700">Pas encore de plan</span> — dis à Paul ce que tu veux faire
      </p>
      {suggestions.length > 0 && <span className="hidden h-4 w-px shrink-0 bg-slate-200 sm:block" aria-hidden />}
      <ul className="flex gap-2">
        {suggestions.map((s) => (
          <li key={s.label} className="shrink-0">
            <button
              type="button"
              onClick={() => onPick(s)}
              disabled={disabled}
              title={s.detail}
              aria-label={`${s.label} — ${s.detail}`}
              className="h-8 whitespace-nowrap rounded-full border border-indigo-200 bg-white px-3 text-[13px] font-medium text-indigo-700 hover:bg-indigo-50 disabled:opacity-40"
            >
              <MathMarkdown content={s.label} inline />
            </button>
          </li>
        ))}
      </ul>
    </div>
  )
}
