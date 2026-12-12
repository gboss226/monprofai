import { FormEvent, useState } from 'react'
import { useNavigate } from 'react-router-dom'
import { SendIcon, SparkIcon } from '../icons'

/** What the course page sends to Paul first, when the student starts from the home page. */
export interface CourseStart {
  message: string
  images?: { data: string }[]
  /** The teacher's course, uploaded on the home page: joined to the course by this first message. */
  documents?: { id: string; fileName: string }[]
  /** A test from Réviser: the length he chose, which Paul's exam timer keeps. */
  minutes?: number
}

const MAX_LENGTH = 2000

/**
 * « Nouveau cours avec Paul » : what to work on, or an exercise pasted. « Démarrer » opens the course with that as the
 * first message, so Paul builds the plan from it. Suggestions fill the field in one click.
 */
export function StartCourseBox({ suggestions = [] }: { suggestions?: string[] }) {
  const navigate = useNavigate()
  const [text, setText] = useState('')

  const go = (raw: string) => {
    const message = raw.trim()
    navigate('/cours', { state: message ? { start: { message } satisfies CourseStart } : {} })
  }
  const start = (e?: FormEvent) => {
    e?.preventDefault()
    go(text)
  }

  return (
    <form
      onSubmit={start}
      aria-label="Nouveau cours avec Paul"
      className="relative overflow-hidden rounded-2xl bg-gradient-to-br from-[#14285a] to-blue-700 p-5 text-white shadow-sm sm:p-6"
    >
      <div className="pointer-events-none absolute -right-20 -top-20 h-56 w-56 rounded-full bg-teal-300/20 blur-3xl" />
      <label htmlFor="start-course" className="relative flex items-center gap-2 text-[17px] font-semibold">
        <SparkIcon size={18} className="text-teal-300" />
        Nouveau cours avec Paul
      </label>
      <p className="relative mt-0.5 text-[14px] text-blue-100">Une notion à comprendre, un exercice à faire : dis-lui ce dont tu as besoin.</p>
      <div className="relative mt-4 flex gap-2 rounded-xl bg-white p-1.5 shadow-lg">
        <input
          id="start-course"
          value={text}
          onChange={(e) => setText(e.target.value)}
          maxLength={MAX_LENGTH}
          placeholder="Ce que tu veux travailler, ou colle l’énoncé d’un exercice"
          className="h-11 min-w-0 flex-1 rounded-lg px-3 text-[15px] text-slate-900 placeholder:text-slate-400 focus:outline-none"
        />
        <button
          type="submit"
          className="flex h-11 shrink-0 items-center gap-2 rounded-lg bg-blue-600 px-5 text-[15px] font-semibold text-white transition hover:bg-blue-700"
        >
          <span className="hidden sm:inline">Démarrer</span>
          <SendIcon size={17} />
        </button>
      </div>
      {suggestions.length > 0 && (
        <div className="relative mt-3 flex flex-wrap gap-2">
          {suggestions.map((s) => (
            <button
              key={s}
              type="button"
              onClick={() => go(s)}
              className="max-w-full truncate rounded-full border border-white/25 bg-white/10 px-3 py-1 text-[13px] text-white transition hover:bg-white/20"
            >
              {s}
            </button>
          ))}
        </div>
      )}
    </form>
  )
}
