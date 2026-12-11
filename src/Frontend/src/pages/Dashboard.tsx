import { useEffect, useMemo, useState } from 'react'
import { Link } from 'react-router-dom'
import { getHome, Home } from '../api/home'
import { getMyProfile } from '../api/learnerProfile'
import { AppShell } from '../components/AppShell'
import { GapReminder } from '../components/GapCard'
import { ProgrammeList } from '../components/home/ProgrammeList'
import { ResumeCard } from '../components/home/ResumeCard'
import { StartCourseBox } from '../components/home/StartCourseBox'
import { TodayList } from '../components/home/TodayList'
import { WeekStrip } from '../components/home/WeekStrip'
import { longDay } from '../components/home/format'
import { CalendarIcon, ChevronRightIcon, FlameIcon, TimerIcon } from '../components/icons'
import { useAuthStore } from '../store/authStore'

/**
 * The home page: start a course with Paul (a notion, a typed or photographed exercise), take up the last one, what to
 * do today, the week, the programme of the class and the study plan.
 */
export function Dashboard() {
  const user = useAuthStore((state) => state.user)
  const profile = useAuthStore((state) => state.profile)
  const setProfile = useAuthStore((state) => state.setProfile)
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

  const firstName = user?.fullName?.trim().split(/\s+/)[0] ?? ''
  const hour = new Date().getHours()
  const greeting = hour >= 18 || hour < 5 ? 'Bonsoir' : 'Bonjour'
  const todayRaw = new Date().toLocaleDateString('fr-FR', { weekday: 'long', day: 'numeric', month: 'long' })
  const today = todayRaw.charAt(0).toUpperCase() + todayRaw.slice(1)

  // Days in a row with some work, ending today (or yesterday, if nothing yet today).
  const streak = useMemo(() => {
    if (!home) return 0
    const days = home.week.days
    let i = days.findIndex((d) => d.isToday)
    if (i < 0) return 0
    if (days[i].minutes === 0) i--
    let n = 0
    while (i >= 0 && days[i].minutes > 0) {
      n++
      i--
    }
    return n
  }, [home])

  // One sentence on today, from what there is to do.
  const headline = useMemo(() => {
    if (hour >= 23 || hour < 5) return 'Il se fait tard : une petite révision, puis au lit !'
    if (!home) return null
    const left = home.today.filter((t) => !t.done).length
    if (home.today.length > 0 && left === 0) return 'Tout est fait pour aujourd’hui, bravo !'
    const parts: string[] = []
    if (home.flashcardsDue > 0) parts.push(`${home.flashcardsDue} carte${home.flashcardsDue > 1 ? 's' : ''} à revoir`)
    const others = left - (home.flashcardsDue > 0 && home.today.some((t) => t.kind === 'flashcards' && !t.done) ? 1 : 0)
    if (others > 0) parts.push(`${others} autre${others > 1 ? 's' : ''} chose${others > 1 ? 's' : ''} à faire`)
    if (parts.length === 0) return 'Que veux-tu apprendre aujourd’hui ?'
    return `Aujourd’hui : ${parts.join(' et ')}.`
  }, [home, hour])

  // One-click ideas for a new course, from where he is.
  const suggestions = useMemo(() => {
    if (!home) return []
    const out: string[] = []
    const current = home.programme.find((c) => c.current)
    const weakest = home.programme
      .filter((c) => c.mastery !== null && c.mastery < 0.4 && c.id !== current?.id)
      .sort((a, b) => (a.mastery ?? 0) - (b.mastery ?? 0))[0]
    const next = home.programme.find((c) => c.mastery === null && !c.current)
    if (current) out.push(`Explique-moi ${current.title}`)
    if (weakest) out.push(`Des exercices sur ${weakest.title}`)
    if (next) out.push(`Commencer ${next.title}`)
    return out
  }, [home])

  const testDays = home?.nextTest
    ? Math.round((new Date(`${home.nextTest.date}T00:00:00`).getTime() - new Date(new Date().toDateString()).getTime()) / 86_400_000)
    : null

  return (
    <AppShell>
      <header className="flex flex-wrap items-end justify-between gap-4">
        <div className="min-w-0">
          <p className="text-[13px] font-medium uppercase tracking-wide text-slate-400">{today}</p>
          <h1 className="mt-1 text-2xl font-bold tracking-tight text-slate-900 sm:text-[30px]">
            {greeting}
            {firstName ? <span className="text-blue-600"> {firstName}</span> : null}
          </h1>
          {headline && <p className="mt-1.5 text-[15px] text-slate-600">{headline}</p>}
        </div>
        {home && (
          <div className="flex gap-2">
            <div className="flex items-center gap-2 rounded-xl border border-slate-200 bg-white px-3 py-2 shadow-sm" title="Jours de travail d’affilée">
              <span className={`flex h-8 w-8 items-center justify-center rounded-lg ${streak > 0 ? 'bg-orange-100 text-orange-600' : 'bg-slate-100 text-slate-400'}`}>
                <FlameIcon size={17} />
              </span>
              <span className="leading-tight">
                <span className="block text-[15px] font-bold tabular-nums text-slate-900">{streak}</span>
                <span className="block text-[11px] text-slate-500">jour{streak > 1 ? 's' : ''} d’affilée</span>
              </span>
            </div>
            <div className="flex items-center gap-2 rounded-xl border border-slate-200 bg-white px-3 py-2 shadow-sm" title="Temps de travail cette semaine">
              <span className="flex h-8 w-8 items-center justify-center rounded-lg bg-blue-50 text-blue-600">
                <TimerIcon size={17} />
              </span>
              <span className="leading-tight">
                <span className="block text-[15px] font-bold tabular-nums text-slate-900">{home.week.totalMinutes > 0 ? home.week.total : '0 min'}</span>
                <span className="block text-[11px] text-slate-500">cette semaine</span>
              </span>
            </div>
          </div>
        )}
      </header>

      {profile && !profile.onboardingCompleted && (
        <div className="mt-4 flex flex-wrap items-center justify-between gap-3 rounded-xl border border-blue-200 bg-blue-50 px-4 py-3 text-[15px] text-blue-900">
          <span>Complète ton profil pour que Paul s’adapte à toi.</span>
          <Link to="/onboarding" className="whitespace-nowrap rounded-lg bg-blue-600 px-3 py-1.5 text-[14px] font-semibold text-white hover:bg-blue-700">
            Compléter mon profil
          </Link>
        </div>
      )}

      <div className="mt-6">
        <StartCourseBox suggestions={suggestions} />
      </div>

      {error && (
        <p className="mt-6 rounded-lg border border-red-200 bg-red-50 px-4 py-3 text-red-700" role="alert">
          Impossible de charger ton accueil. Recharge la page.
        </p>
      )}
      {!home && !error && (
        <div className="mt-8 grid gap-7 lg:grid-cols-[minmax(0,1.5fr)_minmax(0,1fr)]">
          <div className="space-y-4">
            <div className="h-44 animate-pulse rounded-2xl bg-slate-100" />
            <div className="h-72 animate-pulse rounded-2xl bg-slate-100" />
          </div>
          <div className="space-y-4">
            <div className="h-40 animate-pulse rounded-2xl bg-slate-100" />
            <div className="h-36 animate-pulse rounded-2xl bg-slate-100" />
          </div>
        </div>
      )}

      {home && (
        <div className="mt-8 grid gap-8 lg:grid-cols-[minmax(0,1.5fr)_minmax(0,1fr)] lg:gap-7">
          <div className="space-y-8">
            <GapReminder title="Ce qui te bloque" />
            {home.resume && (
              <section aria-labelledby="resume-title">
                <h2 id="resume-title" className="mb-3 text-[17px] font-semibold text-slate-900">
                  Reprendre là où tu t’es arrêté
                </h2>
                <ResumeCard resume={home.resume} />
              </section>
            )}
            {(home.programme.length > 0 || home.missingSubjects.length > 0) && (
              <ProgrammeList chapters={home.programme} level={home.level} missing={home.missingSubjects} />
            )}
          </div>

          <div className="space-y-8">
            {home.nextTest && testDays !== null && testDays >= 0 && (
              <Link
                to={home.nextTest.conversationId ? `/cours/c/${home.nextTest.conversationId}` : '/planning'}
                className="group flex items-center gap-3 rounded-2xl border border-red-200 bg-red-50 px-4 py-3 transition hover:border-red-300"
              >
                <span className="flex h-11 w-11 shrink-0 flex-col items-center justify-center rounded-xl bg-red-600 text-white">
                  <span className="text-[16px] font-bold leading-none tabular-nums">{testDays}</span>
                  <span className="text-[9px] uppercase">{testDays > 1 ? 'jours' : 'jour'}</span>
                </span>
                <span className="min-w-0 flex-1">
                  <span className="flex items-center gap-1 text-[12px] font-semibold uppercase tracking-wide text-red-700">
                    <TimerIcon size={12} />
                    {testDays === 0 ? 'Contrôle aujourd’hui' : testDays === 1 ? 'Contrôle demain' : 'Prochain contrôle'}
                  </span>
                  <span className="block truncate text-[15px] font-semibold text-slate-900">
                    {home.nextTest.subject ? `${home.nextTest.subject} · ` : ''}
                    {home.nextTest.topic}
                  </span>
                  <span className="block text-[13px] capitalize text-slate-500">{longDay(home.nextTest.date)}</span>
                </span>
                <ChevronRightIcon size={18} className="shrink-0 text-red-400 transition group-hover:translate-x-0.5" />
              </Link>
            )}

            <section aria-labelledby="today-title">
              <h2 id="today-title" className="mb-3 text-[17px] font-semibold text-slate-900">
                À faire aujourd’hui
              </h2>
              <TodayList items={home.today} />
            </section>

            <section aria-labelledby="week-title">
              <h2 id="week-title" className="mb-3 text-[17px] font-semibold text-slate-900">
                Ta semaine
              </h2>
              <WeekStrip week={home.week} />
            </section>

            <section aria-labelledby="plan-title">
              <h2 id="plan-title" className="mb-3 text-[17px] font-semibold text-slate-900">
                Plan d’étude
              </h2>
              <div className="rounded-2xl border border-slate-200 bg-white p-4 shadow-sm">
                {home.studyPlan?.nextTitle ? (
                  <>
                    <div className="flex items-center gap-3 text-[13px] text-slate-500">
                      <span className="h-1.5 flex-1 overflow-hidden rounded-full bg-slate-100" aria-hidden>
                        <span
                          className="block h-full rounded-full bg-teal-500"
                          style={{ width: `${(home.studyPlan.done / Math.max(1, home.studyPlan.total)) * 100}%` }}
                        />
                      </span>
                      <span className="tabular-nums">
                        {home.studyPlan.done}/{home.studyPlan.total} séances
                      </span>
                    </div>
                    <p className="mt-3 text-[12px] font-semibold uppercase tracking-wide text-teal-700">
                      Prochaine séance{home.studyPlan.nextWeek ? ` · semaine ${home.studyPlan.nextWeek}` : ''}
                    </p>
                    <p className="mt-0.5 text-[15px] font-semibold text-slate-900">
                      {home.studyPlan.nextTitle}
                      {home.studyPlan.nextMinutes ? <span className="font-normal text-slate-500"> · {home.studyPlan.nextMinutes} min</span> : null}
                    </p>
                    <div className="mt-3 flex flex-wrap gap-2">
                      <Link
                        to={`/cours/n/${home.studyPlan.nextNotionId}`}
                        className="flex items-center gap-1 rounded-lg bg-teal-600 px-3.5 py-2 text-[14px] font-semibold text-white shadow-sm hover:bg-teal-700"
                      >
                        Commencer
                        <ChevronRightIcon size={16} />
                      </Link>
                      <Link
                        to="/planning"
                        className="flex items-center gap-1.5 rounded-lg border border-slate-300 px-3.5 py-2 text-[14px] font-medium text-slate-700 hover:bg-slate-50"
                      >
                        <CalendarIcon size={15} className="text-slate-500" />
                        Mon planning
                      </Link>
                    </div>
                  </>
                ) : home.studyPlan ? (
                  <p className="text-[15px] text-slate-700">
                    <span className="font-semibold text-emerald-700">Plan terminé, bravo !</span>{' '}
                    <Link to="/plan" className="font-semibold text-blue-600 hover:underline">
                      Refaire un diagnostic
                    </Link>
                  </p>
                ) : (
                  <>
                    <p className="text-[14px] leading-relaxed text-slate-600">
                      Réponds à quelques questions (2 min) et Paul te prépare un programme{' '}
                      {home.level?.includes('Terminale') ? 'jusqu’au bac' : 'semaine par semaine'}.
                    </p>
                    <Link
                      to="/plan"
                      className="mt-3 inline-flex items-center gap-1 rounded-lg bg-teal-600 px-3.5 py-2 text-[14px] font-semibold text-white shadow-sm hover:bg-teal-700"
                    >
                      Faire le diagnostic
                      <ChevronRightIcon size={16} />
                    </Link>
                  </>
                )}
              </div>
            </section>
          </div>
        </div>
      )}
    </AppShell>
  )
}
