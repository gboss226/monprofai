import { useEffect, useRef } from 'react'
import { MicIcon } from './icons'
import { TutorMood } from './TutorAvatar'

/** Heights of the wave's bars at rest (0 to 1); the voice scales them. */
const SHAPE = [0.45, 0.8, 1, 0.65, 0.9, 0.5, 0.75]

/**
 * A sound wave. With `getLevel`, the bars follow the voice (the tutor's or the student's); without it, they move by
 * themselves.
 */
export function SoundWave({ getLevel, className = '' }: { getLevel?: () => number | null; className?: string }) {
  const bars = useRef<(HTMLSpanElement | null)[]>([])

  useEffect(() => {
    if (!getLevel || window.matchMedia('(prefers-reduced-motion: reduce)').matches) return
    let frame = 0
    let smooth = 0
    const tick = (time: number) => {
      const level = getLevel()
      if (level !== null) {
        smooth = smooth * 0.6 + level * 0.4
        bars.current.forEach((bar, i) => {
          if (!bar) return
          const jitter = 0.75 + 0.25 * Math.sin(time / 90 + i * 1.7)
          bar.style.transform = `scaleY(${Math.max(0.15, Math.min(1, smooth * 1.6 * SHAPE[i] * jitter + 0.12))})`
        })
      }
      frame = requestAnimationFrame(tick)
    }
    frame = requestAnimationFrame(tick)
    return () => cancelAnimationFrame(frame)
  }, [getLevel])

  return (
    <span className={`flex h-4 items-center gap-[3px] ${className}`} aria-hidden>
      {SHAPE.map((h, i) => (
        <span
          key={i}
          ref={(el) => (bars.current[i] = el)}
          className={`h-full w-[3px] origin-center rounded-full bg-current ${getLevel ? 'transition-transform duration-75' : 'mood-bar'}`}
          style={{ transform: `scaleY(${h})`, animationDelay: `${i * 0.11}s` }}
        />
      ))}
    </span>
  )
}

/** Three dots that bounce in turn: the tutor is thinking. */
export function ThinkingDots({ className = '' }: { className?: string }) {
  return (
    <span className={`flex h-4 items-center gap-1 ${className}`} aria-hidden>
      {[0, 1, 2].map((i) => (
        <span key={i} className="thinking-dot h-1.5 w-1.5 rounded-full bg-current" style={{ animationDelay: `${i * 0.16}s` }} />
      ))}
    </span>
  )
}

const LOOK: Record<TutorMood, { pill: string; label: string }> = {
  speaking: { pill: 'bg-indigo-50 text-indigo-700', label: 'Paul parle' },
  listening: { pill: 'bg-red-50 text-red-700', label: 'Paul t’écoute' },
  thinking: { pill: 'bg-amber-50 text-amber-800', label: 'Paul réfléchit' },
  idle: { pill: 'bg-slate-100 text-slate-600', label: 'À toi' },
}

/**
 * Who has the floor, in three states that cannot be mixed up: Paul speaks (a wave that follows his voice), Paul
 * listens (a pulsing microphone and a wave that follows the student's voice), Paul thinks (bouncing dots).
 */
export function TutorPresence({
  mood,
  hint,
  getTutorLevel,
  getStudentLevel,
}: {
  mood: TutorMood
  /** A short line under the state ("appuie sur le micro pour l'interrompre"). */
  hint?: string
  getTutorLevel?: () => number | null
  getStudentLevel?: () => number | null
}) {
  const look = LOOK[mood]
  return (
    <div className="mt-1 flex flex-wrap items-center gap-x-2 gap-y-1" role="status" aria-live="polite">
      <span className={`inline-flex h-7 items-center gap-2 rounded-full px-2.5 text-[13px] font-semibold ${look.pill}`}>
        {mood === 'speaking' && <SoundWave getLevel={getTutorLevel} />}
        {mood === 'listening' && (
          <>
            <span className="relative grid h-5 w-5 place-items-center">
              <span className="absolute inset-0 animate-ping rounded-full bg-red-400 opacity-60" aria-hidden />
              <span className="relative grid h-5 w-5 place-items-center rounded-full bg-red-600 text-white">
                <MicIcon size={12} />
              </span>
            </span>
            <SoundWave getLevel={getStudentLevel} />
          </>
        )}
        {mood === 'thinking' && <ThinkingDots />}
        {look.label}
      </span>
      {hint && <span className="text-[13px] leading-snug text-slate-500">{hint}</span>}
    </div>
  )
}
