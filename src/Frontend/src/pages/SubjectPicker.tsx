import { useEffect, useState } from 'react'
import { Link, useNavigate } from 'react-router-dom'
import client from '../api/client'
import { getMyProfile } from '../api/learnerProfile'
import { ChevronRightIcon, LogoutIcon, PlusIcon } from '../components/icons'
import { Reveal } from '../components/motion'
import { useAuthStore } from '../store/authStore'
import { subjectLook, useSubjectStore } from '../store/subjectStore'
import { SCHOOL_LEVELS } from '../types/learnerProfile'

/**
 * After logging in: « Tu travailles quoi aujourd'hui ? ». One card per subject of his profile; the one he picks
 * becomes the space of the app (programme, sessions, flashcards, plan of that subject). Subjects are added in the settings.
 */
export function SubjectPicker() {
  const navigate = useNavigate()
  const user = useAuthStore((s) => s.user)
  const profile = useAuthStore((s) => s.profile)
  const setProfile = useAuthStore((s) => s.setProfile)
  const logout = useAuthStore((s) => s.logout)
  const current = useSubjectStore((s) => s.subject)
  const setSubject = useSubjectStore((s) => s.setSubject)
  const [error, setError] = useState(false)

  useEffect(() => {
    // Always the latest subjects (one may have been added in the settings).
    getMyProfile()
      .then(setProfile)
      .catch(() => setError(true))
  }, [setProfile])

  const subjects = profile?.strugglingSubjects ?? []

  useEffect(() => {
    if (!profile) return
    if (!profile.onboardingCompleted) navigate('/onboarding', { replace: true })
    // No subject: the app shows everything.
    else if (subjects.length === 0) {
      setSubject(null)
      navigate('/dashboard', { replace: true })
    }
  }, [profile, subjects.length, navigate, setSubject])

  const choose = (name: string) => {
    setSubject(name)
    navigate('/dashboard')
  }

  const handleLogout = async () => {
    try {
      await client.post('/auth/logout')
    } catch {
      // logged out locally anyway
    }
    logout()
    navigate('/login')
  }

  const rawName = user?.fullName?.trim().split(/\s+/)[0] ?? ''
  const firstName = rawName ? rawName.charAt(0).toUpperCase() + rawName.slice(1) : ''
  const hour = new Date().getHours()
  const greeting = hour >= 18 || hour < 5 ? 'Bonsoir' : 'Bonjour'
  const level = SCHOOL_LEVELS.find((l) => l.value === profile?.schoolLevel)?.label

  return (
    <div className="min-h-screen bg-slate-50">
      <header className="mx-auto flex max-w-3xl items-center justify-between px-5 py-5">
        <span className="flex items-center gap-2.5">
          <img src="/logo-mark.png" alt="" width={40} height={40} className="h-10 w-10" />
          <span className="text-xl font-display font-bold tracking-tight text-brand">MonProfIA</span>
        </span>
        <button
          onClick={handleLogout}
          aria-label="Se déconnecter"
          title="Se déconnecter"
          className="rounded-lg p-2 text-slate-400 hover:bg-slate-100 hover:text-slate-700"
        >
          <LogoutIcon size={18} />
        </button>
      </header>

      <main className="mx-auto max-w-3xl px-5 pb-16 pt-8 sm:pt-16">
        <Reveal>
          <p className="text-body font-medium text-slate-500">
            {greeting}
            {firstName ? ` ${firstName}` : ''}
            {level && <span className="ml-2 rounded-full bg-white px-2 py-0.5 text-xs font-semibold text-slate-600 ring-1 ring-slate-200">{level}</span>}
          </p>
          <h1 className="mt-2 text-display font-bold tracking-tight text-slate-900 sm:text-3xl">Tu travailles quoi aujourd’hui ?</h1>
        </Reveal>

        {error && !profile && (
          <p className="mt-8 rounded-lg border border-red-200 bg-red-50 px-4 py-3 text-red-700" role="alert">
            Impossible de charger tes matières. Recharge la page.
          </p>
        )}

        {!profile && !error && (
          <div className="mt-8 grid gap-3 sm:grid-cols-2">
            {[0, 1].map((i) => (
              <div key={i} className="h-24 animate-pulse rounded-2xl bg-slate-200/60" />
            ))}
          </div>
        )}

        {profile && subjects.length > 0 && (
          <>
            <ul className="mt-8 grid gap-3 sm:grid-cols-2">
              {subjects.map((name, index) => {
                const look = subjectLook(name)
                const last = name === current
                return (
                  <Reveal as="li" key={name} delay={index * 80}>
                    <button
                      onClick={() => choose(name)}
                      className={`group flex w-full items-center gap-4 rounded-2xl border bg-white p-4 text-left shadow-sm transition duration-200 hover:-translate-y-0.5 hover:shadow-lg focus:outline-none focus-visible:ring-4 focus-visible:ring-blue-600/20 ${look.ring} ${
                        last ? 'border-blue-300 ring-1 ring-blue-300' : 'border-slate-200'
                      }`}
                    >
                      <span className={`flex h-12 w-12 shrink-0 items-center justify-center rounded-xl shadow-sm transition-transform duration-300 group-hover:-rotate-6 group-hover:scale-110 ${look.tile}`} aria-hidden>
                        <look.Icon size={24} />
                      </span>
                      <span className="min-w-0 flex-1">
                        <span className="block truncate text-lead font-semibold text-slate-900">{look.label}</span>
                        {last && <span className="block text-note font-medium text-blue-600">Dernière matière</span>}
                      </span>
                      <ChevronRightIcon size={20} className="shrink-0 text-slate-300 transition group-hover:translate-x-0.5 group-hover:text-slate-500" />
                    </button>
                  </Reveal>
                )
              })}
            </ul>
            <Link
              to="/parametres"
              className="mt-4 inline-flex items-center gap-1.5 rounded-lg px-2 py-1.5 text-sm font-medium text-slate-500 hover:bg-white hover:text-blue-700"
            >
              <PlusIcon size={16} />
              Ajouter une matière
            </Link>
          </>
        )}
      </main>
    </div>
  )
}
