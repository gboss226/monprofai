import { useCallback, useEffect, useMemo, useRef, useState } from 'react'
import { useParams } from 'react-router-dom'
import { isAxiosError } from 'axios'
import { Flashcard, generateFlashcards, KIND_LABELS, listFlashcards, reviewFlashcard } from '../api/flashcards'
import { findNotion, getReferential } from '../api/notions'
import { FlashcardFace } from '../components/FlashcardFace'
import { ReviewScreen } from '../components/flashcards/ReviewScreen'
import { exportPdf } from '../flashcards/exportDeck'
import { AppShell } from '../components/AppShell'
import { CardsIcon, DownloadIcon, RefreshIcon } from '../components/icons'
import { BackLink, Button, ButtonLink, Card, Skeleton } from '../components/ui'

/** The timer chosen for the review, kept from one visit to the next. */
const TIMERS = [null, 10, 20, 30] as const
const TIMER_KEY = 'flashcards.timer'
const savedTimer = (): number | null => {
  const value = Number(localStorage.getItem(TIMER_KEY))
  return TIMERS.includes(value as 10 | 20 | 30) ? value : null
}

const errorMessage = (error: unknown) =>
  isAxiosError(error) && typeof error.response?.data?.message === 'string'
    ? error.response.data.message
    : 'Impossible de préparer les flashcards pour le moment. Réessaie.'

/**
 * The student's flashcards on a notion: made by the tutor, reviewed on screen (the card turns over, then "je savais"
 * or "à revoir" moves it in its Leitner box) and downloaded as a printable PDF.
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
  const [reviewTotal, setReviewTotal] = useState(0)
  const [reviewLabel, setReviewLabel] = useState('Révision du jour')
  // Seconds per card before it turns over by itself, or none; and a count of cards shown, so each starts afresh.
  const [timer, setTimer] = useState<number | null>(savedTimer)
  const [turn, setTurn] = useState(0)
  const chooseTimer = (value: number | null) => {
    setTimer(value)
    if (value) localStorage.setItem(TIMER_KEY, String(value))
    else localStorage.removeItem(TIMER_KEY)
  }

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
    const deck = all ? [...(cards ?? [])] : [...due]
    setQueue(deck)
    setReviewTotal(deck.length)
    setReviewLabel(all ? 'Tout le paquet' : 'Révision du jour')
    setFlipped(false)
    setTurn((t) => t + 1)
    setKnownCount(0)
  }

  const answer = async (known: boolean) => {
    if (!queue?.length) return
    const [card, ...rest] = queue
    setFlipped(false)
    setTurn((t) => t + 1)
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
  const flip = useCallback(() => setFlipped(true), [])
  const stop = useCallback(() => setQueue(null), [])

  return (
    <AppShell
      title={title ?? 'Flashcards'}
      subtitle="Flashcards"
      actions={
        <ButtonLink to={`/cours/n/${notionId}`} variant="secondary">
          Prendre un cours
        </ButtonLink>
      }
    >
      {current && (
        <ReviewScreen
          key={turn}
          label={reviewLabel}
          card={current}
          position={Math.min(knownCount + 1, reviewTotal)}
          total={reviewTotal}
          flipped={flipped}
          timer={timer}
          onFlip={flip}
          onAnswer={answer}
          onClose={stop}
        />
      )}
      <BackLink to="/reviser">Réviser</BackLink>

      <div className="max-w-4xl space-y-6">
        {error && (
          <p role="alert" className="rounded-xl border border-red-200 bg-red-50 px-4 py-3 text-body text-red-700">
            {error}
          </p>
        )}
        {!cards && !error && (
          <>
            <Skeleton className="h-24 rounded-2xl" />
            <div className="grid gap-4 sm:grid-cols-2">
              <Skeleton className="h-44" />
              <Skeleton className="h-44" />
            </div>
          </>
        )}

        {cards && cards.length === 0 && (
          <Card className="px-6 py-8 text-center">
            <span className="mx-auto mb-3 grid h-12 w-12 place-items-center rounded-xl bg-blue-50 text-blue-600">
              <CardsIcon size={24} />
            </span>
            <h2 className="text-xl font-semibold text-slate-900">Tes flashcards sur cette notion</h2>
            <p className="mx-auto mt-1 max-w-md text-body text-slate-600">
              Paul prépare 8 à 12 cartes adaptées à ta classe : définitions, formules, méthodes et pièges.
            </p>
            <Button onClick={() => generate()} disabled={generating} size="lg" className="mt-4">
              {generating ? 'Paul prépare tes cartes…' : 'Créer mes flashcards'}
            </Button>
          </Card>
        )}

        {cards && cards.length > 0 && (
          <>
            {/* Review */}
            <Card className="px-4 py-5 sm:px-6" aria-label="Réviser">
              {current ? (
                <p className="text-sm text-slate-500">Révision en cours…</p>
              ) : (
                <div className="flex flex-wrap items-center gap-3">
                  <div className="min-w-[200px] flex-1">
                    <h2 className="text-lg font-semibold text-slate-900">
                      {queue ? 'Bravo, séance terminée !' : due.length > 0 ? `${due.length} carte${due.length > 1 ? 's' : ''} à réviser` : 'Tout est révisé'}
                    </h2>
                    {(queue || (due.length === 0 && nextDue)) && (
                      <p className="text-sm text-slate-600">
                        {queue
                          ? `${knownCount} carte${knownCount > 1 ? 's' : ''} sue${knownCount > 1 ? 's' : ''}. Les autres reviennent demain.`
                          : `Prochaine carte le ${nextDue!.toLocaleDateString('fr-FR', { weekday: 'long', day: 'numeric', month: 'long' })}.`}
                      </p>
                    )}
                  </div>
                  {due.length > 0 && <Button onClick={() => startReview(false)}>Réviser</Button>}
                  <Button variant="secondary" onClick={() => startReview(true)}>
                    Tout le paquet
                  </Button>
                  <div className="flex w-full items-center gap-2 border-t border-slate-100 pt-3 text-sm text-slate-600">
                    <span id="timer-label">Chrono</span>
                    <div role="radiogroup" aria-labelledby="timer-label" className="inline-flex rounded-lg bg-slate-100 p-0.5">
                      {TIMERS.map((value) => (
                        <button
                          key={value ?? 0}
                          role="radio"
                          aria-checked={timer === value}
                          onClick={() => chooseTimer(value)}
                          className={`rounded-md px-3 py-1 font-medium ${timer === value ? 'bg-white text-blue-700 shadow-sm' : 'text-slate-600 hover:text-slate-900'}`}
                        >
                          {value ? `${value} s` : 'Sans'}
                        </button>
                      ))}
                    </div>
                  </div>
                </div>
              )}
            </Card>

            {/* Download */}
            <section className="flex flex-wrap items-center gap-2">
              <Button variant="secondary" size="sm" onClick={downloadPdf} disabled={exporting}>
                <DownloadIcon size={16} />
                {exporting ? 'Création du PDF…' : 'Télécharger en PDF'}
              </Button>
              <Button variant="ghost" size="sm" onClick={() => generate(true)} disabled={generating} className="ml-auto font-medium">
                <RefreshIcon size={16} />
                {generating ? 'Nouvelles cartes en préparation…' : 'Refaire les cartes'}
              </Button>
            </section>

            {/* The whole deck: these faces are also the ones captured for the PDF. */}
            <section aria-label="Toutes les cartes">
              <h2 className="mb-3 text-xs font-semibold uppercase tracking-wider text-slate-500">Toutes les cartes ({cards.length})</h2>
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
      </div>
    </AppShell>
  )
}
