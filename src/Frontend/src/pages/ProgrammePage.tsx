import { useEffect, useState } from 'react'
import { Link } from 'react-router-dom'
import { getProgramme, Programme, ProgrammeChapter } from '../api/pages'
import { AppShell, MasteryBar } from '../components/AppShell'
import { subjectChoices } from '../components/planning/EventEditor'
import { MyChapters } from '../components/programme/MyChapters'
import { useAuthStore } from '../store/authStore'

/**
 * « Où j'en suis dans le chapitre ? » : the chapters of his class in his subjects, the mastery of each notion, and in
 * each chapter its course sheet, exercises and flashcards. Replaces Exercices, Flashcards and Progression.
 */
export function ProgrammePage() {
  const [programme, setProgramme] = useState<Programme | null>(null)
  const [error, setError] = useState(false)
  const [subject, setSubject] = useState<string | null>(null)
  const [open, setOpen] = useState<string | null>(null)
  const profile = useAuthStore((state) => state.profile)
  // His subjects first, then the others of his class.
  const mySubjects = [...subjectChoices(profile?.strugglingSubjects, profile?.schoolLevel), 'Autre']

  useEffect(() => {
    getProgramme()
      .then(setProgramme)
      .catch(() => setError(true))
  }, [])

  const active = programme?.subjects.find((s) => s.code === subject) ?? programme?.subjects[0] ?? null

  return (
    <AppShell
      title={`Programme${programme?.level ? ` de ${programme.level}` : ''}`}
      subtitle="Où tu en es dans chaque chapitre. Ouvre un chapitre pour sa fiche de cours, tes exercices et tes flashcards."
    >
      {error && <p className="rounded-lg border border-red-200 bg-red-50 px-4 py-3 text-red-700" role="alert">Impossible de charger ton programme.</p>}
      {!programme && !error && <p className="text-slate-500">Chargement…</p>}

      {programme && programme.subjects.length > 1 && (
        <div className="mb-5 flex gap-2 overflow-x-auto [scrollbar-width:none]" role="tablist" aria-label="Matières">
          {programme.subjects.map((s) => (
            <button
              key={s.code}
              role="tab"
              aria-selected={s.code === active?.code}
              onClick={() => setSubject(s.code)}
              className={`whitespace-nowrap rounded-full border px-4 py-1.5 text-[15px] ${
                s.code === active?.code ? 'border-blue-700 bg-blue-700 text-white' : 'border-slate-300 text-slate-700 hover:bg-slate-50'
              }`}
            >
              {s.name}
            </button>
          ))}
        </div>
      )}

      {active && (
        <ul className="divide-y divide-slate-200 border-y border-slate-200">
          {active.chapters.map((c) => (
            <ChapterItem key={c.id} chapter={c} open={open === c.id} onToggle={() => setOpen(open === c.id ? null : c.id)} />
          ))}
        </ul>
      )}

      {programme && programme.missingSubjects.length > 0 && (
        <p className="mt-6 rounded-lg bg-slate-50 px-4 py-3 text-[14px] leading-relaxed text-slate-600">
          {programme.missingSubjects.filter((m) => m !== 'Autre').length > 0 &&
            `${programme.missingSubjects.filter((m) => m !== 'Autre').join(', ')} : pas encore de programme détaillé pour ta classe. `}
          Paul t’aide quand même : ajoute le chapitre dans « Mes chapitres » avec le support de ton professeur.
        </p>
      )}
      {programme && programme.subjects.length === 0 && programme.missingSubjects.length === 0 && (
        <p className="text-slate-600">
          Pas encore de programme : <Link to="/parametres" className="font-semibold text-blue-700 underline">choisis ta classe et tes matières</Link>.
        </p>
      )}

      {programme && <MyChapters subjects={mySubjects} />}
    </AppShell>
  )
}

function ChapterItem({ chapter: c, open, onToggle }: { chapter: ProgrammeChapter; open: boolean; onToggle: () => void }) {
  return (
    <li>
      <button onClick={onToggle} aria-expanded={open} className="grid w-full grid-cols-[3.5rem_1fr_auto] items-center gap-2 py-3 text-left hover:bg-slate-50 sm:grid-cols-[3.5rem_1fr_9rem_10rem]">
        <span className="pl-1 text-[15px] text-slate-500">Ch. {c.number}</span>
        <span className="min-w-0 truncate text-[15px] font-medium text-slate-900">{c.title}</span>
        <span className="hidden text-[13px] text-slate-500 sm:block">
          {c.exercises} exo{c.exercises > 1 ? 's' : ''} · {c.flashcards} carte{c.flashcards > 1 ? 's' : ''}
        </span>
        <MasteryBar value={c.mastery} className="justify-end" />
      </button>
      {open && (
        <div className="mb-4 rounded-xl bg-slate-50 px-4 py-3">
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
          <Link to={`/programme/${c.id}`} className="mt-3 inline-block text-[15px] font-semibold text-blue-700 underline">
            Ouvrir le chapitre : fiche de cours, exercices, flashcards
          </Link>
        </div>
      )}
    </li>
  )
}
