import { FormEvent, useEffect, useRef, useState } from 'react'
import { Link } from 'react-router-dom'
import { ScheduleEventInput } from '../../api/pages'
import { StudyPlanItem } from '../../api/studyPlan'
import { subjectsFor } from '../../types/learnerProfile'
import { BellIcon } from './WeekCalendar'
import { askForNotifications, DAY_NAMES, EditorKind, KINDS, minutesOf, REMINDER_CHOICES, timeOf } from './schedule'

const field = 'mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-[15px]'

/** What the editor fills in: an activity of the timetable, or a test (kind « controle »: date, subject, and the title is its topic). */
export type EditorInput = Omit<ScheduleEventInput, 'kind'> & { kind: EditorKind }

/**
 * The form of the timetable, in a dialog: an activity (new, with its slot, or one to change), a test, or a session of the
 * study plan to place in the week.
 */
export function EventEditor({
  initial,
  editing,
  kinds,
  subjects,
  planItem,
  onSave,
  onDelete,
  onStart,
  onDiagnostic,
  onClose,
}: {
  initial: EditorInput
  /** Changing something that exists (an activity or a test), rather than adding. */
  editing: boolean
  /** The kinds it may take: a test stays a test, an activity stays an activity. */
  kinds: EditorKind[]
  subjects: string[]
  /** The session of the study plan being placed. */
  planItem?: StudyPlanItem
  onSave: (input: EditorInput) => Promise<void>
  onDelete?: () => Promise<void>
  /** « Commencer maintenant » (a session with Paul) or « Réviser avec Paul » (a test). */
  onStart?: () => void
  /** A test: the diagnostic of its subject. */
  onDiagnostic?: () => void
  onClose: () => void
}) {
  const [form, setForm] = useState<EditorInput>(initial)
  const [error, setError] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)
  const first = useRef<HTMLButtonElement>(null)
  const test = form.kind === 'controle'

  useEffect(() => {
    first.current?.focus()
    const onKey = (e: KeyboardEvent) => e.key === 'Escape' && onClose()
    window.addEventListener('keydown', onKey)
    return () => window.removeEventListener('keydown', onKey)
  }, [onClose])

  const set = (change: Partial<EditorInput>) => setForm((f) => ({ ...f, ...change }))

  const setKind = (kind: EditorKind) =>
    // A test happens once, and is about a subject.
    set(kind === 'controle' ? { kind, weekly: false, subject: form.subject ?? subjects[0] ?? null } : { kind })

  const setStart = (start: string) => {
    // The end follows the start, keeping the length.
    const length = Math.max(15, minutesOf(form.end) - minutesOf(form.start))
    set({ start, end: timeOf(Math.min(23 * 60 + 59, minutesOf(start) + length)) })
  }

  const submit = async (e: FormEvent) => {
    e.preventDefault()
    setError(null)
    setBusy(true)
    try {
      if (form.reminder && !test) askForNotifications()
      await onSave(form)
    } catch (err) {
      setError(err instanceof Error ? err.message : 'L’enregistrement a échoué.')
      setBusy(false)
    }
  }

  const remove = async () => {
    if (!onDelete) return
    setBusy(true)
    await onDelete()
  }

  const placeholder = test
    ? 'les fractions, le passé simple…'
    : form.kind === 'paul'
      ? 'Réviser les fractions'
      : form.kind === 'cours'
        ? 'Mathématiques (vide = la matière)'
        : 'Judo, devoirs…'

  const heading = editing
    ? test
      ? 'Modifier le contrôle'
      : 'Modifier l’activité'
    : planItem
      ? 'Placer une séance de ton plan'
      : 'Ajouter à mon emploi du temps'

  return (
    <div className="fixed inset-0 z-50 flex items-end justify-center bg-slate-900/40 sm:items-center" onMouseDown={(e) => e.target === e.currentTarget && onClose()}>
      <form
        onSubmit={submit}
        role="dialog"
        aria-modal="true"
        aria-labelledby="event-title"
        className="max-h-[92vh] w-full max-w-lg overflow-y-auto rounded-t-2xl bg-white px-5 py-4 shadow-xl sm:rounded-2xl"
      >
        <h2 id="event-title" className="text-[18px] font-semibold text-slate-900">
          {heading}
        </h2>

        {planItem && (
          <div className="mt-2 rounded-lg bg-emerald-50 px-3 py-2 text-[14px] text-emerald-900">
            <p>
              <span className="font-semibold">{planItem.notionTitle}</span> · {planItem.chapterTitle} · {planItem.minutes} min
            </p>
            <p className="text-[13px] text-emerald-800">{planItem.reason}</p>
            <p className="mt-1 text-[13px]">
              Choisis quand tu la fais, ou{' '}
              <Link to={`/cours/n/${planItem.notionId}`} className="font-semibold underline">
                commence-la maintenant
              </Link>
              .
            </p>
          </div>
        )}

        {kinds.length > 1 && (
          <div className="mt-3 flex flex-wrap gap-2" role="group" aria-label="Genre">
            {KINDS.filter((k) => kinds.includes(k.value)).map((k, i) => (
              <button
                key={k.value}
                ref={i === 0 ? first : undefined}
                type="button"
                aria-pressed={form.kind === k.value}
                onClick={() => setKind(k.value)}
                className={`flex items-center gap-1.5 rounded-lg border-2 px-3 py-1.5 text-[14px] font-medium ${
                  form.kind === k.value ? 'border-blue-700 bg-blue-50 text-blue-800' : 'border-slate-300 text-slate-700'
                }`}
              >
                <span className={`h-2.5 w-2.5 rounded-full ${k.dot}`} aria-hidden="true" />
                {k.label}
              </button>
            ))}
          </div>
        )}

        <div className="mt-3 grid gap-3 sm:grid-cols-2">
          <label className="text-[14px] text-slate-700">
            Matière
            <select required={test} value={form.subject ?? ''} onChange={(e) => set({ subject: e.target.value || null })} className={field}>
              {!test && <option value="">—</option>}
              {subjects.map((s) => (
                <option key={s}>{s}</option>
              ))}
            </select>
          </label>
          <label className="text-[14px] text-slate-700">
            {test ? 'Sur quoi ?' : 'Nom'}
            <input
              required={test}
              value={form.title}
              maxLength={test ? 120 : 80}
              onChange={(e) => set({ title: e.target.value })}
              placeholder={placeholder}
              className={`${field} placeholder:text-slate-400`}
            />
          </label>
        </div>

        {test ? (
          <label className="mt-3 block text-[14px] text-slate-700 sm:w-1/2">
            Date du contrôle
            <input type="date" required value={form.date ?? ''} onChange={(e) => set({ date: e.target.value })} className={field} />
          </label>
        ) : (
          <fieldset className="mt-3">
            <legend className="text-[14px] text-slate-700">Quand</legend>
            <div className="mt-1 flex gap-4 text-[14px]">
              <label className="flex items-center gap-1.5">
                <input type="radio" name="repeat" checked={form.weekly} onChange={() => set({ weekly: true })} /> Chaque semaine
              </label>
              <label className="flex items-center gap-1.5">
                <input type="radio" name="repeat" checked={!form.weekly} onChange={() => set({ weekly: false })} /> Une seule fois
              </label>
            </div>
            <div className="mt-2 grid grid-cols-3 gap-3">
              {form.weekly ? (
                <label className="text-[14px] text-slate-700">
                  Jour
                  <select value={form.dayOfWeek} onChange={(e) => set({ dayOfWeek: Number(e.target.value) })} className={field}>
                    {DAY_NAMES.map((d, i) => (
                      <option key={d} value={i + 1}>
                        {d}
                      </option>
                    ))}
                  </select>
                </label>
              ) : (
                <label className="text-[14px] text-slate-700">
                  Date
                  <input type="date" required value={form.date ?? ''} onChange={(e) => set({ date: e.target.value })} className={field} />
                </label>
              )}
              <label className="text-[14px] text-slate-700">
                De
                <input type="time" required step={300} value={form.start} onChange={(e) => setStart(e.target.value)} className={field} />
              </label>
              <label className="text-[14px] text-slate-700">
                À
                <input type="time" required step={300} value={form.end} onChange={(e) => set({ end: e.target.value })} className={field} />
              </label>
            </div>
          </fieldset>
        )}

        {form.kind === 'cours' && !form.weekly && (
          <p className="mt-2 text-[13px] text-slate-600">
            Un contrôle ? Écris-le dans le nom (« Contrôle de maths », « DS », « interro ») : il s’affiche en rouge et Paul t’aide à le préparer.
          </p>
        )}

        {!test && form.kind !== 'paul' && (
          <label className="mt-3 block text-[14px] text-slate-700">
            Lieu <span className="text-slate-400">(facultatif)</span>
            <input value={form.location ?? ''} maxLength={60} onChange={(e) => set({ location: e.target.value })} placeholder="salle B12" className={`${field} placeholder:text-slate-400`} />
          </label>
        )}

        {!test && (
          <>
            <div className="mt-4 flex flex-wrap items-center gap-3 rounded-lg bg-slate-50 px-3 py-2">
              <button
                type="button"
                aria-pressed={form.reminder}
                onClick={() => set({ reminder: !form.reminder })}
                className={`flex items-center gap-1.5 rounded-lg border px-3 py-1.5 text-[14px] font-medium ${
                  form.reminder ? 'border-amber-400 bg-amber-50 text-amber-800' : 'border-slate-300 bg-white text-slate-700'
                }`}
              >
                <BellIcon on={form.reminder} />
                {form.reminder ? 'Rappel activé' : 'Activer le rappel'}
              </button>
              {form.reminder && (
                <select
                  aria-label="Quand me le rappeler"
                  value={form.reminderMinutes}
                  onChange={(e) => set({ reminderMinutes: Number(e.target.value) })}
                  className="rounded-lg border border-slate-300 px-2 py-1.5 text-[14px]"
                >
                  {REMINDER_CHOICES.map((c) => (
                    <option key={c.minutes} value={c.minutes}>
                      {c.label}
                    </option>
                  ))}
                </select>
              )}
            </div>
            {form.reminder && (
              <p className="mt-1 text-[12px] text-slate-500">Le rappel s’affiche quand MonProfIA est ouvert (et en notification si ton navigateur l’autorise).</p>
            )}
          </>
        )}
        {test && <p className="mt-3 text-[13px] text-slate-500">Paul voit tes contrôles des trois semaines à venir et propose de les préparer.</p>}

        {error && (
          <p className="mt-3 text-[14px] text-red-700" role="alert">
            {error}
          </p>
        )}

        <div className="mt-4 flex flex-wrap items-center gap-3">
          <button
            ref={kinds.length > 1 ? undefined : first}
            type="submit"
            disabled={busy}
            className="rounded-lg bg-blue-700 px-4 py-2 text-[15px] font-semibold text-white hover:bg-blue-800 disabled:opacity-60"
          >
            Enregistrer
          </button>
          <button type="button" onClick={onClose} className="rounded-lg border border-slate-300 px-4 py-2 text-[15px] text-slate-700">
            Annuler
          </button>
          {onStart && (
            <button type="button" onClick={onStart} className="rounded-lg border border-teal-600 px-4 py-2 text-[15px] font-semibold text-teal-800">
              {test || (form.kind === 'cours' && !form.weekly) ? 'Réviser avec Paul' : 'Commencer maintenant'}
            </button>
          )}
          {onDiagnostic && (
            <button type="button" onClick={onDiagnostic} className="rounded-lg border border-slate-300 px-4 py-2 text-[15px] text-slate-700 hover:bg-slate-50">
              Faire le diagnostic
            </button>
          )}
          {onDelete && (
            <button type="button" disabled={busy} onClick={remove} className="ml-auto text-[14px] text-red-700 underline">
              Supprimer
            </button>
          )}
        </div>
      </form>
    </div>
  )
}

/** Subjects for the select: his first (questionnaire), then the others of his class. */
export const subjectChoices = (mine: string[] = [], level = '') => {
  const own = mine.filter((s) => s !== 'Autre')
  return [...own, ...subjectsFor(level).filter((s) => !own.includes(s) && s !== 'Autre')]
}
