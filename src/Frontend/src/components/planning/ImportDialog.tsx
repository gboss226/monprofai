import { ChangeEvent, useEffect, useRef, useState } from 'react'
import { importSchedule, ScheduleImportResult } from '../../api/pages'
import { ImportPlan, planImport } from './ical'
import { DAY_NAMES, hourLabel } from './schedule'

/**
 * « Importer mon emploi du temps » : a calendar file (.ics) from Pronote, the ENT, Google Agenda or Outlook. The page
 * reads it, shows what it found, and the student imports it, replacing his classes or adding to them.
 */
export function ImportDialog({ hasClasses, onDone, onClose }: { hasClasses: boolean; onDone: () => void; onClose: () => void }) {
  const [plan, setPlan] = useState<ImportPlan | null>(null)
  const [fileName, setFileName] = useState('')
  const [replace, setReplace] = useState(hasClasses)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [result, setResult] = useState<ScheduleImportResult | null>(null)
  const input = useRef<HTMLInputElement>(null)

  useEffect(() => {
    input.current?.focus()
    const onKey = (e: KeyboardEvent) => e.key === 'Escape' && onClose()
    window.addEventListener('keydown', onKey)
    return () => window.removeEventListener('keydown', onKey)
  }, [onClose])

  const read = async (e: ChangeEvent<HTMLInputElement>) => {
    const file = e.target.files?.[0]
    setError(null)
    setPlan(null)
    if (!file) return
    if (file.size > 5_000_000) return setError('Ce fichier est trop gros (5 Mo au plus).')
    setFileName(file.name)
    const text = await file.text()
    if (!text.includes('BEGIN:VCALENDAR')) return setError('Ce n’est pas un fichier de calendrier (.ics).')
    const found = planImport(text)
    if (found.events.length === 0) return setError('Aucun cours trouvé dans ce fichier (ou seulement des journées entières ou des cours passés).')
    setPlan(found)
  }

  const send = async () => {
    if (!plan) return
    setBusy(true)
    setError(null)
    try {
      setResult(await importSchedule(plan.events, replace))
      onDone()
    } catch (e) {
      setError(e instanceof Error ? e.message : 'L’import a échoué.')
    } finally {
      setBusy(false)
    }
  }

  const weekly = plan?.events.filter((e) => e.weekly) ?? []
  const byDay = DAY_NAMES.map((name, i) => ({ name, classes: weekly.filter((e) => e.dayOfWeek === i + 1) })).filter((d) => d.classes.length)

  return (
    <div className="fixed inset-0 z-50 flex items-end justify-center bg-slate-900/40 sm:items-center" onMouseDown={(e) => e.target === e.currentTarget && onClose()}>
      <div role="dialog" aria-modal="true" aria-labelledby="import-title" className="max-h-[92vh] w-full max-w-lg overflow-y-auto rounded-t-2xl bg-white px-5 py-4 shadow-xl sm:rounded-2xl">
        <h2 id="import-title" className="text-[18px] font-semibold text-slate-900">
          Importer mon emploi du temps
        </h2>

        {result ? (
          <>
            <p className="mt-3 text-[15px] text-slate-800" role="status">
              {result.imported} cours importé{result.imported > 1 ? 's' : ''}
              {result.duplicates ? `, ${result.duplicates} déjà dans ton emploi du temps` : ''}
              {result.refused ? `, ${result.refused} refusé${result.refused > 1 ? 's' : ''}` : ''}.
            </p>
            {result.reasons.length > 0 && (
              <ul className="mt-1 list-disc pl-5 text-[13px] text-slate-600">
                {result.reasons.map((r, i) => (
                  <li key={i}>{r}</li>
                ))}
              </ul>
            )}
            <button onClick={onClose} className="mt-4 rounded-lg bg-blue-700 px-4 py-2 text-[15px] font-semibold text-white hover:bg-blue-800">
              Voir mon emploi du temps
            </button>
          </>
        ) : (
          <>
            <p className="mt-1 text-[14px] text-slate-600">
              Un fichier de calendrier <strong>.ics</strong> : Pronote, ton ENT, Google Agenda ou Outlook savent exporter ton emploi du temps
              sous ce format (cherche « Exporter », « iCal » ou « .ics »).
            </p>
            <label className="mt-3 block text-[14px] text-slate-700">
              Fichier
              <input
                ref={input}
                type="file"
                accept=".ics,text/calendar"
                onChange={read}
                className="mt-1 block w-full text-[14px] file:mr-3 file:rounded-lg file:border-0 file:bg-slate-100 file:px-3 file:py-2 file:text-slate-800"
              />
            </label>

            {plan && (
              <div className="mt-3 rounded-lg bg-slate-50 px-3 py-2 text-[14px]">
                <p className="font-semibold text-slate-900">
                  {fileName} : {plan.weekly} cours chaque semaine
                  {plan.once ? `, ${plan.once} une seule fois` : ''}
                </p>
                {plan.skipped > 0 && (
                  <p className="text-[13px] text-slate-500">{plan.skipped} laissés de côté (journées entières, cours passés ou sur plusieurs jours).</p>
                )}
                <ul className="mt-2 space-y-1 text-[13px] text-slate-700">
                  {byDay.map((d) => (
                    <li key={d.name}>
                      <span className="font-semibold capitalize">{d.name}</span> :{' '}
                      {d.classes.map((c) => `${c.title} ${hourLabel(c.start)}`).join(', ')}
                    </li>
                  ))}
                </ul>
                <label className="mt-3 flex items-start gap-2 text-[14px] text-slate-800">
                  <input type="checkbox" checked={replace} onChange={(e) => setReplace(e.target.checked)} className="mt-1" />
                  <span>
                    Remplacer mes cours en classe actuels
                    <span className="block text-[12px] text-slate-500">Tes séances avec Paul et tes autres activités sont gardées.</span>
                  </span>
                </label>
              </div>
            )}

            {error && (
              <p className="mt-3 text-[14px] text-red-700" role="alert">
                {error}
              </p>
            )}

            <div className="mt-4 flex gap-3">
              <button
                onClick={send}
                disabled={!plan || busy}
                className="rounded-lg bg-blue-700 px-4 py-2 text-[15px] font-semibold text-white hover:bg-blue-800 disabled:opacity-50"
              >
                {busy ? 'Import…' : 'Importer'}
              </button>
              <button onClick={onClose} className="rounded-lg border border-slate-300 px-4 py-2 text-[15px] text-slate-700">
                Annuler
              </button>
            </div>
          </>
        )}
      </div>
    </div>
  )
}
