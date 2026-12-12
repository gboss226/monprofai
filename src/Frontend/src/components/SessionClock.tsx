import { useEffect, useState } from 'react'
import { TimerIcon } from './icons'

const clock = (ms: number) => {
  const s = Math.floor(ms / 1000)
  const h = Math.floor(s / 3600)
  const mm = String(Math.floor((s % 3600) / 60)).padStart(h ? 2 : 1, '0')
  const ss = String(s % 60).padStart(2, '0')
  return h ? `${h}:${mm}:${ss}` : `${mm}:${ss}`
}

/** Time spent since `since` (an ISO date; the moment it is shown when absent). */
export function SessionClock({ since, label = 'Durée de la séance', className = '' }: { since?: string; label?: string; className?: string }) {
  const [start] = useState(() => {
    const at = since ? Date.parse(since) : NaN
    return Number.isNaN(at) || at > Date.now() ? Date.now() : at
  })
  const [now, setNow] = useState(() => Date.now())
  useEffect(() => {
    const id = window.setInterval(() => setNow(Date.now()), 1000)
    return () => window.clearInterval(id)
  }, [])
  return (
    <span className={`inline-flex items-center gap-2 tabular-nums ${className}`} title={label}>
      <TimerIcon size={17} />
      {clock(now - start)}
      <span className="sr-only">{label}</span>
    </span>
  )
}
