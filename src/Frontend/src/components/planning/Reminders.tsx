import { useEffect, useState } from 'react'
import { useNavigate } from 'react-router-dom'
import { getSchedule, ScheduleEvent } from '../../api/pages'
import { useAuthStore } from '../../store/authStore'
import { CourseStart } from '../home/StartCourseBox'
import { BellIcon } from './WeekCalendar'
import { DueReminder, dueReminders, hourLabel, kindOf, paulSessionMessage, SCHEDULE_CHANGED } from './schedule'

const RUNG = 'monprofai.reminders.rung'

/** The reminders already shown (« event:day »), kept two days so that a reload does not ring them again. */
const rung = (): Record<string, number> => {
  try {
    return JSON.parse(localStorage.getItem(RUNG) ?? '{}')
  } catch {
    return {}
  }
}

const remember = (key: string) => {
  const all = rung()
  const now = Date.now()
  for (const k of Object.keys(all)) if (now - all[k] > 2 * 86_400_000) delete all[k]
  all[key] = now
  localStorage.setItem(RUNG, JSON.stringify(all))
}

const inWords = (r: DueReminder, now: Date) => {
  const minutes = Math.round((r.startsAt.getTime() - now.getTime()) / 60_000)
  if (minutes <= 1) return 'maintenant'
  if (minutes < 60) return `dans ${minutes} min`
  const tomorrow = r.startsAt.getDate() !== now.getDate()
  return `${tomorrow ? 'demain' : 'aujourd’hui'} à ${hourLabel(r.event.start)}`
}

/**
 * The bells of the timetable, on every page while the student is logged in: when the time of a reminder comes, a card
 * at the bottom of the screen, and a notification of the browser if he allowed them.
 */
export function Reminders() {
  const status = useAuthStore((state) => state.status)
  const isParent = useAuthStore((state) => state.user?.role === 'Parent')
  const navigate = useNavigate()
  const [events, setEvents] = useState<ScheduleEvent[]>([])
  const [shown, setShown] = useState<DueReminder[]>([])

  useEffect(() => {
    if (status !== 'authenticated' || isParent) {
      setEvents([])
      return
    }
    const load = () => getSchedule().then(setEvents).catch(() => {})
    load()
    const every = window.setInterval(load, 10 * 60_000)
    window.addEventListener(SCHEDULE_CHANGED, load)
    return () => {
      window.clearInterval(every)
      window.removeEventListener(SCHEDULE_CHANGED, load)
    }
  }, [status, isParent])

  useEffect(() => {
    const check = () => {
      const now = new Date()
      const already = rung()
      const fresh = dueReminders(events, now).filter((r) => !already[r.key])
      if (fresh.length === 0) return
      for (const r of fresh) {
        remember(r.key)
        if ('Notification' in window && Notification.permission === 'granted') {
          try {
            new Notification(`${kindOf(r.event.kind).short} · ${r.event.title}`, {
              body: `${inWords(r, now)}${r.event.location ? ` · ${r.event.location}` : ''}`,
              icon: '/favicon.png',
              tag: r.key,
            })
          } catch {
            // Some browsers only notify from a service worker: the card is enough.
          }
        }
      }
      setShown((all) => [...all, ...fresh])
    }
    check()
    const every = window.setInterval(check, 30_000)
    return () => window.clearInterval(every)
  }, [events])

  if (shown.length === 0) return null
  const close = (key: string) => setShown((all) => all.filter((r) => r.key !== key))

  return (
    <div className="fixed bottom-4 right-4 z-40 flex w-[min(22rem,calc(100vw-2rem))] flex-col gap-2" aria-live="polite">
      {shown.map((r) => (
        <div key={r.key} role="status" className="rounded-xl border border-amber-300 bg-white px-4 py-3 shadow-lg">
          <p className="flex items-center gap-1.5 text-note font-semibold text-amber-700">
            <BellIcon on className="h-4 w-4" /> Rappel · {inWords(r, new Date())}
          </p>
          <p className="mt-0.5 text-body font-semibold text-slate-900">{r.event.title}</p>
          <p className="text-note text-slate-600">
            {kindOf(r.event.kind).label} · {hourLabel(r.event.start)}–{hourLabel(r.event.end)}
            {r.event.location ? ` · ${r.event.location}` : ''}
          </p>
          <div className="mt-2 flex gap-3 text-sm">
            {r.event.kind === 'paul' && (
              <button
                onClick={() => {
                  close(r.key)
                  const state: { start: CourseStart } = { start: { message: paulSessionMessage(r.event) } }
                  navigate('/cours', { state })
                }}
                className="rounded-lg bg-blue-600 px-3 py-1.5 font-semibold text-white hover:bg-blue-700"
              >
                Commencer avec Paul
              </button>
            )}
            <button onClick={() => close(r.key)} className="rounded-lg border border-slate-300 px-3 py-1.5 text-slate-700">
              OK
            </button>
          </div>
        </div>
      ))}
    </div>
  )
}
