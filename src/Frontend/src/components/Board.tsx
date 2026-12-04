import { useMemo } from 'react'
import katex from 'katex'
import { Circle, Coordinates, LaTeX, Line, Mafs, Plot, Point, Polygon, Text, Theme, Vector } from 'mafs'
import 'mafs/core.css'
import 'katex/dist/katex.min.css'
import { BoardState, Frame, Shape } from '../types/board'
import { toFunction } from '../utils/mathFunction'

const DEFAULT_FRAME: Frame = { type: 'repere', repere: 'orthonorme', xmin: -5, xmax: 5, ymin: -5, ymax: 5 }
/** A formula whose caption says it is an example or something to try is drawn as a dashed card. */
const EXAMPLE_LEGEND = /exemple|application|à toi|a toi|essai|exercice|calcul/i
const COLORS = [Theme.blue, Theme.red, Theme.green, Theme.violet, Theme.orange]

/** Names like "u", "theta" or "θ" shown with KaTeX; vectors get an arrow. */
function labelTex(name: string, vector = false): string {
  const escaped = name.replace(/[\\{}$]/g, '')
  return vector ? `\\vec{${escaped}}` : escaped
}

function Label({ x, y, name, vector }: { x: number; y: number; name?: string; vector?: boolean }) {
  if (!name) return null
  return <LaTeX at={[x, y]} tex={labelTex(name, vector)} />
}

/** The tutor's figure, drawn with Mafs. */
function Figure({ frame, shapes, height }: { frame: Frame; shapes: Shape[]; height: number }) {
  const span = Math.max(frame.xmax - frame.xmin, frame.ymax - frame.ymin)
  const offset = span / 30 // label distance from what it names

  return (
    <Mafs
      viewBox={{ x: [frame.xmin, frame.xmax], y: [frame.ymin, frame.ymax] }}
      preserveAspectRatio="contain"
      pan={false}
      zoom={false}
      height={height}
    >
      <Coordinates.Cartesian
        xAxis={{ lines: span > 20 ? 5 : 1, labels: (n) => (Number.isInteger(n) ? n : '') }}
        yAxis={frame.repere === 'droite_graduee' ? false : { lines: span > 20 ? 5 : 1, labels: (n) => (Number.isInteger(n) ? n : '') }}
      />
      {frame.repere === 'plan_complexe' && (
        <>
          <Text x={frame.xmax - offset * 2} y={offset * 1.5} attach="n" size={14}>Re</Text>
          <Text x={offset * 1.5} y={frame.ymax - offset * 2} attach="e" size={14}>Im</Text>
        </>
      )}
      {frame.repere === 'cercle_trigo' && <Circle center={[0, 0]} radius={1} color={Theme.foreground} fillOpacity={0} />}

      {shapes.map((shape, i) => {
        const color = COLORS[i % COLORS.length]
        switch (shape.type) {
          case 'point':
            return (
              <g key={i}>
                <Point x={shape.x} y={shape.y} color={color} />
                <Label x={shape.x + offset} y={shape.y + offset} name={shape.nom} />
              </g>
            )
          case 'segment':
          case 'droite':
          case 'vecteur': {
            const mid: [number, number] = [(shape.x1 + shape.x2) / 2 + offset, (shape.y1 + shape.y2) / 2 + offset]
            const Shape =
              shape.type === 'vecteur' ? (
                <Vector tail={[shape.x1, shape.y1]} tip={[shape.x2, shape.y2]} color={color} />
              ) : shape.type === 'droite' ? (
                <Line.ThroughPoints point1={[shape.x1, shape.y1]} point2={[shape.x2, shape.y2]} color={color} />
              ) : (
                <Line.Segment point1={[shape.x1, shape.y1]} point2={[shape.x2, shape.y2]} color={color} />
              )
            return (
              <g key={i}>
                {Shape}
                <Label x={mid[0]} y={mid[1]} name={shape.nom} vector={shape.type === 'vecteur'} />
              </g>
            )
          }
          case 'cercle':
            return (
              <g key={i}>
                <Circle center={[shape.cx, shape.cy]} radius={shape.r} color={color} fillOpacity={0.05} />
                <Label x={shape.cx + shape.r * 0.72 + offset} y={shape.cy + shape.r * 0.72 + offset} name={shape.nom} />
              </g>
            )
          case 'angle': {
            const a1 = Math.atan2(shape.y1 - shape.sy, shape.x1 - shape.sx)
            let a2 = Math.atan2(shape.y2 - shape.sy, shape.x2 - shape.sx)
            if (a2 < a1) a2 += 2 * Math.PI // counterclockwise from side 1 to side 2
            const r = span / 12
            if (shape.droit) {
              const u: [number, number] = [Math.cos(a1) * r * 0.7, Math.sin(a1) * r * 0.7]
              const v: [number, number] = [Math.cos(a2) * r * 0.7, Math.sin(a2) * r * 0.7]
              return (
                <Polygon
                  key={i}
                  points={[[shape.sx, shape.sy], [shape.sx + u[0], shape.sy + u[1]], [shape.sx + u[0] + v[0], shape.sy + u[1] + v[1]], [shape.sx + v[0], shape.sy + v[1]]]}
                  color={color}
                  fillOpacity={0.1}
                />
              )
            }
            const mid = (a1 + a2) / 2
            return (
              <g key={i}>
                <Plot.Parametric
                  domain={[a1, a2]}
                  xy={(t) => [shape.sx + r * Math.cos(t), shape.sy + r * Math.sin(t)]}
                  color={color}
                />
                <Label x={shape.sx + r * 1.6 * Math.cos(mid)} y={shape.sy + r * 1.6 * Math.sin(mid)} name={shape.nom} />
              </g>
            )
          }
          case 'fonction': {
            const fn = toFunction(shape.expression)
            if (!fn) return null
            return <Plot.OfX key={i} y={fn} domain={[shape.xmin, shape.xmax]} color={color} />
          }
          default:
            return null
        }
      })}
    </Mafs>
  )
}

interface Props {
  state: BoardState
  /** Height of the figure, in pixels. */
  figureHeight?: number
}

/** The shared whiteboard: the formulas the tutor wrote, and his figure. */
export function Board({ state, figureHeight = 280 }: Props) {
  const formulas = useMemo(
    () =>
      state.formulas.map((f) => ({
        html: katex.renderToString(f.latex, { throwOnError: false, displayMode: true, strict: false }),
        legende: f.legende,
      })),
    [state.formulas]
  )
  const frame = state.frame ?? (state.shapes.length > 0 ? DEFAULT_FRAME : null)

  return (
    <div className="board space-y-3" aria-label="Tableau du prof">
      {frame && (
        <div className="relative rounded-lg overflow-hidden border border-gray-200 bg-white" role="img" aria-label="Figure du prof">
          <Figure frame={frame} shapes={state.shapes} height={figureHeight} />
        </div>
      )}
      {formulas.length > 0 && (
        // One card per formula: a rule is filled, an example or something to try is dashed.
        <ol className={`grid gap-3 ${formulas.length > 1 ? 'sm:grid-cols-2' : ''}`}>
          {formulas.map((f, i) => {
            const example = Boolean(f.legende && EXAMPLE_LEGEND.test(f.legende))
            return (
              <li
                key={i}
                className={`min-w-0 overflow-x-auto rounded-xl px-5 py-4 ${
                  example ? 'border border-dashed border-indigo-300 bg-white' : 'bg-indigo-50'
                }`}
              >
                {f.legende && (
                  <p className={`text-xs font-semibold uppercase tracking-wider ${example ? 'text-slate-600' : 'text-indigo-700'}`}>
                    {f.legende}
                  </p>
                )}
                <div className="board-formula text-indigo-950" dangerouslySetInnerHTML={{ __html: f.html }} />
              </li>
            )
          })}
        </ol>
      )}
    </div>
  )
}
