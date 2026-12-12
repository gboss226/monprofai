import { useEffect, useMemo, useState } from 'react'
import { Link, useNavigate } from 'react-router-dom'
import { Flashcard, listFlashcards } from '../api/flashcards'
import { getProgramme, getSchoolTests, Programme, ProgrammeChapter, SchoolTest } from '../api/pages'
import { AppShell } from '../components/AppShell'
import { CardsIcon, CheckIcon, ChevronRightIcon, TimerIcon } from '../components/icons'
import { CourseStart } from '../components/home/StartCourseBox'
import { askForNotifications } from '../components/planning/schedule'

const TEST_MINUTES = [20, 30, 45, 60]
const SERIES_SHOWN = 6
/** About how long one flashcard takes (read, answer, turn over). */
const SECONDS_PER_CARD = 25
/** A school test closer than this is what the page pushes first. */
const TEST_HORIZON_DAYS = 14
const DAY_MS = 86_400_000

/** Lower case, without accents. */
const fold = (text: string) => text.normalize('NFD').replace(/[̀-ͯ]/g, '').toLowerCase()
const words = (text: string) => fold(text).split(/[^a-z0-9]+/).filter((w) => w.length >= 4)

type Chapter = ProgrammeChapter & { subject: string }

/** Whole days from today to a yyyy-MM-dd date (0 = today). */
function daysUntil(date: string, now = new Date()) {
  const today = new Date(now.getFullYear(), now.getMonth(), now.getDate()).getTime()
  return Math.round((new Date(`${date}T00:00:00`).getTime() - today) / DAY_MS)
}

/**
 * The chapter a school test is about: same subject, and the most words of its topic found in the chapter's title
 * and notions. Falls back to nothing rather than to a wrong guess.
 */
function chapterOfTest(test: SchoolTest, chapters: Chapter[]): Chapter | null {
  const subject = fold(test.subject)
  const topic = words(test.topic)
  let best: { chapter: Chapter; score: number } | null = null
  for (const c of chapters) {
    if (subject && !fold(c.subject).includes(subject) && !subject.includes(fold(c.subject))) continue
    const haystack = new Set(words([c.title, ...c.notions.map((n) => n.title)].join(' ')))
    const score = topic.filter((w) => haystack.has(w) || [...haystack].some((h) => h.startsWith(w) || w.startsWith(h))).length
    if (score > 0 && (!best || score > best.score)) best = { chapter: c, score }
  }
  return best?.chapter ?? null
}

/** « Je veux m'entraîner » : the flashcards of the day, the timed test mode, and series of exercises. */
export function RevisePage() {
  const navigate = useNavigate()
  const [cards, setCards] = useState<Flashcard[] | null>(null)
  const [programme, setProgramme] = useState<Programme | null>(null)
  const [tests, setTests] = useState<SchoolTest[]>([])
  const [error, setError] = useState(false)
  const [chapterId, setChapterId] = useState('')
  const [minutes, setMinutes] = useState(30)
  const [subjectFilter, setSubjectFilter] = useState<string | null>(null)
  const [showAll, setShowAll] = useState(false)

  useEffect(() => {
    listFlashcards().then(setCards).catch(() => setError(true))
    getProgramme().then(setProgramme).catch(() => setError(true))
    getSchoolTests().then(setTests).catch(() => {})
  }, [])

  const now = Date.now()
  const due = useMemo(() => (cards ?? []).filter((c) => new Date(c.dueAt).getTime() <= now), [cards, now])
  const overdue = useMemo(() => due.filter((c) => now - new Date(c.dueAt).getTime() > DAY_MS).length, [due, now])
  const dueByNotion = useMemo(() => {
    const groups = new Map<string, { title: string; count: number; weakest: number }>()
    due.forEach((c) => {
      const g = groups.get(c.notionId)
      groups.set(c.notionId, { title: c.notionTitle, count: (g?.count ?? 0) + 1, weakest: Math.min(g?.weakest ?? 5, c.box) })
    })
    // The least-known cards first, then the biggest piles.
    return [...groups.entries()].sort((a, b) => a[1].weakest - b[1].weakest || b[1].count - a[1].count)
  }, [due])
  const nextDue = useMemo(
    () => (cards ?? []).filter((c) => new Date(c.dueAt).getTime() > now).sort((a, b) => a.dueAt.localeCompare(b.dueAt))[0],
    [cards, now]
  )
  const cardMinutes = Math.max(1, Math.round((due.length * SECONDS_PER_CARD) / 60))

  const chapters: Chapter[] = useMemo(
    () => programme?.subjects.flatMap((s) => s.chapters.map((c) => ({ ...c, subject: s.name }))) ?? [],
    [programme]
  )

  // The next school test within two weeks, and the chapter it is about.
  const nextTest = useMemo(() => {
    const t = tests
      .map((test) => ({ test, days: daysUntil(test.date) }))
      .filter((x) => x.days >= 0 && x.days <= TEST_HORIZON_DAYS)
      .sort((a, b) => a.days - b.days)[0]
    return t ? { ...t, chapter: chapterOfTest(t.test, chapters) } : null
  }, [tests, chapters])

  // The chapter suggested for a timed test: the one of the coming test, else the weakest one already worked on.
  const suggestedChapter = useMemo(() => {
    if (nextTest?.chapter) return nextTest.chapter
    const worked = chapters.filter((c) => c.mastery !== null && c.notions.length > 0)
    return worked.sort((a, b) => (a.mastery ?? 0) - (b.mastery ?? 0))[0] ?? chapters.find((c) => c.notions.length > 0) ?? null
  }, [nextTest, chapters])
  const chosen = chapters.find((c) => c.id === chapterId) ?? suggestedChapter ?? chapters[0]

  const subjects = programme?.subjects.map((s) => s.name) ?? []
  const testChapterId = nextTest?.chapter?.id
  // Notions of the coming test first, then fragile, then being learnt, then new; weakest first inside each.
  const allSeries = useMemo(
    () =>
      chapters
        .flatMap((c) => c.notions.map((n) => ({ ...n, chapter: c.title, chapterId: c.id, subject: c.subject })))
        .filter((n) => n.mastery === null || n.mastery < 0.75)
        .sort(
          (a, b) =>
            Number(b.chapterId === testChapterId) - Number(a.chapterId === testChapterId) ||
            rank(a.mastery) - rank(b.mastery) ||
            (a.mastery ?? 0) - (b.mastery ?? 0)
        ),
    [chapters, testChapterId]
  )
  const filtered = subjectFilter ? allSeries.filter((n) => n.subject === subjectFilter) : allSeries
  const series = showAll ? filtered : filtered.slice(0, SERIES_SHOWN)

  const start = (notionId: string, message: string, minutes?: number) => {
    const state: { start: CourseStart } = { start: { message, minutes } }
    navigate(`/cours/n/${notionId}`, { state })
  }

  const startTest = (chapter: Chapter, length: number) => {
    // Paul's message when the time is up reaches him in another tab too.
    askForNotifications()
    start(
      chapter.notions[0].id,
      `Je veux un contrôle chronométré de ${length} minutes sur le chapitre « ${chapter.title} » (${chapter.subject}), comme un vrai sujet : donne-moi tout le sujet, lance le chrono en mode examen pour ${length} minutes en tout, et corrige à la fin.`,
      length
    )
  }

  return (
    <AppShell title="Réviser" subtitle="Tes flashcards du jour, des séries d’exercices, et un contrôle chronométré pour te tester.">
      {error && (
        <p className="mb-4 rounded-lg border border-red-200 bg-red-50 px-4 py-3 text-red-700" role="alert">
          Une partie de la page n’a pas pu être chargée.
        </p>
      )}

      <div className="grid gap-5 lg:grid-cols-2">
        {/* Flashcards of the day */}
        <section aria-labelledby="cards-title" className="flex flex-col rounded-2xl border border-slate-200 bg-white p-5 shadow-sm">
          <div className="flex items-start gap-3">
            <span className="flex h-10 w-10 shrink-0 items-center justify-center rounded-xl bg-orange-50 text-orange-600">
              <CardsIcon size={20} />
            </span>
            <div className="min-w-0 flex-1">
              <h2 id="cards-title" className="flex items-center gap-2 text-[17px] font-semibold text-slate-900">
                Flashcards du jour
                {due.length > 0 && <span className="rounded-full bg-orange-500 px-2 py-px text-[12px] font-semibold tabular-nums text-white">{due.length}</span>}
              </h2>
              <p className="text-[14px] text-slate-500">
                {due.length > 0
                  ? `Environ ${cardMinutes} min${overdue > 0 ? ` · ${overdue} en retard` : ''}`
                  : 'Quelques minutes par jour pour ne rien oublier.'}
              </p>
            </div>
          </div>

          {!cards && (
            <div className="mt-4 space-y-2">
              {[0, 1].map((i) => (
                <div key={i} className="h-14 animate-pulse rounded-xl bg-slate-100" />
              ))}
            </div>
          )}
          {cards && due.length === 0 && (
            <div className="mt-4 flex flex-1 items-center gap-3 rounded-xl bg-emerald-50 px-4 py-3 text-[14px] text-emerald-800">
              <span className="flex h-7 w-7 shrink-0 items-center justify-center rounded-full bg-emerald-500 text-white">
                <CheckIcon size={15} strokeWidth={3} />
              </span>
              <p>
                <span className="font-semibold">Rien à revoir aujourd’hui.</span>
                {nextDue
                  ? ` Prochaines cartes le ${new Date(nextDue.dueAt).toLocaleDateString('fr-FR', { weekday: 'long', day: 'numeric', month: 'long' })}.`
                  : ' Ouvre une notion du programme pour que Paul te prépare des cartes.'}
              </p>
            </div>
          )}
          {dueByNotion.length > 0 && (
            <ul className="mt-4 space-y-2">
              {dueByNotion.map(([notionId, g]) => (
                <li key={notionId}>
                  <Link
                    to={`/flashcards/${notionId}`}
                    className="group flex items-center gap-3 rounded-xl border border-slate-200 px-4 py-3 transition hover:border-orange-300 hover:bg-orange-50/50 focus:outline-none focus-visible:ring-4 focus-visible:ring-orange-500/20"
                  >
                    <span className="min-w-0 flex-1">
                      <span className="block truncate text-[15px] font-medium text-slate-800">{g.title}</span>
                      {g.weakest <= 2 && <span className="block text-[12px] text-orange-700">Des cartes encore fragiles</span>}
                    </span>
                    <span className="whitespace-nowrap rounded-full bg-orange-100 px-2.5 py-0.5 text-[13px] font-semibold tabular-nums text-orange-700">
                      {g.count} carte{g.count > 1 ? 's' : ''}
                    </span>
                    <ChevronRightIcon size={18} className="text-slate-400 transition group-hover:translate-x-0.5 group-hover:text-orange-600" />
                  </Link>
                </li>
              ))}
            </ul>
          )}
        </section>

        {/* Timed test */}
        <section aria-labelledby="test-title" className="flex flex-col rounded-2xl border border-slate-200 bg-white p-5 shadow-sm">
          <div className="flex items-start gap-3">
            <span className="flex h-10 w-10 shrink-0 items-center justify-center rounded-xl bg-slate-900 text-white">
              <TimerIcon size={20} />
            </span>
            <div className="min-w-0 flex-1">
              <h2 id="test-title" className="text-[17px] font-semibold text-slate-900">Mode contrôle</h2>
              <p className="text-[14px] text-slate-500">Un sujet comme en classe, chronométré.</p>
            </div>
          </div>
          <ul className="mt-4 space-y-1.5 text-[14px] text-slate-600">
            {['Le chrono part quand le sujet est prêt', 'Pas d’indice pendant le temps', 'Paul te prévient à la fin et corrige'].map((t) => (
              <li key={t} className="flex items-center gap-2">
                <CheckIcon size={14} className="shrink-0 text-slate-400" />
                {t}
              </li>
            ))}
          </ul>
          {chapters.length > 0 ? (
            <form
              className="mt-auto pt-5"
              onSubmit={(e) => {
                e.preventDefault()
                if (chosen?.notions.length) startTest(chosen, minutes)
              }}
            >
              <label className="block text-[13px] font-medium text-slate-700">
                <span className="flex items-center justify-between gap-2">
                  Chapitre
                  {chosen && chosen.id === suggestedChapter?.id && (
                    <span className="rounded-full bg-blue-50 px-2 py-0.5 text-[11px] font-semibold text-blue-700">
                      {nextTest?.chapter?.id === chosen.id ? 'Celui de ton contrôle' : 'Conseillé'}
                    </span>
                  )}
                </span>
                <select
                  value={chosen?.id ?? ''}
                  onChange={(e) => setChapterId(e.target.value)}
                  className="mt-1 block w-full rounded-lg border border-slate-300 bg-white px-3 py-2 text-[15px] font-normal focus:border-blue-600 focus:outline-none focus:ring-4 focus:ring-blue-600/15"
                >
                  {chapters.map((c) => (
                    <option key={c.id} value={c.id} disabled={c.notions.length === 0}>
                      {subjects.length > 1 ? `${c.subject} · ` : ''}Ch. {c.number} {c.title}
                      {c.mastery !== null ? ` (${Math.round(c.mastery * 100)} %)` : ''}
                    </option>
                  ))}
                </select>
              </label>
              <fieldset className="mt-3">
                <legend className="text-[13px] font-medium text-slate-700">Durée</legend>
                <div className="mt-1 flex flex-wrap items-center gap-2">
                  <div className="flex rounded-lg bg-slate-100 p-1" role="radiogroup" aria-label="Durée">
                    {TEST_MINUTES.map((m) => (
                      <button
                        key={m}
                        type="button"
                        role="radio"
                        aria-checked={minutes === m}
                        onClick={() => setMinutes(m)}
                        className={`rounded-md px-3 py-1.5 text-[14px] tabular-nums transition ${
                          minutes === m ? 'bg-white font-semibold text-slate-900 shadow-sm' : 'text-slate-600 hover:text-slate-900'
                        }`}
                      >
                        {m} min
                      </button>
                    ))}
                  </div>
                  <button
                    type="submit"
                    disabled={!chosen?.notions.length}
                    className="ml-auto flex items-center gap-1.5 rounded-lg bg-slate-900 px-4 py-2 text-[15px] font-semibold text-white shadow-sm hover:bg-slate-800 disabled:opacity-50"
                  >
                    Commencer
                    <ChevronRightIcon size={17} />
                  </button>
                </div>
              </fieldset>
            </form>
          ) : (
            programme && <p className="mt-4 text-[15px] text-slate-600">Pas encore de programme pour ta classe.</p>
          )}
        </section>
      </div>

      {/* Series of exercises */}
      <section aria-labelledby="series-title" className="mt-10">
        <div className="flex flex-wrap items-end justify-between gap-3">
          <div>
            <h2 id="series-title" className="text-[19px] font-semibold text-slate-900">Séries d’exercices</h2>
            <p className="mt-0.5 text-[14px] text-slate-500">Les notions à consolider d’abord. Paul te donne une série, du plus simple au plus complet.</p>
          </div>
          {subjects.length > 1 && (
            <div className="flex flex-wrap gap-1.5" role="group" aria-label="Matière">
              {[null, ...subjects].map((s) => (
                <button
                  key={s ?? 'all'}
                  onClick={() => {
                    setSubjectFilter(s)
                    setShowAll(false)
                  }}
                  aria-pressed={subjectFilter === s}
                  className={`rounded-full px-3 py-1 text-[13px] transition ${
                    subjectFilter === s ? 'bg-slate-900 font-semibold text-white' : 'bg-slate-100 text-slate-700 hover:bg-slate-200'
                  }`}
                >
                  {s ?? 'Toutes'}
                </button>
              ))}
            </div>
          )}
        </div>
        {!programme && !error && (
          <div className="mt-4 grid gap-3 sm:grid-cols-2">
            {[0, 1, 2, 3].map((i) => (
              <div key={i} className="h-28 animate-pulse rounded-xl bg-slate-100" />
            ))}
          </div>
        )}
        {programme && filtered.length === 0 && (
          <p className="mt-4 rounded-xl bg-emerald-50 px-4 py-3 text-[15px] text-emerald-800">Tout est maîtrisé : bravo ! Lance un contrôle pour vérifier.</p>
        )}
        <ul className="mt-4 grid gap-3 sm:grid-cols-2">
          {series.map((n) => {
            const level = levelOf(n.mastery)
            const pct = n.mastery === null ? 0 : Math.round(n.mastery * 100)
            const forTest = n.chapterId === testChapterId
            return (
              <li key={n.id}>
                <button
                  onClick={() => start(n.id, `Je veux une série d’exercices sur « ${n.title} », du plus simple au plus complet.`)}
                  className={`group flex h-full w-full flex-col rounded-xl border bg-white p-4 text-left shadow-sm transition hover:shadow focus:outline-none focus-visible:ring-4 focus-visible:ring-blue-600/20 ${
                    forTest ? 'border-red-200 hover:border-red-300' : 'border-slate-200 hover:border-blue-300'
                  }`}
                >
                  <div className="flex w-full items-start justify-between gap-3">
                    <span className="min-w-0">
                      <span className="block text-[15px] font-semibold text-slate-900">{n.title}</span>
                      <span className="mt-0.5 block truncate text-[13px] text-slate-500">
                        {subjects.length > 1 ? `${n.subject} · ` : ''}
                        {n.chapter}
                      </span>
                    </span>
                    <span className="flex shrink-0 flex-col items-end gap-1">
                      {forTest && <span className="rounded-full bg-red-50 px-2 py-0.5 text-[12px] font-medium text-red-700">Pour ton contrôle</span>}
                      <span className={`rounded-full px-2 py-0.5 text-[12px] font-medium ${level.pill}`}>{level.label}</span>
                    </span>
                  </div>
                  <div className="mt-auto flex w-full items-center gap-3 pt-4">
                    <span className="h-1.5 flex-1 overflow-hidden rounded-full bg-slate-100" aria-hidden>
                      <span className={`block h-full rounded-full ${level.bar}`} style={{ width: `${pct}%` }} />
                    </span>
                    <span className="w-10 text-right text-[13px] tabular-nums text-slate-600">{n.mastery === null ? '—' : `${pct} %`}</span>
                    <span className="flex items-center gap-0.5 whitespace-nowrap text-[14px] font-semibold text-blue-600 group-hover:text-blue-700">
                      Lancer une série
                      <ChevronRightIcon size={16} className="transition group-hover:translate-x-0.5" />
                    </span>
                  </div>
                </button>
              </li>
            )
          })}
        </ul>
        {filtered.length > SERIES_SHOWN && (
          <div className="mt-4 text-center">
            <button
              onClick={() => setShowAll((v) => !v)}
              className="rounded-lg border border-slate-300 bg-white px-4 py-2 text-[14px] font-medium text-slate-700 shadow-sm hover:bg-slate-50"
            >
              {showAll ? 'Afficher moins' : `Voir les ${filtered.length - SERIES_SHOWN} autres notions`}
            </button>
          </div>
        )}
      </section>
    </AppShell>
  )
}

/** Fragile (under 40 %) first, then being learnt, then never worked on. */
function rank(mastery: number | null) {
  if (mastery === null) return 2
  return mastery < 0.4 ? 0 : 1
}

/** Label and colours of a notion's mastery, same thresholds as the mastery bar. */
function levelOf(mastery: number | null) {
  if (mastery === null) return { label: 'Nouveau', pill: 'bg-slate-100 text-slate-600', bar: 'bg-slate-300' }
  if (mastery < 0.4) return { label: 'Fragile', pill: 'bg-amber-50 text-amber-700', bar: 'bg-amber-500' }
  return { label: 'En cours', pill: 'bg-blue-50 text-blue-700', bar: 'bg-blue-600' }
}
