import { ReactNode, useEffect, useState } from 'react'
import { Link, NavLink, useNavigate, useParams } from 'react-router-dom'
import {
  Child,
  ChildOverview,
  ChildPlan,
  ChildSession,
  ChildWeek,
  getChildOverview,
  getChildProgramme,
  getChildSessions,
  listChildren,
  removeChild,
} from '../api/parents'
import { Programme } from '../api/pages'
import { MasteryBar } from '../components/AppShell'
import { longDay, when } from '../components/home/format'
import { shortDay } from '../components/home/format'
import { CalendarIcon, CheckIcon, ChevronRightIcon, PlusIcon, TimerIcon } from '../components/icons'
import { subjectLook } from '../store/subjectStore'
import { SkeletonList } from '../components/ui'
import { MathMarkdown } from '../components/MathMarkdown'
import { firstName, ParentFrame } from '../components/parent/ParentFrame'

export type ParentTab = 'suivi' | 'programme' | 'seances'

const plural = (n: number, word: string) => `${n} ${word}${n > 1 ? 's' : ''}`
const cap = (t: string) => (t ? t.charAt(0).toUpperCase() + t.slice(1) : t)
const DAY_MS = 86_400_000
const daysUntil = (date: string) => {
  const now = new Date()
  return Math.round((new Date(`${date}T00:00:00`).getTime() - new Date(now.getFullYear(), now.getMonth(), now.getDate()).getTime()) / DAY_MS)
}
const fmtMinutes = (m: number) => (m >= 60 ? `${Math.floor(m / 60)} h${m % 60 ? ` ${String(m % 60).padStart(2, '0')}` : ''}` : `${m} min`)

/** The child a parent follows, read only: the week, the programme, the sessions. The child is picked in the header. */
export function ParentChild({ tab }: { tab: ParentTab }) {
  const { childId = '' } = useParams()
  const navigate = useNavigate()
  const [children, setChildren] = useState<Child[] | null>(null)
  const [error, setError] = useState(false)

  useEffect(() => {
    listChildren()
      .then(setChildren)
      .catch(() => setError(true))
  }, [])

  const child = children?.find((c) => c.id === childId)
  const base = `/parent/${childId}`

  const [confirming, setConfirming] = useState(false)
  const [stopping, setStopping] = useState(false)
  useEffect(() => setConfirming(false), [childId])

  const stop = async () => {
    if (!child) return
    setStopping(true)
    try {
      await removeChild(child.id)
      navigate('/parent')
    } catch {
      setError(true)
      setStopping(false)
    }
  }

  return (
    <ParentFrame
      bar={
        <nav aria-label="Enfants" className="flex gap-1.5 overflow-x-auto [scrollbar-width:none]">
          {children && children.length > 1 &&
            children.map((c) => (
              <Link
                key={c.id}
                to={tab === 'suivi' ? `/parent/${c.id}` : `/parent/${c.id}/${tab}`}
                aria-current={c.id === childId ? 'true' : undefined}
                className={`whitespace-nowrap rounded-full px-3.5 py-1.5 text-sm font-medium ${
                  c.id === childId ? 'bg-blue-600 text-white' : 'bg-slate-100 text-slate-700 hover:bg-slate-200'
                }`}
              >
                {cap(firstName(c.name))}
              </Link>
            ))}
          <Link
            to="/parent/ajouter"
            className="flex items-center gap-1 whitespace-nowrap rounded-full px-3 py-1.5 text-sm font-medium text-slate-500 hover:bg-slate-100 hover:text-blue-700"
          >
            <PlusIcon size={15} />
            Ajouter un enfant
          </Link>
        </nav>
      }
    >
      {error && <Problem />}
      {children && !child && !error && (
        <p className="text-slate-700">
          Tu ne suis pas cet enfant.{' '}
          <Link to="/parent" className="font-medium text-blue-700 hover:underline">
            Retour
          </Link>
        </p>
      )}
      {child && (
        <>
          <div className="flex items-center gap-4">
            <span className="flex h-12 w-12 shrink-0 items-center justify-center rounded-full bg-brand text-lg font-bold text-white" aria-hidden>
              {cap(firstName(child.name)).charAt(0)}
            </span>
            <div className="min-w-0">
              <h1 className="flex flex-wrap items-center gap-2 text-2xl font-bold tracking-tight text-slate-900">
                {cap(firstName(child.name))}
                {child.level && (
                  <span className="rounded-full bg-white px-2.5 py-0.5 text-note font-semibold text-slate-600 ring-1 ring-slate-200">{child.level}</span>
                )}
              </h1>
              <p className="text-sm text-slate-500">
                {child.lastActivity ? `Dernière activité ${when(child.lastActivity)}` : 'Pas encore d’activité'}
              </p>
            </div>
          </div>
          <nav aria-label="Suivi" className="mb-6 mt-4 flex gap-6 border-b border-slate-200 text-body">
            {(
              [
                [base, 'Suivi'],
                [`${base}/programme`, 'Programme'],
                [`${base}/seances`, 'Séances'],
              ] as const
            ).map(([to, label]) => (
              <NavLink
                key={to}
                to={to}
                end
                className={({ isActive }) =>
                  `-mb-px border-b-2 pb-2.5 ${isActive ? 'border-blue-600 font-semibold text-blue-700' : 'border-transparent text-slate-600 hover:text-slate-900'}`
                }
              >
                {label}
              </NavLink>
            ))}
          </nav>
          {/* key: another child starts from an empty page, never from the previous one's data. */}
          {tab === 'suivi' && <Overview key={child.id} id={child.id} />}
          {tab === 'programme' && <ProgrammeView key={child.id} id={child.id} />}
          {tab === 'seances' && <Sessions key={child.id} id={child.id} />}
          {tab === 'suivi' && (
            <div className="mt-12 flex flex-wrap items-center justify-end gap-3 border-t border-slate-200 pt-5">
              {confirming ? (
                <>
                  <p className="mr-auto text-sm text-slate-700">
                    Ne plus suivre {cap(firstName(child.name))} ? <span className="text-slate-500">Il faudra un nouveau code.</span>
                  </p>
                  <button
                    onClick={() => setConfirming(false)}
                    className="rounded-lg px-3 py-1.5 text-sm text-slate-600 hover:bg-slate-100"
                  >
                    Annuler
                  </button>
                  <button
                    onClick={stop}
                    disabled={stopping}
                    className="rounded-lg bg-red-600 px-3.5 py-1.5 text-sm font-semibold text-white shadow-sm hover:bg-red-700 disabled:opacity-60"
                  >
                    {stopping ? 'Un instant…' : 'Confirmer'}
                  </button>
                </>
              ) : (
                <button
                  onClick={() => setConfirming(true)}
                  className="flex items-center gap-1.5 rounded-lg border border-slate-200 bg-white px-3 py-1.5 text-note font-medium text-slate-500 transition hover:border-red-200 hover:bg-red-50 hover:text-red-700"
                >
                  <svg viewBox="0 0 24 24" width={14} height={14} fill="none" stroke="currentColor" strokeWidth={2} strokeLinecap="round" aria-hidden>
                    <circle cx="9" cy="8" r="4" />
                    <path d="M2 21c0-4 3-7 7-7s7 3 7 7M17 8h5" />
                  </svg>
                  Ne plus suivre {cap(firstName(child.name))}
                </button>
              )}
            </div>
          )}
        </>
      )}
    </ParentFrame>
  )
}

const Problem = () => (
  <p className="rounded-lg border border-red-200 bg-red-50 px-4 py-3 text-red-700" role="alert">
    Impossible de charger ces informations. Recharge la page.
  </p>
)

/** Loads what a tab shows. */
function useLoaded<T>(load: () => Promise<T>) {
  const [data, setData] = useState<T | null>(null)
  const [error, setError] = useState(false)
  useEffect(() => {
    let here = true
    load()
      .then((d) => here && setData(d))
      .catch(() => here && setError(true))
    return () => {
      here = false
    }
    // The tab is mounted again for another child.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [])
  return { data, placeholder: error ? <Problem /> : data ? null : <SkeletonList count={3} className="h-20 rounded-2xl" /> }
}

function Section({ title, children }: { title: string; children: ReactNode }) {
  return (
    <section>
      <h2 className="mb-3 text-lead font-semibold text-slate-900">{title}</h2>
      {children}
    </section>
  )
}

const card = 'rounded-2xl border border-slate-200 bg-white shadow-sm'
const Nothing = ({ children }: { children: ReactNode }) => <p className={`${card} px-4 py-3 text-body text-slate-500`}>{children}</p>

// ---------- Suivi ----------

function Overview({ id }: { id: string }) {
  const { data, placeholder } = useLoaded<ChildOverview>(() => getChildOverview(id))
  if (!data) return placeholder
  const week = data.weeks[data.weeks.length - 1]
  const previous = data.weeks.length > 1 ? data.weeks[data.weeks.length - 2] : null
  const sessions = data.plans.reduce((n, p) => n + p.thisWeek.length, 0)
  const sessionsDone = data.plans.reduce((n, p) => n + p.done, 0)
  const nextTest = data.tests[0]
  const testIn = nextTest ? daysUntil(nextTest.date) : null
  const trend = previous ? week.totalMinutes - previous.totalMinutes : 0

  return (
    <div className="space-y-6">
      {/* At a glance */}
      <div className="grid grid-cols-2 gap-3 lg:grid-cols-4">
        <Kpi
          label="Temps cette semaine"
          value={fmtMinutes(week.totalMinutes)}
          hint={
            previous
              ? trend === 0
                ? 'comme la semaine dernière'
                : `${trend > 0 ? '+' : '−'}${fmtMinutes(Math.abs(trend))} vs sem. dernière`
              : undefined
          }
          tone={previous ? (trend > 0 ? 'good' : trend < 0 ? 'bad' : undefined) : undefined}
        />
        <Kpi label="Jours de travail" value={`${week.activeDays}/7`} hint={previous ? `${previous.activeDays}/7 la semaine dernière` : undefined} />
        <Kpi
          label="Séances du plan"
          value={sessions > 0 ? `${sessionsDone}/${sessions}` : '—'}
          hint={sessions > 0 ? 'faites cette semaine' : 'pas de plan d’étude'}
          tone={sessions > 0 && sessionsDone === sessions ? 'good' : undefined}
        />
        <Kpi
          label="Prochain contrôle"
          value={testIn === null ? '—' : testIn === 0 ? 'Aujourd’hui' : testIn === 1 ? 'Demain' : `Dans ${testIn} j`}
          hint={nextTest ? nextTest.subject || nextTest.topic : 'aucun noté'}
          tone={testIn !== null && testIn <= 3 ? 'bad' : undefined}
        />
      </div>

      <div className="grid gap-6 lg:grid-cols-2">
        <Section title="Temps de travail">
          <WorkTime weeks={data.weeks} />
        </Section>
        <Section title="Plan d’étude">
          {data.plans.length === 0 ? (
            <Nothing>Pas encore de plan d’étude.</Nothing>
          ) : (
            <ul className={`${card} divide-y divide-slate-100`}>
              {data.plans.map((p) => (
                <Plan key={p.id} plan={p} />
              ))}
            </ul>
          )}
        </Section>
      </div>

      <div className="grid gap-6 lg:grid-cols-2">
        <Section title="Contrôles à venir">
          {data.tests.length === 0 ? (
            <Nothing>Aucun contrôle noté.</Nothing>
          ) : (
            <ul className={`${card} divide-y divide-slate-100`}>
              {data.tests.map((t, i) => {
                const d = daysUntil(t.date)
                return (
                  <li key={i} className="flex items-center gap-3 px-4 py-3">
                    <span
                      className={`flex h-10 w-10 shrink-0 flex-col items-center justify-center rounded-lg ${d <= 3 ? 'bg-red-50 text-red-700' : 'bg-slate-100 text-slate-600'}`}
                    >
                      <span className="text-sm font-bold leading-none tabular-nums">{d}</span>
                      <span className="text-3xs uppercase">{d > 1 ? 'jours' : 'jour'}</span>
                    </span>
                    <span className="min-w-0 flex-1">
                      <span className="block truncate text-body font-medium text-slate-900">{t.topic}</span>
                      <span className="block text-note text-slate-500">{[t.subject, longDay(t.date)].filter(Boolean).join(' · ')}</span>
                    </span>
                  </li>
                )
              })}
            </ul>
          )}
        </Section>
        <Section title="Ce qui bloque">
          {data.blocks.length === 0 ? (
            <Nothing>Rien de particulier en ce moment.</Nothing>
          ) : (
            <ul className={`${card} divide-y divide-slate-100`}>
              {data.blocks.map((b) => (
                <li key={b.notionId} className="flex items-start gap-3 px-4 py-3">
                  <span className="mt-1.5 h-2 w-2 shrink-0 rounded-full bg-amber-500" aria-hidden />
                  <span className="min-w-0 flex-1">
                    <span className="block text-body font-medium text-slate-900">{b.title}</span>
                    <span className="block text-note text-slate-500">
                      {b.subject}
                      {b.since && ` · ${when(b.since)}`}
                    </span>
                    {b.from && <span className="mt-0.5 block text-note text-amber-800">Vient de : {b.from}</span>}
                  </span>
                </li>
              ))}
            </ul>
          )}
        </Section>
      </div>
    </div>
  )
}

function Kpi({ label, value, hint, tone }: { label: string; value: string; hint?: string; tone?: 'good' | 'bad' }) {
  return (
    <div className={`${card} px-4 py-3.5`}>
      <p className="text-xs font-medium text-slate-500">{label}</p>
      <p className="mt-1 text-title font-bold leading-tight tabular-nums text-slate-900">{value}</p>
      {hint && (
        <p className={`mt-0.5 truncate text-xs ${tone === 'good' ? 'text-emerald-700' : tone === 'bad' ? 'text-red-600' : 'text-slate-500'}`}>{hint}</p>
      )}
    </div>
  )
}

/** This week day by day, then the last weeks. */
function WorkTime({ weeks }: { weeks: ChildWeek[] }) {
  const week = weeks[weeks.length - 1]
  const maxDay = Math.max(30, ...week.days.map((d) => d.minutes))
  const maxWeek = Math.max(60, ...weeks.map((w) => w.totalMinutes))
  return (
    <div className={card}>
      <ol className="grid grid-cols-7 gap-2 px-4 pt-4" aria-label="Minutes par jour cette semaine">
        {week.days.map((d) => (
          <li key={d.date} className="flex flex-col items-center gap-1.5">
            <span className="flex h-20 w-full items-end justify-center rounded-md bg-slate-50" title={d.minutes ? `${d.minutes} min` : 'Rien'}>
              {d.minutes > 0 && (
                <span
                  className={`w-full max-w-[1.75rem] rounded-md ${d.isToday ? 'bg-blue-600' : 'bg-blue-400'}`}
                  style={{ height: `${Math.max(8, (d.minutes / maxDay) * 100)}%` }}
                />
              )}
            </span>
            <span className={`text-xs ${d.isToday ? 'font-bold text-blue-700' : 'text-slate-500'}`}>{shortDay(d.date).replace('.', '')}</span>
          </li>
        ))}
      </ol>
      <ul className="mt-4 divide-y divide-slate-100 border-t border-slate-100">
        {[...weeks].reverse().slice(1).map((w, i) => (
          <li key={w.monday} className="flex items-center gap-3 px-4 py-2 text-note">
            <span className="w-28 shrink-0 text-slate-600">
              {i === 0 ? 'Sem. dernière' : `Sem. du ${new Date(`${w.monday}T12:00:00`).toLocaleDateString('fr-FR', { day: 'numeric', month: 'short' })}`}
            </span>
            <span className="h-1.5 min-w-0 flex-1 overflow-hidden rounded-full bg-slate-100" aria-hidden>
              <span className="block h-full rounded-full bg-slate-400" style={{ width: `${(w.totalMinutes / maxWeek) * 100}%` }} />
            </span>
            <span className="w-14 shrink-0 text-right text-slate-500">{plural(w.activeDays, 'jour')}</span>
            <span className="w-14 shrink-0 text-right font-medium tabular-nums text-slate-800">{fmtMinutes(w.totalMinutes)}</span>
          </li>
        ))}
      </ul>
    </div>
  )
}

/** One subject's plan: a line with its progress this week; open to see the sessions. */
function Plan({ plan }: { plan: ChildPlan }) {
  const [open, setOpen] = useState(false)
  const subject = plan.subjects.length === 1 ? plan.subjects[0] : null
  const look = subject ? subjectLook(subject) : null
  const total = plan.thisWeek.length
  return (
    <li>
      <button onClick={() => setOpen((v) => !v)} aria-expanded={open} className="flex w-full items-center gap-3 px-4 py-3 text-left hover:bg-slate-50">
        {look ? (
          <span className={`flex h-9 w-9 shrink-0 items-center justify-center rounded-lg ${look.tile}`} aria-hidden>
            <look.Icon size={17} />
          </span>
        ) : (
          <span className="flex h-9 w-9 shrink-0 items-center justify-center rounded-lg bg-slate-100 text-slate-500" aria-hidden>
            <CalendarIcon size={17} />
          </span>
        )}
        <span className="min-w-0 flex-1">
          <span className="block truncate text-body font-semibold text-slate-900">{look?.label ?? (plan.subjects.join(', ') || 'Toutes les matières')}</span>
          <span className="block text-xs text-slate-500">
            {plan.lastWeek ? `Sem. dernière : ${plan.lastWeek.done}/${plan.lastWeek.planned}` : 'Première semaine'}
          </span>
        </span>
        <span className="h-1.5 w-16 overflow-hidden rounded-full bg-slate-100" aria-hidden>
          <span className="block h-full rounded-full bg-blue-600" style={{ width: `${total ? (plan.done / total) * 100 : 0}%` }} />
        </span>
        <span className="w-10 text-right text-sm font-semibold tabular-nums text-slate-800">
          {plan.done}/{total}
        </span>
        <ChevronRightIcon size={16} className={`shrink-0 text-slate-400 transition-transform ${open ? 'rotate-90' : ''}`} />
      </button>
      {open && (
        <ul className="border-t border-slate-100 bg-slate-50/60 px-4 py-2">
          {plan.thisWeek.map((s, i) => (
            <li key={i} className="flex items-center gap-2.5 py-1.5 text-sm">
              <span
                aria-hidden
                className={`flex h-[18px] w-[18px] shrink-0 items-center justify-center rounded-full ${
                  s.succeeded ? 'bg-emerald-500 text-white' : s.done ? 'bg-blue-600 text-white' : 'border border-slate-300 bg-white'
                }`}
              >
                {s.done && <CheckIcon size={11} strokeWidth={3} />}
              </span>
              <span className="min-w-0 flex-1 truncate text-slate-800">{s.title}</span>
              <span className={`shrink-0 text-note ${s.succeeded ? 'text-emerald-700' : s.done ? 'text-blue-700' : 'text-slate-500'}`}>
                {s.succeeded ? 'Réussie' : s.done ? 'Faite' : (
                  <span className="flex items-center gap-1">
                    <TimerIcon size={12} />
                    {s.minutes} min
                  </span>
                )}
              </span>
            </li>
          ))}
        </ul>
      )}
    </li>
  )
}

// ---------- Programme ----------

function ProgrammeView({ id }: { id: string }) {
  const { data, placeholder } = useLoaded<Programme>(() => getChildProgramme(id))
  const [open, setOpen] = useState<string | null>(null)
  if (!data) return placeholder
  if (data.subjects.length === 0) return <Nothing>Le programme apparaîtra quand le questionnaire de départ sera rempli.</Nothing>
  return (
    <div className="space-y-8">
      {data.subjects.map((s) => (
        <Section key={s.code} title={s.name}>
          <ul className={`${card} divide-y divide-slate-100`}>
            {s.chapters.map((c) => (
              <li key={c.id}>
                <button
                  onClick={() => setOpen(open === c.id ? null : c.id)}
                  aria-expanded={open === c.id}
                  className="flex w-full flex-wrap items-center gap-x-3 gap-y-1 px-4 py-3 text-left hover:bg-slate-50"
                >
                  <ChevronRightIcon size={16} className={`shrink-0 text-slate-400 transition ${open === c.id ? 'rotate-90' : ''}`} />
                  <span className="min-w-0 flex-1 text-body text-slate-900">
                    {c.number}. {c.title}
                  </span>
                  <MasteryBar value={c.mastery} />
                </button>
                {open === c.id && (
                  <ul className="border-t border-slate-100 bg-slate-50/60 py-1.5 pl-11 pr-4">
                    {c.notions.map((n) => (
                      <li key={n.id} className="flex flex-wrap items-center justify-between gap-x-3 py-1.5 text-sm text-slate-700">
                        {n.title}
                        <MasteryBar value={n.mastery} />
                      </li>
                    ))}
                  </ul>
                )}
              </li>
            ))}
          </ul>
        </Section>
      ))}
    </div>
  )
}

// ---------- Séances ----------

/** « Aujourd'hui », « Hier », « Dimanche 6 décembre ». */
function dayLabel(iso: string) {
  const d = new Date(iso)
  const today = new Date()
  const start = (x: Date) => new Date(x.getFullYear(), x.getMonth(), x.getDate()).getTime()
  const diff = Math.round((start(today) - start(d)) / DAY_MS)
  if (diff === 0) return 'Aujourd’hui'
  if (diff === 1) return 'Hier'
  return cap(d.toLocaleDateString('fr-FR', { weekday: 'long', day: 'numeric', month: 'long' }))
}

function Sessions({ id }: { id: string }) {
  const { data, placeholder } = useLoaded<ChildSession[]>(() => getChildSessions(id))
  if (!data) return placeholder
  if (data.length === 0) return <Nothing>Pas encore de séance.</Nothing>

  const days: { label: string; sessions: ChildSession[] }[] = []
  for (const session of data) {
    const label = dayLabel(session.startedAt)
    if (days.at(-1)?.label !== label) days.push({ label, sessions: [] })
    days.at(-1)!.sessions.push(session)
  }
  const minutes = data.reduce((n, x) => n + x.minutes, 0)

  return (
    <div className="space-y-6">
      <p className="text-sm text-slate-500">
        <span className="font-semibold text-slate-900">{plural(data.length, 'séance')}</span> · {fmtMinutes(minutes)} au total
      </p>
      {days.map((day) => (
        <section key={day.label}>
          <h2 className="mb-2 text-note font-semibold uppercase tracking-wide text-slate-500">{day.label}</h2>
          <ul className={`${card} divide-y divide-slate-100`}>
            {day.sessions.map((x) => (
              <SessionItem key={x.id} session={x} />
            ))}
          </ul>
        </section>
      ))}
      <p className="text-note text-slate-400">Les conversations restent privées : tu vois les résumés de Paul.</p>
    </div>
  )
}

function SessionItem({ session: x }: { session: ChildSession }) {
  const [open, setOpen] = useState(false)
  const time = new Date(x.startedAt).toLocaleTimeString('fr-FR', { hour: '2-digit', minute: '2-digit' })
  return (
    <li className="px-4 py-3.5">
      <div className="flex items-start gap-3">
        <span className="w-11 shrink-0 pt-0.5 text-note tabular-nums text-slate-400">{time}</span>
        <div className="min-w-0 flex-1">
          <p className="text-body font-semibold text-slate-900">{x.title}</p>
          <div className="mt-1 flex flex-wrap items-center gap-1.5 text-xs">
            {x.chapter && <span className="truncate rounded-full bg-blue-50 px-2 py-0.5 font-medium text-blue-700">{x.chapter}</span>}
            <span className="flex items-center gap-1 rounded-full bg-slate-100 px-2 py-0.5 text-slate-600">
              <TimerIcon size={11} />
              {fmtMinutes(x.minutes)}
            </span>
            {x.exercises > 0 && (
              <span className="rounded-full bg-emerald-50 px-2 py-0.5 font-medium text-emerald-700">
                {x.succeeded}/{x.exercises} exercice{x.exercises > 1 ? 's' : ''} réussi{x.succeeded > 1 ? 's' : ''}
              </span>
            )}
          </div>
          {x.summary && (
            <div className="mt-2">
              <div className={`text-sm leading-relaxed text-slate-600 ${open ? '' : 'line-clamp-2'}`}>
                <MathMarkdown content={x.summary} />
              </div>
              <button onClick={() => setOpen((v) => !v)} className="mt-1 text-note font-medium text-blue-600 hover:underline">
                {open ? 'Réduire' : 'Lire le résumé'}
              </button>
            </div>
          )}
        </div>
      </div>
    </li>
  )
}
