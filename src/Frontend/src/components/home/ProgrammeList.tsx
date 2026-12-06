import { Link } from 'react-router-dom'
import { ChapterProgress } from '../../api/home'

/**
 * « Programme de 6ème » : the chapters of the student's class in the subjects he chose in the questionnaire, subject by
 * subject, and how far he is in each. Subjects with no programme yet say that Paul works from the student's course.
 */
export function ProgrammeList({ chapters, level, missing }: { chapters: ChapterProgress[]; level: string | null; missing: string[] }) {
  const subjects = [...new Set(chapters.map((c) => c.subject))]
  return (
    <section aria-labelledby="programme-title">
      <div className="mb-2 flex items-baseline justify-between">
        <h2 id="programme-title" className="text-[17px] font-semibold text-slate-900">
          Programme{level ? ` de ${level}` : ''}
        </h2>
        <Link to="/programme" className="text-sm text-blue-700 underline hover:text-blue-800">
          Tout voir
        </Link>
      </div>
      {subjects.map((subject) => (
        <div key={subject} className="mb-4 last:mb-0">
          {subjects.length > 1 && <h3 className="mb-1 mt-3 text-[15px] font-semibold text-slate-700">{subject}</h3>}
          <ul className="border-t border-slate-200">
            {chapters.filter((c) => c.subject === subject).map((c) => (
              <ChapterRow key={c.id} chapter={c} />
            ))}
          </ul>
        </div>
      ))}
      {missing.length > 0 && (
        <p className="mt-3 rounded-lg bg-slate-50 px-3 py-2 text-[14px] leading-relaxed text-slate-600">
          {missing.filter((m) => m !== 'Autre').length > 0 && (
            <>
              {missing.filter((m) => m !== 'Autre').join(', ')} : le programme{level ? ` de ${level}` : ''} n’est pas encore détaillé ici.{' '}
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
  return (
    <li className={`grid grid-cols-[3rem_1fr_auto] items-center gap-2 border-b border-slate-200 py-3 sm:grid-cols-[3.5rem_1fr_10rem_3.5rem] ${c.current ? 'bg-slate-50' : ''}`}>
      <span className="pl-1 text-[15px] text-slate-500">Ch. {c.number}</span>
      <span className={`truncate text-[15px] ${pct === null ? 'text-slate-500' : 'text-slate-900'}`}>
        <Link to={`/programme/${c.id}`} className={`hover:underline ${c.current ? 'font-semibold' : ''}`}>
          {c.title}
        </Link>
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
}
