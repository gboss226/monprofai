import { PointerEvent, useCallback, useEffect, useRef, useState } from 'react'
import { Annotation } from '../types/board'

/** Internal resolution of the sheet; it is scaled to the width of the screen. */
const WIDTH = 1000
const HEIGHT = 640
/** Time without writing after which the sheet is shown to the tutor, when "the tutor watches" is on. */
const PAUSE_MS = 2500

interface Props {
  /** Zones the tutor circled, in fractions of the sheet (0 to 1). */
  annotations: Annotation[]
  /** Sends a capture of the sheet (PNG data URL) to the tutor. */
  onShow: (capture: string) => void
  /** False while the tutor is answering: nothing is sent automatically then. */
  canSend: boolean
  /** Called when the student writes on the sheet (to know he is still working). */
  onActivity?: () => void
}

/**
 * The student's sheet: he writes or draws with a finger, a stylus or the mouse. A capture goes to the tutor when he
 * pauses (if he lets the tutor watch) or when he asks; the tutor's circles appear on top. Captures are not kept.
 */
export function StudentSheet({ annotations, onShow, canSend, onActivity }: Props) {
  const canvasRef = useRef<HTMLCanvasElement>(null)
  const drawing = useRef(false)
  const last = useRef<{ x: number; y: number } | null>(null)
  const [tool, setTool] = useState<'pen' | 'eraser'>('pen')
  const [watching, setWatching] = useState(true)
  const [dirty, setDirty] = useState(false) // written since the last capture
  const [empty, setEmpty] = useState(true)
  const pauseTimer = useRef<number | null>(null)

  const clearCanvas = useCallback(() => {
    const ctx = canvasRef.current?.getContext('2d')
    if (!ctx) return
    ctx.fillStyle = '#ffffff' // white background: the capture must be readable as an image
    ctx.fillRect(0, 0, WIDTH, HEIGHT)
    setEmpty(true)
    setDirty(false)
  }, [])

  useEffect(() => clearCanvas(), [clearCanvas])

  const capture = useCallback(() => {
    const canvas = canvasRef.current
    if (!canvas || empty) return
    onShow(canvas.toDataURL('image/png'))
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
    drawing.current = true
    last.current = point(e)
    onActivity?.()
    if (pauseTimer.current) window.clearTimeout(pauseTimer.current)
  }

  const onMove = (e: PointerEvent<HTMLCanvasElement>) => {
    if (!drawing.current || !last.current) return
    const ctx = canvasRef.current?.getContext('2d')
    if (!ctx) return
    const p = point(e)
    ctx.strokeStyle = tool === 'pen' ? '#111827' : '#ffffff'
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
    drawing.current = false
    last.current = null
  }

  const button = (active: boolean) =>
    `h-8 px-3 rounded-full text-xs font-medium border ${active ? 'bg-blue-600 text-white border-blue-600' : 'bg-white text-gray-700 border-gray-300'}`

  return (
    <section aria-label="Ma feuille" className="space-y-2">
      <div className="flex flex-wrap items-center gap-2">
        <span className="text-xs font-semibold uppercase tracking-wide text-gray-600 mr-auto">Ma feuille</span>
        <button type="button" className={button(tool === 'pen')} onClick={() => setTool('pen')} aria-pressed={tool === 'pen'}>
          ✏️ Stylo
        </button>
        <button type="button" className={button(tool === 'eraser')} onClick={() => setTool('eraser')} aria-pressed={tool === 'eraser'}>
          Gomme
        </button>
        <button type="button" className={button(false)} onClick={clearCanvas}>
          Effacer tout
        </button>
      </div>

      <div className="relative rounded-lg border border-gray-300 bg-white overflow-hidden" style={{ aspectRatio: `${WIDTH} / ${HEIGHT}` }}>
        <canvas
          ref={canvasRef}
          width={WIDTH}
          height={HEIGHT}
          onPointerDown={onDown}
          onPointerMove={onMove}
          onPointerUp={onUp}
          onPointerCancel={onUp}
          className="absolute inset-0 h-full w-full touch-none cursor-crosshair"
          aria-label="Zone où écrire ta réponse"
        />
        {empty && (
          <p className="pointer-events-none absolute inset-0 flex items-center justify-center text-sm text-gray-400">
            Écris ton calcul ici : le prof le regarde quand tu fais une pause.
          </p>
        )}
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

      <div className="flex flex-wrap items-center gap-3">
        <label className="flex items-center gap-2 text-xs text-gray-700">
          <input type="checkbox" checked={watching} onChange={(e) => setWatching(e.target.checked)} />
          Le prof regarde quand je fais une pause
        </label>
        <button
          type="button"
          onClick={capture}
          disabled={empty || !canSend}
          className="ml-auto h-8 px-3 rounded-full bg-blue-600 text-white text-xs font-medium disabled:opacity-40"
        >
          Montrer au prof
        </button>
      </div>
    </section>
  )
}
