import { useEffect, useState } from 'react'
import { Navigate, useNavigate } from 'react-router-dom'
import { completeOnboarding, getMyProfile } from '../api/learnerProfile'
import { useAuthStore } from '../store/authStore'
import {
  fitToLevel,
  goalsFor,
  LEARNING_STYLES,
  SCHOOL_LEVELS,
  subjectsFor,
} from '../types/learnerProfile'
import { AuthLayout, ErrorBox, Spinner } from '../components/AuthLayout'
import { CheckIcon } from '../components/icons'
import { Button } from '../components/ui'

const TOTAL_STEPS = 4

export function Onboarding() {
  const navigate = useNavigate()
  const profile = useAuthStore((state) => state.profile)
  const setProfile = useAuthStore((state) => state.setProfile)

  useEffect(() => {
    if (!profile) {
      getMyProfile()
        .then(setProfile)
        .catch(() => {
          // non-blocking: the questionnaire can still be filled in
        })
    }
  }, [profile, setProfile])

  const [step, setStep] = useState(0)
  const [loading, setLoading] = useState(false)
  const [error, setError] = useState('')

  const [schoolLevel, setSchoolLevel] = useState('')
  const [strugglingSubjects, setStrugglingSubjects] = useState<string[]>([])
  const [goal, setGoal] = useState('')
  const [preferredLearningStyle, setPreferredLearningStyle] = useState('')

  const canGoNext = [
    schoolLevel !== '',
    true, // struggling subjects are optional
    goal !== '',
    preferredLearningStyle !== '',
  ][step]

  const toggleSubject = (subject: string) => {
    setStrugglingSubjects((prev) =>
      prev.includes(subject)
        ? prev.filter((s) => s !== subject)
        : [...prev, subject]
    )
  }

  // The next questions follow the class: no brevet in Terminale, no technologie in lycée.
  const chooseLevel = (level: string) => {
    const kept = fitToLevel(level, goal, strugglingSubjects)
    setSchoolLevel(level)
    setGoal(kept.goal)
    setStrugglingSubjects(kept.subjects)
  }

  const handleNext = () => {
    if (step < TOTAL_STEPS - 1) {
      setStep((s) => s + 1)
    } else {
      handleSubmit()
    }
  }

  const handleBack = () => {
    if (step > 0) setStep((s) => s - 1)
  }

  const handleSkip = () => {
    navigate('/dashboard')
  }

  const handleSubmit = async () => {
    setError('')
    setLoading(true)
    try {
      const profile = await completeOnboarding({
        schoolLevel,
        strugglingSubjects,
        goal,
        preferredLearningStyle,
      })
      setProfile(profile)
      navigate('/matiere')
    } catch (err: any) {
      setError(err.response?.data?.message || "Une erreur est survenue")
    } finally {
      setLoading(false)
    }
  }

  // Once completed, the questionnaire is never shown again.
  if (profile?.onboardingCompleted) {
    return <Navigate to="/dashboard" replace />
  }

  const question = QUESTIONS[step]
  const choiceClass = (selected: boolean, left = false) =>
    `rounded-lg border px-4 py-3 text-body font-medium transition ${left ? 'text-left' : ''} ${
      selected ? 'border-blue-600 bg-blue-50 text-blue-700 ring-1 ring-blue-600' : 'border-slate-300 bg-white text-slate-700 hover:border-slate-400 hover:bg-slate-50'
    }`

  return (
    <AuthLayout title={question.title} subtitle={question.subtitle} width="max-w-lg" panel={<Steps current={step} />}>
      <p className="mb-2 text-sm font-medium text-slate-500">
        Question {step + 1} sur {TOTAL_STEPS}
      </p>
      <div
        className="mb-6 h-1.5 w-full overflow-hidden rounded-full bg-slate-200"
        role="progressbar"
        aria-valuemin={1}
        aria-valuemax={TOTAL_STEPS}
        aria-valuenow={step + 1}
        aria-label="Progression du questionnaire"
      >
        <div className="h-full rounded-full bg-blue-600 transition-all" style={{ width: `${((step + 1) / TOTAL_STEPS) * 100}%` }} />
      </div>

      {error && <ErrorBox>{error}</ErrorBox>}

      {step === 0 && (
        <div className="grid grid-cols-2 gap-3">
          {SCHOOL_LEVELS.map((level) => (
            <button key={level.value} type="button" onClick={() => chooseLevel(level.value)} aria-pressed={schoolLevel === level.value} className={choiceClass(schoolLevel === level.value)}>
              {level.label}
            </button>
          ))}
        </div>
      )}

      {step === 1 && (
        <div className="grid grid-cols-2 gap-3">
          {subjectsFor(schoolLevel).map((subject) => (
            <button
              key={subject}
              type="button"
              onClick={() => toggleSubject(subject)}
              aria-pressed={strugglingSubjects.includes(subject)}
              className={choiceClass(strugglingSubjects.includes(subject))}
            >
              {subject}
            </button>
          ))}
        </div>
      )}

      {step === 2 && (
        <div className="flex flex-col gap-3">
          {goalsFor(schoolLevel).map((g) => (
            <button key={g.value} type="button" onClick={() => setGoal(g.value)} aria-pressed={goal === g.value} className={choiceClass(goal === g.value, true)}>
              {g.label}
            </button>
          ))}
        </div>
      )}

      {step === 3 && (
        <div className="flex flex-col gap-3">
          {LEARNING_STYLES.map((style) => (
            <button
              key={style.value}
              type="button"
              onClick={() => setPreferredLearningStyle(style.value)}
              aria-pressed={preferredLearningStyle === style.value}
              className={choiceClass(preferredLearningStyle === style.value, true)}
            >
              {style.label}
            </button>
          ))}
        </div>
      )}

      <div className="mt-8 flex items-center justify-between gap-3">
        <div className="flex gap-1">
          {step > 0 && (
            <Button variant="ghost" onClick={handleBack}>
              Retour
            </Button>
          )}
          <Button variant="ghost" onClick={handleSkip} className="font-medium text-slate-500">
            Plus tard
          </Button>
        </div>
        <Button onClick={handleNext} disabled={!canGoNext || loading} size="lg">
          {loading && <Spinner />}
          {loading ? 'Enregistrement…' : step === TOTAL_STEPS - 1 ? 'Terminer' : 'Suivant'}
        </Button>
      </div>

      <p className="mt-6 text-note text-slate-500">Tes réponses servent seulement à adapter tes cours.</p>
    </AuthLayout>
  )
}

const QUESTIONS = [
  { step: 'Ta classe', title: 'Dans quelle classe es-tu ?', subtitle: undefined },
  { step: 'Tes matières', title: 'Quelles matières travailler avec Paul ?', subtitle: 'Choisis-en une ou plusieurs. Aucune = toutes.' },
  { step: 'Ton objectif', title: 'Quel est ton objectif ?', subtitle: undefined },
  { step: 'Ta façon d’apprendre', title: 'Comment préfères-tu apprendre ?', subtitle: undefined },
]

/** The brand panel: the four questions, the ones answered ticked. */
function Steps({ current }: { current: number }) {
  return (
    <div className="relative max-w-md">
      <h2 className="text-4xl font-bold leading-tight">
        Faisons connaissance.
        <br />
        <span className="text-teal-300">Quatre questions, une minute.</span>
      </h2>
      <ol className="mt-8 space-y-4 text-body">
        {QUESTIONS.map((q, i) => (
          <li key={q.step} className={`flex items-center gap-3 ${i === current ? 'font-semibold text-white' : i < current ? 'text-blue-100' : 'text-blue-200/60'}`}>
            <span
              className={`flex h-7 w-7 shrink-0 items-center justify-center rounded-full text-sm ${
                i < current ? 'bg-teal-400/20 text-teal-300' : i === current ? 'bg-white text-brand' : 'border border-blue-200/30'
              }`}
            >
              {i < current ? <CheckIcon size={14} /> : i + 1}
            </span>
            {q.step}
          </li>
        ))}
      </ol>
    </div>
  )
}
