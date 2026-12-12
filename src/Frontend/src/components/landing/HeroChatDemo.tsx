import { useEffect, useState } from 'react'
import { TutorAvatar, TutorMood } from '../TutorAvatar'
import { usePrefersReducedMotion } from '../motion'

type Message = { from: 'student' | 'tutor'; text: string }

/** A real way Paul works: he asks a question and gives a hint, never the answer straight away. */
const SCRIPT: Message[] = [
  { from: 'student', text: 'Je comprends pas comment faire 2/3 + 1/4 😕' },
  { from: 'tutor', text: 'Pas de panique ! Les deux fractions ont-elles le même dénominateur ?' },
  { from: 'student', text: 'Non… il y a 3 et 4.' },
  { from: 'tutor', text: 'Exactement 👏 Indice n°1 : trouve un nombre qui est à la fois dans la table de 3 et dans celle de 4.' },
  { from: 'student', text: '12 ! Donc 8/12 + 3/12 = 11/12 ?' },
  { from: 'tutor', text: 'Bravo, c’est juste ! 🎉 Tu as trouvé tout seul.' },
]

const STUDENT_DELAY = 1300
const TYPING_DELAY = 1200
const SPEAKING_TIME = 1400
const END_PAUSE = 5000

/**
 * The animated conversation of the landing page hero: messages arrive one by one, Paul « types » and talks,
 * the notion's mastery fills up at the end, then the scene starts again.
 */
export function HeroChatDemo() {
  const reduced = usePrefersReducedMotion()
  const [shown, setShown] = useState(reduced ? SCRIPT.length : 0)
  const [typing, setTyping] = useState(false)
  const [speaking, setSpeaking] = useState(false)

  useEffect(() => {
    if (reduced) {
      setShown(SCRIPT.length)
      return
    }
    const timers: number[] = []
    const later = (fn: () => void, ms: number) => timers.push(window.setTimeout(fn, ms))

    if (shown >= SCRIPT.length) {
      later(() => setShown(0), END_PAUSE)
    } else if (SCRIPT[shown].from === 'student') {
      later(() => setShown((n) => n + 1), shown === 0 ? 600 : STUDENT_DELAY)
    } else {
      setTyping(true)
      later(() => {
        setTyping(false)
        setSpeaking(true)
        setShown((n) => n + 1)
        later(() => setSpeaking(false), SPEAKING_TIME)
      }, TYPING_DELAY)
    }
    return () => timers.forEach(window.clearTimeout)
  }, [shown, reduced])

  const mood: TutorMood = typing ? 'thinking' : speaking ? 'speaking' : 'idle'
  const done = shown >= SCRIPT.length

  return (
    <div className="relative">
      {/* Floating badges around the window. */}
      <div className="float-y absolute -left-4 top-16 z-10 hidden rounded-xl border border-slate-200 bg-white px-3 py-2 text-xs font-semibold text-slate-700 shadow-lg sm:block">
        💡 Indice 1 sur 3
      </div>
      <div className="float-y-slow absolute -right-4 -top-5 z-10 hidden rounded-xl border border-slate-200 bg-white px-3 py-2 text-xs font-semibold text-slate-700 shadow-lg sm:block">
        🔥 5 jours d’affilée
      </div>

      <div className="relative overflow-hidden rounded-3xl border border-slate-200 bg-white shadow-2xl shadow-blue-900/10">
        <div className="flex items-center gap-3 border-b border-slate-100 bg-slate-50/80 px-4 py-3">
          <TutorAvatar mood={mood} size={44} />
          <div className="min-w-0">
            <p className="font-display text-sm font-bold text-slate-900">Paul, ton prof IA</p>
            <p className="text-xs text-slate-500">
              {typing ? 'écrit…' : 'Mathématiques · 4ème'}
            </p>
          </div>
          <span className="ml-auto flex items-center gap-1.5 text-xs font-medium text-emerald-600">
            <span className="h-2 w-2 animate-pulse rounded-full bg-emerald-500" />
            En ligne
          </span>
        </div>

        {/* Fixed height: messages pile up from the bottom without moving the page. */}
        <div
          className="flex h-[300px] flex-col justify-end gap-2.5 overflow-hidden px-4 py-4 sm:h-[330px]"
          aria-live="off"
          aria-label="Exemple de conversation avec Paul"
        >
          {SCRIPT.slice(0, shown).map((message, index) => (
            <div
              key={index}
              className={`bubble-in max-w-[85%] rounded-2xl px-3.5 py-2 text-sm leading-snug ${
                message.from === 'student'
                  ? 'self-end rounded-br-md bg-blue-600 text-white'
                  : 'self-start rounded-bl-md bg-slate-100 text-slate-800'
              }`}
            >
              {message.text}
            </div>
          ))}
          {typing && (
            <div className="bubble-in flex gap-1 self-start rounded-2xl rounded-bl-md bg-slate-100 px-4 py-3">
              {[0, 1, 2].map((dot) => (
                <span
                  key={dot}
                  className="h-1.5 w-1.5 animate-bounce rounded-full bg-slate-400"
                  style={{ animationDelay: `${dot * 120}ms` }}
                />
              ))}
            </div>
          )}
        </div>

        <div className="border-t border-slate-100 px-4 py-3">
          <div className="flex items-center justify-between text-xs">
            <span className="font-medium text-slate-600">Additionner des fractions</span>
            <span className={`font-semibold transition-colors duration-700 ${done ? 'text-emerald-600' : 'text-slate-400'}`}>
              {done ? 'Maîtrise 72 %' : 'Maîtrise 30 %'}
            </span>
          </div>
          <div className="mt-1.5 h-2 overflow-hidden rounded-full bg-slate-100">
            <div
              className="h-full rounded-full bg-gradient-to-r from-blue-500 to-emerald-500 transition-[width] duration-[1200ms] ease-out"
              style={{ width: done ? '72%' : '30%' }}
            />
          </div>
        </div>
      </div>
    </div>
  )
}
