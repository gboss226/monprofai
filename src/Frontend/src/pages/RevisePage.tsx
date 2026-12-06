import { useEffect, useMemo, useState } from 'react'
import { Link, useNavigate } from 'react-router-dom'
import { Flashcard, listFlashcards } from '../api/flashcards'
import { getProgramme, Programme } from '../api/pages'
import { AppShell, MasteryBar } from '../components/AppShell'
import { CourseStart } from '../components/home/StartCourseBox'
import { askForNotifications } from '../components/planning/schedule'

const TEST_MINUTES = [20, 30, 45, 60]
const SERIES_SHOWN = 6

/** « Je veux m'entraîner » : the flashcards of the day, series of exercises, and the timed test mode. */
export function RevisePage() {
  const navigate = useNavigate()
  const [cards, setCards] = useState<Flashcard[] | null>(null)
  const [programme, setProgramme] = useState<Programme | null>(null)
  const [error, setError] = useState(false)
  const [chapterId, setChapterId] = useState('')
  const [minutes, setMinutes] = useState(30)

  useEffect(() => {
    listFlashcards().then(setCards).catch(() => setError(true))
    getProgramme().then(setProgramme).catch(() => setError(true))
  }, [])

  const now = Date.now()
  const due = useMemo(() => (cards ?? []).filter((c) => new Date(c.dueAt).getTime() <= now), [cards, now])
  const dueByNotion = useMemo(() => {
    const groups = new Map<string, { title: string; count: number }>()
    due.forEach((c) => groups.set(c.notionId, { title: c.notionTitle, count: (groups.get(c.notionId)?.count ?? 0) + 1 }))
    return [...groups.entries()].sort((a, b) => b[1].count - a[1].count)
  }, [due])
  const nextDue = useMemo(
    () => (cards ?? []).filter((c) => new Date(c.dueAt).getTime() > now).sort((a, b) => a.dueAt.localeCompare(b.dueAt))[0],
    [cards, now]
  )

  const chapters = programme?.subjects.flatMap((s) => s.chapters.map((c) => ({ ...c, subject: s.name }))) ?? []
  // Fragile notions first, then the ones being learnt, then the new ones, in programme order.
  const series = chapters
    .flatMap((c) => c.notions.map((n) => ({ ...n, chapter: c.title, subject: c.subject })))
    .filter((n) => n.mastery === null || n.mastery < 0.75)
    .sort((a, b) => rank(a.mastery) - rank(b.mastery))
    .slice(0, SERIES_SHOWN)
  const chosen = chapters.find((c) => c.id === chapterId) ?? chapters[0]

  const start = (notionId: string, message: string, minutes?: number) => {
    const state: { start: CourseStart } = { start: { message, minutes } }
    navigate(`/cours/n/${notionId}`, { state })
  }

  return (
    <AppShell title="Réviser" subtitle="Tes flashcards du jour, des séries d’exercices, et un contrôle chronométré pour te tester.">
      {error && <p className="mb-4 rounded-lg border border-red-200 bg-red-50 px-4 py-3 text-red-700" role="alert">Une partie de la page n’a pas pu être chargée.</p>}

      <div className="grid gap-8 lg:grid-cols-2">
        <section aria-labelledby="cards-title" className="rounded-xl border border-slate-200 px-5 py-4">
          <h2 id="cards-title" className="flex items-center gap-2 text-[17px] font-semibold text-slate-900">
            Flashcards du jour
            {due.length > 0 && <span className="rounded-full bg-blue-700 px-2 text-sm text-white">{due.length}</span>}
          </h2>
          {!cards && <p className="mt-2 text-slate-500">Chargement…</p>}
          {cards && due.length === 0 && (
            <p className="mt-2 text-[15px] text-slate-600">
              Rien à revoir aujourd’hui.
              {nextDue ? ` Prochaines cartes le ${new Date(nextDue.dueAt).toLocaleDateString('fr-FR', { weekday: 'long', day: 'numeric', month: 'long' })}.` : ' Ouvre une notion du programme pour que Paul te prépare des cartes.'}
            </p>
          )}
          <ul className="mt-3 divide-y divide-slate-200">
            {dueByNotion.map(([notionId, g]) => (
              <li key={notionId} className="flex items-center justify-between gap-3 py-2.5">
                <span className="text-[15px] text-slate-800">{g.title}</span>
                <Link to={`/flashcards/${notionId}`} className="whitespace-nowrap rounded-lg bg-blue-700 px-3 py-1.5 text-[14px] font-semibold text-white hover:bg-blue-800">
                  Réviser {g.count} carte{g.count > 1 ? 's' : ''}
                </Link>
              </li>
            ))}
          </ul>
        </section>

        <section aria-labelledby="test-title" className="rounded-xl border border-slate-200 px-5 py-4">
          <h2 id="test-title" className="text-[17px] font-semibold text-slate-900">Mode contrôle</h2>
          <p className="mt-1 text-[15px] text-slate-600">Paul te donne un sujet comme en classe, chronométré. Le chrono part quand le sujet est prêt, et Paul te prévient à la fin. Pas d’indice pendant le temps : la correction vient à la fin.</p>
          {chapters.length > 0 ? (
            <form
              className="mt-3 flex flex-wrap items-end gap-3"
              onSubmit={(e) => {
                e.preventDefault()
                if (!chosen) return
                // Paul's message when the time is up reaches him in another tab too.
                askForNotifications()
                start(
                  chosen.notions[0].id,
                  `Je veux un contrôle chronométré de ${minutes} minutes sur le chapitre « ${chosen.title} » (${chosen.subject}), comme un vrai sujet : donne-moi tout le sujet, lance le chrono en mode examen pour ${minutes} minutes en tout, et corrige à la fin.`,
                  minutes
                )
              }}
            >
              <label className="min-w-0 flex-1 text-[14px] text-slate-700">
                Chapitre
                <select value={chosen?.id ?? ''} onChange={(e) => setChapterId(e.target.value)} className="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-[15px]">
                  {chapters.map((c) => (
                    <option key={c.id} value={c.id}>
                      {programme!.subjects.length > 1 ? `${c.subject} · ` : ''}Ch. {c.number} {c.title}
                    </option>
                  ))}
                </select>
              </label>
              <label className="text-[14px] text-slate-700">
                Durée
                <select value={minutes} onChange={(e) => setMinutes(Number(e.target.value))} className="mt-1 block rounded-lg border border-slate-300 px-3 py-2 text-[15px]">
                  {TEST_MINUTES.map((m) => (
                    <option key={m} value={m}>{m} min</option>
                  ))}
                </select>
              </label>
              <button type="submit" className="rounded-lg bg-slate-900 px-4 py-2.5 text-[15px] font-semibold text-white hover:bg-slate-800">
                Commencer le contrôle
              </button>
            </form>
          ) : (
            programme && <p className="mt-2 text-[15px] text-slate-600">Pas encore de programme pour ta classe.</p>
          )}
        </section>
      </div>

      <section aria-labelledby="series-title" className="mt-8">
        <h2 id="series-title" className="text-[17px] font-semibold text-slate-900">Séries d’exercices</h2>
        <p className="mt-1 text-[15px] text-slate-600">Les notions à consolider d’abord. Paul te donne une série, du plus simple au plus complet.</p>
        {!programme && !error && <p className="mt-2 text-slate-500">Chargement…</p>}
        {programme && series.length === 0 && <p className="mt-2 text-[15px] text-slate-600">Tout est maîtrisé : bravo ! Lance un contrôle pour vérifier.</p>}
        <ul className="mt-3 divide-y divide-slate-200 border-y border-slate-200">
          {series.map((n) => (
            <li key={n.id} className="flex flex-wrap items-center justify-between gap-x-4 gap-y-1 py-3">
              <span className="min-w-0 flex-1">
                <span className="block text-[15px] text-slate-900">{n.title}</span>
                <span className="block text-[13px] text-slate-500">{n.subject} · {n.chapter}</span>
              </span>
              <MasteryBar value={n.mastery} />
              <button
                onClick={() => start(n.id, `Je veux une série d’exercices sur « ${n.title} », du plus simple au plus complet.`)}
                className="rounded-lg border border-slate-300 px-3 py-1.5 text-[14px] font-semibold text-slate-800 hover:bg-slate-50"
              >
                Lancer une série
              </button>
            </li>
          ))}
        </ul>
      </section>
    </AppShell>
  )
}

/** Fragile (under 40 %) first, then being learnt, then never worked on. */
function rank(mastery: number | null) {
  if (mastery === null) return 2
  return mastery < 0.4 ? 0 : 1
}
