import { useEffect, useState } from 'react'
import { Link } from 'react-router-dom'
import { CourseExercise, getCourse } from '../api/course'
import { getSessions, Session } from '../api/pages'
import { AppShell } from '../components/AppShell'
import { MathMarkdown } from '../components/MathMarkdown'

/** « On avait vu quoi la dernière fois ? » : his courses with Paul, the summary, the board, the exercises; reopen one. */
export function SessionsPage() {
  const [sessions, setSessions] = useState<Session[] | null>(null)
  const [error, setError] = useState(false)

  useEffect(() => {
    getSessions()
      .then(setSessions)
      .catch(() => setError(true))
  }, [])

  return (
    <AppShell title="Mes séances" subtitle="Tes cours avec Paul : ce que vous avez vu, le tableau, tes exercices. Rouvre une séance pour la continuer.">
      {error && (
        <p className="rounded-lg border border-red-200 bg-red-50 px-4 py-3 text-red-700" role="alert">
          Impossible de charger tes séances.
        </p>
      )}
      {!sessions && !error && <p className="text-slate-500">Chargement…</p>}
      {sessions && sessions.length === 0 && (
        <p className="text-[15px] text-slate-600">
          Pas encore de séance.{' '}
          <Link to="/dashboard" className="font-semibold text-blue-700 underline">
            Commence un cours avec Paul
          </Link>
          .
        </p>
      )}
      <ul className="space-y-4">
        {sessions?.map((s) => (
          <SessionCard key={s.conversationId} session={s} />
        ))}
      </ul>
    </AppShell>
  )
}

function SessionCard({ session: s }: { session: Session }) {
  const [exercises, setExercises] = useState<CourseExercise[] | null>(null)
  const [open, setOpen] = useState(false)

  const toggle = () => {
    setOpen(!open)
    if (!exercises)
      getCourse(s.conversationId)
        .then((c) => setExercises(c.exercises))
        .catch(() => setExercises([]))
  }

  const date = new Date(s.updatedAt).toLocaleDateString('fr-FR', { weekday: 'long', day: 'numeric', month: 'long' })
  return (
    <li className="rounded-xl border border-slate-200 px-5 py-4">
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div className="min-w-0">
          <p className="text-[13px] text-slate-500">
            {date}
            {s.minutes > 0 ? ` · ${s.minutes} min` : ''}
            {s.chapter ? ` · ${s.chapter}` : ''}
          </p>
          <h2 className="text-[17px] font-semibold text-slate-900">{s.title}</h2>
        </div>
        <Link to={`/cours/c/${s.conversationId}`} className="rounded-lg bg-blue-700 px-4 py-2 text-[15px] font-semibold text-white hover:bg-blue-800">
          {s.finished ? 'Rouvrir' : 'Continuer'}
        </Link>
      </div>

      {s.summary && (
        <div className="mt-2 text-[15px] text-slate-700">
          {!s.summarized && <span className="text-slate-500">Paul en était à : </span>}
          <MathMarkdown content={s.summary} inline={!s.summarized} />
        </div>
      )}

      {s.formulas.length > 0 && (
        <div className="mt-3 rounded-lg bg-slate-50 px-3 py-2" aria-label="Tableau de la séance">
          <p className="text-[12px] uppercase tracking-wide text-slate-500">Au tableau</p>
          <ul className="mt-1 flex flex-wrap gap-x-6 gap-y-1 text-[15px]">
            {s.formulas.map((f, i) => (
              <li key={i}>
                <MathMarkdown content={'$' + f + '$'} inline />
              </li>
            ))}
          </ul>
        </div>
      )}

      <p className="mt-3 flex flex-wrap gap-x-4 gap-y-1 text-[14px] text-slate-600">
        {s.plan && <span>{s.plan}</span>}
        <span>
          {s.exercises} exercice{s.exercises > 1 ? 's' : ''}
          {s.exercises > 0 ? `, ${s.succeeded} réussi${s.succeeded > 1 ? 's' : ''}` : ''}
        </span>
        {s.documents.length > 0 && <span>📄 {s.documents.join(', ')}</span>}
        {s.exercises > 0 && (
          <button onClick={toggle} aria-expanded={open} className="text-blue-700 underline">
            {open ? 'Masquer les exercices' : 'Voir les exercices'}
          </button>
        )}
      </p>
      {open && (
        <ul className="mt-2 space-y-2 border-t border-slate-100 pt-2">
          {!exercises && <li className="text-slate-500">Chargement…</li>}
          {exercises?.map((e) => (
            <li key={e.id} className="text-[15px] text-slate-800">
              <span className={`mr-2 text-[13px] font-semibold ${e.result?.succeeded ? 'text-emerald-700' : e.result ? 'text-amber-700' : 'text-slate-500'}`}>
                {e.result?.succeeded ? 'Réussi' : e.result ? 'Raté' : 'Pas fini'}
              </span>
              <MathMarkdown content={e.statement} inline />
            </li>
          ))}
        </ul>
      )}
    </li>
  )
}
