import { FormEvent, useEffect, useRef, useState } from 'react'
import { Link, useNavigate, useParams, useSearchParams } from 'react-router-dom'
import {
  answerLevelCheck,
  ERROR_LABELS,
  getLevelCheck,
  LEVEL_LABELS,
  LevelCheck,
  LevelCheckQuestion,
  LevelCheckResult,
  NotionLevel,
  startLevelCheck,
} from '../api/levelChecks'
import { AppShell } from '../components/AppShell'
import { GapCard } from '../components/GapCard'
import { MathMarkdown } from '../components/MathMarkdown'
import { CheckCircleIcon, CircleDashIcon, XCircleIcon } from '../components/icons'

const LEVEL_STYLES: Record<NotionLevel, string> = {
  acquis: 'bg-emerald-50 text-emerald-800 border-emerald-200',
  fragile: 'bg-amber-50 text-amber-800 border-amber-200',
  a_revoir: 'bg-rose-50 text-rose-800 border-rose-200',
}
const RANK: Record<NotionLevel, number> = { a_revoir: 0, fragile: 1, acquis: 2 }

/** Where a diagnostic on the same subject or chapter starts again. */
const againLink = (c: LevelCheck) => (c.chapterId ? `/diagnostic?chapitre=${c.chapterId}` : `/diagnostic?matiere=${encodeURIComponent(c.subjectCode)}`)

/**
 * `/diagnostic?matiere=…` or `?chapitre=…` starts a diagnostic; `/diagnostic/:id` asks its questions one by one, then
 * shows what is mastered, fragile or to review, and the kind of mistakes he makes.
 */
export function DiagnosticPage() {
  const { id } = useParams<{ id: string }>()
  const [params] = useSearchParams()
  const navigate = useNavigate()
  const [check, setCheck] = useState<LevelCheck | null>(null)
  const [error, setError] = useState<string | null>(null)
  const started = useRef(false)

  useEffect(() => {
    if (id) {
      if (check?.id === id) return
      getLevelCheck(id)
        .then(setCheck)
        .catch(() => setError('Ce diagnostic est introuvable.'))
      return
    }
    // Starting: once, even when React runs the effect twice.
    if (started.current) return
    started.current = true
    const chapterId = params.get('chapitre') ?? undefined
    const subject = params.get('matiere') ?? undefined
    setCheck(null)
    setError(null)
    startLevelCheck({ chapterId, subject })
      .then((c) => {
        setCheck(c)
        navigate(`/diagnostic/${c.id}`, { replace: true })
      })
      .catch((e: Error) => setError(e.message))
  }, [id, params, navigate, check?.id])

  return (
    <AppShell title={check ? `Diagnostic · ${check.title}` : 'Diagnostic'}>
      <div className="max-w-2xl">
        {error && (
          <div className="rounded-lg border border-red-200 bg-red-50 px-4 py-3 text-red-700" role="alert">
            {error}{' '}
            <Link to="/programme" className="font-semibold underline">
              Retour au programme
            </Link>
          </div>
        )}
        {!check && !error && (
          <div className="rounded-xl border border-slate-200 bg-white px-6 py-10 text-center" role="status">
            <p className="text-lead font-semibold text-slate-900">Paul prépare tes questions…</p>
            <p className="mt-1 text-sm text-slate-600">Deux questions par notion : la deuxième s’adapte à ta première réponse.</p>
          </div>
        )}
        {check?.current && <QuestionCard key={check.current.id} check={check} question={check.current} onAnswered={setCheck} />}
        {check?.result && <ResultView check={check} result={check.result} />}
      </div>
    </AppShell>
  )
}

function QuestionCard({ check, question: q, onAnswered }: { check: LevelCheck; question: LevelCheckQuestion; onAnswered: (c: LevelCheck) => void }) {
  const [choice, setChoice] = useState<number | null>(null)
  const [text, setText] = useState('')
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<string | null>(null)

  const send = async (dontKnow = false) => {
    setBusy(true)
    setError(null)
    try {
      onAnswered(
        await answerLevelCheck(check.id, {
          questionId: q.id,
          ...(q.kind === 'qcm' ? { choice: dontKnow ? -1 : (choice ?? -1) } : { text: dontKnow ? '' : text }),
        })
      )
    } catch (e) {
      setError((e as Error).message)
      setBusy(false)
    }
  }

  const submit = (e: FormEvent) => {
    e.preventDefault()
    if (q.kind === 'qcm' ? choice !== null : text.trim()) send()
  }

  return (
    <form onSubmit={submit} aria-label={`Question ${q.position} sur ${q.total}`}>
      <div className="mb-3 flex items-center justify-between text-sm text-slate-600">
        <span>
          Question {q.position} sur {q.total}
        </span>
        <span className="truncate pl-4">{q.notionTitle}</span>
      </div>
      <div className="h-1.5 overflow-hidden rounded-full bg-slate-100" aria-hidden>
        <div className="h-full bg-blue-600 transition-all" style={{ width: `${((q.position - 1) / q.total) * 100}%` }} />
      </div>

      {q.probeFor && (
        <p className="mt-4 rounded-lg border border-amber-200 bg-amber-50 px-4 py-2.5 text-sm text-amber-950">
          Paul cherche d’où vient ton blocage sur « {q.probeFor} » : il vérifie une notion de {q.probeLevel}.
        </p>
      )}

      <div className="mt-5 rounded-xl border border-slate-200 bg-white px-5 py-5 text-lg text-slate-900">
        <MathMarkdown content={q.question} />
      </div>

      {q.kind === 'qcm' && q.choices ? (
        <div className="mt-4 grid gap-2" role="radiogroup" aria-label="Choix">
          {q.choices.map((c, i) => (
            <button
              key={i}
              type="button"
              role="radio"
              aria-checked={choice === i}
              disabled={busy}
              onClick={() => setChoice(i)}
              className={`rounded-lg border px-4 py-3 text-left text-base ${
                choice === i ? 'border-blue-600 bg-blue-50 ring-2 ring-blue-600' : 'border-slate-300 bg-white hover:bg-slate-50'
              }`}
            >
              <MathMarkdown content={c} inline />
            </button>
          ))}
        </div>
      ) : (
        <input
          autoFocus
          value={text}
          maxLength={1000}
          disabled={busy}
          onChange={(e) => setText(e.target.value)}
          placeholder="Ta réponse"
          aria-label="Ta réponse"
          className="mt-4 h-12 w-full rounded-lg border border-slate-300 px-4 text-base placeholder:text-slate-400 focus:outline-none focus:ring-2 focus:ring-blue-600"
        />
      )}

      <div className="mt-4 flex items-center gap-3">
        <button
          type="submit"
          disabled={busy || (q.kind === 'qcm' ? choice === null : !text.trim())}
          className="h-11 rounded-lg bg-blue-600 px-6 font-semibold text-white hover:bg-blue-700 disabled:opacity-50"
        >
          {busy ? (q.kind === 'courte' ? 'Paul corrige…' : 'Envoi…') : 'Valider'}
        </button>
        <button type="button" disabled={busy} onClick={() => send(true)} className="text-body text-slate-600 underline hover:text-slate-900">
          Je ne sais pas
        </button>
      </div>
      {error && (
        <p className="mt-3 text-sm text-red-700" role="alert">
          {error}
        </p>
      )}
    </form>
  )
}

function ResultView({ check, result: r }: { check: LevelCheck; result: LevelCheckResult }) {
  const toWork = [...r.notions].filter((n) => n.level !== 'acquis').sort((a, b) => RANK[a.level] - RANK[b.level])[0]
  const main = r.errors[0]

  return (
    <div className="space-y-8">
      <section>
        <p className="text-body text-slate-600">
          {r.correct} bonne{r.correct > 1 ? 's' : ''} réponse{r.correct > 1 ? 's' : ''} sur {r.asked}
        </p>
        <ul className="mt-3 divide-y divide-slate-200 border-y border-slate-200" aria-label="Tes notions">
          {r.notions.map((n) => (
            <li key={n.notionId} className="flex flex-wrap items-center gap-x-3 gap-y-1 py-3">
              <span className="min-w-0 flex-1 text-body font-medium text-slate-900">{n.title}</span>
              {n.previousLevel && (
                <span className="text-note text-slate-500" title="À ton diagnostic précédent">
                  {LEVEL_LABELS[n.previousLevel]}{' '}
                  {RANK[n.level] > RANK[n.previousLevel] ? (
                    <span className="text-emerald-700">↗</span>
                  ) : RANK[n.level] < RANK[n.previousLevel] ? (
                    <span className="text-rose-700">↘</span>
                  ) : (
                    '→'
                  )}
                </span>
              )}
              <span className={`rounded-full border px-2.5 py-0.5 text-note font-semibold ${LEVEL_STYLES[n.level]}`}>{LEVEL_LABELS[n.level]}</span>
              {n.level !== 'acquis' && (
                <Link to={`/cours/n/${n.notionId}`} className="text-sm font-semibold text-blue-700 underline">
                  Travailler
                </Link>
              )}
            </li>
          ))}
        </ul>
        {r.gaps.length > 0 && (
          <div className="mt-6 space-y-3" aria-labelledby="gaps-title" role="group">
            <h2 id="gaps-title" className="text-lead font-semibold text-slate-900">
              D’où ça vient
            </h2>
            {r.gaps.map((g) => (
              <GapCard key={g.root.notionId} gap={g} />
            ))}
          </div>
        )}
        {r.solid.length > 0 && (
          <p className="mt-4 text-sm text-slate-600">
            Bases vérifiées, et solides : {r.solid.map((t) => `« ${t} »`).join(', ')}.
          </p>
        )}
        <div className="mt-4 flex flex-wrap items-center gap-3">
          {toWork ? (
            <Link
              to={`/cours/n/${toWork.notionId}`}
              className={`rounded-lg px-5 py-2.5 font-semibold ${
                r.gaps.length > 0 ? 'border border-slate-300 text-slate-800 hover:bg-slate-50' : 'bg-blue-600 text-white hover:bg-blue-700'
              }`}
            >
              Travailler ça avec Paul
            </Link>
          ) : (
            <p className="text-body font-semibold text-emerald-800">Tout est acquis : bravo !</p>
          )}
          <Link to={againLink(check)} reloadDocument className="rounded-lg border border-slate-300 px-4 py-2.5 text-slate-700 hover:bg-slate-50">
            Refaire le diagnostic
          </Link>
        </div>
      </section>

      {r.errors.length > 0 && (
        <section aria-labelledby="errors-title">
          <h2 id="errors-title" className="text-lead font-semibold text-slate-900">
            Tes erreurs
          </h2>
          <ul className="mt-2 flex flex-wrap gap-2">
            {r.errors.map((e) => (
              <li key={e.type} className="rounded-full border border-slate-300 bg-white px-3 py-1 text-sm text-slate-800">
                {ERROR_LABELS[e.type].label} · {e.count}
              </li>
            ))}
          </ul>
          {main && <p className="mt-2 text-body text-slate-700">{ERROR_LABELS[main.type].hint}</p>}
        </section>
      )}

      <section aria-labelledby="corrections-title">
        <h2 id="corrections-title" className="text-lead font-semibold text-slate-900">
          La correction
        </h2>
        <ol className="mt-2 space-y-2">
          {r.corrections.map((c, i) => (
            <li key={c.id}>
              <details className="rounded-lg border border-slate-200 bg-white px-4 py-2.5">
                <summary className="flex cursor-pointer items-center gap-2 text-body">
                  {c.correct ? (
                    <CheckCircleIcon size={18} className="shrink-0 text-emerald-600" />
                  ) : c.answer === 'Je ne sais pas' ? (
                    <CircleDashIcon size={18} className="shrink-0 text-slate-400" />
                  ) : (
                    <XCircleIcon size={18} className="shrink-0 text-red-600" />
                  )}
                  <span className="min-w-0 flex-1 truncate text-slate-800">
                    {i + 1}. {c.notionTitle}
                  </span>
                  {c.errorType && <span className="text-note text-slate-500">{ERROR_LABELS[c.errorType].label}</span>}
                </summary>
                <div className="mt-2 space-y-2 text-body text-slate-700">
                  <MathMarkdown content={c.question} />
                  <p>
                    Ta réponse : <MathMarkdown content={c.answer ?? '—'} inline />
                  </p>
                  {!c.correct && (
                    <p>
                      Bonne réponse : <MathMarkdown content={c.rightAnswer} inline />
                    </p>
                  )}
                  {c.feedback && <p className="text-slate-600">{c.feedback}</p>}
                  {c.explanation && (
                    <div className="rounded-md bg-slate-50 px-3 py-2 text-sm">
                      <MathMarkdown content={c.explanation} />
                    </div>
                  )}
                </div>
              </details>
            </li>
          ))}
        </ol>
      </section>

      {r.history.length > 0 && (
        <section aria-labelledby="history-title">
          <h2 id="history-title" className="text-lead font-semibold text-slate-900">
            Tes diagnostics précédents
          </h2>
          <ul className="mt-2 space-y-1 text-sm text-slate-700">
            {r.history.map((h) => (
              <li key={h.id}>
                <Link to={`/diagnostic/${h.id}`} className="underline">
                  {new Date(h.completedAt).toLocaleDateString('fr-FR', { day: 'numeric', month: 'long' })}
                </Link>{' '}
                : {h.mastered} acquise{h.mastered > 1 ? 's' : ''}, {h.fragile} fragile{h.fragile > 1 ? 's' : ''}, {h.toReview} à revoir
              </li>
            ))}
          </ul>
        </section>
      )}
    </div>
  )
}
