import { useEffect, useMemo, useState } from 'react'
import { Link } from 'react-router-dom'
import { getMyProfile } from '../api/learnerProfile'
import { getReferential } from '../api/notions'
import { getProgress } from '../api/progress'
import { GapReminder } from '../components/GapCard'
import { useAuthStore } from '../store/authStore'
import { SCHOOL_LEVELS } from '../types/learnerProfile'
import { masteryColor, masteryLevel, percent, Progress } from '../types/progress'
import { ChapterDto, NotionDto, SubjectDto } from '../types/tutor'

const levelLabel = (value: string) => SCHOOL_LEVELS.find((l) => l.value === value)?.label ?? value
const levelRank = (value: string) => SCHOOL_LEVELS.findIndex((l) => l.value === value)

const LEGEND = [
  { label: 'À découvrir', score: undefined },
  { label: 'Fragile', score: 0.15 },
  { label: 'En cours', score: 0.55 },
  { label: 'Maîtrisée', score: 0.9 },
]

/**
 * The notion map: every notion of a class as a stop on its chapter's path, coloured by the student's mastery
 * (grey, then red to green). Choosing a notion shows its score, its prerequisites and what to do next.
 */
export function NotionMap() {
  const profile = useAuthStore((state) => state.profile)
  const setProfile = useAuthStore((state) => state.setProfile)
  const [progress, setProgress] = useState<Progress | null>(null)
  const [subjects, setSubjects] = useState<SubjectDto[] | null>(null)
  const [failed, setFailed] = useState(false)
  const [level, setLevel] = useState<string | null>(null)
  const [selectedId, setSelectedId] = useState<string | null>(null)

  useEffect(() => {
    Promise.all([getProgress(), getReferential()])
      .then(([p, s]) => {
        setProgress(p)
        setSubjects(s)
      })
      .catch(() => setFailed(true))
    if (!profile) getMyProfile().then(setProfile).catch(() => {})
  }, [profile, setProfile])

  const scores = useMemo(() => new Map(progress?.masteries.map((m) => [m.notionId, m.score]) ?? []), [progress])
  const chapters = useMemo(() => subjects?.flatMap((s) => s.chapters) ?? [], [subjects])
  // Several subjects (questionnaire): each chapter says which one it belongs to.
  const subjectOf = useMemo(
    () => new Map((subjects ?? []).flatMap((s) => s.chapters.map((c) => [c.id, s.name] as const))),
    [subjects]
  )
  const notions = useMemo(() => {
    const all = new Map<string, { notion: NotionDto; chapter: ChapterDto }>()
    chapters.forEach((chapter) => chapter.notions.forEach((notion) => all.set(notion.id, { notion, chapter })))
    return all
  }, [chapters])
  const levels = useMemo(
    () => [...new Set(chapters.map((c) => c.schoolLevel))].sort((a, b) => levelRank(a) - levelRank(b)),
    [chapters]
  )
  const activeLevel = level ?? (profile && levels.includes(profile.schoolLevel) ? profile.schoolLevel : levels[0] ?? null)
  const shown = chapters.filter((c) => c.schoolLevel === activeLevel)
  const shownNotions = shown.flatMap((c) => c.notions)
  const average = shownNotions.length
    ? shownNotions.reduce((sum, n) => sum + (scores.get(n.id) ?? 0), 0) / shownNotions.length
    : 0
  const masteredCount = shownNotions.filter((n) => (scores.get(n.id) ?? 0) >= 0.75).length

  const selected = selectedId ? notions.get(selectedId) ?? null : null
  const prerequisites = new Set(selected?.notion.prerequisiteIds ?? [])
  const dependents = new Set(
    selected ? [...notions.values()].filter((n) => n.notion.prerequisiteIds?.includes(selected.notion.id)).map((n) => n.notion.id) : []
  )

  return (
    <div className="min-h-screen bg-slate-50">
      <header className="bg-gradient-to-r from-blue-800 to-indigo-700 text-white shadow">
        <div className="max-w-5xl mx-auto px-4 py-3 flex items-center gap-3">
          <Link to="/dashboard" className="text-blue-100 hover:text-white p-2 -ml-2 rounded" aria-label="Retour au tableau de bord">
            ←
          </Link>
          <div className="flex-1">
            <p className="text-[11px] uppercase tracking-wider text-blue-200">Ma progression</p>
            <h1 className="text-lg font-semibold">Carte des notions</h1>
          </div>
          <Link to="/progress" className="text-sm text-blue-100 hover:text-white">
            Vue en liste
          </Link>
        </div>
      </header>

      <main className="max-w-5xl mx-auto px-4 py-6 space-y-5">
        {failed && (
          <div className="bg-red-50 border border-red-200 text-red-700 px-4 py-3 rounded">
            Impossible de charger ta carte. Recharge la page.
          </div>
        )}
        {!subjects && !failed && <p className="text-gray-500">Chargement…</p>}

        {subjects && (
          <>
            <section className="flex flex-wrap items-center gap-4 bg-white rounded-xl border border-slate-200 px-4 py-3 shadow-sm">
              <div className="relative h-16 w-16 shrink-0" aria-label={`Maîtrise moyenne : ${percent(average)}`} role="img">
                <svg viewBox="0 0 36 36" className="h-16 w-16 -rotate-90">
                  <circle cx="18" cy="18" r="15.9" fill="none" stroke="#e2e8f0" strokeWidth="3.5" />
                  <circle
                    cx="18"
                    cy="18"
                    r="15.9"
                    fill="none"
                    stroke={masteryColor(average)}
                    strokeWidth="3.5"
                    strokeLinecap="round"
                    strokeDasharray={`${average * 100} 100`}
                    pathLength={100}
                  />
                </svg>
                <span className="absolute inset-0 grid place-items-center text-sm font-semibold text-slate-800">
                  {Math.round(average * 100)}%
                </span>
              </div>
              <div className="min-w-0 flex-1">
                <p className="font-semibold text-slate-900">
                  {masteredCount} notion{masteredCount > 1 ? 's' : ''} maîtrisée{masteredCount > 1 ? 's' : ''} sur {shownNotions.length}
                </p>
                <p className="text-sm text-slate-600">Touche une notion pour voir ta note, ses prérequis et y revenir.</p>
              </div>
              <ul className="flex flex-wrap gap-3 text-xs text-slate-600" aria-label="Légende">
                {LEGEND.map((l) => (
                  <li key={l.label} className="flex items-center gap-1.5">
                    <span className="h-3 w-3 rounded-full" style={{ background: masteryColor(l.score) }} aria-hidden />
                    {l.label}
                  </li>
                ))}
              </ul>
            </section>

            <div className="flex gap-2 overflow-x-auto pb-1" role="tablist" aria-label="Classe">
              {levels.map((l) => (
                <button
                  key={l}
                  role="tab"
                  aria-selected={l === activeLevel}
                  onClick={() => {
                    setLevel(l)
                    setSelectedId(null)
                  }}
                  className={`px-4 py-2 rounded-full text-sm font-medium whitespace-nowrap border ${
                    l === activeLevel ? 'bg-blue-600 text-white border-blue-600' : 'bg-white text-gray-700 border-gray-300'
                  }`}
                >
                  {levelLabel(l)}
                </button>
              ))}
            </div>

            <div className="grid gap-5 lg:grid-cols-[1fr_320px] items-start">
              <div className="space-y-4">
                {shown.map((chapter) => (
                  <section key={chapter.id} className="bg-white rounded-xl border border-slate-200 shadow-sm px-4 pt-3 pb-4">
                    <h2 className="font-semibold text-slate-900">
                      <span className="block text-[11px] uppercase tracking-wide text-slate-500">
                        {(subjects?.length ?? 0) > 1 ? `${subjectOf.get(chapter.id)} · ` : ''}Chapitre {chapter.order}
                      </span>
                      {chapter.title}
                    </h2>
                    {/* The chapter's path: one stop per notion, in programme order. */}
                    <ol className="relative mt-3 flex flex-wrap gap-x-2 gap-y-4">
                      {chapter.notions.map((notion, i) => {
                        const score = scores.get(notion.id)
                        const isSelected = notion.id === selectedId
                        const ring = isSelected
                          ? 'ring-4 ring-blue-500'
                          : prerequisites.has(notion.id)
                            ? 'ring-4 ring-amber-400'
                            : dependents.has(notion.id)
                              ? 'ring-4 ring-indigo-300'
                              : ''
                        return (
                          <li key={notion.id} className="flex items-start">
                            {i > 0 && <span className="mt-7 h-1 w-4 rounded-full bg-slate-200" aria-hidden />}
                            <button
                              onClick={() => setSelectedId(isSelected ? null : notion.id)}
                              aria-pressed={isSelected}
                              className="group flex w-28 flex-col items-center gap-1.5 text-center"
                            >
                              <span
                                className={`grid h-14 w-14 place-items-center rounded-full text-sm font-bold text-white shadow transition group-hover:scale-105 ${ring}`}
                                style={{ background: masteryColor(score), color: score === undefined ? '#475569' : 'white' }}
                              >
                                {score === undefined ? '?' : `${Math.round(score * 100)}%`}
                              </span>
                              <span className="text-xs leading-tight text-slate-700 line-clamp-3">{notion.title}</span>
                            </button>
                          </li>
                        )
                      })}
                    </ol>
                  </section>
                ))}
              </div>

              <aside className="lg:sticky lg:top-4">
                {selected ? (
                  <NotionPanel
                    notion={selected.notion}
                    chapter={selected.chapter}
                    score={scores.get(selected.notion.id)}
                    prerequisites={[...prerequisites].map((id) => notions.get(id)).filter((n) => n !== undefined)}
                    scores={scores}
                    onSelect={setSelectedId}
                  />
                ) : (
                  <div className="rounded-xl border border-dashed border-slate-300 bg-white/60 px-4 py-6 text-center text-sm text-slate-500">
                    Choisis une notion sur la carte.
                  </div>
                )}
              </aside>
            </div>
          </>
        )}
      </main>
    </div>
  )
}

function NotionPanel({
  notion,
  chapter,
  score,
  prerequisites,
  scores,
  onSelect,
}: {
  notion: NotionDto
  chapter: ChapterDto
  score: number | undefined
  prerequisites: { notion: NotionDto; chapter: ChapterDto }[]
  scores: Map<string, number>
  onSelect: (id: string) => void
}) {
  const lvl = masteryLevel(score)
  return (
    <section className="rounded-xl border border-slate-200 bg-white shadow-sm overflow-hidden" aria-label={notion.title}>
      <div className="px-4 py-3 text-white" style={{ background: masteryColor(score) }}>
        <p className={`text-[11px] uppercase tracking-wide ${score === undefined ? 'text-slate-600' : 'text-white/80'}`}>{chapter.title}</p>
        <h2 className={`font-semibold leading-snug ${score === undefined ? 'text-slate-800' : ''}`}>{notion.title}</h2>
      </div>
      <div className="px-4 py-3 space-y-3">
        <div>
          <div className="flex items-center justify-between text-sm">
            <span className="font-medium text-slate-800">Ma note de maîtrise</span>
            <span className="font-semibold text-slate-900">{score === undefined ? '—' : `${Math.round(score * 100)} / 100`}</span>
          </div>
          <div className="mt-1 h-2 rounded-full bg-slate-100 overflow-hidden">
            <div className={`h-full ${lvl.bar}`} style={{ width: `${Math.round((score ?? 0) * 100)}%` }} />
          </div>
          <span className={`mt-1.5 inline-block text-xs rounded-full px-2 py-0.5 ${lvl.badge}`}>{lvl.label}</span>
        </div>
        {notion.shortDescription && <p className="text-sm text-slate-600">{notion.shortDescription}</p>}

        {prerequisites.length > 0 && (
          <div>
            <p className="text-xs font-semibold uppercase tracking-wide text-slate-500 mb-1">Prérequis (entourés en orange)</p>
            <ul className="space-y-1">
              {prerequisites.map((p) => (
                <li key={p.notion.id}>
                  <button onClick={() => onSelect(p.notion.id)} className="flex w-full items-center gap-2 text-left text-sm hover:underline">
                    <span className="h-3 w-3 shrink-0 rounded-full" style={{ background: masteryColor(scores.get(p.notion.id)) }} aria-hidden />
                    <span className="flex-1">
                      {p.notion.title}
                      {p.chapter.schoolLevel !== chapter.schoolLevel && (
                        <span className="text-slate-500"> · {levelLabel(p.chapter.schoolLevel)}</span>
                      )}
                    </span>
                    <span className="text-xs text-slate-500">
                      {scores.has(p.notion.id) ? `${Math.round(scores.get(p.notion.id)! * 100)}%` : '—'}
                    </span>
                  </button>
                </li>
              ))}
            </ul>
          </div>
        )}
        {/* The gap may be further back than the prerequisites listed here. */}
        {(score === undefined || score < 0.75) && <GapReminder notionId={notion.id} />}

        <div className="grid gap-2">
          <Link
            to={`/cours/n/${notion.id}`}
            className="rounded-lg bg-blue-600 px-4 py-2 text-center text-sm font-semibold text-white hover:bg-blue-700"
          >
            {score === undefined ? 'Découvrir cette notion' : 'Revenir sur ce point'}
          </Link>
          <Link
            to={`/flashcards/${notion.id}`}
            className="rounded-lg border border-slate-300 px-4 py-2 text-center text-sm font-medium text-slate-800 hover:bg-slate-50"
          >
            🃏 Mes flashcards
          </Link>
        </div>
      </div>
    </section>
  )
}
