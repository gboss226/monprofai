import { ComponentType, SVGProps } from 'react'
import { BookIcon, CpuIcon, FlaskIcon, GlobeIcon, LanguageIcon, LeafIcon, PenIcon, SigmaIcon } from '../components/icons'
import { create } from 'zustand'

const KEY = 'monprofai.subject'

const read = () => {
  try {
    return sessionStorage.getItem(KEY)
  } catch {
    return null
  }
}

interface SubjectStore {
  /** The subject chosen after logging in (« Mathématiques »): the app is the space of that subject. Null: not chosen. */
  subject: string | null
  setSubject: (subject: string | null) => void
}

/**
 * The subject of the session. Kept for the tab (a reload stays in the subject), asked again at each login. Every
 * request sends it to the server (header X-Subject), which narrows the programme, sessions, flashcards and plan to it.
 */
export const useSubjectStore = create<SubjectStore>((set) => ({
  subject: read(),
  setSubject: (subject) => {
    try {
      if (subject) sessionStorage.setItem(KEY, subject)
      else sessionStorage.removeItem(KEY)
    } catch {
      // private browsing: kept in memory only
    }
    set({ subject })
  },
}))

type SubjectIcon = ComponentType<SVGProps<SVGSVGElement> & { size?: number }>

/** Icon and colours of a subject, for its card and the menu. */
export function subjectLook(name: string): { Icon: SubjectIcon; tile: string; ring: string; label: string } {
  const looks: Record<string, { Icon: SubjectIcon; tile: string; ring: string }> = {
    Mathématiques: { Icon: SigmaIcon, tile: 'bg-blue-600 text-white', ring: 'hover:border-blue-300' },
    Français: { Icon: BookIcon, tile: 'bg-rose-500 text-white', ring: 'hover:border-rose-300' },
    'Histoire-Géographie': { Icon: GlobeIcon, tile: 'bg-amber-500 text-white', ring: 'hover:border-amber-300' },
    Anglais: { Icon: LanguageIcon, tile: 'bg-indigo-500 text-white', ring: 'hover:border-indigo-300' },
    SVT: { Icon: LeafIcon, tile: 'bg-emerald-500 text-white', ring: 'hover:border-emerald-300' },
    'Physique-Chimie': { Icon: FlaskIcon, tile: 'bg-violet-500 text-white', ring: 'hover:border-violet-300' },
    Technologie: { Icon: CpuIcon, tile: 'bg-slate-600 text-white', ring: 'hover:border-slate-300' },
  }
  const look = looks[name] ?? { Icon: PenIcon, tile: 'bg-teal-500 text-white', ring: 'hover:border-teal-300' }
  return { ...look, label: name === 'Autre' ? 'Autre matière' : name }
}
