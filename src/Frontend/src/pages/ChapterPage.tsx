import { useEffect, useState } from 'react'
import { Link, useParams } from 'react-router-dom'
import { documentLabel } from '../api/courseDocuments'
import { KIND_LABELS } from '../api/flashcards'
import { ChapterDetail, getChapter, writeChapterSheet } from '../api/pages'
import { AppShell, MasteryBar } from '../components/AppShell'
import { MathMarkdown } from '../components/MathMarkdown'

type Tab = 'fiche' | 'exercices' | 'flashcards'

/** One chapter: its notions and their mastery, the course sheet, the exercises he did and his flashcards. */
export function ChapterPage() {
  const { chapterId = '' } = useParams()
  const [detail, setDetail] = useState<ChapterDetail | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [tab, setTab] = useState<Tab>('fiche')
  const [writing, setWriting] = useState(false)
  const [sheetError, setSheetError] = useState<string | null>(null)

  useEffect(() => {
    setDetail(null)
    getChapter(chapterId)
      .then(setDetail)
      .catch(() => setError('Ce chapitre est introuvable.'))
  }, [chapterId])

  const write = async (rewrite = false) => {
    setSheetError(null)
    setWriting(true)
    try {
      const sheet = await writeChapterSheet(chapterId, rewrite)
      setDetail((d) => (d ? { ...d, sheet, chapter: { ...d.chapter, hasSheet: true } } : d))
    } catch (e) {
      setSheetError(e instanceof Error ? e.message : 'La fiche n’a pas pu être écrite.')
    } finally {
      setWriting(false)
    }
  }

  const c = detail?.chapter
  const tabs: { id: Tab; label: string }[] = [
    { id: 'fiche', label: 'Fiche de cours' },
    { id: 'exercices', label: `Exercices${detail ? ` (${detail.exercises.length})` : ''}` },
    { id: 'flashcards', label: `Flashcards${detail ? ` (${detail.flashcards.length})` : ''}` },
  ]
  const firstNotion = c?.notions.find((n) => n.mastery === null || n.mastery < 0.75) ?? c?.notions[0]

  return (
    <AppShell
      title={c ? `Ch. ${c.number} · ${c.title}` : error ? 'Chapitre' : '…'}
      subtitle={detail ? `${detail.subject} · ${detail.level}` : undefined}
      actions={
        firstNotion && (
          <Link to={`/cours/n/${firstNotion.id}`} className="rounded-lg bg-blue-700 px-4 py-2.5 text-[15px] font-semibold text-white hover:bg-blue-800">
            Travailler ce chapitre avec Paul
          </Link>
        )
      }
    >
      <Link to="/programme" className="mb-4 inline-block text-[14px] text-slate-600 underline">← Programme</Link>
      {error && <p className="rounded-lg border border-red-200 bg-red-50 px-4 py-3 text-red-700" role="alert">{error}</p>}
      {!detail && !error && <p className="text-slate-500">Chargement…</p>}

      {detail && c && (
        <div className="grid gap-8 lg:grid-cols-[minmax(0,1.6fr)_minmax(0,1fr)]">
          <div className="min-w-0">
            <div className="mb-4 flex gap-1 border-b border-slate-200" role="tablist">
              {tabs.map((t) => (
                <button
                  key={t.id}
                  role="tab"
                  aria-selected={tab === t.id}
                  onClick={() => setTab(t.id)}
                  className={`-mb-px border-b-2 px-3 py-2 text-[15px] ${tab === t.id ? 'border-blue-700 font-semibold text-blue-700' : 'border-transparent text-slate-600 hover:text-slate-900'}`}
                >
                  {t.label}
                </button>
              ))}
            </div>

            {tab === 'fiche' && (
              <section aria-label="Fiche de cours">
                {detail.sheet ? (
                  <>
                    <article className="chapter-sheet rounded-xl border border-slate-200 bg-white px-5 py-4 text-[15px] leading-relaxed text-slate-800">
                      <MathMarkdown content={detail.sheet} />
                    </article>
                    <div className="mt-3 flex gap-4 text-[14px]">
                      <button onClick={() => window.print()} className="text-slate-600 underline">Imprimer</button>
                      <button onClick={() => write(true)} disabled={writing} className="text-slate-600 underline disabled:opacity-50">
                        {writing ? 'Paul réécrit la fiche…' : 'Réécrire la fiche'}
                      </button>
                    </div>
                  </>
                ) : (
                  <div className="rounded-xl border border-dashed border-slate-300 px-5 py-8 text-center">
                    <p className="text-[15px] text-slate-700">La fiche de ce chapitre n’est pas encore écrite.</p>
                    <button onClick={() => write()} disabled={writing} className="mt-3 rounded-lg bg-blue-700 px-4 py-2 text-[15px] font-semibold text-white hover:bg-blue-800 disabled:opacity-60">
                      {writing ? 'Paul écrit la fiche…' : 'Demander la fiche à Paul'}
                    </button>
                  </div>
                )}
                {sheetError && <p className="mt-2 text-[14px] text-red-700" role="alert">{sheetError}</p>}
              </section>
            )}

            {tab === 'exercices' && (
              <section aria-label="Exercices">
                {detail.exercises.length === 0 ? (
                  <p className="text-[15px] text-slate-600">Pas encore d’exercice sur ce chapitre. Lance un cours avec Paul ou une série dans Réviser.</p>
                ) : (
                  <ul className="divide-y divide-slate-200 border-y border-slate-200">
                    {detail.exercises.map((e) => (
                      <li key={e.id} className="py-3">
                        <div className="flex items-baseline justify-between gap-3">
                          <span className="text-[13px] text-slate-500">{e.notionTitle} · {new Date(e.createdAt).toLocaleDateString('fr-FR')}</span>
                          <span className={`text-[13px] font-semibold ${e.succeeded ? 'text-emerald-700' : e.done ? 'text-amber-700' : 'text-slate-500'}`}>
                            {e.succeeded ? 'Réussi' : e.done ? 'Raté' : 'En cours'}
                            {e.hintsUsed ? ` · ${e.hintsUsed} indice${e.hintsUsed > 1 ? 's' : ''}` : ''}
                          </span>
                        </div>
                        <div className="mt-1 line-clamp-3 text-[15px] text-slate-800">
                          <MathMarkdown content={e.statement} />
                        </div>
                        <Link to={e.conversationId ? `/cours/c/${e.conversationId}` : `/exercises/${e.id}`} className="text-[14px] text-blue-700 underline">
                          {e.conversationId ? 'Revoir la séance' : 'Ouvrir l’exercice'}
                        </Link>
                      </li>
                    ))}
                  </ul>
                )}
              </section>
            )}

            {tab === 'flashcards' && (
              <section aria-label="Flashcards">
                {detail.flashcards.length === 0 ? (
                  <p className="text-[15px] text-slate-600">Pas encore de flashcards : ouvre une notion pour que Paul les prépare.</p>
                ) : (
                  <ul className="grid gap-3 sm:grid-cols-2">
                    {detail.flashcards.map((f) => (
                      <li key={f.id} className="rounded-xl border border-slate-200 bg-white px-4 py-3">
                        <p className="text-[12px] uppercase tracking-wide text-slate-500">{KIND_LABELS[f.kind]} · {f.notionTitle}</p>
                        <div className="mt-1 text-[15px] font-medium text-slate-900"><MathMarkdown content={f.front} /></div>
                        <div className="mt-1 text-[14px] text-slate-600"><MathMarkdown content={f.back} /></div>
                      </li>
                    ))}
                  </ul>
                )}
              </section>
            )}
          </div>

          <aside className="space-y-6">
            <section aria-labelledby="notions-title">
              <h2 id="notions-title" className="mb-2 text-[17px] font-semibold text-slate-900">Notions</h2>
              <ul className="divide-y divide-slate-200 border-y border-slate-200">
                {c.notions.map((n) => (
                  <li key={n.id} className="py-2.5">
                    <div className="flex items-center justify-between gap-3">
                      <span className="text-[15px] text-slate-800">{n.title}</span>
                      <MasteryBar value={n.mastery} />
                    </div>
                    <div className="mt-1 flex gap-3 text-[13px]">
                      <Link to={`/cours/n/${n.id}`} className="text-blue-700 underline">Travailler</Link>
                      <Link to={`/flashcards/${n.id}`} className="text-slate-600 underline">
                        Flashcards{n.flashcardsDue ? ` · ${n.flashcardsDue} à revoir` : ''}
                      </Link>
                    </div>
                  </li>
                ))}
              </ul>
            </section>
            {detail.documents.length > 0 && (
              <section aria-labelledby="docs-title">
                <h2 id="docs-title" className="mb-2 text-[17px] font-semibold text-slate-900">Cours de ton professeur</h2>
                <ul className="space-y-1 text-[14px] text-slate-700">
                  {detail.documents.map((d) => (
                    <li key={d.id}>📄 {documentLabel(d)}</li>
                  ))}
                </ul>
              </section>
            )}
          </aside>
        </div>
      )}
    </AppShell>
  )
}
