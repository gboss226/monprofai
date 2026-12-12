import { FormEvent, useEffect, useState } from 'react'
import { Link, useNavigate, useSearchParams } from 'react-router-dom'
import { adminError, AdminUserPage, createUser, listUsers, Role } from '../api/admin'
import { AdminFrame, date, dollars, ROLE_LABELS } from '../components/admin/AdminFrame'
import { when } from '../components/home/format'
import { Button, Card, Pill, SkeletonList } from '../components/ui'
import { PasswordShown } from './AdminUser'

const PAGE_SIZE = 25

/** Every account: search by name or email, filter by role and status, open one to act on it. */
export function AdminUsers() {
  const [params, setParams] = useSearchParams()
  const search = params.get('q') ?? ''
  const role = (params.get('role') ?? '') as Role | ''
  const status = (params.get('statut') ?? '') as 'active' | 'inactive' | ''
  const page = Math.max(1, Number(params.get('page')) || 1)

  const [typed, setTyped] = useState(search)
  const [data, setData] = useState<AdminUserPage | null>(null)
  const [error, setError] = useState(false)
  const [creating, setCreating] = useState(false)

  const update = (changes: Record<string, string>) => {
    const next = new URLSearchParams(params)
    Object.entries(changes).forEach(([k, v]) => (v ? next.set(k, v) : next.delete(k)))
    if (!('page' in changes)) next.delete('page')
    setParams(next, { replace: true })
  }

  // The search follows the typing, a moment after the last key.
  useEffect(() => {
    if (typed === search) return
    const timer = setTimeout(() => update({ q: typed.trim() }), 300)
    return () => clearTimeout(timer)
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [typed])

  useEffect(() => {
    let current = true
    setError(false)
    listUsers({ search, role, status, page })
      .then((d) => current && setData(d))
      .catch(() => current && setError(true))
    return () => {
      current = false
    }
  }, [search, role, status, page])

  const pages = data ? Math.max(1, Math.ceil(data.total / PAGE_SIZE)) : 1

  return (
    <AdminFrame>
      <div className="flex flex-wrap items-end justify-between gap-3">
        <div>
          <h1 className="text-display font-bold tracking-tight text-slate-900">Comptes</h1>
          <p className="mt-1 text-note text-slate-500">
            {data ? `${data.total} compte${data.total > 1 ? 's' : ''}` : 'Chargement…'}
          </p>
        </div>
        <Button onClick={() => setCreating((c) => !c)} variant={creating ? 'secondary' : 'primary'}>
          {creating ? 'Fermer' : 'Créer un compte'}
        </Button>
      </div>

      {creating && <CreateAccount />}

      <div className="mt-6 flex flex-wrap gap-2">
        <input
          type="search"
          value={typed}
          onChange={(e) => setTyped(e.target.value)}
          placeholder="Nom ou email"
          aria-label="Chercher un compte"
          className="min-w-[14rem] flex-1 rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm focus:border-blue-500 focus:outline-none focus:ring-2 focus:ring-blue-500/20"
        />
        <select
          value={role}
          onChange={(e) => update({ role: e.target.value })}
          aria-label="Rôle"
          className="rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm"
        >
          <option value="">Tous les rôles</option>
          <option value="Student">Élèves</option>
          <option value="Parent">Parents</option>
          <option value="Admin">Admins</option>
        </select>
        <select
          value={status}
          onChange={(e) => update({ statut: e.target.value })}
          aria-label="Statut"
          className="rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm"
        >
          <option value="">Actifs et désactivés</option>
          <option value="active">Actifs</option>
          <option value="inactive">Désactivés</option>
        </select>
      </div>

      {error && (
        <p className="mt-4 rounded-lg border border-red-200 bg-red-50 px-4 py-3 text-red-700" role="alert">
          Impossible de charger les comptes. Recharge la page.
        </p>
      )}
      {!data && !error && <SkeletonList count={6} className="mt-4 h-12 rounded-xl" />}

      {data && (
        <Card className="mt-4 overflow-hidden">
          {data.users.length === 0 ? (
            <p className="p-6 text-center text-note text-slate-500">Aucun compte ne correspond.</p>
          ) : (
            <div className="overflow-x-auto">
              <table className="w-full text-left text-sm">
                <thead className="border-b border-slate-200 text-xs uppercase tracking-wide text-slate-500">
                  <tr>
                    <th className="px-4 py-2 font-medium">Compte</th>
                    <th className="px-4 py-2 font-medium">Rôle</th>
                    <th className="px-4 py-2 font-medium">Inscrit</th>
                    <th className="px-4 py-2 font-medium">Dernière activité</th>
                    <th className="px-4 py-2 text-right font-medium">Messages 30 j</th>
                    <th className="px-4 py-2 text-right font-medium">IA 30 j</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-slate-100 text-slate-700">
                  {data.users.map((u) => (
                    <tr key={u.id} className="hover:bg-slate-50">
                      <td className="px-4 py-2.5">
                        <Link to={`/admin/comptes/${u.id}`} className="font-medium text-slate-900 hover:text-blue-700 hover:underline">
                          {u.fullName}
                        </Link>
                        {!u.isActive && (
                          <Pill tone="red" className="ml-2">
                            Désactivé
                          </Pill>
                        )}
                        <span className="block text-xs text-slate-500">{u.email}</span>
                      </td>
                      <td className="px-4 py-2.5">
                        {ROLE_LABELS[u.role] ?? u.role}
                        {u.level && <span className="text-slate-400"> · {u.level}</span>}
                      </td>
                      <td className="whitespace-nowrap px-4 py-2.5">{date(u.createdAt)}</td>
                      <td className="whitespace-nowrap px-4 py-2.5">{u.lastActivity ? when(u.lastActivity) : '—'}</td>
                      <td className="px-4 py-2.5 text-right tabular-nums">{u.messages30}</td>
                      <td className="px-4 py-2.5 text-right tabular-nums">{u.cost30 ? dollars(u.cost30) : '—'}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </Card>
      )}

      {data && pages > 1 && (
        <nav className="mt-4 flex items-center justify-center gap-3 text-sm" aria-label="Pages">
          <Button size="sm" variant="secondary" disabled={page <= 1} onClick={() => update({ page: String(page - 1) })}>
            Précédente
          </Button>
          <span className="text-slate-500">
            Page {page} sur {pages}
          </span>
          <Button size="sm" variant="secondary" disabled={page >= pages} onClick={() => update({ page: String(page + 1) })}>
            Suivante
          </Button>
        </nav>
      )}
    </AdminFrame>
  )
}

/** A student or parent account, with a password chosen here or a temporary one, shown once. */
function CreateAccount() {
  const navigate = useNavigate()
  const [fullName, setFullName] = useState('')
  const [email, setEmail] = useState('')
  const [role, setRole] = useState<'Student' | 'Parent'>('Student')
  const [password, setPassword] = useState('')
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const [created, setCreated] = useState<{ id: string; password: string } | null>(null)

  const submit = async (e: FormEvent) => {
    e.preventDefault()
    setBusy(true)
    setError('')
    try {
      setCreated(await createUser({ fullName, email, role, password }))
    } catch (err) {
      setError(adminError(err))
    } finally {
      setBusy(false)
    }
  }

  if (created)
    return (
      <Card className="mt-4 p-4">
        <p className="font-semibold text-slate-900">Compte créé pour {fullName}.</p>
        <PasswordShown password={created.password} email={email.trim().toLowerCase()} />
        <Button className="mt-3" size="sm" onClick={() => navigate(`/admin/comptes/${created.id}`)}>
          Ouvrir le compte
        </Button>
      </Card>
    )

  return (
    <Card as="div" className="mt-4 p-4">
      <form onSubmit={submit} className="grid gap-3 sm:grid-cols-2">
        <label className="text-sm font-medium text-slate-700">
          Nom
          <input required value={fullName} onChange={(e) => setFullName(e.target.value)} className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-2" />
        </label>
        <label className="text-sm font-medium text-slate-700">
          Email
          <input required type="email" value={email} onChange={(e) => setEmail(e.target.value)} className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-2" />
        </label>
        <label className="text-sm font-medium text-slate-700">
          Type de compte
          <select value={role} onChange={(e) => setRole(e.target.value as 'Student' | 'Parent')} className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-2">
            <option value="Student">Élève (remplira le questionnaire à sa première connexion)</option>
            <option value="Parent">Parent</option>
          </select>
        </label>
        <label className="text-sm font-medium text-slate-700">
          Mot de passe <span className="font-normal text-slate-400">(vide : un provisoire est généré)</span>
          <input type="text" autoComplete="new-password" minLength={8} value={password} onChange={(e) => setPassword(e.target.value)} className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-2" />
        </label>
        {error && (
          <p className="text-sm text-red-700 sm:col-span-2" role="alert">
            {error}
          </p>
        )}
        <div className="sm:col-span-2">
          <Button type="submit" disabled={busy}>
            {busy ? 'Création…' : 'Créer le compte'}
          </Button>
        </div>
      </form>
    </Card>
  )
}
