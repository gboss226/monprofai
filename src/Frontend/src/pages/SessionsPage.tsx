import { FormEvent, useEffect, useMemo, useState } from 'react'
import { Link } from 'react-router-dom'
import { CourseExercise, getCourse } from '../api/course'
import { getSessions, renameSession, Session } from '../api/pages'
import { AppShell } from '../components/AppShell'
import { PenIcon } from '../components/icons'
import { MathMarkdown } from '../components/MathMarkdown'

type Order = 'recent' | 'old'

/** Lower case, without accents: « Équations » is found by « equation ». */
const fold = (text: string) => text.normalize('NFD').replace(/[\u0300-\u036f]/g, '').toLowerCase()

/** Everything the search looks in: his name for it, the chapter, Paul's summary, the plan, the board, the files. */
const searchable = (s: Session) =>
  fold([s.title, s.chapter, s.summary, s.plan, ...s.formulas, ...s.documents].filter(Boolean).join(' '))

const monthOf = (date: string) => {
  const label = new Date(date).toLocaleDateString('fr-FR', { month: 'long', year: 'numeric' })
  return label.charAt(0).toUpperCase() + label.slice(1)
}

/** « On avait vu quoi la dernière fois ? » : his courses with Paul, by date and month, searchable; rename or reopen one. */
export function SessionsPage() {
  const [sessions, setSessions] = useState<Session[] | null>(null)
  const [error, setError] = useState(false)
  const [query, setQuery] = useState('')
  const [order, setOrder] = useState<Order>('recent')

  const load = () =>
    getSessions()
      .then(setSessions)
      .catch(() => setError(true))

  useEffect(() => {
    load()
  }, [])

  const months = useMemo(() => {
    const words = fold(query).split(/\s+/).filter(Boolean)
    const shown = (sessions ?? [])
      .filter((s) => words.every((w) => searchable(s).includes(w)))
      .sort((a, b) => (order === 'recent' ? 1 : -1) * (Date.parse(b.updatedAt) - Date.parse(a.updatedAt)))
    const groups: { month: string; sessions: Session[] }[] = []
    for (const s of shown) {
      const month = monthOf(s.updatedAt)
      if (groups.at(-1)?.month !== month) groups.push({ month, sessions: [] })
      groups.at(-1)!.sessions.push(s)
    }
    return groups
  }, [sessions, query, order])

  const found = months.reduce((n, m) => n + m.sessions.length, 0)

  return (
    <AppShell title="Mes séances">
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

      {sessions && sessions.length > 0 && (
        <div className="mb-5 flex flex-wrap items-center gap-3">
          <label className="relative min-w-[14rem] flex-1">
            <span className="sr-only">Rechercher une séance</span>
            <svg className="pointer-events-none absolute left-3 top-1/2 h-4 w-4 -translate-y-1/2 text-slate-400" viewBox="0 0 20 20" fill="none" stroke="currentColor" strokeWidth="2" aria-hidden="true">
              <circle cx="9" cy="9" r="6" />
              <path d="m14 14 4 4" strokeLinecap="round" />
            </svg>
            <input
              type="search"
              value={query}
              onChange={(e) => setQuery(e.target.value)}
              placeholder="Rechercher : fractions, Pythagore, contrôle…"
              className="w-full rounded-lg border border-slate-300 py-2 pl-9 pr-3 text-[15px] placeholder:text-slate-400"
            />
          </label>
          <label className="flex items-center gap-2 text-[14px] text-slate-700">
            Trier
            <select value={order} onChange={(e) => setOrder(e.target.value as Order)} className="rounded-lg border border-slate-300 px-2 py-2 text-[15px]">
              <option value="recent">Plus récentes d’abord</option>
              <option value="old">Plus anciennes d’abord</option>
            </select>
          </label>
        </div>
      )}

      {sessions && sessions.length > 0 && query.trim() && (
        <p className="mb-3 text-[14px] text-slate-600" aria-live="polite">
          {found === 0 ? `Aucune séance ne parle de « ${query.trim()} ».` : `${found} séance${found > 1 ? 's' : ''} trouvée${found > 1 ? 's' : ''}.`}
        </p>
      )}

      {months.map((m) => (
        <section key={m.month} aria-label={m.month} className="mb-6">
          <h2 className="mb-2 text-[14px] font-semibold uppercase tracking-wide text-slate-500">{m.month}</h2>
          <ul className="space-y-4">
            {m.sessions.map((s) => (
              <SessionCard key={s.conversationId} session={s} onRenamed={load} />
            ))}
          </ul>
        </section>
      ))}
    </AppShell>
  )
}

function SessionCard({ session: s, onRenamed }: { session: Session; onRenamed: () => Promise<void> }) {
  const [exercises, setExercises] = useState<CourseExercise[] | null>(null)
  const [open, setOpen] = useState(false)
  const [naming, setNaming] = useState(false)
  const [name, setName] = useState(s.title)
  const [saving, setSaving] = useState(false)
  const [nameError, setNameError] = useState<string | null>(null)

  const save = async (e: FormEvent) => {
    e.preventDefault()
    setNameError(null)
    setSaving(true)
    try {
      await renameSession(s.conversationId, name.trim())
      await onRenamed()
      setNaming(false)
    } catch (err) {
      setNameError(err instanceof Error ? err.message : 'La séance n’a pas pu être renommée.')
    } finally {
      setSaving(false)
    }
  }

  const startNaming = () => {
    setName(s.renamed ? s.title : '')
    setNameError(null)
    setNaming(true)
  }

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
          {naming ? (
            <form onSubmit={save} className="mt-1 flex flex-wrap items-center gap-2">
              <input
                autoFocus
                value={name}
                maxLength={120}
                onChange={(e) => setName(e.target.value)}
                onKeyDown={(e) => e.key === 'Escape' && setNaming(false)}
                placeholder={s.title}
                aria-label="Nom de la séance"
                className="w-72 max-w-full rounded-lg border border-slate-300 px-3 py-1.5 text-[16px] placeholder:text-slate-400"
              />
              <button type="submit" disabled={saving} className="rounded-lg bg-blue-700 px-3 py-1.5 text-[14px] font-semibold text-white disabled:opacity-60">
                Enregistrer
              </button>
              <button type="button" onClick={() => setNaming(false)} className="text-[14px] text-slate-600 underline">
                Annuler
              </button>
              {s.renamed && <span className="w-full text-[12px] text-slate-500">Laisse vide pour revenir au nom de la notion.</span>}
              {nameError && <span className="w-full text-[13px] text-red-700" role="alert">{nameError}</span>}
            </form>
          ) : (
            <div className="flex flex-wrap items-center gap-x-1.5">
              <h3 className="text-[17px] font-semibold text-slate-900">{s.title}</h3>
              <button
                onClick={startNaming}
                aria-label="Renommer la séance"
                title="Renommer"
                className="grid h-7 w-7 place-items-center rounded-md text-slate-400 hover:bg-slate-100 hover:text-slate-700"
              >
                <PenIcon size={15} />
              </button>
            </div>
          )}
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
