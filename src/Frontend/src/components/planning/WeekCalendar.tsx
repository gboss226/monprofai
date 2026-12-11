import { useEffect, useState } from 'react'
import { ScheduleEvent, SchoolTest } from '../../api/pages'
import { DAY_NAMES, hourLabel, isoDate, isTestEvent, kindOf, minutesOf, occursOn, reminderLabel } from './schedule'

const HOUR_PX = 52

/** Minutes since midnight, refreshed every minute (for the « now » line). */
function useNowMinutes() {
  const read = () => {
    const d = new Date()
    return d.getHours() * 60 + d.getMinutes()
  }
  const [now, setNow] = useState(read)
  useEffect(() => {
    const id = window.setInterval(() => setNow(read()), 60_000)
    return () => window.clearInterval(id)
  }, [])
  return now
}

/** Side by side when they overlap: each event gets a lane and the number of lanes of its group. */
function lanes(events: ScheduleEvent[]) {
  const sorted = [...events].sort((a, b) => minutesOf(a.start) - minutesOf(b.start) || minutesOf(b.end) - minutesOf(a.end))
  const placed: { event: ScheduleEvent; lane: number; of: number }[] = []
  let group: typeof placed = []
  let groupEnd = -1
  const close = () => {
    const of = Math.max(1, ...group.map((p) => p.lane + 1))
    group.forEach((p) => (p.of = of))
  }
  for (const event of sorted) {
    const start = minutesOf(event.start)
    if (start >= groupEnd) {
      close()
      group = []
    }
    const taken = new Set(group.filter((p) => minutesOf(p.event.end) > start).map((p) => p.lane))
    let lane = 0
    while (taken.has(lane)) lane++
    const p = { event, lane, of: 1 }
    group.push(p)
    placed.push(p)
    groupEnd = Math.max(groupEnd, minutesOf(event.end))
  }
  close()
  return placed
}

export function BellIcon({ on, className = 'h-4 w-4' }: { on: boolean; className?: string }) {
  return (
    <svg viewBox="0 0 24 24" className={className} fill={on ? 'currentColor' : 'none'} stroke="currentColor" strokeWidth={2} aria-hidden="true">
      <path strokeLinecap="round" strokeLinejoin="round" d="M15 17h5l-1.4-1.4A2 2 0 0 1 18 14.2V11a6 6 0 1 0-12 0v3.2a2 2 0 0 1-.6 1.4L4 17h5m6 0a3 3 0 1 1-6 0m6 0H9" />
      {!on && <path strokeLinecap="round" d="M4 4l16 16" />}
    </svg>
  )
}

/**
 * The week of the timetable: a column per day, the hours down the side. A click on an empty slot adds an activity there,
 * a click on an activity opens it, and its bell switches its reminder on or off. Tests sit at the top of their day.
 */
export function WeekCalendar({
  days,
  events,
  tests,
  onSlot,
  onOpen,
  onBell,
  onTest,
}: {
  days: Date[]
  events: ScheduleEvent[]
  tests: SchoolTest[]
  onSlot: (day: Date, start: string) => void
  onOpen: (event: ScheduleEvent) => void
  onBell: (event: ScheduleEvent) => void
  onTest: (test: SchoolTest) => void
}) {
  const today = isoDate(new Date())
  const nowMinutes = useNowMinutes()
  const shown = events.filter((e) => days.some((d) => occursOn(e, d)))
  const first = Math.min(8, ...shown.map((e) => Math.floor(minutesOf(e.start) / 60)))
  const last = Math.max(19, ...shown.map((e) => Math.ceil(minutesOf(e.end) / 60)))
  const hours = Array.from({ length: last - first }, (_, i) => first + i)
  const columns = { gridTemplateColumns: `3rem repeat(${days.length}, minmax(0, 1fr))` }

  return (
    <div className="overflow-hidden rounded-xl border border-slate-200 bg-white shadow-sm">
      {/* Day names, and the tests of each day. */}
      <div className="grid border-b border-slate-200 bg-white" style={columns}>
        <div />
        {days.map((d) => {
          const iso = isoDate(d)
          const dayTests = tests.filter((t) => t.date === iso)
          return (
            <div key={iso} className="border-l border-slate-200 px-1.5 py-2 text-center">
              <p className={`text-[11px] font-medium uppercase tracking-wide ${iso === today ? 'text-blue-600' : 'text-slate-500'}`}>
                {DAY_NAMES[(d.getDay() + 6) % 7].slice(0, 3)}
              </p>
              <p
                className={`mx-auto mt-0.5 flex h-8 w-8 items-center justify-center rounded-full text-[17px] tabular-nums ${
                  iso === today ? 'bg-blue-600 font-semibold text-white' : 'font-medium text-slate-800'
                }`}
              >
                {d.getDate()}
              </p>
              {dayTests.map((t) => (
                <button
                  key={t.id}
                  type="button"
                  onClick={() => onTest(t)}
                  className="mt-1.5 block w-full truncate rounded-md border-l-[3px] border-red-600 bg-red-50 px-1.5 py-0.5 text-left text-[11px] font-semibold text-red-800 hover:bg-red-100"
                  title={`Contrôle de ${t.subject} : ${t.topic}`}
                  aria-label={`Contrôle de ${t.subject} le ${DAY_NAMES[(d.getDay() + 6) % 7]} ${d.getDate()} : ${t.topic}. Modifier`}
                >
                  Contrôle · {t.subject}
                </button>
              ))}
            </div>
          )
        })}
      </div>

      <div className="grid" style={columns}>
        <div>
          {hours.map((h) => (
            <div key={h} className="relative text-right text-[11px] tabular-nums text-slate-400" style={{ height: HOUR_PX }}>
              <span className={`absolute right-2 bg-white px-0.5 ${h === first ? 'top-0.5' : '-top-2'}`}>{h} h</span>
            </div>
          ))}
        </div>
        {days.map((d) => {
          const iso = isoDate(d)
          const dayName = DAY_NAMES[(d.getDay() + 6) % 7]
          return (
            <div key={iso} className={`relative border-l border-slate-200 ${iso === today ? 'bg-blue-50/40' : ''}`}>
              {hours.map((h) => (
                <button
                  key={h}
                  type="button"
                  onClick={() => onSlot(d, `${String(h).padStart(2, '0')}:00`)}
                  aria-label={`Ajouter une activité le ${dayName} ${d.getDate()} à ${h} h`}
                  className="block w-full border-t border-slate-100 first:border-t-0 hover:bg-blue-50/60 focus:outline-none focus-visible:bg-blue-50"
                  style={{ height: HOUR_PX }}
                />
              ))}
              {iso === today && nowMinutes >= first * 60 && nowMinutes <= last * 60 && (
                <div
                  className="pointer-events-none absolute inset-x-0 z-20 flex items-center"
                  style={{ top: ((nowMinutes - first * 60) / 60) * HOUR_PX - 4 }}
                  aria-hidden
                >
                  <span className="-ml-1 h-2 w-2 rounded-full bg-red-500" />
                  <span className="h-0.5 flex-1 bg-red-500" />
                </div>
              )}
              {lanes(shown.filter((e) => occursOn(e, d))).map(({ event: e, lane, of }) => {
                const top = ((minutesOf(e.start) - first * 60) / 60) * HOUR_PX
                const height = Math.max(22, ((minutesOf(e.end) - minutesOf(e.start)) / 60) * HOUR_PX - 2)
                const kind = kindOf(isTestEvent(e) ? 'controle' : e.kind)
                return (
                  <div
                    key={e.id}
                    className={`absolute z-10 overflow-hidden rounded-md border-l-[3px] px-2 py-1 shadow-sm ring-1 ring-black/5 transition-colors ${kind.accent}`}
                    style={{ top: top + 1, height, left: `calc(${(lane / of) * 100}% + 3px)`, width: `calc(${100 / of}% - 6px)` }}
                  >
                    <button
                      type="button"
                      onClick={() => onOpen(e)}
                      className="block h-full w-full pr-5 text-left"
                      aria-label={`${e.title}, ${dayName} de ${hourLabel(e.start)} à ${hourLabel(e.end)}${e.location ? `, ${e.location}` : ''}. Modifier`}
                    >
                      <span className="block truncate text-[12px] font-semibold leading-tight">{e.title}</span>
                      {height > 30 && (
                        <span className="block truncate text-[11px] leading-tight opacity-80">
                          {hourLabel(e.start)}–{hourLabel(e.end)}
                          {e.location ? ` · ${e.location}` : ''}
                        </span>
                      )}
                    </button>
                    <button
                      type="button"
                      onClick={() => onBell(e)}
                      aria-pressed={e.reminder}
                      aria-label={e.reminder ? `Rappel activé (${reminderLabel(e.reminderMinutes)}) : le couper` : 'Activer le rappel'}
                      title={e.reminder ? `Rappel ${reminderLabel(e.reminderMinutes)}` : 'Activer le rappel'}
                      className={`absolute right-0.5 top-0.5 rounded p-0.5 ${e.reminder ? 'text-amber-600' : 'text-slate-400 hover:text-slate-700'}`}
                    >
                      <BellIcon on={e.reminder} className="h-3.5 w-3.5" />
                    </button>
                  </div>
                )
              })}
            </div>
          )
        })}
      </div>
    </div>
  )
}
