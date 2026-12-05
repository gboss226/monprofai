import { useEffect, useState } from 'react'
import { Link, useNavigate } from 'react-router-dom'
import {
  addSchoolTest,
  deleteScheduleEvent,
  deleteSchoolTest,
  getSchedule,
  getSchoolTests,
  saveScheduleEvent,
  ScheduleEvent,
  ScheduleEventInput,
  SchoolTest,
} from '../../api/pages'
import { getStudyPlan, StudyPlan, StudyPlanItem } from '../../api/studyPlan'
import { longDay } from '../home/format'
import { CourseStart } from '../home/StartCourseBox'
import { useAuthStore } from '../../store/authStore'
import { EditorInput, EventEditor, subjectChoices } from './EventEditor'
import { downloadICalendar } from './ical'
import { ImportDialog } from './ImportDialog'
import { WeekCalendar } from './WeekCalendar'
import {
  addDays,
  askForNotifications,
  DAY_NAMES,
  EditorKind,
  hourLabel,
  isoDate,
  isoDay,
  isTestEvent,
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

const ACTIVITY_KINDS: EditorKind[] = ['cours', 'paul', 'autre']

type Editing = {
  initial: EditorInput
  kinds: EditorKind[]
  event?: ScheduleEvent
  test?: SchoolTest
  planItem?: StudyPlanItem
}

const blank = (day: Date, start: string, minutes = 60): EditorInput => ({
  kind: 'cours',
  title: '',
  subject: null,
  location: null,
  weekly: true,
  dayOfWeek: isoDay(day),
  date: isoDate(day),
  start,
  end: timeOf(Math.min(23 * 60 + 59, minutesOf(start) + minutes)),
  reminder: false,
  reminderMinutes: 15,
})

const MS_WEEK = 7 * 86_400_000

/**
 * « Mon emploi du temps » : his week, editable, with everything in it. His classes, his sessions with Paul and his
 * activities (a bell on each), his tests at the top of their day, and the sessions of his study plan for that week, to
 * place in a slot.
 */
export function Timetable() {
  const navigate = useNavigate()
  const profile = useAuthStore((state) => state.profile)
  const phone = usePhone()
  const [events, setEvents] = useState<ScheduleEvent[] | null>(null)
  const [tests, setTests] = useState<SchoolTest[]>([])
  const [plan, setPlan] = useState<StudyPlan | null | undefined>(undefined)
  const [error, setError] = useState<string | null>(null)
  const [monday, setMonday] = useState(() => mondayOf(new Date()))
  const [day, setDay] = useState(() => isoDay(new Date()))
  const [editing, setEditing] = useState<Editing | null>(null)
  const [importing, setImporting] = useState(false)

  const loadEvents = () =>
    getSchedule()
      .then(setEvents)
      .catch(() => setError('Impossible de charger ton emploi du temps.'))

  useEffect(() => {
    loadEvents()
    getSchoolTests().then(setTests).catch(() => {})
    getStudyPlan()
      .then(setPlan)
      .catch(() => setPlan(null))
  }, [])

  const week = Array.from({ length: 7 }, (_, i) => addDays(monday, i))
  const days = phone ? [week[day - 1]] : week
  const thisMonday = mondayOf(new Date())
  const thisWeek = isoDate(monday) === isoDate(thisMonday)
  const subjects = subjectChoices(profile?.strugglingSubjects, profile?.schoolLevel)
  const today = new Date()

  /** The first day of the shown week that is not past: where a new thing goes by default. */
  const firstDay = () => week.find((d) => isoDate(d) >= isoDate(today)) ?? week[0]

  const replace = (saved: ScheduleEvent) => {
    setEvents((all) => [...(all ?? []).filter((e) => e.id !== saved.id), saved])
    scheduleChanged()
  }

  // --- The study plan, week by week from the week it was made in.
  const planWeek = plan ? Math.round((monday.getTime() - mondayOf(new Date(plan.createdAt)).getTime()) / MS_WEEK) + 1 : 0
  const planItems = plan
    ? plan.items.filter((i) => i.week === planWeek || (thisWeek && !i.done && i.week < planWeek)).sort((a, b) => a.week - b.week || a.order - b.order)
    : []
  // A session of the plan is placed by a session with Paul of the same name in the shown week. Two sessions on the same
  // notion take two of them, in order.
  const placements = new Map<string, ScheduleEvent>()
  {
    const inWeek = (events ?? [])
      .filter((e) => e.kind === 'paul' && (e.weekly || (e.date !== null && week.some((d) => isoDate(d) === e.date))))
      .sort((a, b) => (a.date ?? '').localeCompare(b.date ?? '') || a.dayOfWeek - b.dayOfWeek || a.start.localeCompare(b.start))
    const used = new Set<string>()
    for (const item of planItems.filter((i) => !i.done)) {
      const e = inWeek.find((x) => x.title === item.notionTitle && !used.has(x.id))
      if (e) {
        used.add(e.id)
        placements.set(item.id, e)
      }
    }
  }
  const placedFor = (item: StudyPlanItem) => placements.get(item.id)
  const doneCount = plan?.items.filter((i) => i.done).length ?? 0

  // --- Opening the editor.
  const newAt = (d: Date, start: string) => setEditing({ initial: blank(d, start), kinds: ACTIVITY_KINDS })

  const openEvent = (e: ScheduleEvent) =>
    setEditing({
      event: e,
      kinds: ACTIVITY_KINDS,
      initial: { ...e, date: e.date ?? isoDate(week[e.dayOfWeek - 1]), location: e.location ?? '' },
    })

  const openTest = (t: SchoolTest) =>
    setEditing({
      test: t,
      kinds: ['controle'],
      initial: { ...blank(new Date(`${t.date}T12:00:00`), '08:00'), kind: 'controle', weekly: false, date: t.date, subject: t.subject, title: t.topic },
    })

  const placeItem = (item: StudyPlanItem) => {
    const placed = placedFor(item)
    if (placed) return openEvent(placed)
    setEditing({
      planItem: item,
      kinds: ['paul'],
      initial: { ...blank(firstDay(), '17:00', item.minutes), kind: 'paul', weekly: false, title: item.notionTitle, reminder: true },
    })
  }

  // --- Saving.
  const save = async (input: EditorInput) => {
    if (input.kind === 'controle') {
      const added = await addSchoolTest({ date: input.date ?? '', subject: input.subject ?? '', topic: input.title })
      if (editing?.test) await deleteSchoolTest(editing.test.id).catch(() => {})
      setTests((all) => [...all.filter((t) => t.id !== editing?.test?.id), added].sort((a, b) => a.date.localeCompare(b.date)))
    } else {
      replace(await saveScheduleEvent(input as ScheduleEventInput, editing?.event?.id))
    }
    setEditing(null)
  }

  const remove = async () => {
    if (editing?.test) {
      const id = editing.test.id
      await deleteSchoolTest(id).catch(() => {})
      setTests((all) => all.filter((t) => t.id !== id))
    } else if (editing?.event) {
      const id = editing.event.id
      await deleteScheduleEvent(id).catch(() => {})
      setEvents((all) => all?.filter((e) => e.id !== id) ?? null)
      scheduleChanged()
    }
    setEditing(null)
  }

  const startCourse = (message: string) => {
    const state: { start: CourseStart } = { start: { message } }
    navigate('/cours', { state })
  }

  const start = () => {
    if (editing?.test) {
      const t = editing.test
      startCourse(`J’ai un contrôle de ${t.subject} le ${longDay(t.date)} sur « ${t.topic} » : aide-moi à le réviser.`)
    } else if (editing?.event && isTestEvent(editing.event)) {
      const e = editing.event
      startCourse(`J’ai « ${e.title} »${e.subject && !e.title.includes(e.subject) ? ` (${e.subject})` : ''} le ${longDay(e.date!)} : aide-moi à le réviser.`)
    } else if (editing?.event) {
      // A session of the plan opens on its notion.
      const item = plan?.items.find((i) => i.notionTitle === editing.event!.title)
      if (item) navigate(`/cours/n/${item.notionId}`)
      else startCourse(paulSessionMessage(editing.event))
    }
  }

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

  const range = `${week[0].toLocaleDateString('fr-FR', { day: 'numeric', month: 'long' })} – ${week[6].toLocaleDateString('fr-FR', { day: 'numeric', month: 'long' })}`
  // The next test: one he noted before, or a class of the timetable named « Contrôle… ».
  const upcoming = [
    ...tests.map((t) => ({ date: t.date, text: `${t.subject}, « ${t.topic} »` })),
    ...(events ?? []).filter(isTestEvent).map((e) => ({ date: e.date!, text: e.title })),
  ]
    .filter((t) => t.date >= isoDate(today))
    .sort((a, b) => a.date.localeCompare(b.date))

  return (
    <section aria-labelledby="timetable-title">
      <div className="mb-3 flex flex-wrap items-center justify-between gap-3">
        <div>
          <h2 id="timetable-title" className="text-[17px] font-semibold text-slate-900">
            Mon emploi du temps
          </h2>
          <p className="text-[14px] text-slate-600">
            Clique sur un créneau pour ajouter un cours (un contrôle : un cours nommé « Contrôle… »), une séance avec Paul ou une activité ; sur
            la cloche pour un rappel.
          </p>
        </div>
        <div className="flex flex-wrap gap-2 print:hidden">
          <button onClick={() => setImporting(true)} className="rounded-lg border border-slate-300 px-3 py-2 text-[14px] text-slate-700 hover:bg-slate-50">
            Importer
          </button>
          <button
            onClick={() => events && downloadICalendar(events, tests)}
            disabled={!events || (events.length === 0 && tests.length === 0)}
            title="Un fichier .ics pour Google Agenda, Apple Calendrier, Outlook…"
            className="rounded-lg border border-slate-300 px-3 py-2 text-[14px] text-slate-700 hover:bg-slate-50 disabled:opacity-50"
          >
            Exporter (.ics)
          </button>
          <button onClick={() => window.print()} className="rounded-lg border border-slate-300 px-3 py-2 text-[14px] text-slate-700 hover:bg-slate-50">
            Imprimer
          </button>
          <button onClick={() => newAt(phone ? week[day - 1] : firstDay(), '17:00')} className="rounded-lg bg-blue-700 px-4 py-2 text-[15px] font-semibold text-white hover:bg-blue-800">
            + Ajouter
          </button>
        </div>
      </div>

      <div className="mb-2 flex flex-wrap items-center gap-2 text-[14px]">
        <button onClick={() => setMonday(addDays(monday, -7))} className="rounded-lg border border-slate-300 px-2.5 py-1" aria-label="Semaine précédente">
          ←
        </button>
        <button onClick={() => setMonday(addDays(monday, 7))} className="rounded-lg border border-slate-300 px-2.5 py-1" aria-label="Semaine suivante">
          →
        </button>
        {!thisWeek && (
          <button onClick={() => setMonday(thisMonday)} className="rounded-lg border border-slate-300 px-2.5 py-1">
            Cette semaine
          </button>
        )}
        <span className="font-medium text-slate-800">{range}</span>
        <span className="ml-auto flex flex-wrap gap-3 text-[12px] text-slate-600">
          {KINDS.filter((k) => k.value !== 'controle').map((k) => (
            <span key={k.value} className="flex items-center gap-1">
              <span className={`h-2.5 w-2.5 rounded-full ${k.dot}`} aria-hidden="true" />
              {k.label}
            </span>
          ))}
        </span>
      </div>

      {/* The study plan of the shown week: its sessions, to place in a slot. */}
      {plan !== undefined && (
        <div className="mb-3 rounded-xl border border-emerald-200 bg-emerald-50/60 px-4 py-3 print:hidden" aria-label="Plan d’étude de la semaine">
          {plan === null ? (
            <p className="text-[14px] text-emerald-900">
              <span className="font-semibold">Pas encore de plan d’étude.</span> Fais le{' '}
              <Link to="/plan" className="font-semibold underline">
                mini-diagnostic
              </Link>{' '}
              (2 à 3 min) : Paul te prépare des séances, que tu places ici dans ta semaine.
            </p>
          ) : (
            <>
              <div className="flex flex-wrap items-baseline gap-x-3 gap-y-1">
                <p className="text-[14px] font-semibold text-emerald-900">
                  Plan d’étude{planWeek >= 1 && planItems.length > 0 ? ` · semaine ${planWeek}` : ''}
                </p>
                <p className="text-[13px] text-emerald-800">
                  {doneCount}/{plan.items.length} séances faites · {plan.sessionsPerWeek} × {plan.sessionMinutes} min par semaine
                </p>
                <Link to="/plan" className="ml-auto text-[13px] text-emerald-800 underline">
                  Refaire le plan
                </Link>
              </div>
              {planItems.length === 0 ? (
                <p className="mt-1 text-[13px] text-emerald-800">Ton plan ne prévoit pas de séance cette semaine.</p>
              ) : (
                <ul className="mt-2 flex flex-wrap gap-2">
                  {planItems.map((item) => {
                    const placed = placedFor(item)
                    const late = item.week < planWeek
                    return (
                      <li key={item.id}>
                        <button
                          type="button"
                          onClick={() => !item.done && placeItem(item)}
                          disabled={item.done}
                          className={`rounded-lg border px-2.5 py-1 text-left text-[13px] ${
                            item.done
                              ? 'border-emerald-300 bg-white text-emerald-700'
                              : placed
                                ? 'border-teal-400 bg-teal-50 text-teal-900 hover:bg-teal-100'
                                : 'border-dashed border-emerald-500 bg-white text-emerald-900 hover:bg-emerald-50'
                          }`}
                        >
                          {item.done ? '✓ ' : ''}
                          <span className="font-semibold">{item.notionTitle}</span>
                          <span className="text-slate-500">
                            {' · '}
                            {item.done
                              ? 'faite'
                              : placed
                                ? `${placed.weekly ? DAY_NAMES[placed.dayOfWeek - 1] : new Date(`${placed.date}T12:00:00`).toLocaleDateString('fr-FR', { weekday: 'long' })} ${hourLabel(placed.start)}`
                                : `${item.minutes} min, à placer`}
                            {late && !item.done ? ' · en retard' : ''}
                          </span>
                        </button>
                      </li>
                    )
                  })}
                </ul>
              )}
            </>
          )}
        </div>
      )}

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
      {events && <WeekCalendar days={days} events={events} tests={tests} onSlot={newAt} onOpen={openEvent} onBell={bell} onTest={openTest} />}

      <p className="mt-2 text-[13px] text-slate-600">
        {upcoming.length > 0
          ? `Prochain contrôle : ${upcoming[0].text}, ${longDay(upcoming[0].date)}.`
          : 'Pas de contrôle prévu. Pour en noter un, ajoute un cours en classe une seule fois et appelle-le « Contrôle de… » : Paul t’aidera à le préparer.'}
      </p>

      {importing && (
        <ImportDialog
          hasClasses={!!events?.some((e) => e.kind === 'cours')}
          onDone={() => {
            loadEvents()
            scheduleChanged()
          }}
          onClose={() => setImporting(false)}
        />
      )}

      {editing && (
        <EventEditor
          initial={editing.initial}
          editing={!!(editing.event || editing.test)}
          kinds={editing.kinds}
          subjects={subjects}
          planItem={editing.planItem}
          onClose={() => setEditing(null)}
          onSave={save}
          onDelete={editing.event || editing.test ? remove : undefined}
          onStart={editing.test || editing.event?.kind === 'paul' || (editing.event && isTestEvent(editing.event)) ? start : undefined}
        />
      )}
    </section>
  )
}
