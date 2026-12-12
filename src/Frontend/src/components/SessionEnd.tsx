import { CourseRecap, RecapNotion } from '../api/course'
import { masteryColor, percent } from '../types/progress'
import { MathMarkdown } from './MathMarkdown'
import { ThinkingDots } from './TutorPresence'
import { AwardIcon, CalendarIcon, CheckCircleIcon, TimerIcon } from './icons'
import { Button, ButtonLink } from './ui'

interface Props {
  recap: CourseRecap | null
  /** The tutor is still writing his summary. */
  preparing: boolean
  succeeded: number
  exercises: number
  /** Minutes spent in the session. */
  minutes: number
  /** The course's notion, for the flashcards when the recap names none. */
  notionId?: string | null
  onContinue: () => void
}

/** "Demain", "après-demain", or "jeudi 10 décembre". */
export function reviewDay(iso: string, now = new Date()) {
  const day = new Date(iso)
  const days = Math.round(
    (new Date(day.getFullYear(), day.getMonth(), day.getDate()).getTime() - new Date(now.getFullYear(), now.getMonth(), now.getDate()).getTime()) /
      86_400_000
  )
  if (days <= 0) return 'aujourd’hui'
  if (days === 1) return 'demain'
  if (days === 2) return 'après-demain'
  return day.toLocaleDateString('fr-FR', { weekday: 'long', day: 'numeric', month: 'long' })
}

function NotionProgress({ notion }: { notion: RecapNotion }) {
  const before = notion.masteryBefore
  const after = notion.masteryAfter
  const delta = before !== null && after !== null ? Math.round((after - before) * 100) : null
  return (
    <li className="space-y-1.5">
      <div className="flex items-baseline gap-2">
        <span className="min-w-0 flex-1 truncate font-medium text-slate-900">{notion.title}</span>
        {after === null ? (
          <span className="shrink-0 text-sm text-slate-500">pas encore évaluée</span>
        ) : before === null || before === after ? (
          <span className="shrink-0 text-sm font-semibold tabular-nums text-slate-900">{percent(after)}</span>
        ) : (
          <span className="shrink-0 text-sm tabular-nums text-slate-600">
            {percent(before)} → <span className="font-semibold text-slate-900">{percent(after)}</span>
          </span>
        )}
        {delta !== null && delta !== 0 && (
          <span className={`shrink-0 rounded-full px-2 py-0.5 text-xs font-semibold ${delta > 0 ? 'bg-emerald-50 text-emerald-700' : 'bg-rose-50 text-rose-700'}`}>
            {delta > 0 ? '+' : ''}
            {delta} pts
          </span>
        )}
      </div>
      {/* The bar: what was there before, then what the session added. */}
      {after !== null && (
      <div className="relative h-2.5 overflow-hidden rounded-full bg-slate-100" aria-hidden>
        {after !== null && (
          <div className="absolute inset-y-0 left-0 rounded-full" style={{ width: `${after * 100}%`, background: masteryColor(after) }} />
        )}
        {before !== null && after !== null && after > before && (
          <div className="absolute inset-y-0 left-0 rounded-l-full bg-slate-900/15" style={{ width: `${before * 100}%` }} />
        )}
      </div>
      )}
      {notion.exercises === 0 && after === null && (
        <p className="text-xs text-slate-500">Un exercice la prochaine fois donnera ta première note.</p>
      )}
      {notion.exercises > 0 && (
        <p className="text-xs text-slate-500">
          {notion.succeeded}/{notion.exercises} exercice{notion.exercises > 1 ? 's' : ''} réussi{notion.succeeded > 1 ? 's' : ''}
        </p>
      )}
    </li>
  )
}

/**
 * The end of the session: the notions worked on with mastery before and after, what is left to review, and when to
 * come back. It is what makes the student want to come back.
 */
export function SessionEnd({ recap, preparing, succeeded, exercises, minutes, notionId, onContinue }: Props) {
  const nextNotion = recap?.nextReviewNotionId ?? notionId
  return (
    <div className="fixed inset-0 z-40 flex items-end justify-center bg-slate-900/40 p-0 sm:items-center sm:p-6" role="dialog" aria-modal="true" aria-labelledby="session-end-title">
      <div className="max-h-[100dvh] w-full max-w-xl overflow-y-auto rounded-t-3xl bg-white shadow-2xl sm:max-h-[90vh] sm:rounded-3xl">
        <div className="border-b border-slate-100 px-6 pb-5 pt-6">
          <div className="flex items-center gap-4">
            <span className="grid h-12 w-12 shrink-0 place-items-center rounded-2xl bg-blue-50 text-blue-600">
              <AwardIcon size={24} />
            </span>
            <div className="min-w-0">
              <p className="text-sm text-slate-500">Fin de la séance</p>
              <h2 id="session-end-title" className="text-2xl font-bold text-slate-900">
                Bien joué !
              </h2>
            </div>
          </div>
          <div className="mt-4 flex flex-wrap gap-2 text-sm">
            <span className="inline-flex items-center gap-1.5 rounded-full bg-slate-100 px-3 py-1 font-medium text-slate-700">
              <TimerIcon size={15} />
              {minutes} min
            </span>
            {exercises > 0 && (
              <span className="inline-flex items-center gap-1.5 rounded-full bg-emerald-50 px-3 py-1 font-medium text-emerald-700">
                <CheckCircleIcon size={15} />
                {succeeded}/{exercises} exercice{exercises > 1 ? 's' : ''} réussi{succeeded > 1 ? 's' : ''}
              </span>
            )}
          </div>
        </div>

        <div className="space-y-6 px-6 py-6">
          {preparing || !recap ? (
            <p className="flex items-center gap-2 text-slate-600" role="status">
              <ThinkingDots className="text-blue-600" />
              Paul prépare ton bilan…
            </p>
          ) : (
            <>
              {recap.notions.length > 0 && (
                <section aria-labelledby="recap-notions">
                  <h3 id="recap-notions" className="mb-3 text-xs font-semibold uppercase tracking-wider text-slate-500">
                    Notions travaillées
                  </h3>
                  <ul className="space-y-4">
                    {recap.notions.map((n) => (
                      <NotionProgress key={n.notionId} notion={n} />
                    ))}
                  </ul>
                </section>
              )}

              {recap.summary && (
                <section className="rounded-2xl bg-slate-50 px-4 py-3 text-body text-slate-700" aria-label="Le mot de Paul">
                  <p className="mb-1 text-xs font-semibold uppercase tracking-wider text-slate-500">Le mot de Paul</p>
                  <MathMarkdown content={recap.summary} />
                </section>
              )}

              {recap.toReview.length > 0 && (
                <section aria-labelledby="recap-review">
                  <h3 id="recap-review" className="mb-2 text-xs font-semibold uppercase tracking-wider text-slate-500">
                    À revoir
                  </h3>
                  <ul className="space-y-1.5">
                    {recap.toReview.map((item) => (
                      <li key={item} className="flex gap-2 text-body text-slate-800">
                        <span className="mt-1 text-amber-500" aria-hidden>
                          ●
                        </span>
                        <MathMarkdown content={item} />
                      </li>
                    ))}
                  </ul>
                </section>
              )}

              {recap.nextReviewAt && (
                <section className="flex items-center gap-4 rounded-2xl border border-blue-100 bg-blue-50 px-4 py-4" aria-label="Prochaine révision">
                  <span className="grid h-10 w-10 shrink-0 place-items-center rounded-xl bg-white text-blue-600">
                    <CalendarIcon size={20} />
                  </span>
                  <div className="min-w-0 flex-1">
                    <p className="text-sm text-blue-700">Prochaine révision</p>
                    <p className="font-semibold text-slate-900 first-letter:uppercase">
                      {reviewDay(recap.nextReviewAt)}
                      {recap.nextReviewNotionTitle && <span className="font-normal text-slate-600"> · {recap.nextReviewNotionTitle}</span>}
                    </p>
                  </div>
                  {nextNotion && (
                    <ButtonLink to={`/flashcards/${nextNotion}`} size="sm">
                      Flashcards
                    </ButtonLink>
                  )}
                </section>
              )}
            </>
          )}

          <div className="flex flex-wrap gap-2 border-t border-slate-100 pt-5">
            <ButtonLink to="/dashboard">Retour à l’accueil</ButtonLink>
            <ButtonLink to="/carte" variant="secondary">
              Ma carte des notions
            </ButtonLink>
            <Button variant="ghost" onClick={onContinue} className="ml-auto font-medium">
              Continuer le cours
            </Button>
          </div>
        </div>
      </div>
    </div>
  )
}
