import { useEffect } from 'react'
import { Flashcard, FlashcardCheck, KIND_LABELS } from '../../api/flashcards'
import { KIND_COLORS } from '../FlashcardFace'
import { MathMarkdown } from '../MathMarkdown'
import { FlashcardAnswer } from './FlashcardAnswer'

const VERDICTS: Record<FlashcardCheck['verdict'], { label: string; box: string }> = {
  juste: { label: 'Juste !', box: 'border-emerald-200 bg-emerald-50 text-emerald-900' },
  presque: { label: 'Presque', box: 'border-amber-200 bg-amber-50 text-amber-900' },
  faux: { label: 'Pas encore', box: 'border-rose-200 bg-rose-50 text-rose-900' },
}

/** Typing in a field or on a button: Space belongs to it. */
const typing = (target: EventTarget | null) =>
  target instanceof HTMLElement && (target.isContentEditable || ['INPUT', 'TEXTAREA', 'SELECT', 'BUTTON'].includes(target.tagName))

/**
 * The review, full screen: the progress at the top, the card, « Voir la réponse » (Space), and below it his answer if he
 * wants Paul to check it. Once turned over: Paul's verdict, then « À revoir » or « Je savais ».
 */
export function ReviewScreen({
  label,
  card,
  position,
  total,
  flipped,
  check,
  onFlip,
  onChecked,
  onAnswer,
  onClose,
}: {
  label: string
  card: Flashcard
  position: number
  total: number
  flipped: boolean
  check: FlashcardCheck | null
  onFlip: () => void
  onChecked: (check: FlashcardCheck) => void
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
            <div className="flex items-baseline justify-between gap-3 text-[13px] text-slate-600">
              <span className="truncate">
                {label} · {card.notionTitle}
              </span>
              <span className="shrink-0 tabular-nums">
                {position} / {total}
              </span>
            </div>
            <div className="mt-1.5 h-1.5 overflow-hidden rounded-full bg-slate-100" role="progressbar" aria-valuemin={1} aria-valuemax={total} aria-valuenow={position}>
              <div className="h-full rounded-full bg-blue-700 transition-[width]" style={{ width: `${(position / total) * 100}%` }} />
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
          <div className="flex items-center justify-between text-[12px]">
            <span className="font-bold uppercase tracking-wider" style={{ color: color.band }}>
              {KIND_LABELS[card.kind]}
            </span>
            <span className="text-slate-500">{flipped ? 'Réponse' : 'Question'}</span>
          </div>
          <div className={`flashcard-content flex flex-1 flex-col items-center justify-center text-center ${flipped ? 'py-4' : 'py-8'}`}>
            <div className={flipped ? 'text-[17px] text-slate-600' : 'text-[24px] text-slate-900'}>
              <MathMarkdown content={card.front} />
            </div>
            {flipped && (
              <div className="mt-4 w-full rounded-xl px-5 py-4 text-[18px]" style={{ background: color.soft, color: color.text }}>
                <MathMarkdown content={card.back} />
              </div>
            )}
          </div>
        </div>

        {flipped ? (
          <div className="space-y-4">
            {check && (
              <div className={`rounded-xl border px-4 py-3 ${VERDICTS[check.verdict].box}`} role="status">
                <p className="font-semibold">{VERDICTS[check.verdict].label}</p>
                <div className="text-[15px]">
                  <MathMarkdown content={check.feedback} />
                </div>
              </div>
            )}
            {check ? (
              // Paul has checked: his verdict says whether the card is known, so one button moves on.
              <div className="flex flex-col items-center gap-1.5">
                <button
                  onClick={() => onAnswer(check.verdict === 'juste')}
                  autoFocus
                  className="h-11 w-full max-w-xs rounded-lg bg-blue-700 font-semibold text-white shadow-sm hover:bg-blue-800"
                >
                  Suivant
                </button>
                {check.verdict !== 'juste' && <p className="text-[13px] text-slate-500">Cette carte reviendra pour que tu la revoies.</p>}
              </div>
            ) : (
              <div className="flex justify-center gap-3">
                <button
                  onClick={() => onAnswer(false)}
                  className="rounded-lg border border-rose-300 bg-rose-50 px-6 py-2.5 font-medium text-rose-800 hover:bg-rose-100"
                >
                  À revoir
                </button>
                <button onClick={() => onAnswer(true)} className="rounded-lg bg-emerald-600 px-6 py-2.5 font-semibold text-white hover:bg-emerald-700">
                  Je savais ✓
                </button>
              </div>
            )}
          </div>
        ) : (
          <>
            <div className="text-center">
              <button onClick={onFlip} className="inline-flex h-11 w-full max-w-xs items-center justify-center gap-3 rounded-lg bg-blue-700 font-semibold text-white shadow-sm hover:bg-blue-800">
                Voir la réponse
                <kbd className="rounded bg-white/15 px-1.5 py-0.5 font-sans text-[11px] font-normal text-blue-100">Espace</kbd>
              </button>
            </div>
            <FlashcardAnswer key={card.id} cardId={card.id} onChecked={onChecked} />
          </>
        )}
      </main>
    </div>
  )
}
