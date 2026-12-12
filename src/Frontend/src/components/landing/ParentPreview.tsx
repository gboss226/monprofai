import { useInView } from '../motion'

const NOTIONS = [
  { name: 'Fonctions affines', value: 82, tone: 'bg-emerald-500' },
  { name: 'Équations', value: 64, tone: 'bg-blue-500' },
  { name: 'Identités remarquables', value: 41, tone: 'bg-amber-500' },
  { name: 'Racines carrées', value: 23, tone: 'bg-rose-500' },
]

/** Minutes of work per day this week. */
const WEEK = [
  { day: 'L', minutes: 25 },
  { day: 'M', minutes: 40 },
  { day: 'M', minutes: 15 },
  { day: 'J', minutes: 35 },
  { day: 'V', minutes: 50 },
  { day: 'S', minutes: 20 },
  { day: 'D', minutes: 0 },
]
const MAX_MINUTES = 50

/** An example of the parent follow-up page: the bars grow when the card scrolls into view. */
export function ParentPreview() {
  const [ref, inView] = useInView<HTMLDivElement>({ threshold: 0.3 })

  return (
    <div
      ref={ref}
      className={`rounded-3xl border border-slate-200 bg-white p-6 shadow-2xl shadow-blue-900/10 ${inView ? 'is-visible' : ''}`}
      aria-label="Exemple de suivi parent"
    >
      <div className="flex items-center gap-3">
        <span className="flex h-11 w-11 items-center justify-center rounded-full bg-brand font-display font-bold text-white">
          A
        </span>
        <div>
          <p className="font-display font-bold text-slate-900">Adam · 2nde</p>
          <p className="text-xs text-slate-500">Exemple de suivi</p>
        </div>
        <span className="ml-auto rounded-full bg-orange-50 px-3 py-1 text-xs font-semibold text-orange-600">🔥 4 jours</span>
      </div>

      <p className="mt-6 text-xs font-semibold uppercase tracking-wide text-slate-400">Maîtrise des notions</p>
      <ul className="mt-3 space-y-3">
        {NOTIONS.map((notion, index) => (
          <li key={notion.name}>
            <div className="flex justify-between text-sm">
              <span className="text-slate-700">{notion.name}</span>
              <span className="font-semibold text-slate-900">{notion.value} %</span>
            </div>
            <div className="mt-1 h-2 overflow-hidden rounded-full bg-slate-100">
              <div
                className={`grow-bar h-full rounded-full ${notion.tone}`}
                style={{ ['--w' as string]: `${notion.value}%`, transitionDelay: `${index * 120}ms` }}
              />
            </div>
          </li>
        ))}
      </ul>

      <p className="mt-6 text-xs font-semibold uppercase tracking-wide text-slate-400">Temps de travail cette semaine</p>
      <div className="mt-3 flex h-24 items-end gap-2">
        {WEEK.map((day, index) => (
          <div key={index} className="flex flex-1 flex-col items-center gap-1.5">
            <div className="flex h-20 w-full items-end">
              <div
                className="grow-col w-full rounded-t-md bg-gradient-to-t from-blue-600 to-blue-400"
                style={{
                  ['--h' as string]: `${(day.minutes / MAX_MINUTES) * 100}%`,
                  transitionDelay: `${300 + index * 70}ms`,
                }}
              />
            </div>
            <span className="text-2xs font-medium text-slate-400">{day.day}</span>
          </div>
        ))}
      </div>
    </div>
  )
}
