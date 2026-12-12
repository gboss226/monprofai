import { FormEvent, useEffect, useState } from 'react'
import { Link, Navigate, useNavigate } from 'react-router-dom'
import { addChild, Child, listChildren } from '../api/parents'
import { when } from '../components/home/format'
import { ChevronRightIcon, PlusIcon } from '../components/icons'
import { firstName, ParentFrame } from '../components/parent/ParentFrame'
import { SkeletonList } from '../components/ui'

/**
 * Where a parent arrives: straight to the child when there is one, « Qui veux-tu suivre ? » with a card per child when
 * there are several, and the code to type when there is none yet.
 */
export function ParentHome() {
  const [children, setChildren] = useState<Child[] | null>(null)
  const [error, setError] = useState(false)

  useEffect(() => {
    listChildren()
      .then(setChildren)
      .catch(() => setError(true))
  }, [])

  if (children?.length === 1) return <Navigate to={`/parent/${children[0].id}`} replace />

  return (
    <ParentFrame>
      {error && (
        <p className="rounded-lg border border-red-200 bg-red-50 px-4 py-3 text-red-700" role="alert">
          Impossible de charger la page. Recharge-la.
        </p>
      )}
      {!children && !error && <SkeletonList count={2} className="h-24 rounded-2xl" />}
      {children?.length === 0 && <AddChildForm />}
      {children && children.length > 1 && (
        <>
          <h1 className="text-display font-bold tracking-tight text-slate-900">Qui veux-tu suivre ?</h1>
          <ul className="mt-6 grid gap-3 sm:grid-cols-2">
            {children.map((c) => (
              <li key={c.id}>
                <Link
                  to={`/parent/${c.id}`}
                  className="group flex items-center gap-4 rounded-2xl border border-slate-200 bg-white p-4 shadow-sm transition hover:border-blue-300 hover:shadow-md"
                >
                  <span aria-hidden className="flex h-12 w-12 shrink-0 items-center justify-center rounded-full bg-blue-600 text-lg font-semibold text-white">
                    {firstName(c.name).charAt(0).toUpperCase()}
                  </span>
                  <span className="min-w-0 flex-1">
                    <span className="block truncate text-lead font-semibold text-slate-900">
                      {firstName(c.name)}
                      {c.level && <span className="ml-2 text-sm font-medium text-slate-500">{c.level}</span>}
                    </span>
                    <span className="block text-note text-slate-500">
                      {c.lastActivity ? `Dernière activité : ${when(c.lastActivity)}` : 'Pas encore d’activité'}
                    </span>
                  </span>
                  <ChevronRightIcon size={20} className="shrink-0 text-slate-300 group-hover:text-slate-500" />
                </Link>
              </li>
            ))}
          </ul>
          <Link
            to="/parent/ajouter"
            className="mt-4 inline-flex items-center gap-1.5 rounded-lg px-2 py-1.5 text-sm font-medium text-slate-600 hover:bg-white hover:text-blue-700"
          >
            <PlusIcon size={16} />
            Ajouter un enfant
          </Link>
        </>
      )}
    </ParentFrame>
  )
}

export function ParentAddChild() {
  return (
    <ParentFrame>
      <AddChildForm />
      <p className="mt-6 text-center">
        <Link to="/parent" className="text-sm font-medium text-slate-600 hover:text-blue-700">
          Retour
        </Link>
      </p>
    </ParentFrame>
  )
}

function AddChildForm() {
  const navigate = useNavigate()
  const [code, setCode] = useState('')
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<string | null>(null)

  const submit = async (e: FormEvent) => {
    e.preventDefault()
    setBusy(true)
    setError(null)
    try {
      navigate(`/parent/${await addChild(code)}`)
    } catch (err) {
      setError((err as Error).message)
      setBusy(false)
    }
  }

  return (
    <form onSubmit={submit} className="mx-auto mt-6 max-w-md rounded-2xl border border-slate-200 bg-white p-6 shadow-sm">
      <h1 className="text-title font-bold text-slate-900">Ajouter un enfant</h1>
      <p className="mt-2 text-body leading-relaxed text-slate-600">
        Demande à ton enfant de cliquer sur « Inviter un parent » dans ses Paramètres, puis saisis le code qu’il obtient.
      </p>
      <label htmlFor="code" className="mb-1.5 mt-5 block text-sm font-medium text-slate-700">
        Code d’invitation
      </label>
      <input
        id="code"
        value={code}
        onChange={(e) => setCode(e.target.value.toUpperCase())}
        placeholder="K7Q-29F"
        maxLength={12}
        autoComplete="off"
        spellCheck={false}
        autoFocus
        required
        className="w-full rounded-lg border border-slate-300 px-4 py-2.5 text-center font-mono text-title tracking-[0.15em] text-slate-900 placeholder:text-slate-300 focus:border-blue-600 focus:outline-none focus:ring-4 focus:ring-blue-600/15"
      />
      {error && (
        <p className="mt-3 text-sm text-red-700" role="alert">
          {error}
        </p>
      )}
      <button
        type="submit"
        disabled={busy || !code.trim()}
        className="mt-4 w-full rounded-lg bg-blue-600 py-2.5 font-semibold text-white hover:bg-blue-700 disabled:cursor-not-allowed disabled:opacity-60"
      >
        {busy ? 'Vérification…' : 'Suivre mon enfant'}
      </button>
    </form>
  )
}
