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
import { proposeSlots, Slot } from './slots'
import { ChevronLeftIcon, ChevronRightIcon, DownloadIcon, PlusIcon, PrinterIcon, UploadIcon } from '../icons'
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
  const [proposal, setProposal] = useState<{ item: StudyPlanItem; slot: Slot; keep: boolean }[] | null>(null)
  const [placing, setPlacing] = useState(false)

  // A proposal is for the week shown.
  useEffect(() => setProposal(null), [monday])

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

  // --- Free slots for the sessions of the week that are not placed yet.
  const unplaced = planItems.filter((i) => !i.done && !placedFor(i))
  const weekOver = isoDate(week[6]) < isoDate(today)
  const propose = () => {
    const slots = proposeSlots(unplaced, week, events ?? [])
    setProposal(unplaced.filter((i) => slots.has(i.id)).map((item) => ({ item, slot: slots.get(item.id)!, keep: true })))
  }
  const placeAll = async () => {
    if (!proposal) return
    setPlacing(true)
    try {
      for (const { item, slot, keep } of proposal) {
        if (!keep) continue
        const input = { ...blank(slot.day, slot.start, item.minutes), kind: 'paul' as const, weekly: false, title: item.notionTitle, end: slot.end, reminder: true }
        replace(await saveScheduleEvent(input as ScheduleEventInput))
      }
      if (proposal.some((p) => p.keep)) askForNotifications()
      setProposal(null)
    } catch {
      setError('Certaines séances n’ont pas pu être placées.')
    } finally {
      setPlacing(false)
    }
  }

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

  return (
    <section aria-labelledby="timetable-title">
      <h2 id="timetable-title" className="sr-only">
        Mon emploi du temps
      </h2>
      {/* Week navigation on the left, actions on the right. */}
      <div className="mb-4 flex flex-wrap items-center gap-3">
        <div className="flex items-center gap-2">
          <div className="flex overflow-hidden rounded-lg border border-slate-300 bg-white shadow-sm">
            <button
              onClick={() => setMonday(addDays(monday, -7))}
              className="px-2 py-1.5 text-slate-600 hover:bg-slate-50 hover:text-slate-900"
              aria-label="Semaine précédente"
            >
              <ChevronLeftIcon />
            </button>
            <button
              onClick={() => setMonday(thisMonday)}
              disabled={thisWeek}
              className="border-x border-slate-300 px-3 py-1.5 text-[14px] font-medium text-slate-700 hover:bg-slate-50 disabled:cursor-default disabled:text-slate-400 disabled:hover:bg-white"
            >
              Aujourd’hui
            </button>
            <button
              onClick={() => setMonday(addDays(monday, 7))}
              className="px-2 py-1.5 text-slate-600 hover:bg-slate-50 hover:text-slate-900"
              aria-label="Semaine suivante"
            >
              <ChevronRightIcon />
            </button>
          </div>
          <p className="text-[17px] font-semibold capitalize text-slate-900" aria-live="polite">
            {range}
          </p>
        </div>

        <div className="ml-auto flex flex-wrap items-center gap-2 print:hidden">
          <div className="flex overflow-hidden rounded-lg border border-slate-300 bg-white shadow-sm">
            <button
              onClick={() => setImporting(true)}
              title="Importer un emploi du temps"
              className="flex items-center gap-1.5 px-3 py-1.5 text-[14px] text-slate-700 hover:bg-slate-50"
            >
              <UploadIcon size={16} className="text-slate-500" />
              <span className="hidden sm:inline">Importer</span>
            </button>
            <button
              onClick={() => events && downloadICalendar(events, tests)}
              disabled={!events || (events.length === 0 && tests.length === 0)}
              title="Un fichier .ics pour Google Agenda, Apple Calendrier, Outlook…"
              className="flex items-center gap-1.5 border-x border-slate-300 px-3 py-1.5 text-[14px] text-slate-700 hover:bg-slate-50 disabled:opacity-50"
            >
              <DownloadIcon size={16} className="text-slate-500" />
              <span className="hidden sm:inline">Exporter</span>
            </button>
            <button
              onClick={() => window.print()}
              title="Imprimer la semaine"
              className="flex items-center gap-1.5 px-3 py-1.5 text-[14px] text-slate-700 hover:bg-slate-50"
            >
              <PrinterIcon size={16} className="text-slate-500" />
              <span className="hidden sm:inline">Imprimer</span>
            </button>
          </div>
          <button
            onClick={() => newAt(phone ? week[day - 1] : firstDay(), '17:00')}
            className="flex items-center gap-1.5 rounded-lg bg-blue-600 px-4 py-1.5 text-[15px] font-semibold text-white shadow-sm hover:bg-blue-700"
          >
            <PlusIcon size={17} />
            Ajouter
          </button>
        </div>
      </div>

      {/* The study plan of the shown week: its sessions, to place in a slot. */}
      {plan !== undefined && (
        <div className="mb-4 rounded-xl border border-emerald-200 bg-emerald-50/60 px-4 py-3 print:hidden" aria-label="Plan d’étude de la semaine">
          {plan === null ? (
            <p className="text-[14px] text-emerald-900">
              <span className="font-semibold">Pas encore de plan d’étude.</span>{' '}
              <Link to="/plan" className="font-semibold underline">
                Le créer
              </Link>
            </p>
          ) : (
            <>
              <div className="flex flex-wrap items-center gap-x-4 gap-y-2">
                <p className="text-[15px] font-semibold text-emerald-950">
                  Plan d’étude{planItems.length > 0 ? (planWeek === 1 ? ' · cette semaine' : planWeek === 2 ? ' · semaine prochaine' : planWeek > 2 ? ` · dans ${planWeek - 1} semaines` : '') : ''}
                </p>
                <div className="flex items-center gap-2 text-[13px] text-emerald-800">
                  <span className="h-1.5 w-24 overflow-hidden rounded-full bg-emerald-200" aria-hidden>
                    <span
                      className="block h-full rounded-full bg-emerald-600"
                      style={{ width: `${plan.items.length ? (doneCount / plan.items.length) * 100 : 0}%` }}
                    />
                  </span>
                  <span className="tabular-nums">
                    {doneCount}/{plan.items.length} séances
                  </span>
                  <span className="text-emerald-700/70">· {plan.sessionsPerWeek} × {plan.sessionMinutes} min / sem.</span>
                </div>
                <Link to="/plan" className="ml-auto text-[13px] font-medium text-emerald-800 hover:text-emerald-950 hover:underline">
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
                          className={`rounded-full border px-3 py-1 text-left text-[13px] transition ${
                            item.done
                              ? 'border-emerald-300 bg-white text-emerald-700'
                              : placed
                                ? 'border-teal-400 bg-teal-50 text-teal-900 hover:bg-teal-100'
                                : late
                                  ? 'border-dashed border-amber-500 bg-white text-amber-900 hover:bg-amber-50'
                                  : 'border-dashed border-emerald-500 bg-white text-emerald-900 hover:bg-emerald-50'
                          }`}
                          title={item.done ? undefined : placed ? 'Voir la séance' : 'Placer cette séance dans ta semaine'}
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
                            {late && !item.done ? <span className="font-semibold text-amber-700"> · en retard</span> : ''}
                          </span>
                        </button>
                      </li>
                    )
                  })}
                </ul>
              )}
              {unplaced.length > 0 && !weekOver && !proposal && (
                <button
                  type="button"
                  onClick={propose}
                  className="mt-3 rounded-lg bg-emerald-600 px-3.5 py-1.5 text-[13px] font-semibold text-white shadow-sm hover:bg-emerald-700"
                >
                  Trouver des créneaux pour {unplaced.length > 1 ? `mes ${unplaced.length} séances` : 'ma séance'}
                </button>
              )}
              {proposal && (
                <div className="mt-3 rounded-lg border border-emerald-200 bg-white p-3">
                  {proposal.length === 0 ? (
                    <p className="text-[13px] text-slate-600">Pas de créneau libre cette semaine entre tes cours et tes activités. Place-les à la main.</p>
                  ) : (
                    <>
                      <p className="text-[13px] font-semibold text-slate-800">Créneaux libres proposés :</p>
                      <ul className="mt-2 space-y-1.5">
                        {proposal.map((p, i) => (
                          <li key={p.item.id}>
                            <label className="flex cursor-pointer items-center gap-2 text-[13px] text-slate-700">
                              <input
                                type="checkbox"
                                checked={p.keep}
                                onChange={() => setProposal((all) => all!.map((x, j) => (j === i ? { ...x, keep: !x.keep } : x)))}
                                className="h-4 w-4 accent-emerald-600"
                              />
                              <span className="font-semibold capitalize">
                                {DAY_NAMES[isoDay(p.slot.day) - 1]} {p.slot.day.getDate()}
                              </span>
                              <span className="tabular-nums">
                                {hourLabel(p.slot.start)}–{hourLabel(p.slot.end)}
                              </span>
                              <span className="truncate text-slate-500">· {p.item.notionTitle}</span>
                            </label>
                          </li>
                        ))}
                      </ul>
                      {proposal.length < unplaced.length && (
                        <p className="mt-2 text-[12px] text-slate-500">
                          {unplaced.length - proposal.length} séance(s) sans créneau libre : place-les à la main.
                        </p>
                      )}
                    </>
                  )}
                  <div className="mt-3 flex gap-2">
                    {proposal.some((p) => p.keep) && (
                      <button
                        type="button"
                        onClick={placeAll}
                        disabled={placing}
                        className="rounded-lg bg-emerald-600 px-3.5 py-1.5 text-[13px] font-semibold text-white hover:bg-emerald-700 disabled:opacity-60"
                      >
                        {placing ? 'Placement…' : `Placer ${proposal.filter((p) => p.keep).length > 1 ? 'ces séances' : 'cette séance'}`}
                      </button>
                    )}
                    <button type="button" onClick={() => setProposal(null)} className="rounded-lg px-3 py-1.5 text-[13px] text-slate-600 hover:bg-slate-100">
                      Annuler
                    </button>
                  </div>
                </div>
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
              className={`shrink-0 rounded-lg px-2.5 py-1.5 text-[13px] ${day === i + 1 ? 'bg-blue-600 font-semibold text-white' : 'bg-slate-100 text-slate-700'}`}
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
      {!events && !error && <div className="h-96 animate-pulse rounded-xl border border-slate-200 bg-slate-50" aria-label="Chargement…" />}
      {events && <WeekCalendar days={days} events={events} tests={tests} onSlot={newAt} onOpen={openEvent} onBell={bell} onTest={openTest} />}
      {events && (
        <div className="mt-3 flex flex-wrap items-center gap-x-4 gap-y-1 text-[12px] text-slate-500">
          {KINDS.filter((k) => k.value !== 'controle').map((k) => (
            <span key={k.value} className="flex items-center gap-1.5">
              <span className={`h-2.5 w-2.5 rounded-sm ${k.dot}`} aria-hidden="true" />
              {k.label}
            </span>
          ))}
          <span className="ml-auto hidden print:hidden sm:inline">Clique sur un créneau vide pour ajouter une activité.</span>
        </div>
      )}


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
          onDiagnostic={
            editing.test?.subject
              ? () => navigate(`/diagnostic?matiere=${encodeURIComponent(editing.test!.subject)}`)
              : undefined
          }
        />
      )}
    </section>
  )
}
