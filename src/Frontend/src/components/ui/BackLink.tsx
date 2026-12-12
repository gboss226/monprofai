import { ReactNode } from 'react'
import { Link } from 'react-router-dom'
import { ChevronLeftIcon } from '../icons'

/** « ‹ Réviser » : back to the page this one comes from, above the title. */
export function BackLink({ to, children, className = '' }: { to: string; children: ReactNode; className?: string }) {
  return (
    <Link to={to} className={`mb-4 inline-flex items-center gap-1 text-sm font-medium text-slate-600 hover:text-slate-900 ${className}`}>
      <ChevronLeftIcon size={16} />
      {children}
    </Link>
  )
}
