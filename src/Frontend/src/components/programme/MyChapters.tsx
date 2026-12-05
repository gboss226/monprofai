import { FormEvent, useEffect, useState } from 'react'
import { Link } from 'react-router-dom'
import { createStudentChapter, deleteStudentChapter, listStudentChapters, StudentChapter } from '../../api/studentChapters'
import { ChapterSupports } from './ChapterSupports'

const field = 'rounded-lg border border-slate-300 px-3 py-2 text-[15px]'

/**
 * « Mes chapitres » : the chapters the student writes in himself (the one his teacher is doing, outside the programme
 * or named his way), with his teacher's course under each. « Travailler avec Paul » starts a course built on it.
 */
export function MyChapters({ subjects }: { subjects: string[] }) {
  const [chapters, setChapters] = useState<StudentChapter[] | null>(null)
  const [subject, setSubject] = useState(subjects[0] ?? '')
  const [title, setTitle] = useState('')
  const [error, setError] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)
  const [open, setOpen] = useState<string | null>(null)

  useEffect(() => {
    listStudentChapters()
      .then(setChapters)
      .catch(() => setChapters([]))
  }, [])

  useEffect(() => {
    if (!subject && subjects[0]) setSubject(subjects[0])
  }, [subjects, subject])

  const add = async (e: FormEvent) => {
    e.preventDefault()
    setError(null)
    setBusy(true)
    try {
      const chapter = await createStudentChapter(subject, title)
      setChapters((all) => [...(all ?? []), chapter])
      setTitle('')
      setOpen(chapter.id)
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Le chapitre n’a pas pu être ajouté.')
    } finally {
      setBusy(false)
    }
  }

  const remove = async (c: StudentChapter) => {
    if (!window.confirm(`Supprimer « ${c.title} » et ses supports ?`)) return
    await deleteStudentChapter(c.id)
    setChapters((all) => (all ?? []).filter((x) => x.id !== c.id))
  }

  const update = (id: string, change: Partial<StudentChapter>) =>
    setChapters((all) => (all ?? []).map((c) => (c.id === id ? { ...c, ...change } : c)))

  return (
    <section aria-labelledby="my-chapters-title" className="mt-10">
      <h2 id="my-chapters-title" className="text-[18px] font-semibold text-slate-900">
        Mes chapitres
      </h2>
      <p className="mt-1 text-[14px] text-slate-600">
        Le chapitre que fait ton professeur n’est pas dans la liste, ou il l’appelle autrement ? Ajoute-le avec ses supports de cours : Paul
        construira le cours dessus.
      </p>

      <form onSubmit={add} className="mt-3 flex flex-wrap items-end gap-2" aria-label="Ajouter un chapitre">
        <label className="text-[14px] text-slate-700">
          <span className="block">Matière</span>
          <select value={subject} onChange={(e) => setSubject(e.target.value)} className={`${field} mt-1`}>
            {subjects.map((s) => (
              <option key={s}>{s}</option>
            ))}
          </select>
        </label>
        <label className="min-w-[14rem] flex-1 text-[14px] text-slate-700">
          <span className="block">Titre du chapitre</span>
          <input
            value={title}
            maxLength={120}
            onChange={(e) => setTitle(e.target.value)}
            placeholder="La Révolution française, les fonctions affines…"
            className={`${field} mt-1 w-full placeholder:text-slate-400`}
          />
        </label>
        <button
          type="submit"
          disabled={busy || !title.trim() || !subject}
          className="rounded-lg bg-blue-700 px-4 py-2 text-[15px] font-semibold text-white hover:bg-blue-800 disabled:opacity-50"
        >
          Ajouter
        </button>
      </form>
      {error && (
        <p className="mt-2 text-[14px] text-red-700" role="alert">
          {error}
        </p>
      )}

      {chapters && chapters.length > 0 && (
        <ul className="mt-4 divide-y divide-slate-200 border-y border-slate-200">
          {chapters.map((c) => (
            <li key={c.id}>
              <button
                onClick={() => setOpen(open === c.id ? null : c.id)}
                aria-expanded={open === c.id}
                className="grid w-full grid-cols-[1fr_auto] items-center gap-3 py-3 text-left hover:bg-slate-50"
              >
                <span className="min-w-0">
                  <span className="block truncate text-[15px] font-medium text-slate-900">{c.title}</span>
                  <span className="text-[13px] text-slate-500">{c.subject}</span>
                </span>
                <span className="text-[13px] text-slate-500">
                  {c.documents.length} support{c.documents.length > 1 ? 's' : ''}
                </span>
              </button>
              {open === c.id && (
                <div className="mb-4 rounded-xl bg-slate-50 px-4 py-3">
                  <ChapterSupports
                    documents={c.documents}
                    target={{ studentChapterId: c.id }}
                    onChange={(documents) => update(c.id, { documents })}
                  />
                  <div className="mt-3 flex flex-wrap items-center gap-4">
                    <Link
                      to={`/cours?chapitre=${c.id}`}
                      className="rounded-lg bg-blue-700 px-4 py-2 text-[15px] font-semibold text-white hover:bg-blue-800"
                    >
                      Travailler ce chapitre avec Paul
                    </Link>
                    <button type="button" onClick={() => remove(c)} className="text-[14px] text-red-700 underline">
                      Supprimer le chapitre
                    </button>
                  </div>
                </div>
              )}
            </li>
          ))}
        </ul>
      )}
    </section>
  )
}
