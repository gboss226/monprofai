import { Link } from 'react-router-dom'
import { Resume } from '../../api/home'
import { MathMarkdown } from '../MathMarkdown'
import { ChevronRightIcon, HistoryIcon } from '../icons'
import { when } from './format'

/** « Reprendre » : the latest course, where it stopped, and the last formulas of Paul's board. */
export function ResumeCard({ resume }: { resume: Resume }) {
  // « Exemple guidé, étape 2 sur 4. » → a progress bar.
  const steps = resume.step?.match(/(\d+)\s+sur\s+(\d+)/)
  const done = steps ? Number(steps[1]) : 0
  const total = steps ? Number(steps[2]) : 0

  return (
    <div className="grid overflow-hidden rounded-2xl border border-slate-200 bg-white shadow-sm sm:grid-cols-[minmax(0,1.3fr)_minmax(0,1fr)]">
      <div className="flex flex-col p-5">
        <p className="flex flex-wrap items-center gap-x-2 gap-y-1 text-[13px] text-slate-500">
          <HistoryIcon size={14} className="text-slate-400" />
          {when(resume.updatedAt)}
          {resume.chapter && <span className="rounded-full bg-blue-50 px-2 py-0.5 text-[12px] font-medium text-blue-700">{resume.chapter}</span>}
        </p>
        <h3 className="mt-2 text-[19px] font-semibold leading-snug text-slate-900">
          <MathMarkdown content={resume.title} inline />
        </h3>
        {total > 0 && (
          <div className="mt-2 flex items-center gap-2 text-[13px] text-slate-500">
            <span className="h-1.5 w-24 overflow-hidden rounded-full bg-slate-100" aria-hidden>
              <span className="block h-full rounded-full bg-blue-600" style={{ width: `${(done / total) * 100}%` }} />
            </span>
            {resume.step}
          </div>
        )}
        {resume.next && (
          <p className="mt-3 line-clamp-3 border-l-2 border-slate-200 pl-3 text-[14px] leading-relaxed text-slate-600">
            {!total && resume.step ? `${resume.step} ` : ''}
            <MathMarkdown content={resume.next} inline />
          </p>
        )}
        <Link
          to={`/cours/c/${resume.conversationId}`}
          className="mt-4 inline-flex h-10 w-fit items-center gap-1.5 rounded-lg bg-blue-600 px-4 text-[15px] font-semibold text-white shadow-sm transition hover:bg-blue-700"
        >
          Reprendre
          <ChevronRightIcon size={17} />
        </Link>
      </div>
      {resume.formulas.length > 0 && (
        <div className="flex min-w-0 flex-col justify-center gap-2 border-t border-slate-200 bg-slate-50 px-5 py-4 text-base text-slate-800 sm:border-l sm:border-t-0" aria-label="Le tableau de Paul">
          <p className="text-[11px] font-semibold uppercase tracking-wide text-slate-400">Au tableau</p>
          {resume.formulas.map((latex, i) => (
            <div key={i} className="overflow-x-auto [scrollbar-width:none]">
              <MathMarkdown content={`$${latex}$`} inline />
            </div>
          ))}
        </div>
      )}
    </div>
  )
}
