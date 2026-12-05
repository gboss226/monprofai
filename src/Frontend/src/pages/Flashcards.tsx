import { useEffect, useMemo, useRef, useState } from 'react'
import { Link, useParams } from 'react-router-dom'
import { isAxiosError } from 'axios'
import { Flashcard, FlashcardCheck, generateFlashcards, KIND_LABELS, listFlashcards, reviewFlashcard } from '../api/flashcards'
import { findNotion, getReferential } from '../api/notions'
import { FlashcardFace } from '../components/FlashcardFace'
import { FlashcardAnswer } from '../components/flashcards/FlashcardAnswer'
import { MathMarkdown } from '../components/MathMarkdown'
import { exportAnki, exportPdf } from '../flashcards/exportDeck'

const VERDICTS: Record<FlashcardCheck['verdict'], { label: string; box: string }> = {
  juste: { label: 'Juste !', box: 'border-emerald-200 bg-emerald-50 text-emerald-900' },
  presque: { label: 'Presque', box: 'border-amber-200 bg-amber-50 text-amber-900' },
  faux: { label: 'Pas encore', box: 'border-rose-200 bg-rose-50 text-rose-900' },
}

const errorMessage = (error: unknown) =>
  isAxiosError(error) && typeof error.response?.data?.message === 'string'
    ? error.response.data.message
    : 'Impossible de préparer les flashcards pour le moment. Réessaie.'

/**
 * The student's flashcards on a notion: made by the tutor, reviewed on screen (the card turns over, then "je savais"
 * or "à revoir" moves it in its Leitner box), downloaded as a printable PDF or exported to Anki.
 */
export function Flashcards() {
  const { notionId = '' } = useParams<{ notionId: string }>()
  const [title, setTitle] = useState<string | null>(null)
  const [cards, setCards] = useState<Flashcard[] | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [generating, setGenerating] = useState(false)
  const [exporting, setExporting] = useState(false)

  // Review session: the queue of cards to go through, the one shown, and whether it is turned over.
  const [queue, setQueue] = useState<Flashcard[] | null>(null)
  const [flipped, setFlipped] = useState(false)
  const [knownCount, setKnownCount] = useState(0)
  // Paul's verdict on the answer he gave for the card shown, if he gave one.
  const [check, setCheck] = useState<FlashcardCheck | null>(null)

  const faceRefs = useRef<Map<string, { front: HTMLDivElement | null; back: HTMLDivElement | null }>>(new Map())

  useEffect(() => {
    getReferential()
      .then((subjects) => setTitle(findNotion(subjects, notionId)?.notion.title ?? 'Notion'))
      .catch(() => setTitle('Notion'))
    listFlashcards(notionId)
      .then(setCards)
      .catch(() => setError('Impossible de charger tes flashcards. Recharge la page.'))
  }, [notionId])

  const due = useMemo(() => (cards ?? []).filter((c) => new Date(c.dueAt) <= new Date()), [cards])
  const nextDue = useMemo(
    () => (cards ?? []).map((c) => new Date(c.dueAt)).sort((a, b) => a.getTime() - b.getTime())[0],
    [cards]
  )

  const generate = async (regenerate = false) => {
    setGenerating(true)
    setError(null)
    try {
      const deck = await generateFlashcards(notionId, regenerate)
      setCards(deck)
      setQueue(null)
    } catch (e) {
      setError(errorMessage(e))
    } finally {
      setGenerating(false)
    }
  }

  const startReview = (all: boolean) => {
    setQueue(all ? [...(cards ?? [])] : [...due])
    setFlipped(false)
    setCheck(null)
    setKnownCount(0)
  }

  const answer = async (known: boolean) => {
    if (!queue?.length) return
    const [card, ...rest] = queue
    setFlipped(false)
    setCheck(null)
    // A card he did not know comes back at the end of this session.
    setQueue(known ? rest : [...rest, card])
    if (known) setKnownCount((n) => n + 1)
    try {
      const updated = await reviewFlashcard(card.id, known)
      setCards((all) => all?.map((c) => (c.id === updated.id ? updated : c)) ?? all)
    } catch {
      // The review is only lost for the Leitner box; the session goes on.
    }
  }

  const downloadPdf = async () => {
    if (!cards?.length) return
    setExporting(true)
    try {
      const faces = cards.map((c) => faceRefs.current.get(c.id)!).filter((f) => f.front && f.back) as {
        front: HTMLDivElement
        back: HTMLDivElement
      }[]
      await exportPdf(faces, title ?? 'Flashcards')
    } catch {
      setError('Le PDF n’a pas pu être créé. Réessaie.')
    } finally {
      setExporting(false)
    }
  }

  const current = queue?.[0]

  return (
    <div className="min-h-screen bg-slate-50">
      <header className="bg-gradient-to-r from-violet-700 to-indigo-700 text-white shadow">
        <div className="max-w-4xl mx-auto px-4 py-3 flex items-center gap-3">
          <Link to="/carte" className="text-violet-100 hover:text-white p-2 -ml-2 rounded" aria-label="Retour à la carte des notions">
            ←
          </Link>
          <div className="min-w-0 flex-1">
            <p className="text-[11px] uppercase tracking-wider text-violet-200">Flashcards</p>
            <h1 className="font-semibold truncate">{title ?? '…'}</h1>
          </div>
          <Link to={`/cours/n/${notionId}`} className="hidden sm:inline text-sm text-violet-100 hover:text-white">
            Prendre un cours →
          </Link>
        </div>
      </header>

      <main className="max-w-4xl mx-auto px-4 py-6 space-y-6">
        {error && <div className="bg-red-50 border border-red-200 text-red-700 px-4 py-3 rounded">{error}</div>}
        {!cards && !error && <p className="text-gray-500">Chargement…</p>}

        {cards && cards.length === 0 && (
          <section className="rounded-2xl bg-white border border-slate-200 shadow-sm px-6 py-8 text-center">
            <p className="text-4xl mb-2" aria-hidden>
              🃏
            </p>
            <h2 className="text-xl font-semibold text-slate-900">Tes flashcards sur cette notion</h2>
            <p className="mt-1 text-slate-600 max-w-md mx-auto">
              Ton prof prépare 8 à 12 cartes : définitions, formules, méthode, exemples et pièges classiques, adaptées à
              ta classe et à tes erreurs.
            </p>
            <button
              onClick={() => generate()}
              disabled={generating}
              className="mt-4 rounded-full bg-violet-600 px-6 py-2.5 font-semibold text-white hover:bg-violet-700 disabled:opacity-60"
            >
              {generating ? 'Ton prof prépare tes cartes…' : 'Créer mes flashcards'}
            </button>
          </section>
        )}

        {cards && cards.length > 0 && (
          <>
            {/* Review */}
            <section className="rounded-2xl bg-white border border-slate-200 shadow-sm px-4 py-5 sm:px-6" aria-label="Réviser">
              {current ? (
                <div className="space-y-4">
                  <div className="flex items-center justify-between text-sm text-slate-600">
                    <span>
                      Carte {knownCount + 1} · encore {queue!.length} à voir
                    </span>
                    <button onClick={() => setQueue(null)} className="text-slate-500 hover:text-slate-800">
                      Arrêter
                    </button>
                  </div>
                  <button
                    onClick={() => setFlipped((f) => !f)}
                    className="flip-card block w-full max-w-xl mx-auto aspect-[3/2]"
                    aria-label={flipped ? 'Voir la question' : 'Voir la réponse'}
                  >
                    <div className={`flip-inner relative h-full w-full ${flipped ? 'flipped' : ''}`}>
                      <FlashcardFace card={current} side="front" className="flip-face absolute inset-0" />
                      <FlashcardFace card={current} side="back" className="flip-face flip-back absolute inset-0" />
                    </div>
                  </button>
                  {flipped ? (
                    <div className="space-y-3">
                      {check && (
                        <div className={`mx-auto max-w-xl rounded-xl border px-4 py-3 ${VERDICTS[check.verdict].box}`} role="status">
                          <p className="font-semibold">{VERDICTS[check.verdict].label}</p>
                          <div className="text-[15px]">
                            <MathMarkdown content={check.feedback} />
                          </div>
                        </div>
                      )}
                      <div className="flex justify-center gap-3">
                        <button
                          onClick={() => answer(false)}
                          className={`rounded-full border border-rose-300 bg-rose-50 px-5 py-2 font-medium text-rose-800 hover:bg-rose-100 ${
                            check && check.verdict !== 'juste' ? 'ring-2 ring-rose-400 ring-offset-2' : ''
                          }`}
                        >
                          À revoir
                        </button>
                        <button
                          onClick={() => answer(true)}
                          className={`rounded-full bg-emerald-600 px-5 py-2 font-semibold text-white hover:bg-emerald-700 ${
                            check?.verdict === 'juste' ? 'ring-2 ring-emerald-400 ring-offset-2' : ''
                          }`}
                        >
                          Je savais ✓
                        </button>
                      </div>
                    </div>
                  ) : (
                    <div className="space-y-2">
                      <FlashcardAnswer
                        key={current.id}
                        cardId={current.id}
                        onChecked={(result) => {
                          setCheck(result)
                          setFlipped(true)
                        }}
                      />
                      <p className="text-center text-sm text-slate-500">Ou réponds dans ta tête, puis touche la carte pour la retourner.</p>
                    </div>
                  )}
                </div>
              ) : (
                <div className="flex flex-wrap items-center gap-4">
                  <div className="flex-1 min-w-[200px]">
                    <h2 className="text-lg font-semibold text-slate-900">
                      {queue ? 'Bravo, séance terminée !' : due.length > 0 ? `${due.length} carte${due.length > 1 ? 's' : ''} à réviser` : 'Tout est révisé ✨'}
                    </h2>
                    <p className="text-sm text-slate-600">
                      {queue
                        ? `${knownCount} carte${knownCount > 1 ? 's' : ''} sue${knownCount > 1 ? 's' : ''}. Les cartes sues reviennent plus tard, les autres demain.`
                        : due.length === 0 && nextDue
                          ? `Prochaine carte à revoir le ${nextDue.toLocaleDateString('fr-FR', { weekday: 'long', day: 'numeric', month: 'long' })}.`
                          : 'Les cartes que tu sais reviennent de plus en plus tard (1, 3, 7 puis 14 jours).'}
                    </p>
                  </div>
                  {due.length > 0 && (
                    <button onClick={() => startReview(false)} className="rounded-full bg-violet-600 px-5 py-2 font-semibold text-white hover:bg-violet-700">
                      Réviser
                    </button>
                  )}
                  <button onClick={() => startReview(true)} className="rounded-full border border-slate-300 px-5 py-2 font-medium text-slate-800 hover:bg-slate-50">
                    Tout le paquet
                  </button>
                </div>
              )}
            </section>

            {/* Download */}
            <section className="flex flex-wrap items-center gap-2">
              <button
                onClick={downloadPdf}
                disabled={exporting}
                className="rounded-full bg-slate-900 px-4 py-2 text-sm font-semibold text-white hover:bg-slate-800 disabled:opacity-60"
              >
                {exporting ? 'Création du PDF…' : '⬇ Télécharger en PDF'}
              </button>
              <button
                onClick={() => exportAnki(cards, title ?? 'Flashcards')}
                className="rounded-full border border-slate-300 bg-white px-4 py-2 text-sm font-medium text-slate-800 hover:bg-slate-50"
                title="Fichier texte à importer dans Anki (Fichier → Importer)"
              >
                Exporter pour Anki
              </button>
              <button
                onClick={() => generate(true)}
                disabled={generating}
                className="ml-auto rounded-full px-4 py-2 text-sm text-slate-600 hover:text-slate-900 disabled:opacity-60"
              >
                {generating ? 'Nouvelles cartes en préparation…' : '↻ Refaire les cartes'}
              </button>
            </section>
            <p className="-mt-4 text-xs text-slate-500">
              Le PDF tient 8 cartes par page A4 : une page de questions, puis les réponses, à imprimer en recto verso et à découper.
            </p>

            {/* The whole deck: these faces are also the ones captured for the PDF. */}
            <section aria-label="Toutes les cartes">
              <h2 className="text-sm font-semibold uppercase tracking-wide text-slate-500 mb-3">Toutes les cartes ({cards.length})</h2>
              <ul className="grid gap-4 sm:grid-cols-2">
                {cards.map((card, i) => (
                  <li key={card.id} className="space-y-2">
                    <div className="flex items-center gap-2 text-xs text-slate-500">
                      <span>{KIND_LABELS[card.kind]}</span>
                      <span aria-label={`Boîte ${card.box} sur 5`} title={`Boîte ${card.box} sur 5`}>
                        {'●'.repeat(card.box)}
                        <span className="text-slate-300">{'●'.repeat(5 - card.box)}</span>
                      </span>
                    </div>
                    <FlashcardFace
                      ref={(el) => faceRefs.current.set(card.id, { ...faceRefs.current.get(card.id), front: el, back: faceRefs.current.get(card.id)?.back ?? null })}
                      card={card}
                      side="front"
                      number={i + 1}
                      total={cards.length}
                      style={{ width: 600, maxWidth: '100%', aspectRatio: '3 / 2' }}
                    />
                    <FlashcardFace
                      ref={(el) => faceRefs.current.set(card.id, { ...faceRefs.current.get(card.id), back: el, front: faceRefs.current.get(card.id)?.front ?? null })}
                      card={card}
                      side="back"
                      number={i + 1}
                      total={cards.length}
                      style={{ width: 600, maxWidth: '100%', aspectRatio: '3 / 2' }}
                    />
                  </li>
                ))}
              </ul>
            </section>
          </>
        )}
      </main>
    </div>
  )
}
