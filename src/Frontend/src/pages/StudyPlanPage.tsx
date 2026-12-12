import { ReactNode, useEffect, useState } from 'react'
import { Link } from 'react-router-dom'
import { isAxiosError } from 'axios'
import {
  Diagnostic,
  DiagnosticResult,
  getStudyPlan,
  startDiagnostic,
  StudyPlan,
  StudyPlanItem,
  submitDiagnostic,
  updateStudyPlan,
} from '../api/studyPlan'
import { ClassProgressPicker } from '../components/planning/ClassProgressPicker'
import { MathMarkdown } from '../components/MathMarkdown'
import { BookIcon, CalendarIcon, CardsIcon, CheckIcon, ChevronRightIcon, SparkIcon } from '../components/icons'

type Step = 'loading' | 'plan' | 'intro' | 'class' | 'preparing' | 'quiz' | 'rhythm' | 'sending' | 'result'

const DONT_KNOW = -1
const SESSION_CHOICES = [1, 2, 3, 4, 5]
const MINUTE_CHOICES = [20, 30, 45, 60]

const message = (error: unknown, fallback: string) =>
  isAxiosError(error) && typeof error.response?.data?.message === 'string' ? error.response.data.message : fallback

const pct = (score: number) => Math.round(score * 100)

/** Colours of a mastery, same thresholds as the rest of the app. */
function levelOf(mastery: number | null) {
  if (mastery === null) return { bar: 'bg-slate-300', text: 'text-slate-500', label: 'Pas commencé' }
  if (mastery >= 0.75) return { bar: 'bg-emerald-500', text: 'text-emerald-700', label: 'Maîtrisé' }
  if (mastery >= 0.4) return { bar: 'bg-blue-600', text: 'text-blue-700', label: 'En cours' }
  return { bar: 'bg-amber-500', text: 'text-amber-700', label: 'Fragile' }
}

/**
 * The study plan. First the chapters seen in class, a mini-diagnostic on them (with « je ne sais pas ») and his rhythm;
 * then the plan, made again every Monday. Embedded in « Plan d'étude » (/plan).
 */
export function StudyPlanPage({ embedded = false }: { embedded?: boolean } = {}) {
  const [step, setStep] = useState<Step>('loading')
  const [plan, setPlan] = useState<StudyPlan | null>(null)
  const [error, setError] = useState<string | null>(null)

  const [diagnostic, setDiagnostic] = useState<Diagnostic | null>(null)
  const [answers, setAnswers] = useState<Record<string, number>>({})
  const [index, setIndex] = useState(0)
  const [sessions, setSessions] = useState(2)
  const [minutes, setMinutes] = useState(30)
  const [goal, setGoal] = useState('')
  const [result, setResult] = useState<DiagnosticResult | null>(null)
  const [subjectCodes, setSubjectCodes] = useState<string[]>([])

  useEffect(() => {
    getStudyPlan()
      .then((p) => {
        setPlan(p)
        setStep(p ? 'plan' : 'intro')
      })
      .catch(() => {
        setError('Impossible de charger ton plan. Recharge la page.')
        setStep('intro')
      })
  }, [])

  const reload = () => getStudyPlan().then(setPlan).catch(() => {})

  const begin = async (codes: string[] = subjectCodes) => {
    setError(null)
    setStep('preparing')
    try {
      setDiagnostic(await startDiagnostic(codes))
      setAnswers({})
      setIndex(0)
      setStep('quiz')
    } catch (e) {
      setError(message(e, 'Le diagnostic n’a pas pu être préparé. Réessaie.'))
      setStep(plan ? 'plan' : 'intro')
    }
  }

  const choose = (choice: number) => {
    if (!diagnostic) return
    setAnswers((a) => ({ ...a, [diagnostic.questions[index].id]: choice }))
    if (index + 1 < diagnostic.questions.length) setIndex(index + 1)
    else setStep('rhythm')
  }

  const send = async () => {
    if (!diagnostic) return
    setError(null)
    setStep('sending')
    try {
      const r = await submitDiagnostic(diagnostic.id, {
        answers: diagnostic.questions.map((q) => ({ questionId: q.id, choice: answers[q.id] ?? DONT_KNOW })),
        sessionsPerWeek: sessions,
        sessionMinutes: minutes,
        goal: goal.trim() || undefined,
        subjectCodes,
      })
      setResult(r)
      setPlan(r.plan)
      setStep('result')
    } catch (e) {
      setError(message(e, 'Ton plan n’a pas pu être créé. Réessaie.'))
      setStep('rhythm')
    }
  }

  const question = diagnostic?.questions[index]

  return (
    <div className={embedded ? 'space-y-5' : 'mx-auto max-w-3xl space-y-5 px-4 py-6'}>
      {error && (
        <div className="rounded-xl border border-red-200 bg-red-50 px-4 py-3 text-[14px] text-red-700" role="alert">
          {error}
        </div>
      )}

      {step === 'loading' && (
        <div className="space-y-3">
          <div className="h-40 animate-pulse rounded-2xl bg-slate-100" />
          <div className="h-28 animate-pulse rounded-2xl bg-slate-100" />
          <div className="h-48 animate-pulse rounded-2xl bg-slate-100" />
        </div>
      )}

      {step === 'intro' && (
        <Card className="px-6 py-8 sm:px-10">
          <span className="flex h-12 w-12 items-center justify-center rounded-2xl bg-blue-50 text-blue-600">
            <CalendarIcon size={24} />
          </span>
          <h2 className="mt-4 text-[22px] font-bold text-slate-900">Ton plan d’étude</h2>
          <p className="mt-1 text-[15px] text-slate-600">3 minutes pour le créer.</p>
          <ol className="mt-6 space-y-3">
            {[
              ['Chapitres vus en classe', '20 s'],
              ['Mini-diagnostic', '2 min'],
              ['Ton rythme', '20 s'],
            ].map(([title, time], i) => (
              <li key={title} className="flex items-start gap-3">
                <span className="flex h-7 w-7 shrink-0 items-center justify-center rounded-full bg-blue-600 text-[13px] font-bold text-white">
                  {i + 1}
                </span>
                <span className="min-w-0 flex-1 text-[15px] font-semibold text-slate-900">{title}</span>
                <span className="shrink-0 text-[12px] text-slate-400">{time}</span>
              </li>
            ))}
          </ol>
          <button
            onClick={() => setStep('class')}
            className="mt-7 flex items-center gap-1.5 rounded-lg bg-blue-600 px-5 py-2.5 text-[15px] font-semibold text-white shadow-sm hover:bg-blue-700"
          >
            Commencer
            <ChevronRightIcon size={17} />
          </button>
        </Card>
      )}

      {step === 'class' && (
        <Card className="p-5 sm:p-6">
          <Stepper current={1} />
          <h2 className="mt-5 mb-4 text-[19px] font-bold text-slate-900">Qu’as-tu déjà vu en classe ?</h2>
          <ClassProgressPicker
            chooseSubjects
            submitLabel="Continuer"
            onSaved={(_, codes) => {
              setSubjectCodes(codes)
              begin(codes)
            }}
            onCancel={() => setStep(plan ? 'plan' : 'intro')}
          />
        </Card>
      )}

      {step === 'preparing' && <Waiting text="Préparation des questions…" />}
      {step === 'sending' && <Waiting text="Création du plan…" />}

      {step === 'quiz' && diagnostic && question && (
        <Card className="p-5 sm:p-6" aria-label="Diagnostic">
          <Stepper current={2} />
          <div className="mt-5 flex items-center justify-between text-[13px] text-slate-500">
            <span className="font-medium">
              Question {index + 1} / {diagnostic.questions.length}
            </span>
            <span className="truncate pl-3">{question.chapterTitle}</span>
          </div>
          <div className="mt-2 h-1.5 overflow-hidden rounded-full bg-slate-100">
            <div className="h-full rounded-full bg-blue-500 transition-all" style={{ width: `${(index / diagnostic.questions.length) * 100}%` }} />
          </div>
          <p className="mt-5 text-[12px] font-semibold uppercase tracking-wide text-blue-700">{question.notionTitle}</p>
          <div className="mt-1 text-[18px] leading-relaxed text-slate-900">
            <MathMarkdown content={question.question} />
          </div>
          <div className="mt-5 grid gap-2 sm:grid-cols-2">
            {question.choices.map((choice, i) => {
              const picked = answers[question.id] === i
              return (
                <button
                  key={i}
                  onClick={() => choose(i)}
                  className={`flex items-start gap-3 rounded-xl border-2 px-4 py-3 text-left transition ${
                    picked ? 'border-blue-500 bg-blue-50' : 'border-slate-200 hover:border-blue-300 hover:bg-blue-50/40'
                  }`}
                >
                  <span
                    className={`flex h-6 w-6 shrink-0 items-center justify-center rounded-md text-[12px] font-bold ${
                      picked ? 'bg-blue-600 text-white' : 'bg-slate-100 text-slate-500'
                    }`}
                  >
                    {'ABCD'[i]}
                  </span>
                  <span className="min-w-0 text-[15px] text-slate-800">
                    <MathMarkdown content={choice} />
                  </span>
                </button>
              )
            })}
          </div>
          <div className="mt-5 flex items-center justify-between">
            <button
              onClick={() => setIndex(Math.max(0, index - 1))}
              disabled={index === 0}
              className="rounded-lg px-2 py-1.5 text-[14px] text-slate-500 hover:bg-slate-100 hover:text-slate-800 disabled:invisible"
            >
              ← Précédente
            </button>
            <button
              onClick={() => choose(DONT_KNOW)}
              className="rounded-lg border border-slate-300 px-4 py-2 text-[14px] font-medium text-slate-700 hover:bg-slate-50"
            >
              Je ne sais pas
            </button>
          </div>
        </Card>
      )}

      {step === 'rhythm' && (
        <Card className="p-5 sm:p-6" aria-label="Ton rythme">
          <Stepper current={3} />
          <h2 className="mt-5 text-[19px] font-bold text-slate-900">Ton rythme</h2>
          <RhythmFields sessions={sessions} minutes={minutes} onSessions={setSessions} onMinutes={setMinutes} />
          <label className="mt-5 block">
            <span className="text-[14px] font-semibold text-slate-800">Objectif</span>
            <span className="ml-1 text-[13px] text-slate-400">(facultatif)</span>
            <input
              value={goal}
              onChange={(e) => setGoal(e.target.value)}
              maxLength={200}
              placeholder="Ex. : contrôle vendredi"
              className="mt-1.5 w-full rounded-lg border border-slate-300 px-3 py-2.5 text-[15px] placeholder:text-slate-400 focus:border-blue-600 focus:outline-none focus:ring-4 focus:ring-blue-600/15"
            />
          </label>
          <div className="mt-6 flex items-center justify-between">
            <button onClick={() => setStep('quiz')} className="rounded-lg px-2 py-1.5 text-[14px] text-slate-500 hover:bg-slate-100 hover:text-slate-800">
              ← Retour
            </button>
            <button onClick={send} className="rounded-lg bg-blue-600 px-5 py-2.5 text-[15px] font-semibold text-white shadow-sm hover:bg-blue-700">
              Créer mon plan
            </button>
          </div>
        </Card>
      )}

      {step === 'result' && result && <DiagnosticReview result={result} />}

      {(step === 'plan' || step === 'result') && plan && <PlanView plan={plan} onRedo={() => setStep('class')} onChanged={reload} />}
    </div>
  )
}

// ---------- Building blocks ----------

function Card({ children, className = '', ...rest }: { children: ReactNode; className?: string; 'aria-label'?: string }) {
  return (
    <section className={`rounded-2xl border border-slate-200 bg-white shadow-sm ${className}`} {...rest}>
      {children}
    </section>
  )
}

function Stepper({ current }: { current: 1 | 2 | 3 }) {
  const steps = ['Chapitres vus', 'Diagnostic', 'Rythme']
  return (
    <ol className="flex items-center gap-2" aria-label={`Étape ${current} sur 3`}>
      {steps.map((label, i) => {
        const n = i + 1
        const done = n < current
        const active = n === current
        return (
          <li key={label} className="flex flex-1 items-center gap-2">
            <span
              className={`flex h-6 w-6 shrink-0 items-center justify-center rounded-full text-[12px] font-bold ${
                done ? 'bg-emerald-500 text-white' : active ? 'bg-blue-600 text-white ring-4 ring-blue-600/15' : 'bg-slate-100 text-slate-400'
              }`}
            >
              {done ? <CheckIcon size={13} strokeWidth={3} /> : n}
            </span>
            <span className={`hidden text-[13px] sm:inline ${active ? 'font-semibold text-slate-900' : 'text-slate-500'}`}>{label}</span>
            {n < 3 && <span className={`h-px flex-1 ${done ? 'bg-blue-400' : 'bg-slate-200'}`} />}
          </li>
        )
      })}
    </ol>
  )
}

function Waiting({ text }: { text: string }) {
  return (
    <Card className="px-6 py-14 text-center">
      <span className="mx-auto mb-4 block h-9 w-9 animate-spin rounded-full border-4 border-blue-100 border-t-blue-600" aria-hidden />
      <p className="text-[15px] text-slate-600" role="status">
        {text}
      </p>
    </Card>
  )
}

function Chip({ active, onClick, children }: { active: boolean; onClick: () => void; children: ReactNode }) {
  return (
    <button
      type="button"
      onClick={onClick}
      aria-pressed={active}
      className={`min-w-[3rem] rounded-lg px-3.5 py-2 text-[14px] font-medium transition ${
        active ? 'bg-blue-600 text-white shadow-sm' : 'bg-slate-100 text-slate-700 hover:bg-slate-200'
      }`}
    >
      {children}
    </button>
  )
}

function RhythmFields({
  sessions,
  minutes,
  onSessions,
  onMinutes,
}: {
  sessions: number
  minutes: number
  onSessions: (n: number) => void
  onMinutes: (n: number) => void
}) {
  return (
    <div className="mt-5 grid gap-5 sm:grid-cols-2">
      <fieldset>
        <legend className="mb-2 text-[14px] font-semibold text-slate-800">Séances par semaine</legend>
        <div className="flex flex-wrap gap-1.5">
          {SESSION_CHOICES.map((n) => (
            <Chip key={n} active={sessions === n} onClick={() => onSessions(n)}>
              {n}
            </Chip>
          ))}
        </div>
      </fieldset>
      <fieldset>
        <legend className="mb-2 text-[14px] font-semibold text-slate-800">Durée d’une séance</legend>
        <div className="flex flex-wrap gap-1.5">
          {MINUTE_CHOICES.map((n) => (
            <Chip key={n} active={minutes === n} onClick={() => onMinutes(n)}>
              {n} min
            </Chip>
          ))}
        </div>
      </fieldset>
    </div>
  )
}

/** A panel over the page, for the editors. */
function Modal({ title, onClose, children }: { title: string; onClose: () => void; children: ReactNode }) {
  useEffect(() => {
    const onKey = (e: KeyboardEvent) => e.key === 'Escape' && onClose()
    window.addEventListener('keydown', onKey)
    return () => window.removeEventListener('keydown', onKey)
  }, [onClose])
  return (
    <div className="fixed inset-0 z-50 flex items-end justify-center bg-slate-900/40 p-0 sm:items-center sm:p-6" onClick={onClose}>
      <div
        role="dialog"
        aria-modal="true"
        aria-label={title}
        onClick={(e) => e.stopPropagation()}
        className="max-h-[92vh] w-full max-w-xl overflow-y-auto rounded-t-2xl bg-white p-5 shadow-2xl sm:rounded-2xl sm:p-6"
      >
        <div className="mb-4 flex items-center justify-between gap-3">
          <h2 className="text-[18px] font-bold text-slate-900">{title}</h2>
          <button onClick={onClose} aria-label="Fermer" className="grid h-8 w-8 place-items-center rounded-lg text-slate-400 hover:bg-slate-100 hover:text-slate-700">
            ✕
          </button>
        </div>
        {children}
      </div>
    </div>
  )
}

// ---------- After the diagnostic ----------

function DiagnosticReview({ result }: { result: DiagnosticResult }) {
  const [open, setOpen] = useState(false)
  const ratio = result.total ? result.correct / result.total : 0
  return (
    <Card className="p-5 sm:p-6" aria-label="Résultat du diagnostic">
      <div className="flex flex-wrap items-center gap-4">
        <span
          className={`flex h-14 w-14 shrink-0 items-center justify-center rounded-2xl text-[18px] font-bold tabular-nums ${
            ratio >= 0.75 ? 'bg-emerald-50 text-emerald-700' : ratio >= 0.4 ? 'bg-blue-50 text-blue-700' : 'bg-amber-50 text-amber-700'
          }`}
        >
          {result.correct}/{result.total}
        </span>
        <div className="min-w-0 flex-1">
          <h2 className="text-[17px] font-semibold text-slate-900">Ton plan est prêt</h2>
        </div>
        <button onClick={() => setOpen((v) => !v)} aria-expanded={open} className="text-[14px] font-medium text-blue-700 hover:underline">
          {open ? 'Masquer' : 'Correction'}
        </button>
      </div>
      {open && (
        <ul className="mt-4 space-y-2 border-t border-slate-100 pt-4">
          {result.questions.map((q) => {
            const dontKnow = q.answerIndex === DONT_KNOW
            return (
              <li key={q.id} className="rounded-xl bg-slate-50 px-4 py-3">
                <p className="flex flex-wrap items-center gap-2 text-[14px] font-semibold text-slate-900">
                  <span
                    className={`flex h-5 w-5 items-center justify-center rounded-full text-[11px] text-white ${
                      q.correct ? 'bg-emerald-500' : dontKnow ? 'bg-slate-400' : 'bg-amber-500'
                    }`}
                    aria-label={q.correct ? 'Juste' : dontKnow ? 'Je ne sais pas' : 'Faux'}
                  >
                    {q.correct ? <CheckIcon size={12} strokeWidth={3} /> : dontKnow ? '?' : '✕'}
                  </span>
                  {q.notionTitle}
                  <span className="text-[12px] font-normal text-slate-500">→ {pct(q.masteryAfter)} %</span>
                </p>
                <div className="mt-1 text-[14px] text-slate-700">
                  <MathMarkdown content={`${q.question} **Réponse : ${q.choices[q.correctIndex]}.** ${q.explanation}`} />
                </div>
              </li>
            )
          })}
        </ul>
      )}
    </Card>
  )
}

// ---------- The plan ----------

const weekLabel = (week: number) => (week === 2 ? 'Semaine prochaine' : `Dans ${week - 1} semaines`)

function PlanView({ plan, onRedo, onChanged }: { plan: StudyPlan; onRedo: () => void; onChanged: () => void }) {
  const [panel, setPanel] = useState<'class' | null>(null)
  const [moving, setMoving] = useState(false)
  const [moveError, setMoveError] = useState<string | null>(null)
  const total = plan.items.length

  // « N° 5 → 1 » : the session moves in the plan (its notion with it), and the weeks follow.
  const move = async (item: StudyPlanItem, to: number) => {
    if (to === item.order) return
    const order = plan.items.filter((i) => i.id !== item.id)
    order.splice(to - 1, 0, item)
    setMoving(true)
    setMoveError(null)
    try {
      await updateStudyPlan({
        notionOrder: [...new Set(order.map((i) => i.notionId))],
        sessionsPerWeek: plan.sessionsPerWeek,
        sessionMinutes: plan.sessionMinutes,
      })
      onChanged()
    } catch (e) {
      setMoveError(message(e, 'La séance n’a pas pu être déplacée.'))
    } finally {
      setMoving(false)
    }
  }
  const [openWeeks, setOpenWeeks] = useState<Record<number, boolean>>({})
  const thisWeek = plan.items.filter((i) => i.week === 1)
  const later = [...new Set(plan.items.filter((i) => i.week > 1).map((i) => i.week))]
  const done = thisWeek.filter((i) => i.done).length
  const next = plan.next && plan.next.week === 1 ? plan.next : null
  const review = plan.lastWeek

  return (
    <div className="space-y-5" aria-label="Mon plan">
      {/* This week, in one line */}
      <Card className="flex flex-wrap items-center gap-x-5 gap-y-3 px-5 py-3.5">
        <div className="flex min-w-0 flex-1 items-center gap-4">
          {thisWeek.length > 0 ? (
            <>
              <p className="shrink-0 text-[15px] text-slate-600">
                Cette semaine <span className="ml-1 font-bold tabular-nums text-slate-900">{done}/{thisWeek.length}</span>
              </p>
              <span className="h-1.5 w-full max-w-[10rem] overflow-hidden rounded-full bg-slate-100" aria-hidden>
                <span className="block h-full rounded-full bg-blue-600 transition-all" style={{ width: `${(done / thisWeek.length) * 100}%` }} />
              </span>
            </>
          ) : (
            <p className="text-[15px] font-medium text-slate-700">{plan.items.length === 0 ? 'Tout est maîtrisé.' : 'Rien cette semaine.'}</p>
          )}
          <span className="hidden shrink-0 text-[13px] text-slate-400 md:inline">
            {plan.sessionsPerWeek} × {plan.sessionMinutes} min
            {review && ` · sem. dernière ${review.done}/${review.planned}`}
          </span>
        </div>
        <div className="flex gap-2">
          <button
            onClick={() => setPanel('class')}
            className="flex items-center gap-1.5 rounded-lg border border-slate-300 px-3 py-1.5 text-[14px] font-medium text-slate-700 hover:bg-slate-50"
          >
            <BookIcon size={15} className="text-slate-500" />
            Chapitres vus
          </button>
          {plan.items.length > 0 && (
            <Link
              to="/planning"
              className="flex items-center gap-1.5 rounded-lg bg-blue-600 px-3 py-1.5 text-[14px] font-semibold text-white shadow-sm hover:bg-blue-700"
            >
              <CalendarIcon size={15} />
              Planning
            </Link>
          )}
        </div>
      </Card>

      {/* The next session */}
      {next && <NextSession item={next} />}

      {moveError && (
        <p className="rounded-lg bg-red-50 px-4 py-2 text-[14px] text-red-700" role="alert">
          {moveError}
        </p>
      )}

      {/* The rest of this week */}
      {thisWeek.length > 0 && (
        <section>
          <h3 className="mb-2 text-[13px] font-semibold uppercase tracking-wide text-slate-500">Cette semaine</h3>
          <ul className="divide-y divide-slate-100 overflow-hidden rounded-2xl border border-slate-200 bg-white shadow-sm">
            {thisWeek.map((item) => (
              <SessionRow key={item.id} item={item} isNext={item.id === next?.id} total={total} busy={moving} onMove={move} />
            ))}
          </ul>
        </section>
      )}

      {/* The weeks after */}
      {later.length > 0 && (
        <section>
          <h3 className="mb-2 text-[13px] font-semibold uppercase tracking-wide text-slate-500">Ensuite</h3>
          <div className="space-y-2">
            {later.map((week) => {
              const items = plan.items.filter((i) => i.week === week)
              const open = openWeeks[week]
              return (
                <div key={week} className="overflow-hidden rounded-xl border border-slate-200 bg-white">
                  <button
                    onClick={() => setOpenWeeks((w) => ({ ...w, [week]: !open }))}
                    aria-expanded={open}
                    className="flex w-full items-center gap-3 px-4 py-3 text-left hover:bg-slate-50"
                  >
                    <span className="min-w-0 flex-1">
                      <span className="block text-[15px] font-semibold text-slate-900">{weekLabel(week)}</span>
                      <span className="block truncate text-[13px] text-slate-500">{[...new Set(items.map((i) => i.notionTitle))].join(' · ')}</span>
                    </span>
                    <span className="shrink-0 rounded-full bg-slate-100 px-2 py-0.5 text-[12px] font-medium text-slate-600">
                      {items.length} séance{items.length > 1 ? 's' : ''}
                    </span>
                    <ChevronRightIcon size={18} className={`shrink-0 text-slate-400 transition-transform ${open ? 'rotate-90' : ''}`} />
                  </button>
                  {open && (
                    <ul className="divide-y divide-slate-100 border-t border-slate-100">
                      {items.map((item) => (
                        <SessionRow key={item.id} item={item} compact total={total} busy={moving} onMove={move} />
                      ))}
                    </ul>
                  )}
                </div>
              )
            })}
          </div>
        </section>
      )}

      <footer className="flex justify-end border-t border-slate-200 pt-4 text-[13px] text-slate-500">
        <button onClick={onRedo} className="font-medium text-slate-600 hover:text-slate-900 hover:underline">
          Refaire un diagnostic
        </button>
      </footer>

      {panel === 'class' && (
        <Modal title="Chapitres vus en classe" onClose={() => setPanel(null)}>
          <ClassProgressPicker
            only={plan.subjectCodes}
            submitLabel="Enregistrer"
            onCancel={() => setPanel(null)}
            onSaved={() => {
              setPanel(null)
              onChanged()
            }}
          />
        </Modal>
      )}
    </div>
  )
}

function MasteryLine({ mastery }: { mastery: number | null }) {
  const level = levelOf(mastery)
  return (
    <span className="flex items-center gap-2 text-[12px]">
      <span className="h-1.5 w-16 overflow-hidden rounded-full bg-slate-100" aria-hidden>
        <span className={`block h-full rounded-full ${level.bar}`} style={{ width: `${mastery === null ? 0 : Math.max(4, pct(mastery))}%` }} />
      </span>
      <span className={`font-medium ${level.text}`}>{mastery === null ? level.label : `${pct(mastery)} %`}</span>
    </span>
  )
}

/** The next session, put forward (like « Reprendre » on the home page). */
function NextSession({ item }: { item: StudyPlanItem }) {
  return (
    <Card className="flex flex-wrap items-center gap-4 p-5">
      <span className="flex h-11 w-11 shrink-0 items-center justify-center rounded-xl bg-blue-50 text-blue-600" aria-hidden>
        <SparkIcon size={20} />
      </span>
      <div className="min-w-0 flex-1">
        <p className="text-[12px] font-semibold uppercase tracking-wide text-blue-600">
          {item.done ? 'À refaire' : 'Prochaine séance'} · {item.minutes} min
        </p>
        <h3 className="truncate text-[17px] font-semibold text-slate-900">{item.notionTitle}</h3>
        <div className="mt-1 flex flex-wrap items-center gap-x-3 gap-y-1 text-[13px] text-slate-500">
          <span className="truncate">{item.chapterTitle}</span>
          <MasteryLine mastery={item.mastery} />
        </div>
      </div>
      <div className="flex gap-2">
        <Link
          to={`/flashcards/${item.notionId}`}
          className="flex items-center gap-1.5 rounded-lg border border-slate-300 px-3 py-2 text-[14px] font-medium text-slate-700 hover:bg-slate-50"
          title="Flashcards"
        >
          <CardsIcon size={15} className="text-slate-500" />
          <span className="hidden sm:inline">Cartes</span>
        </Link>
        <Link
          to={`/cours/n/${item.notionId}`}
          className="flex items-center gap-1 rounded-lg bg-blue-600 px-4 py-2 text-[14px] font-semibold text-white shadow-sm hover:bg-blue-700"
        >
          Commencer
          <ChevronRightIcon size={16} />
        </Link>
      </div>
    </Card>
  )
}

function SessionRow({
  item,
  isNext = false,
  compact = false,
  total,
  busy,
  onMove,
}: {
  item: StudyPlanItem
  isNext?: boolean
  compact?: boolean
  total: number
  busy: boolean
  onMove: (item: StudyPlanItem, to: number) => void
}) {
  const status = item.succeeded ? 'succeeded' : item.done ? 'followed' : 'todo'
  return (
    <li className={`flex items-center gap-3 px-4 ${compact ? 'py-2.5' : 'py-3'} ${isNext ? 'bg-blue-50/50' : ''}`}>
      {status === 'todo' ? (
        <label className="relative shrink-0" title="Changer le numéro de la séance">
          <span className="sr-only">Numéro de la séance « {item.notionTitle} »</span>
          <select
            value={item.order}
            disabled={busy}
            onChange={(e) => onMove(item, Number(e.target.value))}
            className="h-8 w-[3.25rem] cursor-pointer appearance-none rounded-lg border border-slate-200 bg-white pl-2 pr-5 text-[13px] font-bold tabular-nums text-slate-700 hover:border-blue-400 focus:border-blue-500 focus:outline-none focus:ring-2 focus:ring-blue-500/20 disabled:opacity-50"
          >
            {Array.from({ length: total }, (_, i) => i + 1).map((n) => (
              <option key={n} value={n}>
                {n}
              </option>
            ))}
          </select>
          <span className="pointer-events-none absolute right-1.5 top-1/2 -translate-y-1/2 text-[9px] text-slate-400" aria-hidden>
            ▼
          </span>
        </label>
      ) : (
        <span
          className={`flex h-8 w-[3.25rem] shrink-0 items-center justify-center rounded-lg text-white ${status === 'succeeded' ? 'bg-emerald-500' : 'bg-slate-400'}`}
          aria-label={status === 'succeeded' ? 'Réussie' : 'Faite'}
        >
          <CheckIcon size={14} strokeWidth={3} />
        </span>
      )}
      <span className="min-w-0 flex-1">
        <span className={`block truncate text-[15px] ${status === 'succeeded' ? 'text-slate-400 line-through' : 'font-medium text-slate-900'}`}>
          {item.notionTitle}
        </span>
        <span className="block truncate text-[12px] text-slate-500">
          {item.chapterTitle} · {item.minutes} min
          {status === 'followed' && ' · faite'}
        </span>
      </span>
      {!compact && <span className="hidden sm:block"><MasteryLine mastery={item.mastery} /></span>}
      {status !== 'succeeded' && !compact && (
        <Link
          to={`/cours/n/${item.notionId}`}
          className="shrink-0 rounded-lg px-3 py-1.5 text-[13px] font-semibold text-blue-700 hover:bg-blue-50"
        >
          {status === 'followed' ? 'Refaire' : 'Commencer'}
        </Link>
      )}
    </li>
  )
}
