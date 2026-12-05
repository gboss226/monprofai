import { useEffect, useState } from 'react'
import { useNavigate } from 'react-router-dom'
import { deleteScheduleEvent, getSchedule, saveScheduleEvent, ScheduleEvent, ScheduleEventInput, SchoolTest } from '../../api/pages'
import { CourseStart } from '../home/StartCourseBox'
import { useAuthStore } from '../../store/authStore'
import { EventEditor, subjectChoices } from './EventEditor'
import { WeekCalendar } from './WeekCalendar'
import {
  addDays,
  askForNotifications,
  DAY_NAMES,
  isoDate,
  isoDay,
  KINDS,
  minutesOf,
  mondayOf,
  paulSessionMessage,
  scheduleChanged,
  timeOf,
} from './schedule'

const usePhone = () => {
  const query = '(max-width: 639px)'
  const [phone, setPhone] = useState(() => window.matchMedia(query).matches)
  useEffect(() => {
    const m = window.matchMedia(query)
    const change = () => setPhone(m.matches)
    m.addEventListener('change', change)
    return () => m.removeEventListener('change', change)
  }, [])
  return phone
}

type Editing = { existing?: ScheduleEvent; initial: ScheduleEventInput }

/** « Mon emploi du temps » : his week, editable, with a bell on each activity. */
export function Timetable({ tests }: { tests: SchoolTest[] }) {
  const navigate = useNavigate()
  const profile = useAuthStore((state) => state.profile)
  const phone = usePhone()
  const [events, setEvents] = useState<ScheduleEvent[] | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [monday, setMonday] = useState(() => mondayOf(new Date()))
  const [day, setDay] = useState(() => isoDay(new Date()))
  const [editing, setEditing] = useState<Editing | null>(null)

  useEffect(() => {
    getSchedule()
      .then(setEvents)
      .catch(() => setError('Impossible de charger ton emploi du temps.'))
  }, [])

  const week = Array.from({ length: 7 }, (_, i) => addDays(monday, i))
  const days = phone ? [week[day - 1]] : week
  const thisWeek = isoDate(monday) === isoDate(mondayOf(new Date()))
  const subjects = subjectChoices(profile?.strugglingSubjects)

  const replace = (saved: ScheduleEvent) => {
    setEvents((all) => [...(all ?? []).filter((e) => e.id !== saved.id), saved])
    scheduleChanged()
  }

  const newAt = (d: Date, start: string) =>
    setEditing({
      initial: {
        kind: 'cours',
        title: '',
        subject: null,
        location: null,
        weekly: true,
        dayOfWeek: isoDay(d),
        date: isoDate(d),
        start,
        end: timeOf(Math.min(23 * 60 + 59, minutesOf(start) + 60)),
        reminder: false,
        reminderMinutes: 15,
      },
    })

  const open = (e: ScheduleEvent) =>
    setEditing({ existing: e, initial: { ...e, date: e.date ?? isoDate(week[e.dayOfWeek - 1]), location: e.location ?? '' } })

  const bell = async (e: ScheduleEvent) => {
    if (!e.reminder) askForNotifications()
    const flipped = { ...e, reminder: !e.reminder }
    replace(flipped)
    try {
      replace(await saveScheduleEvent(flipped, e.id))
    } catch {
      replace(e)
      setError('Le rappel n’a pas pu être changé.')
    }
  }

  const start = (e: ScheduleEvent) => {
    const state: { start: CourseStart } = { start: { message: paulSessionMessage(e) } }
    navigate('/cours', { state })
  }

  const range = `${week[0].toLocaleDateString('fr-FR', { day: 'numeric', month: 'long' })} – ${week[6].toLocaleDateString('fr-FR', { day: 'numeric', month: 'long' })}`

  return (
    <section aria-labelledby="timetable-title">
      <div className="mb-3 flex flex-wrap items-center justify-between gap-3">
        <div>
          <h2 id="timetable-title" className="text-[17px] font-semibold text-slate-900">
            Mon emploi du temps
          </h2>
          <p className="text-[14px] text-slate-600">
            Tes cours au collège ou au lycée, tes séances avec Paul et tes activités. Clique sur un créneau pour ajouter, sur la cloche
            pour un rappel.
          </p>
        </div>
        <button
          onClick={() => newAt(week[(phone ? day : isoDay(new Date())) - 1], '17:00')}
          className="rounded-lg bg-blue-700 px-4 py-2 text-[15px] font-semibold text-white hover:bg-blue-800"
        >
          + Ajouter
        </button>
      </div>

      <div className="mb-2 flex flex-wrap items-center gap-2 text-[14px]">
        <button onClick={() => setMonday(addDays(monday, -7))} className="rounded-lg border border-slate-300 px-2.5 py-1" aria-label="Semaine précédente">
          ←
        </button>
        <button onClick={() => setMonday(addDays(monday, 7))} className="rounded-lg border border-slate-300 px-2.5 py-1" aria-label="Semaine suivante">
          →
        </button>
        {!thisWeek && (
          <button onClick={() => setMonday(mondayOf(new Date()))} className="rounded-lg border border-slate-300 px-2.5 py-1">
            Cette semaine
          </button>
        )}
        <span className="font-medium text-slate-800">{range}</span>
        <span className="ml-auto flex flex-wrap gap-3 text-[12px] text-slate-600">
          {KINDS.map((k) => (
            <span key={k.value} className="flex items-center gap-1">
              <span className={`h-2.5 w-2.5 rounded-full ${k.dot}`} aria-hidden="true" />
              {k.label}
            </span>
          ))}
        </span>
      </div>

      {phone && (
        <div className="mb-2 flex gap-1 overflow-x-auto" role="tablist" aria-label="Jour">
          {week.map((d, i) => (
            <button
              key={i}
              role="tab"
              aria-selected={day === i + 1}
              onClick={() => setDay(i + 1)}
              className={`shrink-0 rounded-lg px-2.5 py-1.5 text-[13px] ${day === i + 1 ? 'bg-blue-700 font-semibold text-white' : 'bg-slate-100 text-slate-700'}`}
            >
              {DAY_NAMES[i].slice(0, 3)}. {d.getDate()}
            </button>
          ))}
        </div>
      )}

      {error && (
        <p className="mb-2 text-[14px] text-red-700" role="alert">
          {error}
        </p>
      )}
      {!events && !error && <p className="text-slate-500">Chargement…</p>}
      {events && <WeekCalendar days={days} events={events} tests={tests} onSlot={newAt} onOpen={open} onBell={bell} />}
      {events && events.length === 0 && (
        <p className="mt-2 text-[14px] text-slate-600">
          Commence par tes cours de la semaine : clique sur le créneau du lundi 8 h, choisis « Cours en classe » et la matière, « Chaque
          semaine ».
        </p>
      )}

      {editing && (
        <EventEditor
          initial={editing.initial}
          existing={editing.existing}
          subjects={subjects}
          onClose={() => setEditing(null)}
          onSave={async (input) => {
            replace(await saveScheduleEvent(input, editing.existing?.id))
            setEditing(null)
          }}
          onDelete={
            editing.existing
              ? async () => {
                  const id = editing.existing!.id
                  await deleteScheduleEvent(id).catch(() => {})
                  setEvents((all) => all?.filter((e) => e.id !== id) ?? null)
                  scheduleChanged()
                  setEditing(null)
                }
              : undefined
          }
          onStart={editing.existing ? () => start(editing.existing!) : undefined}
        />
      )}
    </section>
  )
}
