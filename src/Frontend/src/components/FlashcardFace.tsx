import { forwardRef } from 'react'
import { Flashcard, FlashcardKind, KIND_LABELS } from '../api/flashcards'
import { MathMarkdown } from './MathMarkdown'

export const KIND_COLORS: Record<FlashcardKind, { band: string; soft: string; text: string }> = {
  definition: { band: '#2563eb', soft: '#eff6ff', text: '#1e3a8a' },
  formule: { band: '#7c3aed', soft: '#f5f3ff', text: '#4c1d95' },
  methode: { band: '#059669', soft: '#ecfdf5', text: '#064e3b' },
  exemple: { band: '#0891b2', soft: '#ecfeff', text: '#164e63' },
  piege: { band: '#e11d48', soft: '#fff1f2', text: '#881337' },
}

interface Props {
  card: Flashcard
  side: 'front' | 'back'
  /** Position in the deck, shown in the footer. */
  number?: number
  total?: number
  className?: string
  style?: React.CSSProperties
}

/** One face of a card, the same on screen and in the PDF: coloured band, centred content, small footer. */
export const FlashcardFace = forwardRef<HTMLDivElement, Props>(function FlashcardFace(
  { card, side, number, total, className = '', style },
  ref
) {
  const color = KIND_COLORS[card.kind]
  const front = side === 'front'
  return (
    <div
      ref={ref}
      className={`flex flex-col overflow-hidden rounded-2xl border shadow-sm ${className}`}
      style={{ background: front ? '#ffffff' : color.soft, borderColor: `${color.band}55`, ...style }}
    >
      <div className="flex items-center gap-2 px-4 py-2 text-white" style={{ background: color.band }}>
        <span className="text-[11px] font-bold uppercase tracking-wider">{front ? KIND_LABELS[card.kind] : 'Réponse'}</span>
        <span className="ml-auto truncate text-[11px] opacity-90">{card.notionTitle}</span>
      </div>
      <div
        className={`flashcard-content flex flex-1 items-center justify-center px-5 py-3 text-center ${front ? 'text-lg font-medium' : 'text-base'}`}
        style={{ color: front ? '#0f172a' : color.text }}
      >
        <div className="max-w-full">
          <MathMarkdown content={front ? card.front : card.back} />
        </div>
      </div>
      <div className="flex items-center justify-between px-4 pb-2 text-[10px] text-slate-400">
        <span>MonProfAI</span>
        {number !== undefined && total !== undefined && (
          <span>
            {number}/{total}
          </span>
        )}
      </div>
    </div>
  )
})
