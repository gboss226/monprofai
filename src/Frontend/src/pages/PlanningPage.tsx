import { FormEvent, useEffect, useState } from 'react'
import { useNavigate } from 'react-router-dom'
import { addSchoolTest, deleteSchoolTest, getSchoolTests, SchoolTest } from '../api/pages'
import { AppShell } from '../components/AppShell'
import { Timetable } from '../components/planning/Timetable'
import { longDay } from '../components/home/format'
import { CourseStart } from '../components/home/StartCourseBox'
import { useAuthStore } from '../store/authStore'
import { SUBJECTS } from '../types/learnerProfile'
import { StudyPlanPage } from './StudyPlanPage'

const today = () => {
  const d = new Date()
  return new Date(d.getTime() - d.getTimezoneOffset() * 60_000).toISOString().slice(0, 10)
}

const daysUntil = (date: string) => Math.round((new Date(`${date}T00:00:00`).getTime() - new Date(`${today()}T00:00:00`).getTime()) / 86_400_000)

/**
 * « Comment je m'organise ? » : his timetable (classes, sessions with Paul, reminders), the tests the student adds (Paul plans for them), and his study plan week by week.
 */
export function PlanningPage() {
  const navigate = useNavigate()
  const profile = useAuthStore((state) => state.profile)
  const [tests, setTests] = useState<SchoolTest[] | null>(null)
  const [date, setDate] = useState('')
  const [subject, setSubject] = useState('')
  const [topic, setTopic] = useState('')
  const [error, setError] = useState<string | null>(null)
  const [saving, setSaving] = useState(false)

  useEffect(() => {
    getSchoolTests()
      .then(setTests)
      .catch(() => setError('Impossible de charger tes contrôles.'))
  }, [])

  // His subjects first (questionnaire), then the others.
  const mine = profile?.strugglingSubjects.filter((s) => s !== 'Autre') ?? []
  const subjects = [...mine, ...SUBJECTS.filter((s) => !mine.includes(s))]
  const chosenSubject = subject || subjects[0]

  const add = async (e: FormEvent) => {
    e.preventDefault()
    setError(null)
    setSaving(true)
    try {
      const added = await addSchoolTest({ date, subject: chosenSubject, topic })
      setTests((all) => [...(all ?? []), added].sort((a, b) => a.date.localeCompare(b.date)))
      setTopic('')
      setDate('')
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Le contrôle n’a pas pu être ajouté.')
    } finally {
      setSaving(false)
    }
  }

  const remove = async (id: string) => {
    setTests((all) => all?.filter((t) => t.id !== id) ?? null)
    await deleteSchoolTest(id).catch(() => {})
  }

  const revise = (t: SchoolTest) => {
    const state: { start: CourseStart } = {
      start: { message: `J’ai un contrôle de ${t.subject} le ${longDay(t.date)} sur « ${t.topic} » : aide-moi à le réviser.` },
    }
    navigate('/cours', { state })
  }

  const upcoming = tests?.filter((t) => daysUntil(t.date) >= 0) ?? []
  const past = tests?.filter((t) => daysUntil(t.date) < 0) ?? []

  return (
    <AppShell title="Mon planning" subtitle="Ton emploi du temps, tes contrôles et ton plan d’étude. Paul s’en sert pour préparer tes séances.">
      <Timetable tests={tests ?? []} />
      <div className="mt-10 grid gap-8 lg:grid-cols-[minmax(0,1fr)_minmax(0,1.3fr)]">
        <section aria-labelledby="tests-title">
          <h2 id="tests-title" className="mb-2 text-[17px] font-semibold text-slate-900">
            Mes contrôles
          </h2>
          <form onSubmit={add} className="rounded-xl border border-slate-200 px-4 py-3" aria-label="Ajouter un contrôle">
            <div className="grid gap-3 sm:grid-cols-2">
              <label className="text-[14px] text-slate-700">
                Date
                <input
                  type="date"
                  required
                  min={today()}
                  value={date}
                  onChange={(e) => setDate(e.target.value)}
                  className="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-[15px]"
                />
              </label>
              <label className="text-[14px] text-slate-700">
                Matière
                <select value={chosenSubject} onChange={(e) => setSubject(e.target.value)} className="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-[15px]">
                  {subjects.map((s) => (
                    <option key={s}>{s}</option>
                  ))}
                </select>
              </label>
            </div>
            <label className="mt-3 block text-[14px] text-slate-700">
              Sur quoi ?
              <input
                required
                maxLength={120}
                value={topic}
                onChange={(e) => setTopic(e.target.value)}
                placeholder="les fractions, le passé simple…"
                className="mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-[15px] placeholder:text-slate-400"
              />
            </label>
            <button type="submit" disabled={saving} className="mt-3 rounded-lg bg-blue-700 px-4 py-2 text-[15px] font-semibold text-white hover:bg-blue-800 disabled:opacity-60">
              Ajouter le contrôle
            </button>
            {error && (
              <p className="mt-2 text-[14px] text-red-700" role="alert">
                {error}
              </p>
            )}
          </form>

          {!tests && !error && <p className="mt-3 text-slate-500">Chargement…</p>}
          {tests && upcoming.length === 0 && <p className="mt-3 text-[15px] text-slate-600">Aucun contrôle à venir.</p>}
          <ul className="mt-3 divide-y divide-slate-200">
            {upcoming.map((t) => {
              const days = daysUntil(t.date)
              return (
                <li key={t.id} className="py-3">
                  <div className="flex items-baseline justify-between gap-3">
                    <span className="text-[15px] font-semibold text-slate-900">
                      {t.subject} · {t.topic}
                    </span>
                    <span className={`whitespace-nowrap text-[13px] ${days <= 3 ? 'font-semibold text-amber-700' : 'text-slate-500'}`}>
                      {days === 0 ? 'aujourd’hui' : days === 1 ? 'demain' : `dans ${days} jours`}
                    </span>
                  </div>
                  <p className="text-[14px] text-slate-600">{longDay(t.date)}</p>
                  <div className="mt-1 flex gap-4 text-[14px]">
                    <button onClick={() => revise(t)} className="font-semibold text-blue-700 underline">
                      Réviser avec Paul
                    </button>
                    <button onClick={() => remove(t.id)} className="text-slate-500 underline">
                      Supprimer
                    </button>
                  </div>
                </li>
              )
            })}
          </ul>
          {past.length > 0 && (
            <p className="mt-2 text-[13px] text-slate-500">
              Passés : {past.map((t) => `${t.subject} (${t.topic})`).join(', ')}
            </p>
          )}
        </section>

        <section aria-labelledby="plan-title">
          <h2 id="plan-title" className="mb-2 text-[17px] font-semibold text-slate-900">
            Plan d’étude
          </h2>
          <StudyPlanPage embedded />
        </section>
      </div>
    </AppShell>
  )
}
