import { FormEvent, useEffect, useMemo, useState } from 'react'
import { Link } from 'react-router-dom'
import { CourseDocument } from '../api/courseDocuments'
import { getProgramme, Programme, ProgrammeChapter } from '../api/pages'
import { createStudentChapter, deleteStudentChapter, listStudentChapters, StudentChapter } from '../api/studentChapters'
import { AppShell } from '../components/AppShell'
import { BookIcon, CardsIcon, ChevronRightIcon, PlusIcon, SparkIcon } from '../components/icons'
import { subjectChoices } from '../components/planning/EventEditor'
import { ChapterSupports } from '../components/programme/ChapterSupports'
import { useAuthStore } from '../store/authStore'
import { useSubjectStore } from '../store/subjectStore'

const plural = (n: number, word: string) => `${n} ${word}${n > 1 ? 's' : ''}`

/** Colours of a mastery, same thresholds as the rest of the app. */
function levelOf(mastery: number | null) {
  if (mastery === null) return { label: 'Pas commencé', text: 'text-slate-400', bar: 'bg-slate-200', badge: 'bg-slate-100 text-slate-500' }
  if (mastery >= 0.75) return { label: 'Maîtrisé', text: 'text-emerald-700', bar: 'bg-emerald-500', badge: 'bg-emerald-100 text-emerald-700' }
  if (mastery >= 0.4) return { label: 'En cours', text: 'text-blue-700', bar: 'bg-blue-600', badge: 'bg-blue-100 text-blue-700' }
  return { label: 'Fragile', text: 'text-amber-700', bar: 'bg-amber-500', badge: 'bg-amber-100 text-amber-800' }
}

/** Bar + percentage, or « Pas commencé ». */
function Mastery({ value, wide = false }: { value: number | null; wide?: boolean }) {
  const level = levelOf(value)
  if (value === null) return <span className="text-[13px] text-slate-400">Pas commencé</span>
  const pct = Math.round(value * 100)
  return (
    <span className="flex items-center gap-2" title={level.label}>
      <span className={`h-1.5 overflow-hidden rounded-full bg-slate-100 ${wide ? 'w-28' : 'w-20'}`} aria-hidden>
        <span className={`block h-full rounded-full ${level.bar}`} style={{ width: `${Math.max(pct, 3)}%` }} />
      </span>
      <span className={`w-10 text-right text-[13px] font-medium tabular-nums ${level.text}`}>{pct} %</span>
    </span>
  )
}

/** Small grey facts, only the ones that are not zero. */
function Facts({ items }: { items: (string | false)[] }) {
  const shown = items.filter(Boolean) as string[]
  if (shown.length === 0) return null
  return <span className="text-[13px] text-slate-500">{shown.join(' · ')}</span>
}

/**
 * « Où j'en suis dans le chapitre ? » : one tab per subject, with the chapters of his class and the ones he added
 * himself after them. Each chapter takes his teacher's course before a course starts, so Paul builds on it without
 * asking for it.
 */
export function ProgrammePage() {
  const [programme, setProgramme] = useState<Programme | null>(null)
  const [own, setOwn] = useState<StudentChapter[]>([])
  const [error, setError] = useState(false)
  const [subject, setSubject] = useState<string | null>(null)
  const [open, setOpen] = useState<string | null>(null)
  const profile = useAuthStore((state) => state.profile)
  const focus = useSubjectStore((state) => state.subject)

  useEffect(() => {
    getProgramme()
      .then(setProgramme)
      .catch(() => setError(true))
    listStudentChapters()
      .then(setOwn)
      .catch(() => setOwn([]))
  }, [])

  // His subjects: those of the programme, those without one for his class yet, and those of the chapters he added.
  const tabs = useMemo(() => {
    if (!programme) return []
    const names = [
      ...programme.subjects.map((s) => s.name),
      ...programme.missingSubjects,
      ...own.map((c) => c.subject),
    ].filter((n) => n !== 'Autre')
    if (names.length === 0) names.push(...subjectChoices(profile?.strugglingSubjects, profile?.schoolLevel))
    // In a subject's space: that subject only.
    const unique = [...new Set(names)]
    return focus && unique.includes(focus) ? [focus] : unique
  }, [programme, own, profile, focus])

  const active = subject && tabs.includes(subject) ? subject : tabs[0] ?? null
  const chapters = programme?.subjects.find((s) => s.name === active)?.chapters ?? []
  const added = own.filter((c) => c.subject === active)

  const setDocuments = (id: string, documents: CourseDocument[]) =>
    setProgramme((p) =>
      p && {
        ...p,
        subjects: p.subjects.map((s) => ({ ...s, chapters: s.chapters.map((c) => (c.id === id ? { ...c, documents } : c)) })),
      }
    )
  const updateOwn = (id: string, change: Partial<StudentChapter>) => setOwn((all) => all.map((c) => (c.id === id ? { ...c, ...change } : c)))
  const toggle = (id: string) => setOpen(open === id ? null : id)

  const remove = async (c: StudentChapter) => {
    if (!window.confirm(`Supprimer « ${c.title} » et ses supports ?`)) return
    await deleteStudentChapter(c.id)
    setOwn((all) => all.filter((x) => x.id !== c.id))
  }

  return (
    <AppShell title={`Programme${programme?.level ? ` de ${programme.level}` : ''}`}>
      {error && <p className="rounded-lg border border-red-200 bg-red-50 px-4 py-3 text-red-700" role="alert">Impossible de charger ton programme.</p>}
      {!programme && !error && (
        <div className="space-y-2">
          <div className="mb-5 h-24 animate-pulse rounded-2xl bg-slate-100" />
          {[0, 1, 2, 3, 4].map((i) => (
            <div key={i} className="h-14 animate-pulse rounded-xl bg-slate-100" />
          ))}
        </div>
      )}

      {tabs.length > 1 && (
        <div className="mb-5 flex gap-1 overflow-x-auto border-b border-slate-200 [scrollbar-width:none]" role="tablist" aria-label="Matières">
          {tabs.map((name) => (
            <button
              key={name}
              role="tab"
              aria-selected={name === active}
              onClick={() => {
                setSubject(name)
                setOpen(null)
              }}
              className={`-mb-px whitespace-nowrap border-b-2 px-4 py-2.5 text-[15px] transition ${
                name === active ? 'border-blue-600 font-semibold text-blue-700' : 'border-transparent text-slate-600 hover:border-slate-300 hover:text-slate-900'
              }`}
            >
              {name}
            </button>
          ))}
        </div>
      )}

      {programme && active && (
        <>
          {chapters.length > 0 && (
            <SubjectSummary
              chapters={chapters}
              subject={active}
              diagnostic={`/diagnostic?matiere=${encodeURIComponent(programme.subjects.find((s) => s.name === active)!.code)}`}
            />
          )}
          <ul className="space-y-2">
            {chapters.map((c) => (
              <ChapterItem
                key={c.id}
                chapter={c}
                open={open === c.id}
                onToggle={() => toggle(c.id)}
                onDocuments={(documents) => setDocuments(c.id, documents)}
              />
            ))}
            {added.map((c, i) => (
              <OwnChapterItem
                key={c.id}
                chapter={c}
                number={chapters.length + i + 1}
                open={open === c.id}
                onToggle={() => toggle(c.id)}
                onDocuments={(documents) => updateOwn(c.id, { documents })}
                onRemove={() => remove(c)}
              />
            ))}
            {chapters.length === 0 && added.length === 0 && (
              <li className="rounded-xl border border-dashed border-slate-300 px-6 py-10 text-center">
                <span className="mx-auto flex h-11 w-11 items-center justify-center rounded-full bg-blue-50 text-blue-600">
                  <BookIcon size={20} />
                </span>
                <p className="mt-3 text-[15px] font-semibold text-slate-900">Pas encore de chapitre en {active}</p>
                <p className="mt-1 text-[14px] text-slate-600">Ajoute celui que fait ton professeur : Paul s’appuiera sur son cours.</p>
              </li>
            )}
          </ul>
          <AddChapter
            subject={active}
            onAdded={(c) => {
              setOwn((all) => [...all, c])
              setOpen(c.id)
            }}
          />
        </>
      )}
    </AppShell>
  )
}

/** The line of a chapter: number, title, what he has done in it, mastery. Click to open its notions. */
function ChapterRow({
  number,
  title,
  mastery,
  facts,
  due,
  mine,
  open,
  onToggle,
}: {
  number: number
  title: string
  mastery: number | null
  facts: (string | false)[]
  due?: number
  mine?: boolean
  open: boolean
  onToggle: () => void
}) {
  const level = levelOf(mastery)
  return (
    <button
      onClick={onToggle}
      aria-expanded={open}
      className="flex w-full items-center gap-3 px-3 py-3 text-left sm:gap-4 sm:px-4"
    >
      <span className={`flex h-9 w-9 shrink-0 items-center justify-center rounded-lg text-[14px] font-bold tabular-nums ${level.badge}`}>
        {number}
      </span>
      <span className="min-w-0 flex-1">
        <span className="flex items-center gap-2">
          <span className="truncate text-[15px] font-semibold text-slate-900">{title}</span>
          {mine && <span className="shrink-0 rounded-full bg-violet-50 px-2 py-0.5 text-[11px] font-medium text-violet-700">Ajouté par toi</span>}
        </span>
        <span className="block sm:hidden">
          <Facts items={facts} />
        </span>
      </span>
      <span className="hidden shrink-0 sm:block">
        <Facts items={facts} />
      </span>
      {!!due && (
        <span className="hidden shrink-0 items-center gap-1 rounded-full bg-orange-100 px-2 py-0.5 text-[12px] font-semibold text-orange-700 sm:flex" title={`${plural(due, 'carte')} à revoir`}>
          <CardsIcon size={12} />
          {due}
        </span>
      )}
      <span className="hidden w-36 shrink-0 justify-end sm:flex">
        <Mastery value={mastery} />
      </span>
      <ChevronRightIcon size={18} className={`shrink-0 text-slate-400 transition-transform ${open ? 'rotate-90' : ''}`} />
    </button>
  )
}

const rowClass = (open: boolean) =>
  `overflow-hidden rounded-xl border bg-white transition ${open ? 'border-blue-200 shadow-md' : 'border-slate-200 shadow-sm hover:border-slate-300 hover:shadow'}`

function ChapterItem({
  chapter: c,
  open,
  onToggle,
  onDocuments,
}: {
  chapter: ProgrammeChapter
  open: boolean
  onToggle: () => void
  onDocuments: (documents: CourseDocument[]) => void
}) {
  const documents = c.documents ?? []
  return (
    <li className={rowClass(open)}>
      <ChapterRow
        number={c.number}
        title={c.title}
        mastery={c.mastery}
        due={c.flashcardsDue}
        open={open}
        onToggle={onToggle}
        facts={[
          c.exercises > 0 && plural(c.exercises, 'exo'),
          c.flashcards > 0 && plural(c.flashcards, 'carte'),
          documents.length > 0 && plural(documents.length, 'support'),
        ]}
      />
      {open && (
        <div className="border-t border-slate-100 bg-slate-50/70 px-4 py-4">
          <div className="mb-3 sm:hidden">
            <Mastery value={c.mastery} wide />
          </div>
          <div className="flex flex-wrap gap-2">
            <Link to={`/programme/${c.id}`} className="flex items-center gap-1.5 rounded-lg bg-blue-600 px-3.5 py-2 text-[14px] font-semibold text-white shadow-sm hover:bg-blue-700">
              <BookIcon size={16} />
              Ouvrir le chapitre
            </Link>
            <Link
              to={`/diagnostic?chapitre=${c.id}`}
              className="flex items-center gap-1.5 rounded-lg border border-slate-300 bg-white px-3.5 py-2 text-[14px] font-medium text-slate-700 hover:bg-slate-50"
            >
              <SparkIcon size={16} className="text-slate-500" />
              Diagnostic du chapitre
            </Link>
          </div>
          <p className="mt-1.5 text-[13px] text-slate-500">Fiche de cours, exercices et flashcards du chapitre.</p>

          <h3 className="mb-2 mt-5 text-[12px] font-semibold uppercase tracking-wide text-slate-500">Notions</h3>
          <ul className="divide-y divide-slate-200 overflow-hidden rounded-lg border border-slate-200 bg-white">
            {c.notions.map((n) => (
              <li key={n.id} className="flex flex-wrap items-center gap-x-4 gap-y-2 px-3 py-2.5">
                <span className="min-w-0 flex-1 text-[15px] text-slate-800">{n.title}</span>
                <Mastery value={n.mastery} />
                <span className="flex items-center gap-1.5">
                  <Link
                    to={`/flashcards/${n.id}`}
                    className={`flex items-center gap-1 rounded-md px-2 py-1 text-[13px] font-medium ${
                      n.flashcardsDue ? 'bg-orange-50 text-orange-700 hover:bg-orange-100' : 'text-slate-600 hover:bg-slate-100'
                    }`}
                  >
                    <CardsIcon size={14} />
                    Cartes{n.flashcardsDue ? ` · ${n.flashcardsDue}` : ''}
                  </Link>
                  <Link to={`/cours/n/${n.id}`} className="rounded-md bg-blue-50 px-2.5 py-1 text-[13px] font-semibold text-blue-700 hover:bg-blue-100">
                    Travailler
                  </Link>
                </span>
              </li>
            ))}
          </ul>

          <div className="mt-5 border-t border-slate-200 pt-4">
            <ChapterSupports compact documents={documents} target={{ chapterId: c.id }} onChange={onDocuments} />
          </div>
        </div>
      )}
    </li>
  )
}

/** A chapter he added himself: after those of the programme, with his teacher's course under it. */
function OwnChapterItem({
  chapter: c,
  number,
  open,
  onToggle,
  onDocuments,
  onRemove,
}: {
  chapter: StudentChapter
  number: number
  open: boolean
  onToggle: () => void
  onDocuments: (documents: CourseDocument[]) => void
  onRemove: () => void
}) {
  return (
    <li className={rowClass(open)}>
      <ChapterRow
        number={number}
        title={c.title}
        mastery={null}
        mine
        open={open}
        onToggle={onToggle}
        facts={[c.documents.length > 0 && plural(c.documents.length, 'support')]}
      />
      {open && (
        <div className="border-t border-slate-100 bg-slate-50/70 px-4 py-4">
          <ChapterSupports
            compact
            documents={c.documents}
            target={{ studentChapterId: c.id }}
            onChange={onDocuments}
            before={
              <Link to={`/cours?chapitre=${c.id}`} className="rounded-lg bg-blue-600 px-3.5 py-2 text-[14px] font-semibold text-white shadow-sm hover:bg-blue-700">
                Démarrer le cours
              </Link>
            }
            after={
              <button type="button" onClick={onRemove} className="rounded-lg px-2 py-1 text-[14px] text-red-600 hover:bg-red-50">
                Supprimer le chapitre
              </button>
            }
          />
        </div>
      )}
    </li>
  )
}

/** Where he stands in the subject: overall mastery, chapters started / mastered, cards due, and the diagnostic. */
function SubjectSummary({ chapters, subject, diagnostic }: { chapters: ProgrammeChapter[]; subject: string; diagnostic: string }) {
  const started = chapters.filter((c) => c.mastery !== null)
  const mastered = chapters.filter((c) => (c.mastery ?? 0) >= 0.75).length
  // Over the whole programme: a chapter not started counts as 0.
  const overall = chapters.reduce((sum, c) => sum + (c.mastery ?? 0), 0) / chapters.length
  const pct = Math.round(overall * 100)
  const due = chapters.reduce((n, c) => n + c.flashcardsDue, 0)
  const R = 26
  const C = 2 * Math.PI * R

  return (
    <section aria-label={`Où j’en suis en ${subject}`} className="mb-5 flex flex-wrap items-center gap-5 rounded-2xl border border-slate-200 bg-white p-5 shadow-sm">
      <div className="relative h-16 w-16 shrink-0">
        <svg viewBox="0 0 64 64" className="h-16 w-16 -rotate-90" aria-hidden>
          <circle cx="32" cy="32" r={R} fill="none" strokeWidth="7" className="stroke-slate-100" />
          <circle
            cx="32"
            cy="32"
            r={R}
            fill="none"
            strokeWidth="7"
            strokeLinecap="round"
            className="stroke-blue-600 transition-all"
            strokeDasharray={`${(C * pct) / 100} ${C}`}
          />
        </svg>
        <span className="absolute inset-0 flex items-center justify-center text-[15px] font-bold tabular-nums text-slate-900">{pct}%</span>
      </div>
      <div className="min-w-0 flex-1">
        <p className="text-[17px] font-semibold text-slate-900">Ta progression en {subject}</p>
        <div className="mt-1.5 flex flex-wrap gap-x-5 gap-y-1 text-[14px] text-slate-600">
          <span>
            <strong className="font-semibold text-slate-900">{started.length}</strong>/{chapters.length} chapitres commencés
          </span>
          <span>
            <strong className="font-semibold text-emerald-700">{mastered}</strong> maîtrisé{mastered > 1 ? 's' : ''}
          </span>
          {due > 0 && (
            <Link to="/reviser" className="font-medium text-orange-700 hover:underline">
              {plural(due, 'carte')} à revoir
            </Link>
          )}
        </div>
      </div>
      <Link
        to={diagnostic}
        className="flex items-center gap-1.5 rounded-lg border border-slate-300 bg-white px-4 py-2 text-[14px] font-medium text-slate-800 shadow-sm hover:bg-slate-50"
      >
        <SparkIcon size={16} className="text-blue-600" />
        Faire le diagnostic
      </Link>
    </section>
  )
}

/** « + Ajouter un chapitre » in the subject shown: it joins the list right away. */
function AddChapter({ subject, onAdded }: { subject: string; onAdded: (chapter: StudentChapter) => void }) {
  const [editing, setEditing] = useState(false)
  const [title, setTitle] = useState('')
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<string | null>(null)

  const add = async (e: FormEvent) => {
    e.preventDefault()
    setError(null)
    setBusy(true)
    try {
      onAdded(await createStudentChapter(subject, title))
      setTitle('')
      setEditing(false)
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Le chapitre n’a pas pu être ajouté.')
    } finally {
      setBusy(false)
    }
  }

  if (!editing)
    return (
      <button
        type="button"
        onClick={() => setEditing(true)}
        className="mt-2 flex w-full items-center justify-center gap-1.5 rounded-xl border border-dashed border-slate-300 py-3 text-[15px] font-medium text-slate-600 transition hover:border-blue-400 hover:bg-blue-50/50 hover:text-blue-700"
      >
        <PlusIcon size={17} />
        Ajouter un chapitre
      </button>
    )

  return (
    <form onSubmit={add} className="mt-2 rounded-xl border border-blue-200 bg-blue-50/40 p-3" aria-label={`Ajouter un chapitre en ${subject}`}>
      <div className="flex flex-wrap gap-2">
        <input
          autoFocus
          value={title}
          maxLength={120}
          onChange={(e) => setTitle(e.target.value)}
          onKeyDown={(e) => e.key === 'Escape' && setEditing(false)}
          placeholder="Titre du chapitre"
          aria-label="Titre du chapitre"
          className="min-w-[14rem] flex-1 rounded-lg border border-slate-300 bg-white px-3 py-2 text-[15px] placeholder:text-slate-400 focus:border-blue-600 focus:outline-none focus:ring-4 focus:ring-blue-600/15"
        />
        <button
          type="submit"
          disabled={busy || !title.trim()}
          className="rounded-lg bg-blue-600 px-4 py-2 text-[15px] font-semibold text-white hover:bg-blue-700 disabled:opacity-50"
        >
          Ajouter
        </button>
        <button type="button" onClick={() => setEditing(false)} className="rounded-lg px-3 py-2 text-[15px] text-slate-600 hover:bg-slate-100">
          Annuler
        </button>
      </div>
      {error && (
        <p className="mt-2 text-[14px] text-red-700" role="alert">
          {error}
        </p>
      )}
    </form>
  )
}
