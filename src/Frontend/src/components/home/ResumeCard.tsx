import { Link } from 'react-router-dom'
import { Resume } from '../../api/home'
import { MathMarkdown } from '../MathMarkdown'
import { when } from './format'

/** « Reprendre » : the latest course, where it stopped, and the last formulas of Paul's board. */
export function ResumeCard({ resume }: { resume: Resume }) {
  return (
    <div className="grid overflow-hidden rounded-xl border border-slate-200 bg-white sm:grid-cols-[minmax(0,1fr)_minmax(0,1fr)]">
      <div className="p-5">
        <p className="text-[13px] text-slate-500">
          {resume.chapter ? `${resume.chapter} · ` : ''}
          {when(resume.updatedAt)}
        </p>
        <h3 className="mt-1 text-lg font-semibold text-slate-900">
          <MathMarkdown content={resume.title} inline />
        </h3>
        {(resume.step || resume.next) && (
          <p className="mt-1 line-clamp-3 text-[15px] leading-snug text-slate-700">
            {resume.step} {resume.next && <MathMarkdown content={resume.next} inline />}
          </p>
        )}
        <Link
          to={`/cours/c/${resume.conversationId}`}
          className="mt-4 inline-flex h-11 items-center rounded-lg bg-blue-700 px-4 text-[15px] font-semibold text-white hover:bg-blue-800"
        >
          Reprendre
        </Link>
      </div>
      {resume.formulas.length > 0 && (
        <div className="flex flex-col justify-center min-w-0 gap-2 border-t border-slate-200 bg-slate-50 px-5 py-4 text-base text-slate-800 sm:border-l sm:border-t-0" aria-label="Le tableau de Paul">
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
