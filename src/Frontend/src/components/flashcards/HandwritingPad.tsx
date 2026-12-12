import { forwardRef, PointerEvent, useImperativeHandle, useRef } from 'react'

const WIDTH = 1200
const HEIGHT = 420
const INK = '#1d4ed8'
const MAX_UNDO = 30

export interface HandwritingPadHandle {
  /** The writing on a white background, as PNG; null when nothing is written. */
  capture(): Promise<Blob | null>
  undo(): void
  clear(): void
}

/**
 * A dotted pad to write an answer with a stylus, a finger or the mouse. Pen or eraser (chosen by the parent), undo.
 * Tells the parent whether something is written.
 */
export const HandwritingPad = forwardRef<HandwritingPadHandle, { tool: 'pen' | 'eraser'; onChange: (state: { empty: boolean; canUndo: boolean }) => void }>(
  function HandwritingPad({ tool, onChange }, ref) {
    const canvas = useRef<HTMLCanvasElement>(null)
    const last = useRef<{ x: number; y: number } | null>(null)
    const history = useRef<ImageData[]>([])
    const written = useRef(false)

    const context = () => canvas.current?.getContext('2d') ?? null

    const isBlank = () => {
      const ctx = context()
      if (!ctx) return true
      const data = ctx.getImageData(0, 0, WIDTH, HEIGHT).data
      for (let i = 3; i < data.length; i += 4) if (data[i] !== 0) return false
      return true
    }

    const report = () => {
      written.current = !isBlank()
      onChange({ empty: !written.current, canUndo: history.current.length > 0 })
    }

    useImperativeHandle(ref, () => ({
      capture: () =>
        new Promise<Blob | null>((resolve) => {
          if (!canvas.current || isBlank()) return resolve(null)
          const out = document.createElement('canvas')
          out.width = WIDTH
          out.height = HEIGHT
          const ctx = out.getContext('2d')!
          ctx.fillStyle = '#ffffff'
          ctx.fillRect(0, 0, WIDTH, HEIGHT)
          ctx.drawImage(canvas.current, 0, 0)
          out.toBlob(resolve, 'image/png')
        }),
      undo: () => {
        const previous = history.current.pop()
        if (previous) context()?.putImageData(previous, 0, 0)
        report()
      },
      clear: () => {
        const ctx = context()
        if (!ctx) return
        history.current.push(ctx.getImageData(0, 0, WIDTH, HEIGHT))
        ctx.clearRect(0, 0, WIDTH, HEIGHT)
        report()
      },
    }))

    const point = (e: PointerEvent<HTMLCanvasElement>) => {
      const box = e.currentTarget.getBoundingClientRect()
      return { x: ((e.clientX - box.left) / box.width) * WIDTH, y: ((e.clientY - box.top) / box.height) * HEIGHT }
    }

    const down = (e: PointerEvent<HTMLCanvasElement>) => {
      const ctx = context()
      if (!ctx) return
      try {
        e.currentTarget.setPointerCapture(e.pointerId)
      } catch {
        // A pointer the browser does not track (simulated): the stroke still draws.
      }
      history.current.push(ctx.getImageData(0, 0, WIDTH, HEIGHT))
      if (history.current.length > MAX_UNDO) history.current.shift()
      last.current = point(e)
      draw(e)
    }

    const draw = (e: PointerEvent<HTMLCanvasElement>) => {
      const ctx = context()
      if (!ctx || !last.current) return
      const p = point(e)
      ctx.globalCompositeOperation = tool === 'eraser' ? 'destination-out' : 'source-over'
      ctx.strokeStyle = INK
      ctx.lineWidth = tool === 'eraser' ? 28 : 4 * (e.pressure > 0 && e.pointerType === 'pen' ? 0.6 + e.pressure : 1)
      ctx.lineCap = 'round'
      ctx.lineJoin = 'round'
      ctx.beginPath()
      ctx.moveTo(last.current.x, last.current.y)
      ctx.lineTo(p.x + 0.01, p.y)
      ctx.stroke()
      last.current = p
    }

    const up = () => {
      if (!last.current) return
      last.current = null
      report()
    }

    return (
      <canvas
        ref={canvas}
        width={WIDTH}
        height={HEIGHT}
        onPointerDown={down}
        onPointerMove={draw}
        onPointerUp={up}
        onPointerCancel={up}
        aria-label="Zone d’écriture : écris ta réponse"
        className={`block h-full w-full touch-none ${tool === 'eraser' ? 'cursor-cell' : 'cursor-crosshair'}`}
      />
    )
  }
)
