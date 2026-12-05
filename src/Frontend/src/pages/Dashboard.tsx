import { useEffect, useState } from 'react'
import { Link, useNavigate } from 'react-router-dom'
import client from '../api/client'
import { getHome, Home } from '../api/home'
import { getMyProfile } from '../api/learnerProfile'
import { longDay } from '../components/home/format'
import { HomeSidebar } from '../components/home/HomeSidebar'
import { ProgrammeList } from '../components/home/ProgrammeList'
import { ResumeCard } from '../components/home/ResumeCard'
import { StartCourseBox } from '../components/home/StartCourseBox'
import { TodayList } from '../components/home/TodayList'
import { WeekStrip } from '../components/home/WeekStrip'
import { useAuthStore } from '../store/authStore'

/**
 * The home page: start a course with Paul (a notion, a typed or photographed exercise), take up the last one, what to
 * do today, the week, the programme of the class and the study plan.
 */
export function Dashboard() {
  const user = useAuthStore((state) => state.user)
  const profile = useAuthStore((state) => state.profile)
  const setProfile = useAuthStore((state) => state.setProfile)
  const logout = useAuthStore((state) => state.logout)
  const navigate = useNavigate()
  const [home, setHome] = useState<Home | null>(null)
  const [error, setError] = useState(false)

  useEffect(() => {
    getHome()
      .then(setHome)
      .catch(() => setError(true))
  }, [])

  useEffect(() => {
    if (!profile) {
      getMyProfile()
        .then(setProfile)
        .catch(() => {
          // profile fetch failure is non-blocking for the dashboard
        })
    }
  }, [profile, setProfile])

  const handleLogout = async () => {
    try {
      await client.post('/auth/logout')
    } catch (err) {
      console.error('Logout error:', err)
    }
    logout()
    navigate('/login')
  }

  const firstName = user?.fullName?.trim().split(/\s+/)[0] ?? ''
  const links = [
    { to: '/dashboard', label: 'Accueil' },
    { to: '/tutor', label: 'Mes cours' },
    { to: home?.flashcardsNotionId ? `/flashcards/${home.flashcardsNotionId}` : '/carte', label: 'Flashcards', badge: home?.flashcardsDue },
    { to: '/progress', label: 'Progression' },
    { to: '/plan', label: 'Plan d’étude' },
  ]

  return (
    <div className="min-h-screen bg-white lg:flex">
      <HomeSidebar links={links} name={user?.fullName ?? ''} level={home?.level ?? null} onLogout={handleLogout} />

      <main className="min-w-0 flex-1 px-4 py-6 sm:px-8 lg:px-10 lg:py-8">
        <div className="mx-auto max-w-6xl">
          <header className="flex flex-wrap items-baseline justify-between gap-2">
            <h1 className="text-2xl font-bold text-slate-900 sm:text-[28px]">Bonjour {firstName}</h1>
            {home?.nextTest && (
              <Link to={`/cours/c/${home.nextTest.conversationId}`} className="text-[15px] text-slate-700 hover:underline">
                Prochain contrôle <mark className="rounded bg-yellow-200 px-1 text-slate-900">{longDay(home.nextTest.date)}</mark> ·{' '}
                {home.nextTest.topic}
              </Link>
            )}
          </header>

          {profile && !profile.onboardingCompleted && (
            <div className="mt-4 flex items-center justify-between rounded-lg border border-blue-200 bg-blue-50 px-4 py-3 text-blue-800">
              <span>Complète ton profil pour une expérience personnalisée.</span>
              <Link to="/onboarding" className="ml-4 whitespace-nowrap font-medium text-blue-700 hover:underline">
                Compléter mon profil
              </Link>
            </div>
          )}

          <div className="mt-7">
            <StartCourseBox />
          </div>

          {error && (
            <p className="mt-6 rounded-lg border border-red-200 bg-red-50 px-4 py-3 text-red-700" role="alert">
              Impossible de charger ton accueil. Recharge la page.
            </p>
          )}
          {!home && !error && <p className="mt-8 text-slate-500">Chargement…</p>}

          {home && (
            <div className="mt-8 grid gap-8 lg:grid-cols-[minmax(0,1.5fr)_minmax(0,1fr)] lg:gap-7">
              <div className="space-y-8">
                {home.resume && (
                  <section aria-labelledby="resume-title">
                    <h2 id="resume-title" className="mb-2 text-[17px] font-semibold text-slate-900">
                      Reprendre
                    </h2>
                    <ResumeCard resume={home.resume} />
                  </section>
                )}
                {(home.programme.length > 0 || home.missingSubjects.length > 0) && (
                  <ProgrammeList chapters={home.programme} level={home.level} missing={home.missingSubjects} />
                )}
              </div>

              <div className="space-y-8">
                <section aria-labelledby="today-title">
                  <h2 id="today-title" className="mb-2 text-[17px] font-semibold text-slate-900">
                    À faire aujourd’hui
                  </h2>
                  <TodayList items={home.today} />
                </section>

                <section aria-labelledby="week-title">
                  <h2 id="week-title" className="mb-2 text-[17px] font-semibold text-slate-900">
                    Ta semaine
                  </h2>
                  <WeekStrip week={home.week} />
                </section>

                <section aria-labelledby="plan-title" className="border-t border-slate-200 pt-6">
                  <h2 id="plan-title" className="mb-1 text-[17px] font-semibold text-slate-900">
                    Plan d’étude
                  </h2>
                  {home.studyPlan?.nextTitle ? (
                    <>
                      <p className="text-[15px] leading-relaxed text-slate-700">
                        Séance {home.studyPlan.done + 1} sur {home.studyPlan.total}
                        {home.studyPlan.nextWeek ? ` · semaine ${home.studyPlan.nextWeek}` : ''} : {home.studyPlan.nextTitle}
                        {home.studyPlan.nextMinutes ? ` (${home.studyPlan.nextMinutes} min)` : ''}.
                      </p>
                      <div className="mt-2 flex gap-4 text-[15px] font-semibold">
                        <Link to={`/cours/n/${home.studyPlan.nextNotionId}`} className="text-blue-700 underline hover:text-blue-800">
                          Commencer la séance
                        </Link>
                        <Link to="/plan" className="text-slate-600 underline hover:text-slate-800">
                          Voir le plan
                        </Link>
                      </div>
                    </>
                  ) : home.studyPlan ? (
                    <p className="text-[15px] leading-relaxed text-slate-700">
                      Plan terminé, bravo !{' '}
                      <Link to="/plan" className="font-semibold text-blue-700 underline">
                        Refaire un diagnostic
                      </Link>
                    </p>
                  ) : (
                    <>
                      <p className="text-[15px] leading-relaxed text-slate-700">
                        Pas encore fait. Réponds à quelques questions (2 min) et Paul te prépare un programme {home.level?.includes('Terminale') ? 'jusqu’au bac' : 'semaine par semaine'}.
                      </p>
                      <Link to="/plan" className="mt-2 inline-block text-[15px] font-semibold text-blue-700 underline hover:text-blue-800">
                        Faire le diagnostic
                      </Link>
                    </>
                  )}
                </section>
              </div>
            </div>
          )}
        </div>
      </main>
    </div>
  )
}
