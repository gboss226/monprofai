import { ReactNode, useState } from 'react'
import { BoardState, isBoardEmpty } from '../types/board'
import { Board } from './Board'

/**
 * The board beside the chat on large screens, above it on phones (folded on demand so the chat stays usable).
 * The board sits in a card with its title; `children` adds content under it, such as the student's sheet in a course.
 */
export function BoardPanel({
  board,
  children,
  title = 'Tableau',
  subtitle,
  className = 'shrink-0 border-b border-gray-200 bg-gray-100 lg:order-2 lg:w-1/2 lg:border-b-0 lg:border-l lg:overflow-y-auto',
}: {
  board: BoardState
  children?: ReactNode
  /** Title of the board's card ("Tableau de Paul"). */
  title?: string
  /** Shown on the right of the title (the step of the course). */
  subtitle?: ReactNode
  /** Placement in the page (the default puts it beside the chat on large screens). */
  className?: string
}) {
  const [open, setOpen] = useState(true)

  return (
    <section className={className} aria-label={title}>
      <div className="flex items-center justify-between px-3 py-2 lg:hidden">
        <span className="text-xs font-semibold uppercase tracking-wide text-gray-600">{title}</span>
        <button onClick={() => setOpen(!open)} aria-expanded={open} className="text-xs font-medium text-indigo-700 hover:underline">
          {open ? 'Replier' : 'Afficher'}
        </button>
      </div>
      <div className={`${open ? 'block' : 'hidden'} lg:block max-h-[45vh] overflow-y-auto lg:max-h-none px-3 pb-3 lg:p-5 space-y-4`}>
        <div className="rounded-2xl border border-slate-200 bg-white p-4 shadow-sm lg:p-6">
          <div className="mb-4 hidden items-baseline gap-3 lg:flex">
            <h2 className="font-semibold text-slate-900">{title}</h2>
            {subtitle && <span className="ml-auto text-[13px] text-slate-500">{subtitle}</span>}
          </div>
          {isBoardEmpty(board) ? (
            <p className="rounded-xl border border-dashed border-slate-300 px-3 py-6 text-center text-sm text-slate-500">
              Les formules et les figures du prof apparaîtront ici.
            </p>
          ) : (
            <Board state={board} />
          )}
        </div>
        {children}
      </div>
    </section>
  )
}
