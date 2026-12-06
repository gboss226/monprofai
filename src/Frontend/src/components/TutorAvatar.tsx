import { useEffect, useId, useRef } from 'react'

export type TutorMood = 'idle' | 'thinking' | 'speaking' | 'listening'

interface Props {
  mood: TutorMood
  /** Loudness of the voice right now (0 to 1), to move the mouth with the sound. Without it, the mouth moves by itself. */
  getLevel?: () => number | null
  size?: number
  className?: string
}

/**
 * The tutor, drawn: his mouth follows his voice while he speaks, he blinks, looks up while he thinks and leans in
 * while the student talks.
 */
export function TutorAvatar({ mood, getLevel, size = 160, className = '' }: Props) {
  // Unique ids: several avatars are on the page, and a hidden one must not hold the others' gradient.
  const uid = useId().replace(/:/g, '')
  const mouthRef = useRef<SVGEllipseElement>(null)
  const innerRef = useRef<SVGEllipseElement>(null)
  const levelRef = useRef(getLevel)
  levelRef.current = getLevel

  // Mouth: opened by the loudness of the voice, smoothed so it does not flicker.
  useEffect(() => {
    const mouth = mouthRef.current
    const inner = innerRef.current
    if (!mouth || !inner) return
    const reduced = window.matchMedia('(prefers-reduced-motion: reduce)').matches
    let open = 0
    let frame = 0
    const draw = (time: number) => {
      let target = 0
      if (mood === 'speaking' && !reduced) {
        const level = levelRef.current?.()
        // No level available (browser voice): a natural-looking talking rhythm.
        target = level ?? 0.35 + 0.3 * Math.sin(time / 90) * Math.sin(time / 47)
        target = Math.max(0, Math.min(1, level == null ? target : level * 2.2))
      }
      open += (target - open) * 0.35
      mouth.setAttribute('ry', String(2.2 + open * 9))
      mouth.setAttribute('rx', String(11 - open * 2))
      inner.setAttribute('ry', String(Math.max(0, open * 6)))
      frame = requestAnimationFrame(draw)
    }
    frame = requestAnimationFrame(draw)
    return () => cancelAnimationFrame(frame)
  }, [mood])

  const lookUp = mood === 'thinking'
  const pupilY = lookUp ? -2.5 : 0
  const pupilX = lookUp ? 2 : 0

  return (
    <svg
      viewBox="0 0 200 200"
      width={size}
      height={size}
      className={`tutor-avatar tutor-${mood} ${className}`}
      role="img"
      aria-label={
        mood === 'speaking' ? 'Ton prof parle' : mood === 'thinking' ? 'Ton prof réfléchit' : mood === 'listening' ? 'Ton prof t’écoute' : 'Ton prof'
      }
    >
      <defs>
        <linearGradient id={`tutor-bg-${uid}`} x1="0" y1="0" x2="1" y2="1">
          <stop offset="0" stopColor="#dbeafe" />
          <stop offset="1" stopColor="#bfdbfe" />
        </linearGradient>
        <clipPath id={`tutor-circle-${uid}`}>
          <circle cx="100" cy="100" r="98" />
        </clipPath>
      </defs>

      <circle cx="100" cy="100" r="98" fill={`url(#tutor-bg-${uid})`} />
      <g clipPath={`url(#tutor-circle-${uid})`}>
        <g className="tutor-body">
          {/* Shoulders: blazer, shirt and collar */}
          <path d="M28 200 C30 160 60 146 100 146 C140 146 170 160 172 200 Z" fill="#1e3a8a" />
          <path d="M82 148 L100 182 L118 148 C112 146 88 146 82 148 Z" fill="#f8fafc" />
          <path d="M100 160 L95 170 L100 190 L105 170 Z" fill="#dc2626" />
          <path d="M82 148 L94 168 L86 172 L74 152 Z" fill="#e2e8f0" />
          <path d="M118 148 L106 168 L114 172 L126 152 Z" fill="#e2e8f0" />
          {/* Neck */}
          <path d="M88 128 L88 150 C94 156 106 156 112 150 L112 128 Z" fill="#e0a77e" />
        </g>

        <g className="tutor-head">
          {/* Ears */}
          <ellipse cx="57" cy="98" rx="8" ry="12" fill="#eab48c" />
          <ellipse cx="143" cy="98" rx="8" ry="12" fill="#eab48c" />
          {/* Face */}
          <ellipse cx="100" cy="94" rx="43" ry="50" fill="#f2c29b" />
          {/* Hair, with a side parting and grey temples */}
          <path d="M57 92 C52 54 74 36 102 37 C130 37 150 54 144 92 C140 74 132 64 118 60 C104 70 82 66 70 60 C62 68 59 80 57 92 Z" fill="#3f2a1d" />
          <path d="M57 92 C56 84 58 78 61 74 L63 92 Z" fill="#9ca3af" />
          <path d="M144 92 C145 84 143 78 140 74 L138 92 Z" fill="#9ca3af" />
          {/* Eyebrows */}
          <path className="tutor-brow" d="M72 78 C78 73 87 73 92 77" stroke="#3f2a1d" strokeWidth="3.5" strokeLinecap="round" fill="none" />
          <path className="tutor-brow" d="M108 77 C113 73 122 73 128 78" stroke="#3f2a1d" strokeWidth="3.5" strokeLinecap="round" fill="none" />
          {/* Eyes */}
          <g className="tutor-eyes">
            <ellipse cx="82" cy="92" rx="6.5" ry="7" fill="#fff" />
            <ellipse cx="118" cy="92" rx="6.5" ry="7" fill="#fff" />
            <circle cx={82 + pupilX} cy={93 + pupilY} r="3.6" fill="#1f2937" style={{ transition: 'all 300ms ease' }} />
            <circle cx={118 + pupilX} cy={93 + pupilY} r="3.6" fill="#1f2937" style={{ transition: 'all 300ms ease' }} />
          </g>
          {/* Glasses */}
          <g stroke="#1f2937" strokeWidth="2.5" fill="none">
            <rect x="68" y="81" width="28" height="22" rx="9" />
            <rect x="104" y="81" width="28" height="22" rx="9" />
            <path d="M96 90 C98 88 102 88 104 90" />
            <path d="M68 89 L59 86 M132 89 L141 86" />
          </g>
          {/* Nose */}
          <path d="M100 98 C97 108 96 112 101 113" stroke="#c98b63" strokeWidth="2.5" strokeLinecap="round" fill="none" />
          {/* Cheeks */}
          <ellipse cx="72" cy="113" rx="7" ry="4" fill="#f59e8b" opacity="0.35" />
          <ellipse cx="128" cy="113" rx="7" ry="4" fill="#f59e8b" opacity="0.35" />
          {/* Short beard line */}
          <path d="M66 112 C70 136 86 144 100 144 C114 144 130 136 134 112 C128 132 114 138 100 138 C86 138 72 132 66 112 Z" fill="#3f2a1d" opacity="0.18" />
          {/* Mouth: its opening follows the voice */}
          <ellipse ref={mouthRef} cx="100" cy="125" rx="11" ry="2.2" fill="#7f1d1d" />
          <ellipse ref={innerRef} cx="100" cy="128" rx="6" ry="0" fill="#f87171" />
          <path d="M88 124 C94 127 106 127 112 124" stroke="#7f1d1d" strokeWidth="2" strokeLinecap="round" fill="none" opacity={mood === 'speaking' ? 0 : 1} />
        </g>

        {mood === 'thinking' && (
          <g className="tutor-thought" fill="#64748b">
            <circle cx="150" cy="52" r="3" />
            <circle cx="160" cy="42" r="4" />
            <circle cx="172" cy="30" r="5" />
          </g>
        )}
      </g>
    </svg>
  )
}
