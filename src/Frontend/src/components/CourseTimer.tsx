import { useEffect, useState } from 'react'
import { PauseIcon, PlayIcon } from './icons'

export type TimerMode = 'indicatif' | 'defi' | 'examen'

/** A timer set by the tutor. Times are in ms since the epoch; a pause shifts the start forward when it ends. */
export interface TimerState {
  mode: TimerMode
  label: string
  parts: { label: string; minutes: number }[]
  startedAt: number
  pausedAt: number | null
  /** The end was already handled (message to the tutor or notice): not again after a reload. */
  ended: boolean
  /** Set by Paul while he is still writing the exercise: it starts once his answer is complete. */
  waiting?: boolean
}

/** Starts a timer that was waiting for the exercise, from now. */
export const startTimer = (t: TimerState): TimerState => (t.waiting ? { ...t, waiting: false, startedAt: Date.now(), pausedAt: null } : t)

export const totalMs = (t: TimerState) => t.parts.reduce((sum, p) => sum + p.minutes, 0) * 60_000
export const elapsedMs = (t: TimerState, now = Date.now()) => Math.max(0, (t.pausedAt ?? now) - t.startedAt)

export function pauseTimer(t: TimerState): TimerState {
  return t.pausedAt ? t : { ...t, pausedAt: Date.now() }
}

export function resumeTimer(t: TimerState): TimerState {
  return t.pausedAt ? { ...t, startedAt: t.startedAt + (Date.now() - t.pausedAt), pausedAt: null } : t
}

/** The part being worked on and the time left in it. */
export function currentPart(t: TimerState, elapsed: number) {
  let start = 0
  for (let i = 0; i < t.parts.length; i++) {
    const end = start + t.parts[i].minutes * 60_000
    if (elapsed < end) return { index: i, left: end - elapsed }
    start = end
  }
  return { index: t.parts.length - 1, left: 0 }
}

const clock = (ms: number) => {
  const seconds = Math.ceil(ms / 1000)
  const h = Math.floor(seconds / 3600)
  const m = Math.floor((seconds % 3600) / 60)
  const s = seconds % 60
  return `${h ? `${h}:${String(m).padStart(2, '0')}` : m}:${String(s).padStart(2, '0')}`
}

const STYLE: Record<TimerMode, { badge: string; name: string; bar: string }> = {
  indicatif: { badge: 'bg-sky-100 text-sky-900', name: 'Chrono indicatif', bar: 'bg-sky-500' },
  defi: { badge: 'bg-orange-100 text-orange-900', name: 'Mode défi', bar: 'bg-orange-500' },
  examen: { badge: 'bg-rose-100 text-rose-900', name: 'Examen', bar: 'bg-rose-500' },
}

interface Props {
  timer: TimerState
  onPause: () => void
  onResume: () => void
  /** The student turns the timer off. */
  onDisable: () => void
  /** The time is up (called once per timer, while it runs). */
  onEnd: () => void
  className?: string
}

/** The countdown shown to the student, with the current part of an exam. He can pause it or turn it off. */
export function CourseTimer({ timer, onPause, onResume, onDisable, onEnd, className = '' }: Props) {
  const [now, setNow] = useState(Date.now())
  const total = totalMs(timer)
  useEffect(() => {
    if (timer.pausedAt || timer.waiting) return
    const id = window.setInterval(() => setNow(Date.now()), 500)
    // In a background tab the interval slows down: the end is also set on its own, to the second.
    const end = window.setTimeout(() => setNow(Date.now()), Math.max(0, timer.startedAt + total - Date.now()) + 50)
    return () => {
      window.clearInterval(id)
      window.clearTimeout(end)
    }
  }, [timer.pausedAt, timer.waiting, timer.startedAt, total])

  const elapsed = timer.waiting ? 0 : elapsedMs(timer, now)
  const over = !timer.waiting && elapsed >= total
  useEffect(() => {
    if (over && !timer.ended) onEnd()
  }, [over, timer.ended, onEnd])

  const part = currentPart(timer, elapsed)
  const style = STYLE[timer.mode]
  const left = Math.max(0, total - elapsed)
  const urgent = !over && left <= 60_000 && timer.mode !== 'indicatif'
  const paused = Boolean(timer.pausedAt)

  return (
    <div
      className={`rounded-xl border border-slate-200 bg-white px-3 py-2 text-left shadow-sm ${className}`}
      role="timer"
      aria-label={`${style.name} : ${over ? 'temps écoulé' : `${clock(left)} restantes`}`}
    >
      <div className="flex items-center gap-2">
        <span className={`rounded-full px-2 py-0.5 text-2xs font-semibold ${style.badge}`}>{style.name}</span>
        <span className="min-w-0 flex-1 truncate text-xs text-slate-600">
          {timer.parts.length > 1 ? `${timer.parts[part.index].label} (${part.index + 1}/${timer.parts.length})` : timer.label}
        </span>
        <span className={`font-mono text-lg font-semibold tabular-nums ${over ? 'text-slate-400' : urgent ? 'text-red-600 animate-pulse' : 'text-slate-900'}`}>
          {over ? '0:00' : clock(left)}
        </span>
      </div>

      <div className="mt-1.5 flex h-1.5 gap-0.5 overflow-hidden rounded-full bg-slate-100" aria-hidden>
        {timer.parts.map((p, i) => {
          const before = timer.parts.slice(0, i).reduce((s, x) => s + x.minutes, 0) * 60_000
          const done = Math.min(1, Math.max(0, (elapsed - before) / (p.minutes * 60_000)))
          return (
            <div key={i} className="h-full bg-slate-200" style={{ flex: p.minutes }}>
              <div className={`h-full ${style.bar} ${paused ? 'opacity-50' : ''}`} style={{ width: `${done * 100}%` }} />
            </div>
          )
        })}
      </div>

      <div className="mt-1.5 flex items-center gap-2 text-xs">
        {timer.waiting && <span className="text-slate-500">Le chrono démarre dès que Paul a fini d’écrire le sujet.</span>}
        {timer.parts.length > 1 && !over && !timer.waiting && <span className="text-slate-500">Partie : {clock(part.left)}</span>}
        {over && (
          <span className="text-slate-600">
            {timer.mode === 'indicatif' ? 'Temps indicatif écoulé : prends le temps qu’il te faut.' : 'Temps écoulé.'}
          </span>
        )}
        <span className="flex-1" />
        {!over && !timer.waiting && (
          <button
            type="button"
            onClick={paused ? onResume : onPause}
            className="rounded-full border border-slate-300 px-2.5 py-0.5 font-medium text-slate-700 hover:bg-slate-50"
          >
            {paused ? <PlayIcon size={12} className="mr-1 inline align-[-1px]" /> : <PauseIcon size={12} className="mr-1 inline align-[-1px]" />}
            {paused ? 'Reprendre' : 'Pause'}
          </button>
        )}
        <button
          type="button"
          onClick={onDisable}
          className="rounded-full border border-slate-300 px-2.5 py-0.5 font-medium text-slate-700 hover:bg-slate-50"
          title="Désactiver le chrono"
        >
          {over ? 'Fermer' : 'Désactiver'}
        </button>
      </div>
    </div>
  )
}
