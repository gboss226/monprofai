import { DragEvent, ReactNode, useCallback, useEffect, useMemo, useRef, useState } from 'react'
import { checkFlashcardAnswer, FlashcardCheck } from '../../api/flashcards'
import { MAX_DOCUMENT_BYTES } from '../../api/courseDocuments'
import { ImageError, prepareImage } from '../../utils/image'
import { createSpeechServices } from '../../voice/speechServices'
import { CameraIcon, EraserIcon, MicIcon, PenIcon, UndoIcon } from '../icons'
import { HandwritingPad, HandwritingPadHandle } from './HandwritingPad'
import { PhoneQr } from './PhoneQr'

type Mode = 'taper' | 'main' | 'photo'

/** What the math keys insert where the cursor is. */
const MATH_KEYS: { label: string; text: string; title: string }[] = [
  { label: 'x²', text: '²', title: 'Au carré' },
  { label: '√', text: '√', title: 'Racine carrée' },
  { label: 'lim', text: 'lim ', title: 'Limite' },
  { label: '→', text: ' → ', title: 'Tend vers' },
  { label: '∞', text: '∞', title: 'Infini' },
  { label: '≤', text: ' ≤ ', title: 'Inférieur ou égal' },
  { label: 'f(x)', text: 'f(x)', title: 'f de x' },
  { label: 'π', text: 'π', title: 'Pi' },
]

const PHOTO_TYPES = 'image/jpeg,image/png,image/webp,.pdf,application/pdf'

const KeyboardIcon = () => (
  <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.8" aria-hidden="true">
    <rect x="2.5" y="6" width="19" height="12" rx="2" />
    <path d="M6 10h.01M10 10h.01M14 10h.01M18 10h.01M7 14h10" strokeLinecap="round" />
  </svg>
)

const SendButton = ({ onClick, disabled, busy }: { onClick: () => void; disabled: boolean; busy: boolean }) => (
  <button
    type="button"
    onClick={onClick}
    disabled={disabled || busy}
    aria-label={busy ? 'Paul vérifie ta réponse' : 'Envoyer à Paul'}
    title="Envoyer à Paul"
    className="ml-auto grid h-9 w-9 shrink-0 place-items-center rounded-full bg-blue-700 text-white shadow-sm hover:bg-blue-800 disabled:opacity-40"
  >
    {busy ? (
      <span className="h-4 w-4 animate-spin rounded-full border-2 border-white/40 border-t-white" aria-hidden="true" />
    ) : (
      <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2.4" aria-hidden="true">
        <path d="M12 19V5M6 11l6-6 6 6" strokeLinecap="round" strokeLinejoin="round" />
      </svg>
    )}
  </button>
)

const toolButton = (on: boolean) =>
  `grid h-8 w-8 place-items-center rounded-lg ${on ? 'bg-blue-50 text-blue-700' : 'text-slate-600 hover:bg-slate-100'} disabled:opacity-40`

/**
 * « Ta réponse · facultatif, Paul la corrige »: typed (with math keys and dictation), written by hand on a dotted pad,
 * or a photo of his sheet (dropped, chosen, or taken with his phone through a QR code). Mount it again for each card.
 */
export function FlashcardAnswer({ cardId, onChecked }: { cardId: string; onChecked: (check: FlashcardCheck) => void }) {
  const [mode, setMode] = useState<Mode>('taper')
  const [text, setText] = useState('')
  const [checking, setChecking] = useState(false)
  const [error, setError] = useState<string | null>(null)

  const send = async (attachment?: { blob: Blob; name: string }, typed = '') => {
    setError(null)
    setChecking(true)
    try {
      onChecked(await checkFlashcardAnswer(cardId, typed, attachment))
    } catch (e) {
      setError(e instanceof Error ? e.message : 'Paul n’a pas pu lire ta réponse. Réessaie.')
      setChecking(false)
    }
  }

  const tab = (value: Mode, label: string, icon: ReactNode) => (
    <button
      type="button"
      role="tab"
      aria-selected={mode === value}
      onClick={() => {
        setMode(value)
        setError(null)
      }}
      className={`flex items-center justify-center gap-2 rounded-lg py-2 text-[14px] ${
        mode === value ? 'bg-white font-medium text-blue-700 shadow-sm' : 'text-slate-600 hover:text-slate-900'
      }`}
    >
      {icon}
      {label}
    </button>
  )

  return (
    <section className="rounded-2xl border border-slate-200 bg-white px-3 py-3 sm:px-4" aria-label="Ta réponse">
      <p className="px-1 text-[13px] text-slate-600">
        <span className="font-semibold text-slate-900">Ta réponse</span> · facultatif, Paul la corrige
      </p>
      <div className="mt-2 grid grid-cols-3 gap-1 rounded-xl bg-slate-100 p-1" role="tablist" aria-label="Comment répondre">
        {tab('taper', 'Taper', <KeyboardIcon />)}
        {tab('main', 'Écrire à la main', <PenIcon size={16} />)}
        {tab('photo', 'Photo', <CameraIcon size={16} />)}
      </div>

      <div className="mt-3">
        {mode === 'taper' && <TypedAnswer text={text} setText={setText} busy={checking} onSend={() => send(undefined, text)} onError={setError} />}
        {mode === 'main' && <HandwrittenAnswer busy={checking} onSend={(blob) => send({ blob, name: 'ecriture.png' }, '')} />}
        {mode === 'photo' && <PhotoAnswer busy={checking} onSend={(file) => send(file, '')} onError={setError} />}
      </div>

      {error && (
        <p className="mt-2 px-1 text-[13px] text-red-700" role="alert">
          {error}
        </p>
      )}
    </section>
  )
}

function TypedAnswer({
  text,
  setText,
  busy,
  onSend,
  onError,
}: {
  text: string
  setText: (text: string) => void
  busy: boolean
  onSend: () => void
  onError: (message: string | null) => void
}) {
  const area = useRef<HTMLTextAreaElement>(null)
  const speech = useMemo(() => createSpeechServices(), [])
  const [listening, setListening] = useState(false)

  // No focus at first: Space turns the card over (« Voir la réponse »).
  useEffect(() => () => speech.recognizer.stop(), [speech])

  const insert = (piece: string) => {
    const el = area.current
    if (!el) return setText(text + piece)
    // The field's own value: several keys in a row each see the one before.
    const start = el.selectionStart
    const next = el.value.slice(0, start) + piece + el.value.slice(el.selectionEnd)
    el.value = next
    el.setSelectionRange(start + piece.length, start + piece.length)
    setText(next)
    requestAnimationFrame(() => {
      el.focus()
      el.setSelectionRange(start + piece.length, start + piece.length)
    })
  }

  const toggleMic = () => {
    if (listening) return speech.recognizer.stop()
    onError(null)
    const before = text ? `${text} ` : ''
    setListening(true)
    speech.recognizer.start({
      onPartial: (t) => setText(before + t),
      onFinal: (t) => setText(before + t),
      onEnd: () => setListening(false),
      onError: (m) => onError(m),
    })
  }

  return (
    <div className="rounded-xl border border-slate-300 focus-within:border-blue-600 focus-within:ring-1 focus-within:ring-blue-600">
      <textarea
        ref={area}
        value={text}
        onChange={(e) => setText(e.target.value)}
        onKeyDown={(e) => {
          if (e.key === 'Enter' && !e.shiftKey) {
            e.preventDefault()
            if (text.trim() && !busy) onSend()
          }
        }}
        maxLength={2000}
        rows={2}
        placeholder="Explique avec tes mots…"
        aria-label="Ta réponse"
        className="block w-full resize-none rounded-t-xl border-0 px-3 pt-2.5 text-[15px] placeholder:text-slate-400 focus:outline-none focus:ring-0"
      />
      <div className="flex flex-wrap gap-1.5 px-3 pb-2.5">
        {MATH_KEYS.map((k) => (
          <button
            key={k.label}
            type="button"
            title={k.title}
            onMouseDown={(e) => e.preventDefault()}
            onClick={() => insert(k.text)}
            className="min-w-[2.25rem] rounded-md border border-slate-200 bg-slate-50 px-2 py-1 font-serif text-[14px] text-slate-700 hover:bg-slate-100"
          >
            {k.label}
          </button>
        ))}
      </div>
      <div className="flex items-center gap-3 border-t border-slate-100 px-3 py-2">
        {speech.recognizer.supported && (
          <button
            type="button"
            onClick={toggleMic}
            aria-pressed={listening}
            aria-label={listening ? 'Arrêter la dictée' : 'Dicter ma réponse'}
            title={listening ? 'Arrêter la dictée' : 'Dicter ma réponse'}
            className={`grid h-8 w-8 place-items-center rounded-full ${listening ? 'bg-red-50 text-red-600' : 'text-slate-500 hover:bg-slate-100'}`}
          >
            <MicIcon size={16} />
          </button>
        )}
        <span className="hidden text-[12px] text-slate-400 sm:inline">
          {listening ? 'Je t’écoute…' : 'Entrée pour envoyer · Maj + Entrée pour aller à la ligne'}
        </span>
        <SendButton onClick={onSend} disabled={!text.trim()} busy={busy} />
      </div>
    </div>
  )
}

function HandwrittenAnswer({ busy, onSend }: { busy: boolean; onSend: (blob: Blob) => void }) {
  const pad = useRef<HandwritingPadHandle>(null)
  const [tool, setTool] = useState<'pen' | 'eraser'>('pen')
  const [state, setState] = useState({ empty: true, canUndo: false })

  const send = async () => {
    const blob = await pad.current?.capture()
    if (blob) onSend(blob)
  }

  return (
    <div className="overflow-hidden rounded-xl border border-slate-300">
      <div
        className="relative aspect-[1200/420] w-full"
        style={{ backgroundImage: 'radial-gradient(circle, #cbd5e1 1px, transparent 1.2px)', backgroundSize: '18px 18px' }}
      >
        <HandwritingPad ref={pad} tool={tool} onChange={setState} />
        <span className="pointer-events-none absolute bottom-1.5 right-2 text-[11px] text-slate-400">au stylet, au doigt ou à la souris</span>
      </div>
      <div className="flex items-center gap-1 border-t border-slate-100 px-2 py-2">
        <button type="button" onClick={() => setTool('pen')} aria-pressed={tool === 'pen'} aria-label="Stylo" title="Stylo" className={toolButton(tool === 'pen')}>
          <PenIcon size={16} />
        </button>
        <button type="button" onClick={() => setTool('eraser')} aria-pressed={tool === 'eraser'} aria-label="Gomme" title="Gomme" className={toolButton(tool === 'eraser')}>
          <EraserIcon size={16} />
        </button>
        <button type="button" onClick={() => pad.current?.undo()} disabled={!state.canUndo} aria-label="Annuler le dernier trait" title="Annuler" className={toolButton(false)}>
          <UndoIcon size={16} />
        </button>
        <span className="ml-2 text-[12px] text-slate-400">Paul lit ton écriture</span>
        <SendButton onClick={send} disabled={state.empty} busy={busy} />
      </div>
    </div>
  )
}

function PhotoAnswer({
  busy,
  onSend,
  onError,
}: {
  busy: boolean
  onSend: (file: { blob: Blob; name: string }) => void
  onError: (message: string | null) => void
}) {
  const input = useRef<HTMLInputElement>(null)
  const [file, setFile] = useState<{ blob: Blob; name: string; fromPhone?: boolean } | null>(null)
  const [over, setOver] = useState(false)
  const preview = useMemo(() => (file?.blob.type.startsWith('image/') ? URL.createObjectURL(file.blob) : null), [file])
  useEffect(() => () => (preview ? URL.revokeObjectURL(preview) : undefined), [preview])

  const choose = async (chosen: File | undefined) => {
    onError(null)
    if (!chosen) return
    if (chosen.size > MAX_DOCUMENT_BYTES) return onError('Le fichier dépasse 10 Mo.')
    const pdf = chosen.type === 'application/pdf' || chosen.name.toLowerCase().endsWith('.pdf')
    if (!pdf && !chosen.type.startsWith('image/')) return onError('Envoie une photo (JPG, PNG) ou un PDF.')
    try {
      // A phone photo is several MB: it is made lighter first.
      setFile(pdf ? { blob: chosen, name: chosen.name } : { blob: await prepareImage(chosen), name: 'photo.jpg' })
    } catch (e) {
      onError(e instanceof ImageError ? e.message : 'Cette photo n’a pas pu être ouverte.')
    }
  }

  const fromPhone = useCallback((photo: Blob) => setFile({ blob: photo, name: 'photo-telephone.jpg', fromPhone: true }), [])

  const drop = (e: DragEvent) => {
    e.preventDefault()
    setOver(false)
    choose(e.dataTransfer.files?.[0])
  }

  return (
    <div className="grid gap-3 sm:grid-cols-[1.6fr_1fr]">
      <input ref={input} type="file" accept={PHOTO_TYPES} className="hidden" onChange={(e) => choose(e.target.files?.[0])} />
      {file ? (
        <div className="flex flex-col rounded-xl border border-slate-300 bg-white">
          <div className="flex flex-1 items-center justify-center p-3">
            {preview ? (
              <img src={preview} alt="Ta photo" className="max-h-44 rounded-lg object-contain" />
            ) : (
              <p className="text-[14px] text-slate-700">📄 {file.name}</p>
            )}
          </div>
          <div className="flex items-center gap-3 border-t border-slate-100 px-3 py-2">
            <span className="text-[12px] text-slate-500">{file.fromPhone ? 'Reçue de ton téléphone' : 'Prête à envoyer'}</span>
            <button type="button" onClick={() => setFile(null)} className="text-[12px] text-slate-600 underline">
              Changer
            </button>
            <SendButton onClick={() => onSend(file)} disabled={false} busy={busy} />
          </div>
        </div>
      ) : (
        <div
          onDragOver={(e) => {
            e.preventDefault()
            setOver(true)
          }}
          onDragLeave={() => setOver(false)}
          onDrop={drop}
          className={`flex flex-col items-center justify-center rounded-xl border-2 border-dashed px-4 py-6 text-center ${
            over ? 'border-blue-500 bg-blue-50' : 'border-slate-300 bg-slate-50'
          }`}
        >
          <span className="grid h-10 w-10 place-items-center rounded-full bg-white text-blue-700 shadow-sm">
            <CameraIcon size={18} />
          </span>
          <p className="mt-3 text-[14px] font-semibold text-slate-900">Glisse la photo de ta copie ici</p>
          <p className="mt-1 text-[12px] text-slate-600">
            ou{' '}
            <button type="button" onClick={() => input.current?.click()} className="text-blue-700 underline">
              choisis un fichier
            </button>{' '}
            · JPG, PNG, PDF
          </p>
        </div>
      )}
      <PhoneQr onPhoto={fromPhone} />
    </div>
  )
}
