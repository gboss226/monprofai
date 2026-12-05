import { FormEvent, useEffect, useRef, useState } from 'react'
import { ScheduleEvent, ScheduleEventInput, ScheduleKind } from '../../api/pages'
import { SUBJECTS } from '../../types/learnerProfile'
import { BellIcon } from './WeekCalendar'
import { askForNotifications, DAY_NAMES, KINDS, minutesOf, REMINDER_CHOICES, timeOf } from './schedule'

const field = 'mt-1 block w-full rounded-lg border border-slate-300 px-3 py-2 text-[15px]'

/** The form of an activity of the timetable, in a dialog: a new one (with its slot) or one to change. */
export function EventEditor({
  initial,
  existing,
  subjects,
  onSave,
  onDelete,
  onStart,
  onClose,
}: {
  initial: ScheduleEventInput
  existing?: ScheduleEvent
  subjects: string[]
  onSave: (input: ScheduleEventInput) => Promise<void>
  onDelete?: () => Promise<void>
  onStart?: () => void
  onClose: () => void
}) {
  const [form, setForm] = useState<ScheduleEventInput>(initial)
  const [error, setError] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)
  const first = useRef<HTMLButtonElement>(null)

  useEffect(() => {
    first.current?.focus()
    const onKey = (e: KeyboardEvent) => e.key === 'Escape' && onClose()
    window.addEventListener('keydown', onKey)
    return () => window.removeEventListener('keydown', onKey)
  }, [onClose])

  const set = (change: Partial<ScheduleEventInput>) => setForm((f) => ({ ...f, ...change }))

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
      if (form.reminder) askForNotifications()
      await onSave(form)
    } catch (err) {
      setError(err instanceof Error ? err.message : 'L’activité n’a pas pu être enregistrée.')
      setBusy(false)
    }
  }

  const remove = async () => {
    if (!onDelete) return
    setBusy(true)
    await onDelete()
  }

  const placeholder = form.kind === 'paul' ? 'Réviser les fractions' : form.kind === 'cours' ? 'Mathématiques (vide = la matière)' : 'Judo, devoirs…'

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
          {existing ? 'Modifier l’activité' : 'Ajouter à mon emploi du temps'}
        </h2>

        <div className="mt-3 flex flex-wrap gap-2" role="group" aria-label="Genre d’activité">
          {KINDS.map((k, i) => (
            <button
              key={k.value}
              ref={i === 0 ? first : undefined}
              type="button"
              aria-pressed={form.kind === k.value}
              onClick={() => set({ kind: k.value as ScheduleKind })}
              className={`flex items-center gap-1.5 rounded-lg border-2 px-3 py-1.5 text-[14px] font-medium ${
                form.kind === k.value ? 'border-blue-700 bg-blue-50 text-blue-800' : 'border-slate-300 text-slate-700'
              }`}
            >
              <span className={`h-2.5 w-2.5 rounded-full ${k.dot}`} aria-hidden="true" />
              {k.label}
            </button>
          ))}
        </div>

        <div className="mt-3 grid gap-3 sm:grid-cols-2">
          <label className="text-[14px] text-slate-700">
            Matière
            <select value={form.subject ?? ''} onChange={(e) => set({ subject: e.target.value || null })} className={field}>
              <option value="">—</option>
              {subjects.map((s) => (
                <option key={s}>{s}</option>
              ))}
            </select>
          </label>
          <label className="text-[14px] text-slate-700">
            Nom
            <input value={form.title} maxLength={80} onChange={(e) => set({ title: e.target.value })} placeholder={placeholder} className={`${field} placeholder:text-slate-400`} />
          </label>
        </div>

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

        {form.kind !== 'paul' && (
          <label className="mt-3 block text-[14px] text-slate-700">
            Lieu <span className="text-slate-400">(facultatif)</span>
            <input value={form.location ?? ''} maxLength={60} onChange={(e) => set({ location: e.target.value })} placeholder="salle B12" className={`${field} placeholder:text-slate-400`} />
          </label>
        )}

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
          <p className="mt-1 text-[12px] text-slate-500">Le rappel s’affiche quand MonProfAI est ouvert (et en notification si ton navigateur l’autorise).</p>
        )}

        {error && (
          <p className="mt-3 text-[14px] text-red-700" role="alert">
            {error}
          </p>
        )}

        <div className="mt-4 flex flex-wrap items-center gap-3">
          <button type="submit" disabled={busy} className="rounded-lg bg-blue-700 px-4 py-2 text-[15px] font-semibold text-white hover:bg-blue-800 disabled:opacity-60">
            Enregistrer
          </button>
          <button type="button" onClick={onClose} className="rounded-lg border border-slate-300 px-4 py-2 text-[15px] text-slate-700">
            Annuler
          </button>
          {existing?.kind === 'paul' && onStart && (
            <button type="button" onClick={onStart} className="rounded-lg border border-teal-600 px-4 py-2 text-[15px] font-semibold text-teal-800">
              Commencer maintenant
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

/** Subjects for the select: his first (questionnaire), then the others. */
export const subjectChoices = (mine: string[] = []) => {
  const own = mine.filter((s) => s !== 'Autre')
  return [...own, ...SUBJECTS.filter((s) => !own.includes(s) && s !== 'Autre')]
}
