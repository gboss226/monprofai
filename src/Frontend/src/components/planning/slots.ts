import { ScheduleEvent } from '../../api/pages'
import { isoDate, isoDay, minutesOf, occursOn, timeOf } from './schedule'

export interface Slot {
  day: Date
  /** « 17:30 » */
  start: string
  end: string
}

/** When a student usually works: after school on weekdays, the day on weekends. */
const WINDOWS: Record<'weekday' | 'weekend', [number, number]> = {
  weekday: [17 * 60, 20 * 60 + 30],
  weekend: [10 * 60, 18 * 60],
}
const STEP = 30
/** A short break around his classes and activities. */
const MARGIN = 15

/**
 * Free slots for the sessions of the plan, in the days given (past days and the next half hour left out). Sessions are
 * spread over the week: one per day first, the earliest free time of the day, never over a class or an activity.
 * Returns one slot per session that fits, by its id.
 */
export function proposeSlots(
  sessions: { id: string; minutes: number }[],
  days: Date[],
  events: ScheduleEvent[],
  now = new Date()
): Map<string, Slot> {
  const today = isoDate(now)
  const soon = now.getHours() * 60 + now.getMinutes() + 30
  const open = days.filter((d) => isoDate(d) >= today)
  const busy = new Map(open.map((d) => [isoDate(d), events.filter((e) => occursOn(e, d)).map((e) => [minutesOf(e.start), minutesOf(e.end)] as const)]))
  const perDay = new Map(open.map((d) => [isoDate(d), 0]))
  const result = new Map<string, Slot>()

  for (const session of sessions) {
    // The emptiest days first, then the earliest.
    const ordered = [...open].sort((a, b) => perDay.get(isoDate(a))! - perDay.get(isoDate(b))! || a.getTime() - b.getTime())
    for (const day of ordered) {
      const key = isoDate(day)
      const [from, to] = WINDOWS[isoDay(day) >= 6 ? 'weekend' : 'weekday']
      let found: number | null = null
      for (let t = from; t + session.minutes <= to; t += STEP) {
        if (key === today && t < soon) continue
        const end = t + session.minutes
        if (busy.get(key)!.every(([s, e]) => end + MARGIN <= s || t >= e + MARGIN)) {
          found = t
          break
        }
      }
      if (found !== null) {
        busy.get(key)!.push([found, found + session.minutes])
        perDay.set(key, perDay.get(key)! + 1)
        result.set(session.id, { day, start: timeOf(found), end: timeOf(found + session.minutes) })
        break
      }
    }
  }
  return result
}
