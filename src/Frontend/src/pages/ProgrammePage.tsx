import { FormEvent, useEffect, useMemo, useState } from 'react'
import { Link } from 'react-router-dom'
import { CourseDocument } from '../api/courseDocuments'
import { getProgramme, Programme, ProgrammeChapter } from '../api/pages'
import { createStudentChapter, deleteStudentChapter, listStudentChapters, StudentChapter } from '../api/studentChapters'
import { AppShell, MasteryBar } from '../components/AppShell'
import { subjectChoices } from '../components/planning/EventEditor'
import { ChapterSupports } from '../components/programme/ChapterSupports'
import { useAuthStore } from '../store/authStore'

const supportsLabel = (n: number) => (n > 0 ? ` · ${n} support${n > 1 ? 's' : ''}` : '')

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
    return [...new Set(names)]
  }, [programme, own, profile])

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
      {!programme && !error && <p className="text-slate-500">Chargement…</p>}

      {tabs.length > 1 && (
        <div className="mb-5 flex gap-2 overflow-x-auto [scrollbar-width:none]" role="tablist" aria-label="Matières">
          {tabs.map((name) => (
            <button
              key={name}
              role="tab"
              aria-selected={name === active}
              onClick={() => {
                setSubject(name)
                setOpen(null)
              }}
              className={`whitespace-nowrap rounded-full border px-4 py-1.5 text-[15px] ${
                name === active ? 'border-blue-700 bg-blue-700 text-white' : 'border-slate-300 text-slate-700 hover:bg-slate-50'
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
            <div className="mb-3 flex justify-end">
              <Link
                to={`/diagnostic?matiere=${encodeURIComponent(programme.subjects.find((s) => s.name === active)!.code)}`}
                className="rounded-lg border border-slate-300 px-4 py-2 text-[15px] font-medium text-slate-800 hover:bg-slate-50"
              >
                Diagnostic de {active}
              </Link>
            </div>
          )}
          <ul className="divide-y divide-slate-200 border-y border-slate-200">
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
              <li className="py-4 text-[15px] text-slate-600">Pas encore de chapitre en {active} : ajoute celui que fait ton professeur.</li>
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
    <li>
      <button onClick={onToggle} aria-expanded={open} className="grid w-full grid-cols-[3.5rem_1fr_auto] items-center gap-2 py-3 text-left hover:bg-slate-50 sm:grid-cols-[3.5rem_1fr_11rem_10rem]">
        <span className="pl-1 text-[15px] text-slate-500">Ch. {c.number}</span>
        <span className="min-w-0 truncate text-[15px] font-medium text-slate-900">{c.title}</span>
        <span className="hidden text-[13px] text-slate-500 sm:block">
          {c.exercises} exo{c.exercises > 1 ? 's' : ''} · {c.flashcards} carte{c.flashcards > 1 ? 's' : ''}
          {supportsLabel(documents.length)}
        </span>
        <MasteryBar value={c.mastery} className="justify-end" />
      </button>
      {open && (
        <div className="mb-4 rounded-xl bg-slate-50 px-4 py-3">
          <div className="mb-3 border-b border-slate-200 pb-3">
            <ChapterSupports compact documents={documents} target={{ chapterId: c.id }} onChange={onDocuments} />
          </div>
          <ul className="space-y-2">
            {c.notions.map((n) => (
              <li key={n.id} className="flex flex-wrap items-center justify-between gap-x-4 gap-y-1">
                <span className="min-w-0 flex-1 text-[15px] text-slate-800">{n.title}</span>
                <MasteryBar value={n.mastery} />
                <span className="flex gap-3 text-[14px]">
                  <Link to={`/cours/n/${n.id}`} className="font-semibold text-blue-700 underline">Travailler</Link>
                  <Link to={`/flashcards/${n.id}`} className="text-slate-600 underline">
                    Flashcards{n.flashcardsDue ? ` (${n.flashcardsDue})` : ''}
                  </Link>
                </span>
              </li>
            ))}
          </ul>
          <div className="mt-3 flex flex-wrap gap-x-5 gap-y-1 text-[15px]">
            <Link to={`/programme/${c.id}`} className="font-semibold text-blue-700 underline">
              Ouvrir le chapitre : fiche de cours, exercices, flashcards
            </Link>
            <Link to={`/diagnostic?chapitre=${c.id}`} className="font-semibold text-blue-700 underline">
              Faire le diagnostic du chapitre
            </Link>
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
    <li>
      <button onClick={onToggle} aria-expanded={open} className="grid w-full grid-cols-[3.5rem_1fr_auto] items-center gap-2 py-3 text-left hover:bg-slate-50 sm:grid-cols-[3.5rem_1fr_11rem_10rem]">
        <span className="pl-1 text-[15px] text-slate-500">Ch. {number}</span>
        <span className="min-w-0 truncate text-[15px] font-medium text-slate-900">{c.title}</span>
        <span className="hidden text-[13px] text-slate-500 sm:block">Ajouté par toi{supportsLabel(c.documents.length)}</span>
        <MasteryBar value={null} className="justify-end" />
      </button>
      {open && (
        <div className="mb-4 rounded-xl bg-slate-50 px-4 py-3">
          <ChapterSupports
            compact
            documents={c.documents}
            target={{ studentChapterId: c.id }}
            onChange={onDocuments}
            before={
              <Link to={`/cours?chapitre=${c.id}`} className="rounded-lg bg-blue-700 px-3 py-1.5 text-[14px] font-semibold text-white hover:bg-blue-800">
                Démarrer le cours
              </Link>
            }
            after={
              <button type="button" onClick={onRemove} className="text-[14px] text-red-700 underline">
                Supprimer le chapitre
              </button>
            }
          />
        </div>
      )}
    </li>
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
      <button type="button" onClick={() => setEditing(true)} className="mt-3 text-[15px] font-semibold text-blue-700 hover:underline">
        + Ajouter un chapitre
      </button>
    )

  return (
    <form onSubmit={add} className="mt-3" aria-label={`Ajouter un chapitre en ${subject}`}>
      <div className="flex flex-wrap gap-2">
        <input
          autoFocus
          value={title}
          maxLength={120}
          onChange={(e) => setTitle(e.target.value)}
          onKeyDown={(e) => e.key === 'Escape' && setEditing(false)}
          placeholder="Titre du chapitre"
          aria-label="Titre du chapitre"
          className="min-w-[14rem] flex-1 rounded-lg border border-slate-300 px-3 py-2 text-[15px] placeholder:text-slate-400"
        />
        <button
          type="submit"
          disabled={busy || !title.trim()}
          className="rounded-lg bg-blue-700 px-4 py-2 text-[15px] font-semibold text-white hover:bg-blue-800 disabled:opacity-50"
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
