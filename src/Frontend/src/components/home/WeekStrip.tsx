import { Home } from '../../api/home'
import { shortDay } from './format'

/** « Ta semaine » : minutes per day as small bars, today marked. */
export function WeekStrip({ week }: { week: Home['week'] }) {
  const max = Math.max(30, ...week.days.map((d) => d.minutes))
  const activeDays = week.days.filter((d) => d.minutes > 0).length
  return (
    <div className="rounded-2xl border border-slate-200 bg-white p-4 shadow-sm">
      <div className="flex items-baseline justify-between">
        <p className="text-[22px] font-bold tabular-nums text-slate-900">
          {week.totalMinutes > 0 ? week.total : '0 min'}
        </p>
        <p className="text-[13px] text-slate-500">
          {activeDays > 0 ? `${activeDays} jour${activeDays > 1 ? 's' : ''} de travail` : 'Pas encore de travail cette semaine'}
        </p>
      </div>
      <ol className="mt-3 grid grid-cols-7 gap-2" aria-label="Temps de travail par jour">
        {week.days.map((d) => {
          const worked = d.minutes > 0
          return (
            <li key={d.date} aria-current={d.isToday ? 'date' : undefined} className="flex flex-col items-center gap-1.5">
              <span className="flex h-16 w-full items-end justify-center rounded-md bg-slate-50" title={worked ? `${d.minutes} min` : 'Rien'}>
                <span
                  className={`w-full max-w-[1.75rem] rounded-md transition-all ${worked ? (d.isToday ? 'bg-blue-600' : 'bg-blue-400') : ''}`}
                  style={{ height: worked ? `${Math.max(10, (d.minutes / max) * 100)}%` : 0 }}
                />
              </span>
              <span className={`text-[12px] ${d.isToday ? 'font-bold text-blue-700' : 'text-slate-500'}`}>{shortDay(d.date).replace('.', '')}</span>
              <span className="sr-only">{worked ? `${d.minutes} min` : 'rien'}</span>
            </li>
          )
        })}
      </ol>
    </div>
  )
}
