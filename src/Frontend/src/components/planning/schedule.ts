import { ScheduleEvent, ScheduleKind } from '../../api/pages'

/** The local day, « YYYY-MM-DD ». */
export const isoDate = (d: Date) =>
  `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`

/** 1 = Monday … 7 = Sunday. */
export const isoDay = (d: Date) => (d.getDay() === 0 ? 7 : d.getDay())

export const addDays = (d: Date, n: number) => new Date(d.getFullYear(), d.getMonth(), d.getDate() + n)

export const mondayOf = (d: Date) => addDays(d, 1 - isoDay(d))

/** « 08:30 » → 510. */
export const minutesOf = (time: string) => {
  const [h, m] = time.split(':').map(Number)
  return h * 60 + (m || 0)
}

/** 510 → « 08:30 ». */
export const timeOf = (minutes: number) =>
  `${String(Math.floor(minutes / 60)).padStart(2, '0')}:${String(minutes % 60).padStart(2, '0')}`

/** « 8 h », « 8 h 30 ». */
export const hourLabel = (time: string) => {
  const [h, m] = time.split(':').map(Number)
  return m ? `${h} h ${String(m).padStart(2, '0')}` : `${h} h`
}

export const occursOn = (e: ScheduleEvent, day: Date) => (e.weekly ? e.dayOfWeek === isoDay(day) : e.date === isoDate(day))

export const DAY_NAMES = ['lundi', 'mardi', 'mercredi', 'jeudi', 'vendredi', 'samedi', 'dimanche']

/**
 * The kinds of the editor: the three of the timetable, and « controle » for the tests noted before tests were classes of
 * the timetable (a test is now a class named « Contrôle… », shown in red).
 */
export type EditorKind = ScheduleKind | 'controle'

export const KINDS: { value: EditorKind; label: string; short: string; block: string; dot: string; accent: string }[] = [
  { value: 'cours', label: 'Cours en classe', short: 'Cours', block: 'border-blue-300 bg-blue-50 text-blue-950', dot: 'bg-blue-600', accent: 'border-l-blue-600 bg-blue-50 text-blue-950 hover:bg-blue-100' },
  { value: 'paul', label: 'Séance avec Paul', short: 'Paul', block: 'border-teal-300 bg-teal-50 text-teal-950', dot: 'bg-teal-600', accent: 'border-l-teal-600 bg-teal-50 text-teal-950 hover:bg-teal-100' },
  { value: 'autre', label: 'Autre activité', short: 'Autre', block: 'border-orange-300 bg-orange-50 text-orange-950', dot: 'bg-orange-500', accent: 'border-l-orange-500 bg-orange-50 text-orange-950 hover:bg-orange-100' },
  { value: 'controle', label: 'Contrôle', short: 'Contrôle', block: 'border-red-300 bg-red-50 text-red-900', dot: 'bg-red-600', accent: 'border-l-red-600 bg-red-50 text-red-900 hover:bg-red-100' },
]

/** The words that make a class a test (as the server reads them): « Contrôle de maths », « DS », « interro »… */
const TEST_WORDS = /(^|[^\p{L}])(contr[ôo]les?|ds|dst|devoirs? surveill[ée]s?|interros?|interrogations?|[ée]valuations?|examens?|bac blanc|brevet blanc|partiels?)($|[^\p{L}])/iu

export const isTestName = (title: string) => TEST_WORDS.test(title)

/** A class at school, on one day, whose name says it is a test. */
export const isTestEvent = (e: ScheduleEvent) => e.kind === 'cours' && !e.weekly && e.date !== null && isTestName(e.title)

export const kindOf = (kind: EditorKind) => KINDS.find((k) => k.value === kind) ?? KINDS[2]

export const REMINDER_CHOICES = [
  { minutes: 0, label: 'à l’heure' },
  { minutes: 5, label: '5 min avant' },
  { minutes: 10, label: '10 min avant' },
  { minutes: 15, label: '15 min avant' },
  { minutes: 30, label: '30 min avant' },
  { minutes: 60, label: '1 h avant' },
  { minutes: 120, label: '2 h avant' },
  { minutes: 1440, label: 'la veille' },
]

export const reminderLabel = (minutes: number) =>
  REMINDER_CHOICES.find((c) => c.minutes === minutes)?.label ?? `${minutes} min avant`

/** A reminder that rings now: the event, the day it happens and when it starts. */
export interface DueReminder {
  key: string
  event: ScheduleEvent
  startsAt: Date
}

/** The reminders whose time has come and whose event has not started yet (today's and tomorrow's events). */
export function dueReminders(events: ScheduleEvent[], now: Date): DueReminder[] {
  const due: DueReminder[] = []
  for (const e of events) {
    if (!e.reminder) continue
    for (const offset of [0, 1]) {
      const day = addDays(now, offset)
      if (!occursOn(e, day)) continue
      const startsAt = new Date(day.getFullYear(), day.getMonth(), day.getDate(), 0, minutesOf(e.start))
      const ringsAt = new Date(startsAt.getTime() - e.reminderMinutes * 60_000)
      if (now >= ringsAt && now < startsAt) due.push({ key: `${e.id}:${isoDate(day)}`, event: e, startsAt })
    }
  }
  return due
}

/** Tells the reminders (mounted on every page) that the timetable changed. */
export const SCHEDULE_CHANGED = 'monprofai:schedule'
export const scheduleChanged = () => window.dispatchEvent(new Event(SCHEDULE_CHANGED))

/** Asks once for the browser's notifications, when the student switches a bell on. */
export function askForNotifications() {
  if ('Notification' in window && Notification.permission === 'default') Notification.requestPermission().catch(() => {})
}

/** The message that starts a planned session with Paul. */
export const paulSessionMessage = (e: ScheduleEvent) =>
  `C’est l’heure de notre séance prévue : « ${e.title} »${e.subject && e.subject !== e.title ? ` (${e.subject})` : ''}. On commence ?`
