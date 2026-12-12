import { ReactNode, useEffect, useState } from 'react'
import { Navigate, useLocation, useNavigate } from 'react-router-dom'
import client from '../api/client'
import { listFlashcards } from '../api/flashcards'
import { getMyProfile } from '../api/learnerProfile'
import { useAuthStore } from '../store/authStore'
import { useSubjectStore } from '../store/subjectStore'
import { SCHOOL_LEVELS } from '../types/learnerProfile'
import { HomeSidebar, SidebarLink } from './home/HomeSidebar'
import { BookIcon, CalendarIcon, CardsIcon, HistoryIcon, HomeIcon, SettingsIcon } from './icons'

/** Flashcards due, shared by the pages so the badge does not reload on every page. */
let dueCache: { at: number; count: number; subject: string | null } | null = null

/** Forget the badge's count (after a review). */
export const refreshDueBadge = () => {
  dueCache = null
}

/**
 * The frame of the student's pages: the menu (Accueil, Programme, Réviser, Mes séances, Mon planning, Paramètres) on
 * the left, or as tabs on a phone, and the page.
 */
export function AppShell({ title, subtitle, actions, children }: { title?: string; subtitle?: ReactNode; actions?: ReactNode; children: ReactNode }) {
  const user = useAuthStore((state) => state.user)
  const profile = useAuthStore((state) => state.profile)
  const setProfile = useAuthStore((state) => state.setProfile)
  const logout = useAuthStore((state) => state.logout)
  const navigate = useNavigate()
  const subject = useSubjectStore((state) => state.subject)
  const setSubject = useSubjectStore((state) => state.setSubject)
  const location = useLocation()
  const [due, setDue] = useState<number | undefined>(dueCache?.subject === subject ? dueCache?.count : undefined)

  useEffect(() => {
    if (!profile) getMyProfile().then(setProfile).catch(() => {})
  }, [profile, setProfile])

  useEffect(() => {
    if (dueCache && dueCache.subject === subject && Date.now() - dueCache.at < 60_000) return
    listFlashcards()
      .then((cards) => {
        const count = cards.filter((c) => new Date(c.dueAt).getTime() <= Date.now()).length
        dueCache = { at: Date.now(), count, subject }
        setDue(count)
      })
      .catch(() => {})
  }, [subject])

  // A subject removed in the settings: back to the choice.
  useEffect(() => {
    if (subject && profile && !profile.strugglingSubjects.includes(subject)) setSubject(null)
  }, [subject, profile, setSubject])

  const handleLogout = async () => {
    try {
      await client.post('/auth/logout')
    } catch {
      // logged out locally anyway
    }
    logout()
    navigate('/login')
  }

  const links: SidebarLink[] = [
    { to: '/dashboard', label: 'Accueil', icon: HomeIcon },
    { to: '/programme', label: 'Programme', icon: BookIcon },
    { to: '/reviser', label: 'Réviser', icon: CardsIcon, badge: due },
    { to: '/seances', label: 'Mes séances', icon: HistoryIcon },
    { to: '/planning', label: 'Mon planning', icon: CalendarIcon },
    { to: '/parametres', label: 'Paramètres', icon: SettingsIcon, mobileOnly: true },
  ]
  const level = profile?.onboardingCompleted ? SCHOOL_LEVELS.find((l) => l.value === profile.schoolLevel)?.label ?? null : null

  // Each subject is its own space: pick one first (the settings stay reachable, to add a subject).
  if (!subject && profile?.onboardingCompleted && profile.strugglingSubjects.length > 0 && location.pathname !== '/parametres')
    return <Navigate to="/matiere" replace />

  return (
    <div className="min-h-screen bg-white lg:flex">
      <HomeSidebar links={links} name={user?.fullName ?? ''} level={level} subject={subject} onLogout={handleLogout} />
      <main className="min-w-0 flex-1 px-4 py-6 sm:px-8 lg:px-10 lg:py-8">
        <div className="mx-auto max-w-6xl">
          {title && (
            <header className="mb-6 flex flex-wrap items-end justify-between gap-3">
              <div>
                <h1 className="text-2xl font-bold text-slate-900 sm:text-[28px]">{title}</h1>
                {subtitle && <p className="mt-1 text-[15px] text-slate-600">{subtitle}</p>}
              </div>
              {actions}
            </header>
          )}
          {children}
        </div>
      </main>
    </div>
  )
}

/** « Ch. 3 » bar: the mastery of a chapter or a notion, or « pas commencé ». */
export function MasteryBar({ value, className = '' }: { value: number | null; className?: string }) {
  if (value === null) return <span className={`text-[13px] text-slate-500 ${className}`}>pas commencé</span>
  const pct = Math.round(value * 100)
  return (
    <span className={`flex items-center gap-2 ${className}`}>
      <span className="h-1.5 w-24 overflow-hidden rounded-full bg-slate-100" aria-hidden>
        <span className={`block h-full rounded-full ${pct >= 75 ? 'bg-emerald-600' : pct >= 40 ? 'bg-blue-700' : 'bg-amber-600'}`} style={{ width: `${pct}%` }} />
      </span>
      <span className="w-11 text-right text-[14px] tabular-nums text-slate-800">{pct} %</span>
    </span>
  )
}
