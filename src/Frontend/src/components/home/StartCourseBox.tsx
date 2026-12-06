import { FormEvent, useState } from 'react'
import { useNavigate } from 'react-router-dom'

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
 * first message, so Paul builds the plan from it.
 */
export function StartCourseBox() {
  const navigate = useNavigate()
  const [text, setText] = useState('')

  const start = (e?: FormEvent) => {
    e?.preventDefault()
    const message = text.trim()
    navigate('/cours', { state: message ? { start: { message } satisfies CourseStart } : {} })
  }

  return (
    <form onSubmit={start} aria-label="Nouveau cours avec Paul">
      <label htmlFor="start-course" className="mb-2 block text-[15px] font-semibold text-slate-900">
        Nouveau cours avec Paul
      </label>
      <div className="flex gap-2">
        <input
          id="start-course"
          value={text}
          onChange={(e) => setText(e.target.value)}
          maxLength={MAX_LENGTH}
          placeholder="Ce que tu veux travailler, ou colle l’énoncé d’un exercice"
          className="h-11 min-w-0 flex-1 rounded-lg border border-slate-300 px-3 text-[15px] placeholder:text-slate-400 focus:outline-none focus:ring-2 focus:ring-blue-600"
        />
        <button type="submit" className="h-11 shrink-0 rounded-lg bg-blue-700 px-5 text-[15px] font-semibold text-white hover:bg-blue-800">
          Démarrer
        </button>
      </div>
    </form>
  )
}
