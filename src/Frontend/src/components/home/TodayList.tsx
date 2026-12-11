import { Link } from 'react-router-dom'
import { TodayItem } from '../../api/home'
import { MathMarkdown } from '../MathMarkdown'
import { BookIcon, CalendarIcon, CardsIcon, CheckIcon, ChevronRightIcon, PenIcon } from '../icons'

const KIND = {
  flashcards: { icon: CardsIcon, tile: 'bg-orange-50 text-orange-600' },
  exercice: { icon: PenIcon, tile: 'bg-blue-50 text-blue-600' },
  revoir: { icon: BookIcon, tile: 'bg-violet-50 text-violet-600' },
  plan: { icon: CalendarIcon, tile: 'bg-teal-50 text-teal-600' },
} as const

/** « À faire aujourd'hui » : what is done is ticked; the rest opens what to do. */
export function TodayList({ items }: { items: TodayItem[] }) {
  if (items.length === 0)
    return (
      <p className="rounded-2xl border border-dashed border-slate-300 px-4 py-5 text-center text-[14px] text-slate-500">
        Rien de prévu : lance un cours avec Paul ou révise tes flashcards.
      </p>
    )
  const done = items.filter((i) => i.done).length
  return (
    <div className="overflow-hidden rounded-2xl border border-slate-200 bg-white shadow-sm">
      <div className="flex items-center gap-3 border-b border-slate-100 px-4 py-2.5">
        <span className="h-1.5 flex-1 overflow-hidden rounded-full bg-slate-100" aria-hidden>
          <span className="block h-full rounded-full bg-emerald-500 transition-all" style={{ width: `${(done / items.length) * 100}%` }} />
        </span>
        <span className="text-[12px] font-medium tabular-nums text-slate-500">
          {done}/{items.length} fait{done > 1 ? 's' : ''}
        </span>
      </div>
      <ul className="divide-y divide-slate-100">
        {items.map((item) => {
          const kind = KIND[item.kind] ?? KIND.exercice
          const Icon = kind.icon
          const body = (
            <>
              <span
                className={`flex h-9 w-9 shrink-0 items-center justify-center rounded-lg ${item.done ? 'bg-emerald-500 text-white' : kind.tile}`}
                aria-hidden
              >
                {item.done ? <CheckIcon size={17} strokeWidth={3} /> : <Icon size={17} />}
              </span>
              <span className="min-w-0 flex-1">
                <span className={`block text-[15px] font-medium ${item.done ? 'text-slate-400 line-through' : 'text-slate-900'}`}>
                  <MathMarkdown content={item.title} inline />
                </span>
                <span className="block truncate text-[13px] text-slate-500">{item.detail}</span>
              </span>
              <span className="sr-only">{item.done ? '(fait)' : '(à faire)'}</span>
              {item.link && !item.done && (
                <ChevronRightIcon size={18} className="shrink-0 text-slate-300 transition group-hover:translate-x-0.5 group-hover:text-slate-500" />
              )}
            </>
          )
          return (
            <li key={item.kind + item.title}>
              {item.link && !item.done ? (
                <Link to={item.link} className="group flex items-center gap-3 px-4 py-3 transition hover:bg-slate-50">
                  {body}
                </Link>
              ) : (
                <div className="flex items-center gap-3 px-4 py-3">{body}</div>
              )}
            </li>
          )
        })}
      </ul>
    </div>
  )
}
