import { useEffect, useState } from 'react'
import { cancelInvite, createInvite, getMyParents, MyParents as Data, removeParent } from '../api/parents'

const until = (iso: string) =>
  new Date(iso).toLocaleString('fr-FR', { weekday: 'long', day: 'numeric', month: 'long', hour: '2-digit', minute: '2-digit' })

/** In the settings: who follows the student, and « Inviter un parent » with its code. */
export function MyParents() {
  const [data, setData] = useState<Data | null>(null)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [copied, setCopied] = useState(false)
  const [removing, setRemoving] = useState<string | null>(null)

  useEffect(() => {
    getMyParents()
      .then(setData)
      .catch(() => setError('Impossible de charger cette partie. Recharge la page.'))
  }, [])

  const run = async (action: () => Promise<unknown>) => {
    setBusy(true)
    setError(null)
    setCopied(false)
    try {
      await action()
      setData(await getMyParents())
      setRemoving(null)
    } catch {
      setError('L’action a échoué. Réessaie.')
    } finally {
      setBusy(false)
    }
  }

  const copy = async (code: string) => {
    try {
      await navigator.clipboard.writeText(code)
      setCopied(true)
    } catch {
      // no access to the clipboard: the code is on the screen
    }
  }

  const invite = data?.invite
  return (
    <section aria-labelledby="parents-title" className="h-fit rounded-xl border border-slate-200 px-5 py-4">
      <h2 id="parents-title" className="text-[17px] font-semibold text-slate-900">
        Mes parents
      </h2>
      <p className="mt-1 text-[13px] leading-relaxed text-slate-500">
        Un parent que tu invites voit ton temps de travail, ta progression, ton plan, tes contrôles et le résumé de tes séances. Il ne voit
        jamais tes conversations avec Paul.
      </p>

      {data && data.parents.length > 0 && (
        <ul className="mt-3 divide-y divide-slate-100 border-y border-slate-100">
          {data.parents.map((p) => (
            <li key={p.parentId} className="flex flex-wrap items-center justify-between gap-2 py-2.5 text-[15px]">
              <span className="text-slate-900">{p.name}</span>
              {removing === p.parentId ? (
                <span className="flex items-center gap-3 text-[14px]">
                  <button disabled={busy} onClick={() => run(() => removeParent(p.parentId))} className="font-semibold text-red-700 hover:underline">
                    Retirer
                  </button>
                  <button onClick={() => setRemoving(null)} className="text-slate-600 hover:underline">
                    Annuler
                  </button>
                </span>
              ) : (
                <button onClick={() => setRemoving(p.parentId)} aria-label={`Retirer ${p.name}`} className="text-[14px] text-slate-500 hover:text-red-700">
                  Retirer
                </button>
              )}
            </li>
          ))}
        </ul>
      )}

      {invite && (
        <div className="mt-3 rounded-lg bg-blue-50 px-4 py-3" role="status">
          <p className="font-mono text-[26px] font-bold tracking-[0.12em] text-blue-900">{invite.code}</p>
          <p className="mt-0.5 text-[13px] text-slate-600">À donner à ton parent. Valable une fois, jusqu’au {until(invite.expiresAt)}.</p>
          <div className="mt-2 flex gap-4 text-[14px] font-medium">
            <button onClick={() => copy(invite.code)} className="text-blue-700 hover:underline">
              {copied ? 'Copié' : 'Copier'}
            </button>
            <button disabled={busy} onClick={() => run(cancelInvite)} className="text-slate-600 hover:underline">
              Annuler ce code
            </button>
          </div>
        </div>
      )}

      {data && !invite && (
        <button
          disabled={busy}
          onClick={() => run(createInvite)}
          className="mt-3 rounded-lg bg-blue-700 px-4 py-2 text-[15px] font-semibold text-white hover:bg-blue-800 disabled:opacity-60"
        >
          Inviter un parent
        </button>
      )}
      {error && (
        <p className="mt-3 text-[14px] text-red-700" role="alert">
          {error}
        </p>
      )}
    </section>
  )
}
