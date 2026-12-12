import { CSSProperties, ReactNode } from 'react'
import { useInView } from './useInView'

type Variant = 'up' | 'left' | 'right' | 'zoom'

/**
 * Fades its content in (and slides it a little) the first time it scrolls into view.
 * `delay` (ms) staggers neighbours: give each card of a grid 0, 80, 160…
 */
export function Reveal({
  children,
  delay = 0,
  variant = 'up',
  className = '',
  as: Tag = 'div',
}: {
  children: ReactNode
  delay?: number
  variant?: Variant
  className?: string
  as?: 'div' | 'section' | 'li' | 'article' | 'span'
}) {
  const [ref, inView] = useInView<HTMLElement>()
  const style: CSSProperties = delay ? { transitionDelay: `${delay}ms` } : {}

  return (
    <Tag
      // The ref type is the same for every tag listed in `as`.
      ref={ref as never}
      style={style}
      className={`reveal reveal-${variant} ${inView ? 'is-visible' : ''} ${className}`}
    >
      {children}
    </Tag>
  )
}
