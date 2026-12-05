import { Link } from 'react-router-dom'
import { TodayItem } from '../../api/home'
import { MathMarkdown } from '../MathMarkdown'

/** « À faire aujourd'hui » : what is done is ticked; the rest opens what to do. */
export function TodayList({ items }: { items: TodayItem[] }) {
  if (items.length === 0)
    return (
      <p className="rounded-xl border border-slate-200 bg-white px-4 py-4 text-[15px] text-slate-500">
        Rien de prévu : lance un cours avec Paul ou révise tes flashcards.
      </p>
    )
  return (
    <ul className="divide-y divide-slate-200 overflow-hidden rounded-xl border border-slate-200 bg-white">
      {items.map((item) => {
        const body = (
          <>
            <span
              aria-hidden
              className={`mt-0.5 grid h-5 w-5 shrink-0 place-items-center rounded border-2 text-[12px] text-white ${
                item.done ? 'border-blue-700 bg-blue-700' : 'border-slate-400 bg-white'
              }`}
            >
              {item.done ? '✓' : ''}
            </span>
            <span className="min-w-0">
              <span className={`block text-[15px] ${item.done ? 'text-slate-500 line-through' : 'text-slate-900'}`}>
                <MathMarkdown content={item.title} inline />
              </span>
              <span className="block text-[13px] text-slate-500">{item.detail}</span>
            </span>
            <span className="sr-only">{item.done ? '(fait)' : '(à faire)'}</span>
          </>
        )
        return (
          <li key={item.kind + item.title}>
            {item.link && !item.done ? (
              <Link to={item.link} className="flex gap-3 px-4 py-3 hover:bg-slate-50">
                {body}
              </Link>
            ) : (
              <div className="flex gap-3 px-4 py-3">{body}</div>
            )}
          </li>
        )
      })}
    </ul>
  )
}
