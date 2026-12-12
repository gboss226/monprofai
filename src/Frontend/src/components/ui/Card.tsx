import { HTMLAttributes } from 'react'

/** The white card of the pages: thin slate border, large rounding, light shadow. */
export function Card({ className = '', as: Tag = 'section', ...rest }: HTMLAttributes<HTMLElement> & { as?: 'section' | 'div' | 'article' | 'li' }) {
  return <Tag className={`rounded-2xl border border-slate-200 bg-white shadow-sm ${className}`} {...rest} />
}
