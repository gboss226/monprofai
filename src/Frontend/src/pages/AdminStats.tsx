import { useEffect, useState } from 'react'
import { AdminDay, AdminModelCost, AdminStats as Stats, getAdminStats } from '../api/admin'
import { ParentFrame } from '../components/parent/ParentFrame'
import { Card, SkeletonList } from '../components/ui'

const integer = new Intl.NumberFormat('fr-FR')

/** Dollars, as the providers bill them; cents of a cent stay visible for small amounts. */
function dollars(value: number) {
  const digits = value !== 0 && Math.abs(value) < 1 ? 3 : 2
  return `${value.toLocaleString('fr-FR', { minimumFractionDigits: 2, maximumFractionDigits: digits })} $`
}

const tokens = (n: number) =>
  n >= 1_000_000 ? `${(n / 1_000_000).toLocaleString('fr-FR', { maximumFractionDigits: 1 })} M` : n >= 1000 ? `${Math.round(n / 1000)} k` : integer.format(n)

const dayLabel = (iso: string, style: 'short' | 'long' = 'short') =>
  new Date(`${iso}T12:00:00`).toLocaleDateString('fr-FR', style === 'short' ? { day: 'numeric', month: 'short' } : { weekday: 'long', day: 'numeric', month: 'long' })

const KINDS: Record<AdminModelCost['kind'], string> = { Chat: 'Texte', Speech: 'Voix', Transcription: 'Dictée' }

/** The administrator's page: is the app used, and what does the AI cost. */
export function AdminStats() {
  const [stats, setStats] = useState<Stats | null>(null)
  const [error, setError] = useState(false)

  useEffect(() => {
    getAdminStats()
      .then(setStats)
      .catch(() => setError(true))
  }, [])

  return (
    <ParentFrame home="/admin" label="Admin">
      <h1 className="text-display font-bold tracking-tight text-slate-900">Statistiques</h1>
      <p className="mt-1 text-note text-slate-500">Les 30 derniers jours, à ton heure.</p>

      {error && (
        <p className="mt-6 rounded-lg border border-red-200 bg-red-50 px-4 py-3 text-red-700" role="alert">
          Impossible de charger les statistiques. Recharge la page.
        </p>
      )}
      {!stats && !error && <SkeletonList count={3} className="mt-6 h-28 rounded-2xl" />}
      {stats && <Content stats={stats} />}
    </ParentFrame>
  )
}

function Content({ stats }: { stats: Stats }) {
  const s = stats.summary
  return (
    <>
      <div className="mt-6 grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
        <Tile
          label="Élèves actifs (7 jours)"
          value={integer.format(s.active7)}
          detail={`${s.activeToday} aujourd’hui · ${s.active30} sur 30 jours · ${s.students} inscrits (+${s.newStudents7} cette semaine)`}
        />
        <Tile label="Séances (7 jours)" value={integer.format(s.sessions7)} detail={`${s.sessionsToday} aujourd’hui · ${s.sessions30} sur 30 jours`} />
        <Tile label="Coût de l’IA (30 jours)" value={dollars(s.cost30)} detail={`${dollars(s.costToday)} aujourd’hui · ${dollars(s.cost7)} sur 7 jours`} />
        <Tile
          label="Coût par élève actif"
          value={s.costPerActiveStudent === null ? '—' : dollars(s.costPerActiveStudent)}
          detail={`Au rythme de la semaine : ≈ ${dollars(s.costMonthEstimate)} par mois`}
        />
      </div>

      {s.unpricedCalls > 0 && (
        <p className="mt-4 rounded-lg border border-amber-200 bg-amber-50 px-4 py-3 text-note text-amber-800">
          {s.unpricedCalls} appel{s.unpricedCalls > 1 ? 's' : ''} à l’IA sans prix connu : leur coût n’est pas compté. Ajoute le
          prix du modèle dans la section <code>Ai:Prices</code> de la configuration.
        </p>
      )}

      <div className="mt-6 grid gap-4 lg:grid-cols-2">
        <DayChart
          title="Séances par jour"
          days={stats.days}
          value={(d) => d.sessions}
          format={integer.format}
          tooltip={(d) => `${d.sessions} séance${d.sessions > 1 ? 's' : ''} · ${d.activeStudents} élève${d.activeStudents > 1 ? 's' : ''} · ${d.messages} messages`}
        />
        <DayChart
          title="Coût de l’IA par jour"
          days={stats.days}
          value={(d) => d.cost}
          format={dollars}
          tooltip={(d) => `${dollars(d.cost)} · ${d.aiCalls} appel${d.aiCalls > 1 ? 's' : ''}`}
        />
      </div>

      <ModelTable models={stats.models} />
    </>
  )
}

function Tile({ label, value, detail }: { label: string; value: string; detail: string }) {
  return (
    <Card as="div" className="p-4">
      <p className="text-note font-medium text-slate-500">{label}</p>
      <p className="mt-1 text-3xl font-bold tabular-nums tracking-tight text-slate-900">{value}</p>
      <p className="mt-1 text-xs text-slate-500">{detail}</p>
    </Card>
  )
}

/** One series, one hue: thin bars from the baseline, the day's figures on hover or focus. */
function DayChart({
  title,
  days,
  value,
  format,
  tooltip,
}: {
  title: string
  days: AdminDay[]
  value: (d: AdminDay) => number
  format: (n: number) => string
  tooltip: (d: AdminDay) => string
}) {
  const max = Math.max(...days.map(value), 0)
  const total = days.reduce((sum, d) => sum + value(d), 0)
  return (
    <Card className="p-4">
      <div className="flex items-baseline justify-between gap-3">
        <h2 className="text-lead font-semibold text-slate-900">{title}</h2>
        <span className="text-note text-slate-500">
          Max {format(max)} · total {format(total)}
        </span>
      </div>
      <ol className="mt-4 flex h-40 items-end gap-[2px] border-b border-slate-200" aria-label={title}>
        {days.map((d) => {
          const v = value(d)
          const label = `${dayLabel(d.date, 'long')} : ${tooltip(d)}`
          return (
            <li key={d.date} className="group relative flex h-full flex-1 items-end" tabIndex={0} aria-label={label}>
              <span
                className="w-full rounded-t-[4px] bg-blue-600 group-hover:bg-blue-700 group-focus:bg-blue-700"
                style={{ height: max > 0 && v > 0 ? `max(2px, ${(v / max) * 100}%)` : 0 }}
              />
              <span
                role="tooltip"
                className="pointer-events-none absolute bottom-full left-1/2 z-10 mb-2 hidden w-max max-w-[14rem] -translate-x-1/2 rounded-lg bg-slate-900 px-2.5 py-1.5 text-xs text-white shadow-lg group-hover:block group-focus:block"
              >
                <span className="block font-semibold">{dayLabel(d.date, 'long')}</span>
                {tooltip(d)}
              </span>
            </li>
          )
        })}
      </ol>
      <div className="mt-1 flex justify-between text-xs text-slate-400">
        <span>{dayLabel(days[0].date)}</span>
        <span>aujourd’hui</span>
      </div>
    </Card>
  )
}

function ModelTable({ models }: { models: AdminModelCost[] }) {
  return (
    <Card className="mt-6 overflow-hidden">
      <h2 className="px-4 pt-4 text-lead font-semibold text-slate-900">Coût par modèle (30 jours)</h2>
      {models.length === 0 ? (
        <p className="px-4 pb-4 pt-2 text-note text-slate-500">Aucun appel à l’IA enregistré pour l’instant.</p>
      ) : (
        <div className="mt-2 overflow-x-auto">
          <table className="w-full text-left text-sm">
            <thead className="border-b border-slate-200 text-xs uppercase tracking-wide text-slate-500">
              <tr>
                <th className="px-4 py-2 font-medium">Modèle</th>
                <th className="px-4 py-2 font-medium">Usage</th>
                <th className="px-4 py-2 text-right font-medium">Appels</th>
                <th className="px-4 py-2 text-right font-medium">Entrée</th>
                <th className="px-4 py-2 text-right font-medium">Cache</th>
                <th className="px-4 py-2 text-right font-medium">Sortie</th>
                <th className="px-4 py-2 text-right font-medium">Coût</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-slate-100 tabular-nums text-slate-700">
              {models.map((m) => (
                <tr key={`${m.provider}/${m.model}/${m.kind}`}>
                  <td className="px-4 py-2">
                    <span className="font-medium text-slate-900">{m.model}</span>
                    <span className="block text-xs text-slate-400">{m.provider}</span>
                  </td>
                  <td className="px-4 py-2">{KINDS[m.kind] ?? m.kind}</td>
                  <td className="px-4 py-2 text-right">{integer.format(m.calls)}</td>
                  {m.kind === 'Chat' ? (
                    <>
                      <td className="px-4 py-2 text-right">{tokens(m.inputTokens)}</td>
                      <td className="px-4 py-2 text-right">{tokens(m.cacheReadTokens + m.cacheWriteTokens)}</td>
                      <td className="px-4 py-2 text-right">{tokens(m.outputTokens)}</td>
                    </>
                  ) : (
                    <td className="px-4 py-2 text-right" colSpan={3}>
                      {m.characters > 0 ? `${tokens(m.characters)} caractères` : '—'}
                    </td>
                  )}
                  <td className="px-4 py-2 text-right font-medium text-slate-900">
                    {m.unpricedCalls === m.calls ? <span className="text-amber-700">prix inconnu</span> : dollars(m.cost)}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
      <p className="px-4 py-3 text-xs text-slate-400">Tokens d’entrée et de sortie, en milliers (k) ou millions (M).</p>
    </Card>
  )
}
