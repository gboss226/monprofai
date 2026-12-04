import { useEffect, useState } from 'react'
import { Link, useNavigate } from 'react-router-dom'
import client from '../api/client'
import { getMyProfile } from '../api/learnerProfile'
import { getProgress } from '../api/progress'
import { getStudyPlan, StudyPlan } from '../api/studyPlan'
import { formatWhen } from '../components/PastConversations'
import { useAuthStore } from '../store/authStore'
import { LastCourse, percent } from '../types/progress'

export function Dashboard() {
  const user = useAuthStore((state) => state.user)
  const profile = useAuthStore((state) => state.profile)
  const setProfile = useAuthStore((state) => state.setProfile)
  const logout = useAuthStore((state) => state.logout)
  const navigate = useNavigate()
  const [lastCourse, setLastCourse] = useState<LastCourse | null>(null)
  const [plan, setPlan] = useState<StudyPlan | null | undefined>(undefined)

  useEffect(() => {
    getProgress()
      .then((p) => setLastCourse(p.lastCourse ?? null))
      .catch(() => {})
    getStudyPlan()
      .then(setPlan)
      .catch(() => setPlan(null))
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

  return (
    <div className="min-h-screen bg-gray-50">
      <nav className="bg-white shadow">
        <div className="max-w-7xl mx-auto px-4 py-4 flex justify-between items-center">
          <h1 className="text-2xl font-bold text-blue-600">MonProfAI</h1>
          <div className="flex items-center gap-4">
            <span className="text-gray-700">Bienvenue, {user?.fullName}</span>
            <button
              onClick={handleLogout}
              className="bg-red-600 text-white px-4 py-2 rounded hover:bg-red-700 transition"
            >
              Déconnexion
            </button>
          </div>
        </div>
      </nav>

      <main className="max-w-7xl mx-auto px-4 py-8">
        {profile && !profile.onboardingCompleted && (
          <div className="bg-blue-50 border border-blue-200 text-blue-800 px-4 py-3 rounded mb-6 flex items-center justify-between">
            <span>Complète ton profil pour une expérience personnalisée.</span>
            <Link
              to="/onboarding"
              className="font-medium text-blue-700 hover:underline whitespace-nowrap ml-4"
            >
              Compléter mon profil
            </Link>
          </div>
        )}

        <Link
          to="/cours"
          className="block bg-gradient-to-r from-blue-700 to-blue-500 text-white rounded-lg shadow p-6 mb-4 hover:from-blue-800 hover:to-blue-600 transition"
        >
          <h2 className="text-2xl font-semibold mb-1">Commencer un cours</h2>
          <p className="text-blue-100">
            Ton prof IA choisit avec toi la notion à travailler, t'explique au tableau, te donne des exercices et suit
            ta progression. Tu peux lui parler au micro. Tu as un exercice ? Écris-le-lui ou montre-le en photo.
          </p>
        </Link>

        {lastCourse && (
          <section className="bg-white rounded-lg shadow p-5 mb-4 border-l-4 border-indigo-500" aria-label="La dernière fois">
            <p className="text-xs font-semibold uppercase tracking-wide text-indigo-600">
              La dernière fois · {formatWhen(lastCourse.updatedAt)}
            </p>
            <h2 className="text-lg font-semibold text-gray-900">{lastCourse.notionTitle ?? 'Cours particulier'}</h2>
            <p className="text-gray-700 mt-1 line-clamp-3">{lastCourse.summary}</p>
            <div className="mt-3 flex flex-wrap gap-3 text-sm font-medium">
              <Link to={`/cours/c/${lastCourse.conversationId}`} className="text-indigo-700 hover:underline">
                Reprendre ce cours →
              </Link>
              {lastCourse.notionId && (
                <Link to={`/flashcards/${lastCourse.notionId}`} className="text-violet-700 hover:underline">
                  🃏 Réviser avec les flashcards
                </Link>
              )}
            </div>
          </section>
        )}

        {plan !== undefined && (
          <section className="bg-gradient-to-r from-emerald-600 to-teal-500 text-white rounded-lg shadow p-5 mb-4" aria-label="Mon plan d'étude">
            {plan?.next ? (
              <>
                <p className="text-xs font-semibold uppercase tracking-wide text-emerald-100">
                  Mon plan d'étude · semaine {plan.next.week} · {plan.items.filter((i) => i.done).length}/{plan.items.length} séances
                </p>
                <h2 className="text-lg font-semibold">Prochaine séance : {plan.next.notionTitle}</h2>
                <p className="text-emerald-50 text-sm">
                  {plan.next.minutes} min · {plan.next.reason}
                  {plan.next.mastery !== null && ` · maîtrise ${percent(plan.next.mastery)}`}
                </p>
                <div className="mt-3 flex flex-wrap gap-3 text-sm font-semibold">
                  <Link to={`/cours/n/${plan.next.notionId}`} className="rounded-full bg-white px-4 py-1.5 text-emerald-800 hover:bg-emerald-50">
                    Commencer la séance
                  </Link>
                  <Link to="/plan" className="rounded-full px-4 py-1.5 text-white ring-1 ring-white/60 hover:bg-white/10">
                    Voir mon plan
                  </Link>
                </div>
              </>
            ) : (
              <Link to="/plan" className="block">
                <p className="text-xs font-semibold uppercase tracking-wide text-emerald-100">Mon plan d'étude</p>
                <h2 className="text-lg font-semibold">{plan ? 'Plan terminé : bravo !' : 'Crée ton plan d’étude'}</h2>
                <p className="text-emerald-50 text-sm">
                  {plan
                    ? 'Refais un mini-diagnostic pour un nouveau plan.'
                    : 'Un mini-diagnostic de 2 minutes, puis ton prof te prépare un programme semaine par semaine.'}
                </p>
              </Link>
            )}
          </section>
        )}

        <Link
          to="/tutor"
          className="block bg-blue-600 text-white rounded-lg shadow p-6 mb-6 hover:bg-blue-700 transition"
        >
          <h2 className="text-xl font-semibold mb-1">Choisir une notion</h2>
          <p className="text-blue-100">Prends un cours sur la notion de ton choix, ou pose tes questions au prof.</p>
        </Link>

        <div className="grid grid-cols-1 md:grid-cols-3 gap-6">
          <Link to="/carte" className="block bg-white rounded-lg shadow p-6 hover:shadow-md transition">
            <h2 className="text-xl font-semibold text-gray-900 mb-4">Carte des notions</h2>
            <p className="text-gray-600">Chaque notion change de couleur selon ta maîtrise : vois d'un coup d'œil où revenir.</p>
            <p className="text-blue-700 font-medium mt-2">Ouvrir la carte →</p>
          </Link>

          <Link to="/progress" className="block bg-white rounded-lg shadow p-6 hover:shadow-md transition">
            <h2 className="text-xl font-semibold text-gray-900 mb-4">Ma progression</h2>
            <p className="text-gray-600">Ta maîtrise de chaque notion et tes derniers exercices.</p>
            <p className="text-blue-700 font-medium mt-2">Voir ma progression →</p>
          </Link>

          <div className="bg-white rounded-lg shadow p-6">
            <h2 className="text-xl font-semibold text-gray-900 mb-4">Notifications</h2>
            <p className="text-gray-600">Aucune notification pour le moment</p>
          </div>
        </div>
      </main>
    </div>
  )
}
