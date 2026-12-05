import { Home } from '../../api/home'
import { shortDay } from './format'

/** « Ta semaine » : minutes per day, today framed. */
export function WeekStrip({ week }: { week: Home['week'] }) {
  return (
    <div>
      <ol className="grid grid-cols-7 gap-1.5" aria-label="Temps de travail par jour">
        {week.days.map((d) => {
          const worked = d.minutes > 0
          return (
            <li
              key={d.date}
              aria-current={d.isToday ? 'date' : undefined}
              className={`flex flex-col items-center rounded-lg py-2 text-[13px] ${
                d.isToday ? 'border border-slate-900' : ''
              } ${worked ? 'bg-blue-50 text-blue-700' : 'text-slate-500'}`}
            >
              <span>{shortDay(d.date)}</span>
              <span className={`mt-1 ${worked ? 'font-semibold' : ''}`}>{worked ? `${d.minutes} min` : '—'}</span>
            </li>
          )
        })}
      </ol>
      <p className="mt-3 text-[15px] text-slate-700">{week.totalMinutes > 0 ? `${week.total} cette semaine.` : 'Pas encore de travail cette semaine.'}</p>
    </div>
  )
}
