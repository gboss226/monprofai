import { Link } from 'react-router-dom'
import { ChapterProgress } from '../../api/home'

/** « Programme de Terminale » : each chapter and how far the student is in it. */
export function ProgrammeList({ chapters, level }: { chapters: ChapterProgress[]; level: string | null }) {
  return (
    <section aria-labelledby="programme-title">
      <div className="mb-2 flex items-baseline justify-between">
        <h2 id="programme-title" className="text-[17px] font-semibold text-slate-900">
          Programme{level ? ` de ${level}` : ''}
        </h2>
        <Link to="/carte" className="text-sm text-blue-700 underline hover:text-blue-800">
          Tout voir
        </Link>
      </div>
      <ul className="border-t border-slate-200">
        {chapters.map((c) => {
          const pct = c.mastery === null ? null : Math.round(c.mastery * 100)
          return (
            <li key={c.id} className={`grid grid-cols-[3rem_1fr_auto] items-center gap-2 border-b border-slate-200 py-3 sm:grid-cols-[3.5rem_1fr_10rem_3.5rem] ${c.current ? 'bg-slate-50' : ''}`}>
              <span className="pl-1 text-[15px] text-slate-500">Ch. {c.number}</span>
              <span className={`truncate text-[15px] ${pct === null ? 'text-slate-500' : 'text-slate-900'}`}>
                <span className={c.current ? 'font-semibold' : ''}>{c.title}</span>
                {c.current && <span className="text-[13px] text-slate-500"> · en cours</span>}
              </span>
              {pct === null ? (
                <span className="text-[13px] text-slate-500 sm:col-span-2">pas commencé</span>
              ) : (
                <>
                  <span className="hidden h-1.5 overflow-hidden rounded-full bg-slate-100 sm:block" aria-hidden>
                    <span className={`block h-full rounded-full ${pct >= 50 ? 'bg-blue-700' : 'bg-amber-700'}`} style={{ width: `${pct}%` }} />
                  </span>
                  <span className="text-right text-[15px] tabular-nums text-slate-800">{pct} %</span>
                </>
              )}
            </li>
          )
        })}
      </ul>
    </section>
  )
}
