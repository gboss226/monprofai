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
  /** False: the sheet is only sent with the button (no « Paul regarde » at each pause). */
  watchable?: boolean
  /** The button's label, « Montrer à Paul » by default. */
  showLabel?: string
  id?: string
}

/**
 * A light ruler under the student's writing, on the capture only: lines every tenth, numbered from 0 to 1 on the edges.
 * The tutor reads the place of a mistake from it, so his red loop lands on the right spot.
 */
function drawRuler(ctx: CanvasRenderingContext2D) {
  ctx.save()
  ctx.strokeStyle = '#dbe4f3'
  ctx.lineWidth = 1
  ctx.fillStyle = '#7b8db5'
  ctx.font = '15px sans-serif'
  for (let i = 1; i < 10; i++) {
    const x = (WIDTH * i) / 10
    const y = (HEIGHT * i) / 10
    ctx.beginPath()
    ctx.moveTo(x, 0)
    ctx.lineTo(x, HEIGHT)
    ctx.moveTo(0, y)
    ctx.lineTo(WIDTH, y)
    ctx.stroke()
    const label = `0,${i}`
    ctx.fillText(label, x + 3, 15)
    ctx.fillText(label, 3, y - 4)
  }
  ctx.restore()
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
export function StudentSheet({ annotations, onShow, canSend, onActivity, tutorName = 'Paul', watchable = true, showLabel, id }: Props) {
  const canvasRef = useRef<HTMLCanvasElement>(null)
  const drawing = useRef(false)
  const last = useRef<{ x: number; y: number } | null>(null)
  const history = useRef<ImageData[]>([])
  const [tool, setTool] = useState<'pen' | 'eraser'>('pen')
  const [ink, setInk] = useState(INKS[0].color)
  const [watching, setWatching] = useState(watchable)
  const [dirty, setDirty] = useState(false) // written since the last capture
  const [empty, setEmpty] = useState(true)
  const [canUndo, setCanUndo] = useState(false)
  const pauseTimer = useRef<number | null>(null)
  // "Effacer tout" also wipes the tutor's red marks: only the ones made after it stay.
  const [shownFrom, setShownFrom] = useState(0)
  useEffect(() => {
    if (annotations.length < shownFrom) setShownFrom(0) // the tutor erased his marks: count again from zero
  }, [annotations.length, shownFrom])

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
    setShownFrom(annotations.length)
  }, [annotations.length])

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
    drawRuler(ctx)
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

        {watchable && (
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
        )}
        <button
          type="button"
          onClick={capture}
          disabled={empty || !canSend}
          className={`${watchable ? '' : 'ml-auto '}h-10 rounded-xl bg-indigo-600 px-4 text-sm font-semibold text-white shadow-sm hover:bg-indigo-700 disabled:opacity-40`}
        >
          {showLabel ?? `Montrer à ${tutorName}`}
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
        <SheetCorrections annotations={annotations.slice(shownFrom)} />
      </div>
    </section>
  )
}

/** A loop drawn by hand around a zone: a slightly uneven ellipse that overshoots where it started. */
function loopPath(cx: number, cy: number, rx: number, ry: number, seed: number) {
  const points: string[] = []
  const start = -0.35 + (seed % 3) * 0.1
  const steps = 48
  for (let i = 0; i <= steps; i++) {
    const t = i / steps
    const angle = start + t * Math.PI * 2 * 1.08
    const wobble = 1 + 0.035 * Math.sin(t * 7 + seed) + (t > 0.9 ? 0.06 * (t - 0.9) * 10 : 0)
    points.push(`${(cx + rx * wobble * Math.cos(angle)).toFixed(1)},${(cy + ry * wobble * Math.sin(angle)).toFixed(1)}`)
  }
  return `M${points.join(' L')}`
}

/**
 * The tutor's corrections on the sheet, like a red pen: a loop around each mistake, drawn stroke by stroke, and his
 * short note beside it (on the right when there is room, under it otherwise).
 */
function SheetCorrections({ annotations }: { annotations: Annotation[] }) {
  if (annotations.length === 0) return null
  return (
    <>
      <svg className="pointer-events-none absolute inset-0 h-full w-full" viewBox={`0 0 ${WIDTH} ${HEIGHT}`} preserveAspectRatio="none" aria-hidden>
        {annotations.map((a, i) => {
          const cx = (a.x + a.largeur / 2) * WIDTH
          const cy = (a.y + a.hauteur / 2) * HEIGHT
          const rx = (a.largeur * WIDTH) / 2 + 14
          const ry = (a.hauteur * HEIGHT) / 2 + 10
          return (
            <path
              key={i}
              d={loopPath(cx, cy, rx, ry, i + 1)}
              pathLength={1}
              className="red-loop"
              style={{ animationDelay: `${i * 0.5}s` }}
              fill="none"
              stroke="#dc2626"
              strokeWidth={4}
              strokeLinecap="round"
              strokeLinejoin="round"
            />
          )
        })}
      </svg>
      {annotations.map((a, i) => {
        if (!a.commentaire) return null
        const beside = a.x + a.largeur < 0.68
        return (
          <p
            key={i}
            className="red-note pointer-events-none absolute max-w-[30%] text-[clamp(13px,2vw,20px)] leading-tight"
            style={{
              left: `${(beside ? a.x + a.largeur + 0.025 : a.x) * 100}%`,
              top: `${(beside ? a.y + a.hauteur / 2 - 0.03 : Math.min(a.y + a.hauteur + 0.03, 0.9)) * 100}%`,
              animationDelay: `${i * 0.5 + 0.6}s`,
            }}
          >
            {a.commentaire}
          </p>
        )
      })}
      <p className="sr-only" role="status">
        {annotations.length === 1 ? 'Paul a entouré une erreur sur ta feuille' : `Paul a entouré ${annotations.length} erreurs sur ta feuille`}
        {annotations.filter((a) => a.commentaire).map((a) => ` : ${a.commentaire}`).join('')}
      </p>
    </>
  )
}
