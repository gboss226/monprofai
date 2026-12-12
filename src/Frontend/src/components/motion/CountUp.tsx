import { useEffect, useState } from 'react'
import { useInView, usePrefersReducedMotion } from './useInView'

const easeOutCubic = (t: number) => 1 - Math.pow(1 - t, 3)

/** A number that counts up from 0 when it scrolls into view, written the French way (3 000). */
export function CountUp({
  to,
  duration = 1400,
  prefix = '',
  suffix = '',
  className = '',
}: {
  to: number
  duration?: number
  prefix?: string
  suffix?: string
  className?: string
}) {
  const [ref, inView] = useInView<HTMLSpanElement>({ threshold: 0.6 })
  const reduced = usePrefersReducedMotion()
  const [value, setValue] = useState(0)

  useEffect(() => {
    if (!inView) return
    if (reduced) {
      setValue(to)
      return
    }
    let frame = 0
    const start = performance.now()
    const tick = (now: number) => {
      const progress = Math.min(1, (now - start) / duration)
      setValue(Math.round(easeOutCubic(progress) * to))
      if (progress < 1) frame = requestAnimationFrame(tick)
    }
    frame = requestAnimationFrame(tick)
    return () => cancelAnimationFrame(frame)
  }, [inView, reduced, to, duration])

  return (
    <span ref={ref} className={`tabular-nums ${className}`}>
      {/* Screen readers get the final number, not every step of the animation. */}
      <span aria-hidden="true">
        {prefix}
        {value.toLocaleString('fr-FR')}
        {suffix}
      </span>
      <span className="sr-only">
        {prefix}
        {to.toLocaleString('fr-FR')}
        {suffix}
      </span>
    </span>
  )
}
