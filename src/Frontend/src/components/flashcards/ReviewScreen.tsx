import { useEffect, useState } from 'react'
import { Flashcard, KIND_LABELS } from '../../api/flashcards'
import { KIND_COLORS } from '../FlashcardFace'
import { MathMarkdown } from '../MathMarkdown'

/** Typing in a field or on a button: Space belongs to it. */
const typing = (target: EventTarget | null) =>
  target instanceof HTMLElement && (target.isContentEditable || ['INPUT', 'TEXTAREA', 'SELECT', 'BUTTON'].includes(target.tagName))

/**
 * The review, full screen: the progress at the top, the card and « Voir la réponse » (Space). With a timer, the card
 * turns over by itself when the time is up. Once turned over: « À revoir » or « Je savais ».
 * Mounted again for each card, so the timer starts over.
 */
export function ReviewScreen({
  label,
  card,
  position,
  total,
  flipped,
  timer,
  onFlip,
  onAnswer,
  onClose,
}: {
  label: string
  card: Flashcard
  position: number
  total: number
  flipped: boolean
  /** Seconds to answer before the card turns over, or null for no timer. */
  timer: number | null
  onFlip: () => void
  onAnswer: (known: boolean) => void
  onClose: () => void
}) {
  useEffect(() => {
    const onKey = (e: KeyboardEvent) => {
      if (e.key === 'Escape') onClose()
      else if (e.key === ' ' && !flipped && !typing(e.target)) {
        e.preventDefault()
        onFlip()
      }
    }
    window.addEventListener('keydown', onKey)
    return () => window.removeEventListener('keydown', onKey)
  }, [flipped, onFlip, onClose])

  const [left, setLeft] = useState(timer ?? 0)
  useEffect(() => {
    if (!timer || flipped) return
    if (left <= 0) {
      onFlip()
      return
    }
    const id = window.setTimeout(() => setLeft((s) => s - 1), 1000)
    return () => window.clearTimeout(id)
  }, [timer, flipped, left, onFlip])

  const color = KIND_COLORS[card.kind]
  return (
    <div className="fixed inset-0 z-40 overflow-y-auto bg-slate-50" role="dialog" aria-modal="true" aria-label={`${label} · ${card.notionTitle}`}>
      <header className="sticky top-0 z-10 border-b border-slate-200 bg-white">
        <div className="mx-auto flex max-w-3xl items-center gap-4 px-4 py-3">
          <button onClick={onClose} aria-label="Arrêter la révision" className="grid h-8 w-8 place-items-center rounded-lg text-slate-600 hover:bg-slate-100">
            <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" aria-hidden="true">
              <path d="M6 6l12 12M18 6L6 18" strokeLinecap="round" />
            </svg>
          </button>
          <div className="min-w-0 flex-1">
            <div className="flex items-baseline justify-between gap-3 text-note text-slate-600">
              <span className="truncate">
                {label} · {card.notionTitle}
              </span>
              <span className="shrink-0 tabular-nums">
                {position} / {total}
              </span>
            </div>
            <div className="mt-1.5 h-1.5 overflow-hidden rounded-full bg-slate-100" role="progressbar" aria-valuemin={1} aria-valuemax={total} aria-valuenow={position}>
              <div className="h-full rounded-full bg-blue-600 transition-[width]" style={{ width: `${(position / total) * 100}%` }} />
            </div>
          </div>
        </div>
      </header>

      <main className="mx-auto max-w-2xl space-y-5 px-4 py-6">
        <div
          role="button"
          tabIndex={0}
          onClick={() => !flipped && onFlip()}
          onKeyDown={(e) => e.key === 'Enter' && !flipped && onFlip()}
          aria-label={flipped ? 'Carte retournée' : 'Retourner la carte'}
          className={`flex min-h-[18rem] flex-col rounded-2xl border border-slate-200 bg-white px-6 py-5 shadow-sm ${flipped ? '' : 'cursor-pointer'}`}
        >
          <div className="flex items-center justify-between text-xs">
            <span className="font-bold uppercase tracking-wider" style={{ color: color.band }}>
              {KIND_LABELS[card.kind]}
            </span>
            {timer && !flipped ? (
              <span className={`tabular-nums font-semibold ${left <= 3 ? 'text-rose-600' : 'text-slate-500'}`} aria-live="polite" aria-label={`${left} secondes`}>
                {left} s
              </span>
            ) : (
              <span className="text-slate-500">{flipped ? (timer && left <= 0 ? 'Temps écoulé' : 'Réponse') : 'Question'}</span>
            )}
          </div>
          {timer && !flipped && (
            <div className="mt-2 h-1 overflow-hidden rounded-full bg-slate-100" aria-hidden="true">
              <div
                className={`h-full rounded-full transition-[width] duration-1000 ease-linear ${left <= 3 ? 'bg-rose-500' : 'bg-blue-600'}`}
                style={{ width: `${(left / timer) * 100}%` }}
              />
            </div>
          )}
          <div className={`flashcard-content flex flex-1 flex-col items-center justify-center text-center ${flipped ? 'py-4' : 'py-8'}`}>
            <div className={flipped ? 'text-lead text-slate-600' : 'text-2xl text-slate-900'}>
              <MathMarkdown content={card.front} />
            </div>
            {flipped && (
              <div className="mt-4 w-full rounded-xl px-5 py-4 text-lg" style={{ background: color.soft, color: color.text }}>
                <MathMarkdown content={card.back} />
              </div>
            )}
          </div>
        </div>

        {flipped ? (
          <div className="flex justify-center gap-3">
            <button
              onClick={() => onAnswer(false)}
              className="rounded-lg border border-rose-300 bg-rose-50 px-6 py-2.5 font-medium text-rose-800 hover:bg-rose-100"
            >
              À revoir
            </button>
            <button onClick={() => onAnswer(true)} autoFocus className="rounded-lg bg-emerald-600 px-6 py-2.5 font-semibold text-white hover:bg-emerald-700">
              Je savais ✓
            </button>
          </div>
        ) : (
          <div className="text-center">
            <button onClick={onFlip} className="inline-flex h-11 w-full max-w-xs items-center justify-center gap-3 rounded-lg bg-blue-600 font-semibold text-white shadow-sm hover:bg-blue-700">
              Voir la réponse
              <kbd className="rounded bg-white/15 px-1.5 py-0.5 font-sans text-2xs font-normal text-blue-100">Espace</kbd>
            </button>
          </div>
        )}
      </main>
    </div>
  )
}
