import { FormEvent, useEffect, useState } from 'react'
import { useNavigate } from 'react-router-dom'
import client from '../api/client'
import { completeOnboarding, getMyProfile } from '../api/learnerProfile'
import { AppShell } from '../components/AppShell'
import { MyParents } from '../components/MyParents'
import { useAuthStore } from '../store/authStore'
import { fitToLevel, goalsFor, LEARNING_STYLES, SCHOOL_LEVELS, subjectsFor } from '../types/learnerProfile'

const chip = (on: boolean) =>
  `rounded-lg border-2 px-3 py-2 text-[15px] font-medium transition ${on ? 'border-blue-700 bg-blue-50 text-blue-800' : 'border-slate-300 text-slate-700 hover:border-slate-400'}`

/**
 * Paramètres : the answers of the questionnaire (class, subjects, goal, way of learning), which set the programme
 * and how Paul teaches, and the account.
 */
export function SettingsPage() {
  const user = useAuthStore((state) => state.user)
  const profile = useAuthStore((state) => state.profile)
  const setProfile = useAuthStore((state) => state.setProfile)
  const logout = useAuthStore((state) => state.logout)
  const navigate = useNavigate()

  const [level, setLevel] = useState('')
  const [subjects, setSubjects] = useState<string[]>([])
  const [goal, setGoal] = useState('')
  const [style, setStyle] = useState('')
  const [state, setState] = useState<'idle' | 'saving' | 'saved'>('idle')
  const [error, setError] = useState<string | null>(null)

  useEffect(() => {
    if (!profile) getMyProfile().then(setProfile).catch(() => {})
  }, [profile, setProfile])

  useEffect(() => {
    if (!profile) return
    const level = profile.onboardingCompleted ? profile.schoolLevel : ''
    // A goal kept from another class (the brevet, then 2nde) is not shown: he picks one of his class.
    const kept = fitToLevel(level, profile.goal ?? '', profile.strugglingSubjects)
    setLevel(level)
    setSubjects(kept.subjects)
    setGoal(kept.goal)
    setStyle(profile.preferredLearningStyle ?? '')
  }, [profile])

  // Changing the class drops the goal and the subjects that do not fit it.
  const chooseLevel = (l: string) => {
    const kept = fitToLevel(l, goal, subjects)
    setLevel(l)
    setGoal(kept.goal)
    setSubjects(kept.subjects)
    setState('idle')
  }

  const toggle = (s: string) => {
    setState('idle')
    setSubjects((all) => (all.includes(s) ? all.filter((x) => x !== s) : [...all, s]))
  }

  const save = async (e: FormEvent) => {
    e.preventDefault()
    if (!level || !goal || !style) {
      setError('Choisis ta classe, ton objectif et ta façon d’apprendre.')
      return
    }
    setError(null)
    setState('saving')
    try {
      setProfile(await completeOnboarding({ schoolLevel: level, strugglingSubjects: subjects, goal, preferredLearningStyle: style }))
      setState('saved')
    } catch {
      setError('L’enregistrement a échoué. Réessaie.')
      setState('idle')
    }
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

  return (
    <AppShell title="Paramètres" subtitle="Ta classe et tes matières décident de ton programme et de la façon dont Paul t’explique.">
      <div className="grid gap-8 lg:grid-cols-[minmax(0,1.6fr)_minmax(0,1fr)]">
        <form onSubmit={save} className="space-y-6" aria-label="Mon profil">
          <fieldset>
            <legend className="mb-2 text-[17px] font-semibold text-slate-900">Ma classe</legend>
            <div className="flex flex-wrap gap-2">
              {SCHOOL_LEVELS.map((l) => (
                <button type="button" key={l.value} aria-pressed={level === l.value} onClick={() => chooseLevel(l.value)} className={chip(level === l.value)}>
                  {l.label}
                </button>
              ))}
            </div>
          </fieldset>

          <fieldset>
            <legend className="mb-1 text-[17px] font-semibold text-slate-900">Mes matières</legend>
            <p className="mb-2 text-[14px] text-slate-600">Celles que tu travailles avec Paul (aucune = toutes).</p>
            <div className="flex flex-wrap gap-2">
              {subjectsFor(level).map((s) => (
                <button type="button" key={s} aria-pressed={subjects.includes(s)} onClick={() => toggle(s)} className={chip(subjects.includes(s))}>
                  {s}
                </button>
              ))}
            </div>
          </fieldset>

          <fieldset>
            <legend className="mb-2 text-[17px] font-semibold text-slate-900">Mon objectif</legend>
            <div className="flex flex-wrap gap-2">
              {goalsFor(level).map((g) => (
                <button type="button" key={g.value} aria-pressed={goal === g.value} onClick={() => { setGoal(g.value); setState('idle') }} className={chip(goal === g.value)}>
                  {g.label}
                </button>
              ))}
            </div>
          </fieldset>

          <fieldset>
            <legend className="mb-2 text-[17px] font-semibold text-slate-900">Comment Paul m’explique</legend>
            <div className="flex flex-wrap gap-2">
              {LEARNING_STYLES.map((s) => (
                <button type="button" key={s.value} aria-pressed={style === s.value} onClick={() => { setStyle(s.value); setState('idle') }} className={chip(style === s.value)}>
                  {s.label}
                </button>
              ))}
            </div>
          </fieldset>

          <div className="flex items-center gap-4">
            <button type="submit" disabled={state === 'saving'} className="rounded-lg bg-blue-700 px-5 py-2.5 text-[15px] font-semibold text-white hover:bg-blue-800 disabled:opacity-60">
              {state === 'saving' ? 'Enregistrement…' : 'Enregistrer'}
            </button>
            {state === 'saved' && (
              <p className="text-[15px] text-emerald-700" role="status">
                Enregistré : ton programme suit ta classe et tes matières.
              </p>
            )}
            {error && (
              <p className="text-[15px] text-red-700" role="alert">
                {error}
              </p>
            )}
          </div>
        </form>

        <div className="space-y-6">
        <MyParents />
        <section aria-labelledby="account-title" className="h-fit rounded-xl border border-slate-200 px-5 py-4">
          <h2 id="account-title" className="text-[17px] font-semibold text-slate-900">
            Mon compte
          </h2>
          <dl className="mt-2 space-y-1 text-[15px]">
            <div>
              <dt className="inline text-slate-500">Nom : </dt>
              <dd className="inline text-slate-900">{user?.fullName}</dd>
            </div>
            <div>
              <dt className="inline text-slate-500">Email : </dt>
              <dd className="inline break-all text-slate-900">{user?.email}</dd>
            </div>
          </dl>
          <p className="mt-3 text-[13px] leading-relaxed text-slate-500">
            Les cours de tes professeurs que tu joins à une séance ne sont gardés qu’en texte, et sont supprimés avec la séance.
          </p>
          <button onClick={handleLogout} className="mt-4 rounded-lg border border-slate-300 px-4 py-2 text-[15px] text-slate-800 hover:bg-slate-50">
            Se déconnecter
          </button>
        </section>
        </div>
      </div>
    </AppShell>
  )
}
