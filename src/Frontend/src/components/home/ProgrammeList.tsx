import { useState } from 'react'
import { Link } from 'react-router-dom'
import { ChapterProgress } from '../../api/home'
import { ChevronRightIcon } from '../icons'
import { Pill, masteryTone } from '../ui'

/** How many chapters per subject before « Voir tout ». */
const SHOWN = 5

function levelOf(mastery: number | null) {
  const tone = masteryTone(mastery)
  return { ...tone, badge: tone.pill }
}

/**
 * « Programme de Terminale » : subject by subject, where he is. The chapters he has started (and the current one) come
 * first, then the next ones; the rest is one click away.
 */
export function ProgrammeList({ chapters, level, missing }: { chapters: ChapterProgress[]; level: string | null; missing: string[] }) {
  const subjects = [...new Set(chapters.map((c) => c.subject))]
  const [expanded, setExpanded] = useState<Record<string, boolean>>({})
  const otherMissing = missing.filter((m) => m !== 'Autre')

  return (
    <section aria-labelledby="programme-title">
      <div className="mb-3 flex items-baseline justify-between">
        <h2 id="programme-title" className="text-lead font-semibold text-slate-900">
          Programme{level ? ` de ${level}` : ''}
        </h2>
        <Link to="/programme" className="flex items-center gap-0.5 text-sm font-medium text-blue-600 hover:text-blue-700">
          Tout voir
          <ChevronRightIcon size={15} />
        </Link>
      </div>
      <div className="space-y-4">
        {subjects.map((subject) => {
          const all = chapters.filter((c) => c.subject === subject)
          const started = all.filter((c) => c.mastery !== null).length
          const overall = Math.round((all.reduce((n, c) => n + (c.mastery ?? 0), 0) / all.length) * 100)
          // Started / current first (programme order), then the next not started.
          const ordered = [...all.filter((c) => c.mastery !== null || c.current), ...all.filter((c) => c.mastery === null && !c.current)]
          const open = expanded[subject]
          const shown = open ? all : ordered.slice(0, SHOWN).sort((a, b) => a.number - b.number)
          return (
            <div key={subject} className="overflow-hidden rounded-2xl border border-slate-200 bg-white shadow-sm">
              <div className="flex items-center gap-3 border-b border-slate-100 px-4 py-3">
                <span className="min-w-0 flex-1">
                  <span className="block text-body font-semibold text-slate-900">{subject}</span>
                  <span className="block text-xs text-slate-500">
                    {started}/{all.length} chapitres commencés
                  </span>
                </span>
                <span className="h-1.5 w-20 overflow-hidden rounded-full bg-slate-100" aria-hidden>
                  <span className="block h-full rounded-full bg-blue-600" style={{ width: `${overall}%` }} />
                </span>
                <span className="w-10 text-right text-note font-semibold tabular-nums text-slate-700">{overall} %</span>
              </div>
              <ul className="divide-y divide-slate-100">
                {shown.map((c) => (
                  <ChapterRow key={c.id} chapter={c} />
                ))}
              </ul>
              {all.length > SHOWN && (
                <button
                  onClick={() => setExpanded((e) => ({ ...e, [subject]: !open }))}
                  className="w-full border-t border-slate-100 py-2 text-note font-medium text-slate-600 transition hover:bg-slate-50 hover:text-slate-900"
                >
                  {open ? 'Afficher moins' : `Voir les ${all.length - shown.length} autres chapitres`}
                </button>
              )}
            </div>
          )
        })}
      </div>
      {missing.length > 0 && (
        <p className="mt-3 rounded-xl bg-slate-50 px-4 py-3 text-sm leading-relaxed text-slate-600">
          {otherMissing.length > 0 && (
            <>
              {otherMissing.join(', ')} : le programme{level ? ` de ${level}` : ''} n’est pas encore détaillé ici.{' '}
            </>
          )}
          Paul t’aide quand même : commence un cours et joins le support de ton professeur.
        </p>
      )}
    </section>
  )
}

function ChapterRow({ chapter: c }: { chapter: ChapterProgress }) {
  const pct = c.mastery === null ? null : Math.round(c.mastery * 100)
  const level = levelOf(c.mastery)
  return (
    <li>
      <Link to={`/programme/${c.id}`} className={`group flex items-center gap-3 px-4 py-2.5 transition hover:bg-slate-50 ${c.current ? 'bg-blue-50/50' : ''}`}>
        <span className={`flex h-7 w-7 shrink-0 items-center justify-center rounded-md text-xs font-bold tabular-nums ${level.badge}`}>{c.number}</span>
        <span className="flex min-w-0 flex-1 items-center gap-2">
          <span className={`truncate text-sm ${pct === null ? 'text-slate-500' : 'font-medium text-slate-900'}`}>{c.title}</span>
          {c.current && <Pill tone="blue">En cours</Pill>}
        </span>
        {pct === null ? (
          <span className="text-xs text-slate-400">Pas commencé</span>
        ) : (
          <span className="flex items-center gap-2">
            <span className="hidden h-1.5 w-16 overflow-hidden rounded-full bg-slate-100 sm:block" aria-hidden>
              <span className={`block h-full rounded-full ${level.bar}`} style={{ width: `${Math.max(pct, 3)}%` }} />
            </span>
            <span className={`w-9 text-right text-note font-medium tabular-nums ${level.text}`}>{pct} %</span>
          </span>
        )}
      </Link>
    </li>
  )
}
