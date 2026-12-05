import { useEffect, useState } from 'react'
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
} from '../api/studyPlan'
import { MathMarkdown } from '../components/MathMarkdown'
import { masteryColor, percent } from '../types/progress'

type Step = 'loading' | 'plan' | 'intro' | 'preparing' | 'quiz' | 'rhythm' | 'sending' | 'result'

const DONT_KNOW = -1
const SESSION_CHOICES = [1, 2, 3, 4, 5]
const MINUTE_CHOICES = [20, 30, 45, 60]

const message = (error: unknown, fallback: string) =>
  isAxiosError(error) && typeof error.response?.data?.message === 'string' ? error.response.data.message : fallback

/**
 * The study plan. Before the plan is made, a mini-diagnostic: a few quick questions on the student's class (with
 * « je ne sais pas »), then his rhythm. The answers set a first mastery and the plan follows, week by week.
 */
/** The study plan: diagnostic, then the plan week by week. Embedded in « Mon planning », or alone at /plan. */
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

  const begin = async () => {
    setError(null)
    setStep('preparing')
    try {
      setDiagnostic(await startDiagnostic())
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
    <div className={embedded ? '' : 'min-h-screen bg-slate-50'}>
      {!embedded && (
      <header className="bg-gradient-to-r from-emerald-700 to-teal-600 text-white shadow">
        <div className="max-w-3xl mx-auto px-4 py-3 flex items-center gap-3">
          <Link to="/dashboard" className="text-emerald-100 hover:text-white p-2 -ml-2 rounded" aria-label="Retour au tableau de bord">
            ←
          </Link>
          <div className="flex-1">
            <p className="text-[11px] uppercase tracking-wider text-emerald-100">Mon programme</p>
            <h1 className="text-lg font-semibold">Plan d'étude</h1>
          </div>
        </div>
      </header>
      )}

      <main className={embedded ? 'space-y-5' : 'max-w-3xl mx-auto px-4 py-6 space-y-5'}>
        {error && <div className="bg-red-50 border border-red-200 text-red-700 px-4 py-3 rounded">{error}</div>}
        {step === 'loading' && <p className="text-gray-500">Chargement…</p>}

        {step === 'intro' && (
          <section className="rounded-2xl bg-white border border-slate-200 shadow-sm px-6 py-8 text-center">
            <p className="text-4xl mb-2" aria-hidden>
              🧭
            </p>
            <h2 className="text-xl font-semibold text-slate-900">D'abord, un mini-diagnostic</h2>
            <p className="mt-1 text-slate-600 max-w-md mx-auto">
              Quelques questions rapides sur ton programme (2 à 3 minutes). Réponds sans calculatrice et choisis « Je ne
              sais pas » plutôt que de deviner : ton plan n'en sera que plus juste.
            </p>
            <button onClick={begin} className="mt-4 rounded-full bg-emerald-600 px-6 py-2.5 font-semibold text-white hover:bg-emerald-700">
              Commencer le diagnostic
            </button>
          </section>
        )}

        {step === 'preparing' && <Waiting text="Ton prof prépare tes questions…" />}
        {step === 'sending' && <Waiting text="Ton prof construit ton plan…" />}

        {step === 'quiz' && diagnostic && question && (
          <section className="rounded-2xl bg-white border border-slate-200 shadow-sm px-5 py-5 space-y-4" aria-label="Diagnostic">
            <div>
              <div className="flex justify-between text-xs text-slate-500">
                <span>
                  Question {index + 1} sur {diagnostic.questions.length}
                </span>
                <span>{question.chapterTitle}</span>
              </div>
              <div className="mt-1 h-1.5 rounded-full bg-slate-100 overflow-hidden">
                <div className="h-full bg-emerald-500 transition-all" style={{ width: `${(index / diagnostic.questions.length) * 100}%` }} />
              </div>
            </div>
            <p className="text-xs font-semibold uppercase tracking-wide text-emerald-700">{question.notionTitle}</p>
            <div className="text-lg text-slate-900">
              <MathMarkdown content={question.question} />
            </div>
            <div className="grid gap-2 sm:grid-cols-2">
              {question.choices.map((choice, i) => (
                <button
                  key={i}
                  onClick={() => choose(i)}
                  className={`rounded-xl border px-4 py-3 text-left hover:border-emerald-500 hover:bg-emerald-50 ${
                    answers[question.id] === i ? 'border-emerald-500 bg-emerald-50' : 'border-slate-300'
                  }`}
                >
                  <span className="mr-2 font-semibold text-slate-500">{'ABCD'[i]}</span>
                  <span className="inline-block align-middle">
                    <MathMarkdown content={choice} />
                  </span>
                </button>
              ))}
            </div>
            <div className="flex items-center justify-between">
              <button
                onClick={() => setIndex(Math.max(0, index - 1))}
                disabled={index === 0}
                className="text-sm text-slate-500 hover:text-slate-800 disabled:opacity-0"
              >
                ← Précédente
              </button>
              <button onClick={() => choose(DONT_KNOW)} className="rounded-full border border-slate-300 px-4 py-2 text-sm text-slate-700 hover:bg-slate-50">
                Je ne sais pas
              </button>
            </div>
          </section>
        )}

        {step === 'rhythm' && (
          <section className="rounded-2xl bg-white border border-slate-200 shadow-sm px-5 py-5 space-y-5" aria-label="Ton rythme">
            <h2 className="text-lg font-semibold text-slate-900">Dernière étape : ton rythme</h2>
            <fieldset>
              <legend className="text-sm font-medium text-slate-700 mb-2">Combien de séances par semaine ?</legend>
              <div className="flex flex-wrap gap-2">
                {SESSION_CHOICES.map((n) => (
                  <Chip key={n} active={sessions === n} onClick={() => setSessions(n)}>
                    {n}
                  </Chip>
                ))}
              </div>
            </fieldset>
            <fieldset>
              <legend className="text-sm font-medium text-slate-700 mb-2">Combien de temps par séance ?</legend>
              <div className="flex flex-wrap gap-2">
                {MINUTE_CHOICES.map((n) => (
                  <Chip key={n} active={minutes === n} onClick={() => setMinutes(n)}>
                    {n} min
                  </Chip>
                ))}
              </div>
            </fieldset>
            <label className="block">
              <span className="text-sm font-medium text-slate-700">Ton objectif (facultatif)</span>
              <input
                value={goal}
                onChange={(e) => setGoal(e.target.value)}
                maxLength={200}
                placeholder="Un contrôle vendredi, le bac, reprendre les bases…"
                className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-2 focus:outline-none focus:ring-2 focus:ring-emerald-500"
              />
            </label>
            <div className="flex justify-between">
              <button onClick={() => setStep('quiz')} className="text-sm text-slate-500 hover:text-slate-800">
                ← Revoir mes réponses
              </button>
              <button onClick={send} className="rounded-full bg-emerald-600 px-6 py-2.5 font-semibold text-white hover:bg-emerald-700">
                Créer mon plan
              </button>
            </div>
          </section>
        )}

        {step === 'result' && result && (
          <section className="rounded-2xl bg-white border border-slate-200 shadow-sm px-5 py-5 space-y-3" aria-label="Résultat du diagnostic">
            <h2 className="text-lg font-semibold text-slate-900">
              Diagnostic : {result.correct} / {result.total}
            </h2>
            <p className="text-sm text-slate-600">Tes réponses ont donné une première note à chaque notion testée. Voici la correction :</p>
            <ul className="space-y-2">
              {result.questions.map((q) => (
                <li key={q.id} className={`rounded-lg px-3 py-2 text-sm ${q.correct ? 'bg-emerald-50' : 'bg-amber-50'}`}>
                  <p className="font-medium text-slate-900">
                    {q.correct ? '✅' : q.answerIndex === DONT_KNOW ? '🤔' : '❌'} {q.notionTitle}
                    <span className="ml-2 text-xs font-normal text-slate-500">→ {percent(q.masteryAfter)}</span>
                  </p>
                  <div className="text-slate-700">
                    <MathMarkdown content={`${q.question} **Réponse : ${q.choices[q.correctIndex]}.** ${q.explanation}`} />
                  </div>
                </li>
              ))}
            </ul>
          </section>
        )}

        {(step === 'plan' || step === 'result') && plan && <PlanView plan={plan} onRedo={begin} />}
      </main>
    </div>
  )
}

function Waiting({ text }: { text: string }) {
  return (
    <div className="rounded-2xl bg-white border border-slate-200 px-6 py-10 text-center text-slate-600" role="status">
      <span className="mx-auto mb-3 block h-8 w-8 animate-spin rounded-full border-4 border-emerald-200 border-t-emerald-600" aria-hidden />
      {text}
    </div>
  )
}

function Chip({ active, onClick, children }: { active: boolean; onClick: () => void; children: React.ReactNode }) {
  return (
    <button
      type="button"
      onClick={onClick}
      aria-pressed={active}
      className={`min-w-12 rounded-full border px-4 py-2 text-sm font-medium ${
        active ? 'border-emerald-600 bg-emerald-600 text-white' : 'border-slate-300 bg-white text-slate-700 hover:bg-slate-50'
      }`}
    >
      {children}
    </button>
  )
}

function PlanView({ plan, onRedo }: { plan: StudyPlan; onRedo: () => void }) {
  const weeks = [...new Set(plan.items.map((i) => i.week))]
  const done = plan.items.filter((i) => i.done).length
  return (
    <section className="space-y-4" aria-label="Mon plan">
      <div className="rounded-2xl bg-white border border-slate-200 shadow-sm px-5 py-4">
        <div className="flex flex-wrap items-center gap-3">
          <div className="flex-1 min-w-[200px]">
            <h2 className="text-lg font-semibold text-slate-900">Mon plan d'étude</h2>
            <p className="text-sm text-slate-600">
              {plan.sessionsPerWeek} séance{plan.sessionsPerWeek > 1 ? 's' : ''} de {plan.sessionMinutes} min par semaine
              {plan.goal ? ` · objectif : ${plan.goal}` : ''}
            </p>
          </div>
          <span className="text-sm font-semibold text-emerald-700">
            {done}/{plan.items.length} séances faites
          </span>
        </div>
        <div className="mt-2 h-2 rounded-full bg-slate-100 overflow-hidden">
          <div className="h-full bg-emerald-500" style={{ width: `${plan.items.length ? (done / plan.items.length) * 100 : 0}%` }} />
        </div>
        {plan.items.length === 0 && <p className="mt-3 text-sm text-slate-600">Tout ton programme est maîtrisé : bravo ! Refais un diagnostic plus tard.</p>}
        {plan.items.length > 0 && (
          <Link to="/planning" className="mt-3 inline-block text-sm font-semibold text-emerald-700 underline hover:text-emerald-800">
            Placer mes séances dans mon emploi du temps →
          </Link>
        )}
      </div>

      {weeks.map((week) => (
        <div key={week}>
          <h3 className="text-sm font-semibold uppercase tracking-wide text-slate-500 mb-2">Semaine {week}</h3>
          <ol className="space-y-2">
            {plan.items
              .filter((i) => i.week === week)
              .map((item) => (
                <PlanSession key={item.id} item={item} next={plan.next?.id === item.id} />
              ))}
          </ol>
        </div>
      ))}

      <button onClick={onRedo} className="text-sm text-slate-600 hover:text-slate-900 underline">
        Refaire un diagnostic et un nouveau plan
      </button>
    </section>
  )
}

function PlanSession({ item, next }: { item: StudyPlanItem; next: boolean }) {
  return (
    <li
      className={`rounded-xl border bg-white px-4 py-3 ${next ? 'border-emerald-400 ring-2 ring-emerald-200 shadow-sm' : 'border-slate-200'} ${
        item.done ? 'opacity-70' : ''
      }`}
    >
      <div className="flex items-start gap-3">
        <span
          className="mt-0.5 grid h-8 w-8 shrink-0 place-items-center rounded-full text-xs font-bold text-white"
          style={{ background: item.done ? '#10b981' : masteryColor(item.mastery ?? undefined) }}
          aria-hidden
        >
          {item.done ? '✓' : item.order}
        </span>
        <div className="min-w-0 flex-1">
          <p className="font-medium text-slate-900">
            {item.notionTitle}
            {next && <span className="ml-2 rounded-full bg-emerald-100 px-2 py-0.5 text-xs font-semibold text-emerald-800">Prochaine</span>}
          </p>
          <p className="text-xs text-slate-500">
            {item.chapterTitle} · {item.minutes} min · maîtrise {item.mastery === null ? '—' : percent(item.mastery)}
          </p>
          <p className="text-sm text-slate-600">{item.reason}</p>
        </div>
      </div>
      {!item.done && (
        <div className="mt-2 flex flex-wrap gap-2 pl-11">
          <Link
            to={`/cours/n/${item.notionId}`}
            className={`rounded-full px-4 py-1.5 text-sm font-semibold ${next ? 'bg-emerald-600 text-white hover:bg-emerald-700' : 'border border-slate-300 text-slate-700 hover:bg-slate-50'}`}
          >
            Commencer la séance
          </Link>
          <Link to={`/flashcards/${item.notionId}`} className="rounded-full border border-slate-300 px-4 py-1.5 text-sm text-slate-700 hover:bg-slate-50">
            🃏 Flashcards
          </Link>
        </div>
      )}
    </li>
  )
}
