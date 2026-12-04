import { PointerEvent, useCallback, useEffect, useRef, useState } from 'react'
import { Annotation } from '../types/board'
import { EraserIcon, EyeIcon, EyeOffIcon, PenIcon, UndoIcon } from './icons'

/** Internal resolution of the sheet; it is scaled to the width of the screen. */
const WIDTH = 1000
const HEIGHT = 640
/** Time without writing after which the sheet is shown to the tutor, when "the tutor watches" is on. */
const PAUSE_MS = 2500
/** How many strokes can be undone. */
const MAX_UNDO = 30
const INKS = [
  { name: 'Noir', color: '#1e1b4b' },
  { name: 'Bleu', color: '#2563eb' },
  { name: 'Rouge', color: '#dc2626' },
]

interface Props {
  /** Zones the tutor circled, in fractions of the sheet (0 to 1). */
  annotations: Annotation[]
  /** Sends a capture of the sheet (PNG data URL) to the tutor. */
  onShow: (capture: string) => void
  /** False while the tutor is answering: nothing is sent automatically then. */
  canSend: boolean
  /** Called when the student writes on the sheet (to know he is still working). */
  onActivity?: () => void
  /** The tutor's name, in the labels ("Montrer à Paul"). */
  tutorName?: string
  id?: string
}

/** True when nothing is drawn on the canvas (every pixel transparent). */
function isBlank(ctx: CanvasRenderingContext2D) {
  const data = ctx.getImageData(0, 0, WIDTH, HEIGHT).data
  for (let i = 3; i < data.length; i += 4) if (data[i] !== 0) return false
  return true
}

/**
 * The student's squared sheet: he writes or draws with a finger, a stylus or the mouse, in three inks, and can undo.
 * A capture (on a white background, without the squares) goes to the tutor when he pauses (if he lets the tutor
 * watch) or when he asks; the tutor's circles appear on top. Captures are not kept.
 */
export function StudentSheet({ annotations, onShow, canSend, onActivity, tutorName = 'Paul', id }: Props) {
  const canvasRef = useRef<HTMLCanvasElement>(null)
  const drawing = useRef(false)
  const last = useRef<{ x: number; y: number } | null>(null)
  const history = useRef<ImageData[]>([])
  const [tool, setTool] = useState<'pen' | 'eraser'>('pen')
  const [ink, setInk] = useState(INKS[0].color)
  const [watching, setWatching] = useState(true)
  const [dirty, setDirty] = useState(false) // written since the last capture
  const [empty, setEmpty] = useState(true)
  const [canUndo, setCanUndo] = useState(false)
  const pauseTimer = useRef<number | null>(null)

  const context = () => canvasRef.current?.getContext('2d', { willReadFrequently: true }) ?? null

  const remember = () => {
    const ctx = context()
    if (!ctx) return
    history.current = [...history.current.slice(-(MAX_UNDO - 1)), ctx.getImageData(0, 0, WIDTH, HEIGHT)]
    setCanUndo(true)
  }

  const clearAll = useCallback(() => {
    const ctx = canvasRef.current?.getContext('2d', { willReadFrequently: true })
    if (!ctx) return
    if (!isBlank(ctx)) {
      history.current = [...history.current.slice(-(MAX_UNDO - 1)), ctx.getImageData(0, 0, WIDTH, HEIGHT)]
      setCanUndo(true)
    }
    ctx.clearRect(0, 0, WIDTH, HEIGHT)
    setEmpty(true)
    setDirty(false)
  }, [])

  const undo = () => {
    const ctx = context()
    const previous = history.current.pop()
    if (!ctx || !previous) return
    ctx.putImageData(previous, 0, 0)
    setCanUndo(history.current.length > 0)
    const blank = isBlank(ctx)
    setEmpty(blank)
    setDirty(!blank)
    onActivity?.()
  }

  const capture = useCallback(() => {
    const canvas = canvasRef.current
    if (!canvas || empty) return
    // White background: the capture must be readable as an image.
    const out = document.createElement('canvas')
    out.width = WIDTH
    out.height = HEIGHT
    const ctx = out.getContext('2d')!
    ctx.fillStyle = '#ffffff'
    ctx.fillRect(0, 0, WIDTH, HEIGHT)
    ctx.drawImage(canvas, 0, 0)
    onShow(out.toDataURL('image/png'))
    setDirty(false)
  }, [empty, onShow])

  // Show the sheet to the tutor when the student pauses.
  useEffect(() => {
    if (!watching || !dirty || !canSend) return
    pauseTimer.current = window.setTimeout(capture, PAUSE_MS)
    return () => {
      if (pauseTimer.current) window.clearTimeout(pauseTimer.current)
    }
  }, [watching, dirty, canSend, capture])

  const point = (e: PointerEvent<HTMLCanvasElement>) => {
    const rect = e.currentTarget.getBoundingClientRect()
    return { x: ((e.clientX - rect.left) / rect.width) * WIDTH, y: ((e.clientY - rect.top) / rect.height) * HEIGHT }
  }

  const onDown = (e: PointerEvent<HTMLCanvasElement>) => {
    e.currentTarget.setPointerCapture(e.pointerId)
    remember()
    drawing.current = true
    last.current = point(e)
    onActivity?.()
    if (pauseTimer.current) window.clearTimeout(pauseTimer.current)
  }

  const onMove = (e: PointerEvent<HTMLCanvasElement>) => {
    if (!drawing.current || !last.current) return
    const ctx = context()
    if (!ctx) return
    const p = point(e)
    ctx.globalCompositeOperation = tool === 'pen' ? 'source-over' : 'destination-out'
    ctx.strokeStyle = ink
    ctx.lineWidth = tool === 'pen' ? (e.pointerType === 'pen' ? 2 + 3 * (e.pressure || 0.5) : 3.5) : 28
    ctx.lineCap = 'round'
    ctx.lineJoin = 'round'
    ctx.beginPath()
    ctx.moveTo(last.current.x, last.current.y)
    ctx.lineTo(p.x, p.y)
    ctx.stroke()
    last.current = p
    if (tool === 'pen') setEmpty(false)
    setDirty(true)
  }

  const onUp = () => {
    if (drawing.current && tool === 'eraser') {
      const ctx = context()
      if (ctx) setEmpty(isBlank(ctx))
    }
    drawing.current = false
    last.current = null
  }

  const toolButton = (active: boolean) =>
    `grid h-9 w-10 place-items-center rounded-lg transition ${active ? 'bg-indigo-600 text-white shadow-sm' : 'text-slate-600 hover:bg-white'} disabled:opacity-40`

  return (
    <section id={id} aria-label="Ma feuille" className="scroll-mt-4 rounded-2xl border border-slate-200 bg-white shadow-sm">
      <div className="flex flex-wrap items-center gap-x-3 gap-y-2 border-b border-slate-200 px-4 py-3">
        <h2 className="mr-1 font-semibold text-slate-900">Ma feuille</h2>

        <div className="flex items-center gap-0.5 rounded-xl bg-slate-100 p-1" role="group" aria-label="Outils">
          <button type="button" className={toolButton(tool === 'pen')} onClick={() => setTool('pen')} aria-pressed={tool === 'pen'} title="Stylo">
            <PenIcon />
            <span className="sr-only">Stylo</span>
          </button>
          <button type="button" className={toolButton(tool === 'eraser')} onClick={() => setTool('eraser')} aria-pressed={tool === 'eraser'} title="Gomme">
            <EraserIcon />
            <span className="sr-only">Gomme</span>
          </button>
          <button type="button" className={toolButton(false)} onClick={undo} disabled={!canUndo} title="Annuler le dernier trait">
            <UndoIcon />
            <span className="sr-only">Annuler le dernier trait</span>
          </button>
        </div>

        <div className="flex items-center gap-1.5" role="group" aria-label="Couleur">
          {INKS.map((i) => {
            const active = ink === i.color && tool === 'pen'
            return (
              <button
                key={i.color}
                type="button"
                onClick={() => {
                  setInk(i.color)
                  setTool('pen')
                }}
                aria-pressed={active}
                title={i.name}
                className={`h-7 w-7 rounded-full border-2 ${active ? 'border-white ring-2 ring-slate-900' : 'border-white ring-1 ring-slate-200'}`}
                style={{ background: i.color }}
              >
                <span className="sr-only">Encre {i.name.toLowerCase()}</span>
              </button>
            )
          })}
        </div>

        <button type="button" onClick={clearAll} className="h-9 rounded-lg border border-slate-200 px-3 text-sm text-slate-700 hover:bg-slate-50">
          Effacer tout
        </button>

        <button
          type="button"
          onClick={() => setWatching((w) => !w)}
          aria-pressed={watching}
          className="ml-auto inline-flex items-center gap-1.5 text-[13px] text-slate-500 hover:text-slate-800"
          title={watching ? 'Cliquer pour que le prof ne regarde plus automatiquement' : 'Cliquer pour que le prof regarde à chaque pause'}
        >
          {watching ? <EyeIcon size={16} /> : <EyeOffIcon size={16} />}
          <span className="hidden xl:inline">
            {watching ? `${tutorName} regarde ta feuille quand tu fais une pause` : `${tutorName} ne regarde pas ta feuille`}
          </span>
          <span className="xl:hidden">{watching ? `${tutorName} regarde` : 'Pas regardée'}</span>
        </button>
        <button
          type="button"
          onClick={capture}
          disabled={empty || !canSend}
          className="h-10 rounded-xl bg-indigo-600 px-4 text-sm font-semibold text-white shadow-sm hover:bg-indigo-700 disabled:opacity-40"
        >
          Montrer à {tutorName}
        </button>
      </div>

      <div className="sheet-grid relative overflow-hidden rounded-b-2xl" style={{ aspectRatio: `${WIDTH} / ${HEIGHT}` }}>
        <canvas
          ref={canvasRef}
          width={WIDTH}
          height={HEIGHT}
          onPointerDown={onDown}
          onPointerMove={onMove}
          onPointerUp={onUp}
          onPointerCancel={onUp}
          className={`absolute inset-0 h-full w-full touch-none ${tool === 'eraser' ? 'cursor-cell' : 'cursor-crosshair'}`}
          aria-label="Zone où écrire ta réponse"
        />
        <p className="pointer-events-none absolute bottom-3 left-4 text-[13px] text-slate-500">
          Écris ton calcul ici, au stylet, à la souris ou au doigt.
        </p>
        {annotations.map((a, i) => (
          <div
            key={i}
            className="pointer-events-none absolute rounded-xl border-[3px] border-red-500/80"
            style={{ left: `${a.x * 100}%`, top: `${a.y * 100}%`, width: `${a.largeur * 100}%`, height: `${a.hauteur * 100}%` }}
          >
            {a.commentaire && (
              <span className="absolute left-0 top-full mt-1 whitespace-nowrap rounded bg-red-600 px-1.5 py-0.5 text-[11px] text-white">
                {a.commentaire}
              </span>
            )}
          </div>
        ))}
      </div>
    </section>
  )
}
