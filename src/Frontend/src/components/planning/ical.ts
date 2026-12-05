import { ScheduleEvent, ScheduleEventInput, SchoolTest } from '../../api/pages'
import { SUBJECTS } from '../../types/learnerProfile'
import { addDays, isoDate, isoDay, isTestName, kindOf, mondayOf, timeOf } from './schedule'

/*
 * The timetable as a calendar file (iCalendar, .ics): what Google Agenda, Apple Calendrier, Outlook, Pronote and the
 * ENT read and write. Export: every activity, weekly ones repeating, with their reminder. Import: the classes of the
 * file, a class seen on the same day and hours in several weeks becoming a weekly one.
 */

/** Local wall time, « 20261207T080000 ». */
const stamp = (day: Date, time: string) => `${isoDate(day).replace(/-/g, '')}T${time.replace(':', '')}00`

const escape = (text: string) => text.replace(/\\/g, '\\\\').replace(/;/g, '\\;').replace(/,/g, '\\,').replace(/\r?\n/g, '\\n')

/** Lines of at most 75 characters, the next ones starting with a space. */
const fold = (line: string) => {
  const parts: string[] = []
  for (let i = 0; i < line.length; i += 73) parts.push((i ? ' ' : '') + line.slice(i, i + 73))
  return parts.join('\r\n')
}

const BYDAY = ['MO', 'TU', 'WE', 'TH', 'FR', 'SA', 'SU']

export function toICalendar(events: ScheduleEvent[], tests: SchoolTest[], now = new Date()): string {
  const utc = now.toISOString().replace(/[-:]/g, '').replace(/\.\d{3}/, '')
  const monday = mondayOf(now)
  const lines = ['BEGIN:VCALENDAR', 'VERSION:2.0', 'PRODID:-//MonProfIA//Emploi du temps//FR', 'CALSCALE:GREGORIAN', 'X-WR-CALNAME:Mon emploi du temps']

  for (const e of events) {
    const day = e.weekly ? addDays(monday, e.dayOfWeek - 1) : new Date(`${e.date}T12:00:00`)
    lines.push('BEGIN:VEVENT', `UID:${e.id}@monprofai`, `DTSTAMP:${utc}`, `DTSTART:${stamp(day, e.start)}`, `DTEND:${stamp(day, e.end)}`)
    if (e.weekly) lines.push(`RRULE:FREQ=WEEKLY;BYDAY=${BYDAY[e.dayOfWeek - 1]}`)
    lines.push(`SUMMARY:${escape(e.title)}`)
    if (e.location) lines.push(`LOCATION:${escape(e.location)}`)
    lines.push(`DESCRIPTION:${escape(kindOf(e.kind).label + (e.subject ? ` · ${e.subject}` : ''))}`, `CATEGORIES:${escape(kindOf(e.kind).label)}`)
    if (e.reminder)
      lines.push('BEGIN:VALARM', 'ACTION:DISPLAY', `DESCRIPTION:${escape(e.title)}`, `TRIGGER:-PT${e.reminderMinutes}M`, 'END:VALARM')
    lines.push('END:VEVENT')
  }

  for (const t of tests) {
    const d = t.date.replace(/-/g, '')
    const next = isoDate(addDays(new Date(`${t.date}T12:00:00`), 1)).replace(/-/g, '')
    lines.push(
      'BEGIN:VEVENT',
      `UID:${t.id}@monprofai`,
      `DTSTAMP:${utc}`,
      `DTSTART;VALUE=DATE:${d}`,
      `DTEND;VALUE=DATE:${next}`,
      `SUMMARY:${escape(`Contrôle de ${t.subject} : ${t.topic}`)}`,
      'CATEGORIES:Contrôle',
      'END:VEVENT'
    )
  }
  lines.push('END:VCALENDAR')
  return lines.map(fold).join('\r\n') + '\r\n'
}

export function downloadICalendar(events: ScheduleEvent[], tests: SchoolTest[]) {
  const blob = new Blob([toICalendar(events, tests)], { type: 'text/calendar;charset=utf-8' })
  const url = URL.createObjectURL(blob)
  const a = document.createElement('a')
  a.href = url
  a.download = 'emploi-du-temps.ics'
  a.click()
  setTimeout(() => URL.revokeObjectURL(url), 1000)
}

// --- Import.

interface RawEvent {
  summary: string
  location: string
  start: Date
  end: Date
  weekly: boolean
}

/** « 20261207T080000Z », « 20261207T080000 » (wall time, with or without TZID); null for a whole day. */
function parseDate(value: string): Date | null {
  const m = /^(\d{4})(\d{2})(\d{2})T(\d{2})(\d{2})(\d{2})?(Z?)$/.exec(value.trim())
  if (!m) return null
  const [, y, mo, d, h, mi, s, z] = m
  return z
    ? new Date(Date.UTC(+y, +mo - 1, +d, +h, +mi, +(s ?? 0)))
    : new Date(+y, +mo - 1, +d, +h, +mi, +(s ?? 0))
}

const unescape = (text: string) => text.replace(/\\n/gi, ' ').replace(/\\([,;\\])/g, '$1').trim()

function readEvents(text: string): { events: RawEvent[]; skipped: number } {
  // Unfold the lines that go on on the next one.
  const lines = text.replace(/\r\n[ \t]/g, '').replace(/\n[ \t]/g, '').split(/\r?\n/)
  const events: RawEvent[] = []
  let skipped = 0
  let current: Record<string, string> | null = null
  for (const line of lines) {
    if (line === 'BEGIN:VEVENT') current = {}
    else if (line === 'END:VEVENT' && current) {
      const start = current.DTSTART ? parseDate(current.DTSTART) : null
      const end = current.DTEND ? parseDate(current.DTEND) : null
      const rrule = current.RRULE ?? ''
      if (!start || !end || end <= start || isoDate(start) !== isoDate(end) || (rrule && !/FREQ=WEEKLY/.test(rrule)) || /INTERVAL=[2-9]/.test(rrule))
        skipped++
      else
        events.push({
          summary: unescape(current.SUMMARY ?? ''),
          location: unescape(current.LOCATION ?? ''),
          start,
          end,
          weekly: /FREQ=WEEKLY/.test(rrule),
        })
      current = null
    } else if (current) {
      const colon = line.indexOf(':')
      if (colon < 0) continue
      const name = line.slice(0, colon).split(';')[0].toUpperCase()
      if (!(name in current)) current[name] = line.slice(colon + 1)
    }
  }
  return { events, skipped }
}

const plain = (s: string) => s.normalize('NFD').replace(/[\u0300-\u036f]/g, '').toLowerCase()

const ALIASES: [RegExp, string][] = [
  [/\bmath/, 'Mathématiques'],
  [/\bfran[cç]/, 'Français'],
  [/\b(hist|geo|hg\b|histoire)/, 'Histoire-Géographie'],
  [/\b(anglais|lv1 ang|english|ang\b)/, 'Anglais'],
  [/\b(svt|sciences de la vie)/, 'SVT'],
  [/\b(physique|chimie|pc\b|sp\b)/, 'Physique-Chimie'],
  [/\btechno/, 'Technologie'],
]

/** The subject a class name speaks of (« MATHEMATIQUES », « Hist-Géo 5B »), if one of the list. */
export function guessSubject(name: string): string | null {
  const p = plain(name)
  const exact = SUBJECTS.find((s) => s !== 'Autre' && p.includes(plain(s)))
  if (exact) return exact
  return ALIASES.find(([re]) => re.test(p))?.[1] ?? null
}

/** « MATHEMATIQUES » → « Mathématiques » when it is just the subject; the name as it is otherwise. */
function titleOf(summary: string, subject: string | null) {
  const name = summary.replace(/\s+/g, ' ').trim()
  if (subject && name === name.toUpperCase() && plain(name).replace(/[^a-z]/g, '').length <= plain(subject).length + 2) return subject
  return name.slice(0, 80)
}

export interface ImportPlan {
  events: ScheduleEventInput[]
  weekly: number
  once: number
  /** Events of the file not taken: whole days, several days, other repetitions, past ones. */
  skipped: number
}

/**
 * The classes of a calendar file. A class found on the same weekday and hours in two different weeks or more (the way
 * Pronote and the ENT export each class one by one) becomes a weekly class; the others are kept once, from today to a
 * year from now.
 */
export function planImport(text: string, today = new Date()): ImportPlan {
  const { events, skipped: unreadable } = readEvents(text)
  let skipped = unreadable
  const time = (d: Date) => timeOf(d.getHours() * 60 + d.getMinutes())

  const groups = new Map<string, RawEvent[]>()
  for (const e of events) {
    const key = [e.summary.toLowerCase(), isoDay(e.start), time(e.start), time(e.end), e.location.toLowerCase(), e.weekly].join('|')
    groups.set(key, [...(groups.get(key) ?? []), e])
  }

  // A file of one week only (a timetable exported for a week): all its classes come back every week.
  const oneWeek = new Set(events.map((e) => isoDate(mondayOf(e.start)))).size === 1

  const from = isoDate(today)
  const until = isoDate(addDays(today, 365))
  const result: ScheduleEventInput[] = []
  let weekly = 0
  let once = 0
  for (const group of groups.values()) {
    const first = group[0]
    const subject = guessSubject(first.summary)
    const base = {
      kind: 'cours' as const,
      title: titleOf(first.summary, subject) || subject || 'Cours',
      subject,
      location: first.location.slice(0, 60) || null,
      start: time(first.start),
      end: time(first.end),
      reminder: false,
      reminderMinutes: 15,
    }
    const weeks = new Set(group.map((e) => isoDate(mondayOf(e.start))))
    if (first.weekly || weeks.size >= 2 || (oneWeek && !isTestName(first.summary))) {
      result.push({ ...base, weekly: true, dayOfWeek: isoDay(first.start), date: null })
      weekly++
      continue
    }
    for (const e of group) {
      const day = isoDate(e.start)
      if (day < from || day > until) {
        skipped++
        continue
      }
      result.push({ ...base, weekly: false, dayOfWeek: isoDay(e.start), date: day })
      once++
    }
  }
  result.sort((a, b) => a.dayOfWeek - b.dayOfWeek || a.start.localeCompare(b.start))
  return { events: result, weekly, once, skipped }
}

