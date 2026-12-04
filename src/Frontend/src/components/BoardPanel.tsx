import { ReactNode, useState } from 'react'
import { BoardState, isBoardEmpty } from '../types/board'
import { Board } from './Board'

/**
 * The board beside the chat on large screens, above it on phones (folded on demand so the chat stays usable).
 * `children` adds content under the board, such as the student's sheet in a course.
 */
export function BoardPanel({
  board,
  children,
  className = 'shrink-0 border-b border-gray-200 bg-gray-100 lg:order-2 lg:w-1/2 lg:border-b-0 lg:border-l lg:overflow-y-auto',
}: {
  board: BoardState
  children?: ReactNode
  /** Placement in the page (the default puts it beside the chat on large screens). */
  className?: string
}) {
  const [open, setOpen] = useState(true)

  return (
    <section className={className} aria-label="Tableau">
      <div className="flex items-center justify-between px-3 py-2 lg:hidden">
        <span className="text-xs font-semibold uppercase tracking-wide text-gray-600">Tableau</span>
        <button
          onClick={() => setOpen(!open)}
          aria-expanded={open}
          className="text-xs font-medium text-blue-700 hover:underline"
        >
          {open ? 'Replier' : 'Afficher'}
        </button>
      </div>
      <div className={`${open ? 'block' : 'hidden'} lg:block max-h-[45vh] overflow-y-auto lg:max-h-none px-3 pb-3 lg:p-4 space-y-3`}>
        {isBoardEmpty(board) ? (
          <p className="rounded-lg border border-dashed border-gray-300 bg-white px-3 py-6 text-center text-sm text-gray-500">
            Le tableau du prof : les figures et les formules apparaîtront ici.
          </p>
        ) : (
          <Board state={board} />
        )}
        {children}
      </div>
    </section>
  )
}
