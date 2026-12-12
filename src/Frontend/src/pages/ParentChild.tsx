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
import { WeekStrip } from '../components/home/WeekStrip'
import { CheckIcon, ChevronRightIcon, PlusIcon } from '../components/icons'
import { MathMarkdown } from '../components/MathMarkdown'
import { firstName, ParentFrame } from '../components/parent/ParentFrame'

export type ParentTab = 'suivi' | 'programme' | 'seances'

const plural = (n: number, word: string) => `${n} ${word}${n > 1 ? 's' : ''}`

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

  const stop = async () => {
    if (!child || !window.confirm(`Ne plus suivre ${firstName(child.name)} ? Il faudra un nouveau code pour le suivre à nouveau.`)) return
    try {
      await removeChild(child.id)
      navigate('/parent')
    } catch {
      setError(true)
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
                className={`whitespace-nowrap rounded-full px-3.5 py-1.5 text-[14px] font-medium ${
                  c.id === childId ? 'bg-blue-600 text-white' : 'bg-slate-100 text-slate-700 hover:bg-slate-200'
                }`}
              >
                {firstName(c.name)}
              </Link>
            ))}
          <Link
            to="/parent/ajouter"
            className="flex items-center gap-1 whitespace-nowrap rounded-full px-3 py-1.5 text-[14px] font-medium text-slate-500 hover:bg-slate-100 hover:text-blue-700"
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
          <h1 className="text-[26px] font-bold tracking-tight text-slate-900">
            {firstName(child.name)}
            {child.level && <span className="ml-3 text-[17px] font-medium text-slate-500">{child.level}</span>}
          </h1>
          <p className="mt-0.5 text-[14px] text-slate-500">
            {child.lastActivity ? `Dernière activité : ${when(child.lastActivity)}` : 'Pas encore d’activité'}
          </p>
          <nav aria-label="Suivi" className="mb-6 mt-4 flex gap-6 border-b border-slate-200 text-[15px]">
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
            <button onClick={stop} className="mt-10 text-[13px] text-slate-500 hover:text-red-700 hover:underline">
              Ne plus suivre {firstName(child.name)}
            </button>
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
  return { data, placeholder: error ? <Problem /> : data ? null : <p className="text-slate-500">Chargement…</p> }
}

function Section({ title, children }: { title: string; children: ReactNode }) {
  return (
    <section>
      <h2 className="mb-3 text-[17px] font-semibold text-slate-900">{title}</h2>
      {children}
    </section>
  )
}

const card = 'rounded-2xl border border-slate-200 bg-white shadow-sm'
const Nothing = ({ children }: { children: ReactNode }) => <p className={`${card} px-4 py-3 text-[15px] text-slate-500`}>{children}</p>

// ---------- Suivi ----------

function Overview({ id }: { id: string }) {
  const { data, placeholder } = useLoaded<ChildOverview>(() => getChildOverview(id))
  if (!data) return placeholder
  const week = data.weeks[data.weeks.length - 1]
  return (
    <div className="grid gap-8 lg:grid-cols-2">
      <div className="space-y-8">
        <Section title="Cette semaine">
          <WeekStrip week={week} />
        </Section>
        <Section title="Régularité">
          <Regularity weeks={data.weeks} />
        </Section>
        <Section title="Contrôles à venir">
          {data.tests.length === 0 ? (
            <Nothing>Aucun contrôle noté.</Nothing>
          ) : (
            <ul className={`${card} divide-y divide-slate-100`}>
              {data.tests.map((t, i) => (
                <li key={i} className="px-4 py-3">
                  <p className="text-[15px] font-medium text-slate-900">{t.topic}</p>
                  <p className="text-[13px] text-slate-500">{[t.subject, longDay(t.date)].filter(Boolean).join(' · ')}</p>
                </li>
              ))}
            </ul>
          )}
        </Section>
      </div>
      <div className="space-y-8">
        <Section title="Plan d’étude">
          {data.plans.length === 0 ? <Nothing>Pas encore de plan d’étude.</Nothing> : <div className="space-y-3">{data.plans.map((p) => <Plan key={p.id} plan={p} />)}</div>}
        </Section>
        <Section title="Ce qui bloque">
          {data.blocks.length === 0 ? (
            <Nothing>Rien de particulier en ce moment.</Nothing>
          ) : (
            <ul className={`${card} divide-y divide-slate-100`}>
              {data.blocks.map((b) => (
                <li key={b.notionId} className="px-4 py-3">
                  <p className="text-[15px] font-medium text-slate-900">{b.title}</p>
                  <p className="text-[13px] text-slate-500">
                    {b.subject}
                    {b.since && ` · difficulté ${when(b.since)}`}
                  </p>
                  {b.from && <p className="mt-0.5 text-[13px] text-amber-800">Vient de : {b.from}</p>}
                </li>
              ))}
            </ul>
          )}
        </Section>
      </div>
    </div>
  )
}

/** The last weeks, one line each: days worked and time. */
function Regularity({ weeks }: { weeks: ChildWeek[] }) {
  const max = Math.max(60, ...weeks.map((w) => w.totalMinutes))
  return (
    <ul className={`${card} divide-y divide-slate-100`}>
      {[...weeks].reverse().map((w, i) => (
        <li key={w.monday} className="flex items-center gap-3 px-4 py-2.5 text-[14px]">
          <span className="w-32 shrink-0 text-slate-700">
            {i === 0
              ? 'Cette semaine'
              : i === 1
                ? 'Semaine dernière'
                : `Sem. du ${new Date(`${w.monday}T12:00:00`).toLocaleDateString('fr-FR', { day: 'numeric', month: 'short' })}`}
          </span>
          <span className="h-1.5 min-w-0 flex-1 overflow-hidden rounded-full bg-slate-100" aria-hidden>
            <span className="block h-full rounded-full bg-blue-600" style={{ width: `${(w.totalMinutes / max) * 100}%` }} />
          </span>
          <span className="w-12 shrink-0 text-right text-slate-500">{plural(w.activeDays, 'jour')}</span>
          <span className="w-16 shrink-0 text-right font-medium tabular-nums text-slate-900">{w.total}</span>
        </li>
      ))}
    </ul>
  )
}

function Plan({ plan }: { plan: ChildPlan }) {
  return (
    <div className={card}>
      <div className="border-b border-slate-100 px-4 py-3">
        {plan.subjects.length > 0 && <p className="text-[13px] font-medium text-slate-500">{plan.subjects.join(', ')}</p>}
        <p className="text-[15px] font-semibold text-slate-900">
          {plan.done} sur {plural(plan.thisWeek.length, 'séance')} cette semaine
          {plan.succeeded > 0 && <span className="font-medium text-emerald-700">, {plural(plan.succeeded, 'réussie')}</span>}
        </p>
      </div>
      <ul className="px-4 py-2">
        {plan.thisWeek.map((s, i) => (
          <li key={i} className="flex items-start gap-2.5 py-1.5 text-[14px]">
            <span
              aria-hidden
              className={`mt-0.5 flex h-[18px] w-[18px] shrink-0 items-center justify-center rounded-full ${
                s.succeeded ? 'bg-emerald-600 text-white' : s.done ? 'bg-blue-600 text-white' : 'border border-slate-300'
              }`}
            >
              {s.done && <CheckIcon size={11} strokeWidth={3} />}
            </span>
            <span className="min-w-0 flex-1 text-slate-800">{s.title}</span>
            <span className="shrink-0 text-slate-500">{s.succeeded ? 'Réussie' : s.done ? 'Faite' : `${s.minutes} min`}</span>
          </li>
        ))}
      </ul>
      {plan.lastWeek && (
        <p className="border-t border-slate-100 px-4 py-2.5 text-[13px] text-slate-600">
          Semaine dernière : {plan.lastWeek.done} sur {plural(plan.lastWeek.planned, 'séance')}, {plural(plan.lastWeek.succeeded, 'réussie')}
        </p>
      )}
    </div>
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
                  <span className="min-w-0 flex-1 text-[15px] text-slate-900">
                    {c.number}. {c.title}
                  </span>
                  <MasteryBar value={c.mastery} />
                </button>
                {open === c.id && (
                  <ul className="border-t border-slate-100 bg-slate-50/60 py-1.5 pl-11 pr-4">
                    {c.notions.map((n) => (
                      <li key={n.id} className="flex flex-wrap items-center justify-between gap-x-3 py-1.5 text-[14px] text-slate-700">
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

function Sessions({ id }: { id: string }) {
  const { data, placeholder } = useLoaded<ChildSession[]>(() => getChildSessions(id))
  if (!data) return placeholder
  if (data.length === 0) return <Nothing>Pas encore de séance.</Nothing>
  return (
    <>
      <ul className={`${card} divide-y divide-slate-100`}>
        {data.map((s) => (
          <li key={s.id} className="px-4 py-3.5">
            <p className="text-[15px] font-semibold text-slate-900">{s.title}</p>
            <p className="text-[13px] text-slate-500">
              {[
                s.chapter,
                when(s.startedAt),
                `${s.minutes} min`,
                s.exercises > 0 && `${plural(s.exercises, 'exercice')}, ${plural(s.succeeded, 'réussi')}`,
              ]
                .filter(Boolean)
                .join(' · ')}
            </p>
            {s.summary && (
              <div className="mt-1.5 text-[14px] text-slate-700">
                <MathMarkdown content={s.summary} />
              </div>
            )}
          </li>
        ))}
      </ul>
      <p className="mt-3 text-[13px] text-slate-500">Le contenu des conversations reste entre ton enfant et Paul.</p>
    </>
  )
}
