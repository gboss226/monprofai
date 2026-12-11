import { useEffect, useState } from 'react'
import { isAxiosError } from 'axios'
import { ClassSubject, getClassProgress, setClassProgress } from '../../api/studyPlan'
import { CheckIcon } from '../icons'

const loadError = (e: unknown) =>
  isAxiosError(e) && e.response?.status === 404
    ? 'Le serveur n’est pas à jour : recompile et redémarre le backend.'
    : isAxiosError(e) && e.response?.status === 409
      ? 'Complète d’abord ton profil (ta classe).'
      : 'Impossible de charger ton programme.'

/**
 * « Pour quelle matière ? » then « Quels chapitres as-tu déjà vus en classe ? » : the subjects of the plan, and in each
 * the chapters his teacher has done, in any order. The diagnostic and the plan only work on what was seen.
 */
export function ClassProgressPicker({
  onSaved,
  onCancel,
  submitLabel = 'Valider',
  chooseSubjects = false,
  only,
}: {
  /** The subjects saved, and the codes of the ones he chose. */
  onSaved: (subjects: ClassSubject[], chosen: string[]) => void
  onCancel?: () => void
  submitLabel?: string
  /** Ask which subjects the plan is for first. */
  chooseSubjects?: boolean
  /** Only these subjects (codes); empty or absent: all. */
  only?: string[] | null
}) {
  const [subjects, setSubjects] = useState<ClassSubject[] | null>(null)
  const [chosen, setChosen] = useState<string[]>([])
  const [seen, setSeen] = useState<Record<string, string[]>>({})
  const [saving, setSaving] = useState(false)
  const [error, setError] = useState<string | null>(null)

  useEffect(() => {
    getClassProgress()
      .then((all) => {
        const s = only && only.length > 0 ? all.filter((x) => only.includes(x.code)) : all
        setSubjects(s)
        setSeen(Object.fromEntries(s.map((x) => [x.code, x.chapters.filter((c) => c.seen).map((c) => c.id)])))
        // One subject, or no choice to make: all of them.
        setChosen(!chooseSubjects || s.length === 1 ? s.map((x) => x.code) : [])
      })
      .catch((e) => setError(loadError(e)))
  }, [chooseSubjects, only])

  const save = async () => {
    setSaving(true)
    setError(null)
    try {
      const saved = await setClassProgress(Object.fromEntries(chosen.map((code) => [code, seen[code] ?? []])))
      onSaved(saved, chosen)
    } catch {
      setError('Ça n’a pas pu être enregistré. Réessaie.')
      setSaving(false)
    }
  }

  const tick = (code: string, id: string) =>
    setSeen((all) => {
      const list = all[code] ?? []
      return { ...all, [code]: list.includes(id) ? list.filter((x) => x !== id) : [...list, id] }
    })
  const toggle = (code: string) => setChosen((all) => (all.includes(code) ? all.filter((c) => c !== code) : [...all, code]))

  if (error && !subjects) return <p className="rounded-lg bg-red-50 px-4 py-3 text-[14px] text-red-700">{error}</p>
  if (!subjects)
    return (
      <div className="space-y-2">
        {[0, 1, 2].map((i) => (
          <div key={i} className="h-10 animate-pulse rounded-lg bg-slate-100" />
        ))}
      </div>
    )
  if (subjects.length === 0) return <p className="text-[14px] text-slate-600">Pas encore de programme détaillé pour ta classe.</p>

  const shown = subjects.filter((s) => chosen.includes(s.code))

  return (
    <div className="space-y-6">
      {chooseSubjects && subjects.length > 1 && (
        <fieldset>
          <legend className="mb-2 text-[15px] font-semibold text-slate-900">Matière</legend>
          <div className="flex flex-wrap gap-2">
            {subjects.map((s) => {
              const on = chosen.includes(s.code)
              return (
                <button
                  key={s.code}
                  type="button"
                  onClick={() => toggle(s.code)}
                  aria-pressed={on}
                  className={`flex items-center gap-1.5 rounded-full border px-4 py-2 text-[14px] font-medium transition ${
                    on ? 'border-blue-600 bg-blue-600 text-white' : 'border-slate-300 bg-white text-slate-700 hover:bg-slate-50'
                  }`}
                >
                  {on && <CheckIcon size={14} strokeWidth={3} />}
                  {s.name}
                </button>
              )
            })}
          </div>
        </fieldset>
      )}

      {shown.map((subject) => {
        const ticked = seen[subject.code] ?? []
        const all = ticked.length === subject.chapters.length
        return (
          <fieldset key={subject.code}>
            <div className="mb-2 flex flex-wrap items-baseline justify-between gap-2">
              <legend className="text-[15px] font-semibold text-slate-900">
                {shown.length > 1 || chooseSubjects ? subject.name : 'Chapitres vus'}
              </legend>
              <span className="text-[13px] text-slate-500">
                {ticked.length}/{subject.chapters.length} ·{' '}
                <button
                  type="button"
                  onClick={() => setSeen((s) => ({ ...s, [subject.code]: all ? [] : subject.chapters.map((c) => c.id) }))}
                  className="font-medium text-blue-600 hover:underline"
                >
                  {all ? 'Tout décocher' : 'Tout cocher'}
                </button>
              </span>
            </div>
            <ul className="space-y-1">
              {subject.chapters.map((c) => {
                const on = ticked.includes(c.id)
                return (
                  <li key={c.id}>
                    <label
                      className={`flex cursor-pointer items-center gap-3 rounded-lg border px-3 py-2 text-[14px] transition ${
                        on ? 'border-emerald-300 bg-emerald-50 text-slate-900' : 'border-slate-200 text-slate-600 hover:border-slate-300 hover:bg-slate-50'
                      }`}
                    >
                      <input type="checkbox" checked={on} onChange={() => tick(subject.code, c.id)} className="sr-only" />
                      <span
                        className={`flex h-5 w-5 shrink-0 items-center justify-center rounded-md border-2 transition ${
                          on ? 'border-emerald-500 bg-emerald-500 text-white' : 'border-slate-300 bg-white'
                        }`}
                        aria-hidden
                      >
                        {on && <CheckIcon size={13} strokeWidth={3} />}
                      </span>
                      <span className="w-12 shrink-0 text-[13px] tabular-nums text-slate-400">Ch. {c.number}</span>
                      <span className={`min-w-0 flex-1 truncate ${on ? 'font-medium' : ''}`}>{c.title}</span>
                      {on && <span className="shrink-0 text-[12px] font-medium text-emerald-700">Vu</span>}
                    </label>
                  </li>
                )
              })}
            </ul>
            {ticked.length === 0 && (
              <p className="mt-2 text-[13px] text-slate-500">Rien de coché = tout le programme.</p>
            )}
          </fieldset>
        )
      })}

      {error && <p className="text-[14px] text-red-700">{error}</p>}
      <div className="flex flex-wrap items-center justify-end gap-2">
        {onCancel && (
          <button type="button" onClick={onCancel} className="rounded-lg px-3 py-2 text-[14px] text-slate-600 hover:bg-slate-100">
            Annuler
          </button>
        )}
        <button
          type="button"
          onClick={save}
          disabled={saving || chosen.length === 0}
          className="rounded-lg bg-blue-600 px-5 py-2.5 text-[15px] font-semibold text-white shadow-sm hover:bg-blue-700 disabled:opacity-50"
        >
          {saving ? 'Enregistrement…' : submitLabel}
        </button>
      </div>
    </div>
  )
}
