import { FormEvent, ReactNode, useCallback, useEffect, useState } from 'react'
import { Link, useNavigate, useParams } from 'react-router-dom'
import {
  adminError,
  AdminAudit,
  AdminUserDetail,
  deleteUser,
  getUser,
  resetPassword,
  revokeSessions,
  setActive,
  updateUser,
} from '../api/admin'
import { ACTION_LABELS, AdminFrame, date, dateTime, dollars, ROLE_LABELS } from '../components/admin/AdminFrame'
import { when } from '../components/home/format'
import { BackLink, Button, Card, Pill, SkeletonList } from '../components/ui'
import { useAuthStore } from '../store/authStore'

/** One account: what it is, what it did, and the admin's actions on it. */
export function AdminUser() {
  const { id = '' } = useParams()
  const [user, setUser] = useState<AdminUserDetail | null>(null)
  const [error, setError] = useState<'notfound' | 'failed' | null>(null)

  const load = useCallback(() => {
    getUser(id)
      .then((u) => {
        setUser(u)
        setError(null)
      })
      .catch((e) => setError(e?.response?.status === 404 ? 'notfound' : 'failed'))
  }, [id])

  useEffect(() => {
    setUser(null)
    load()
  }, [load])

  return (
    <AdminFrame>
      <BackLink to="/admin/comptes">Comptes</BackLink>
      {error && (
        <p className="mt-4 rounded-lg border border-red-200 bg-red-50 px-4 py-3 text-red-700" role="alert">
          {error === 'notfound' ? 'Ce compte n’existe pas (ou plus).' : 'Impossible de charger le compte. Recharge la page.'}
        </p>
      )}
      {!user && !error && <SkeletonList count={3} className="mt-4 h-32 rounded-2xl" />}
      {user && <Detail user={user} reload={load} />}
    </AdminFrame>
  )
}

function Detail({ user, reload }: { user: AdminUserDetail; reload: () => void }) {
  const me = useAuthStore((s) => s.user?.id)
  const isMe = me === user.id
  return (
    <>
      <div className="mt-3 flex flex-wrap items-center gap-2">
        <h1 className="text-display font-bold tracking-tight text-slate-900">{user.fullName}</h1>
        <Pill tone="blue">{ROLE_LABELS[user.role] ?? user.role}</Pill>
        {user.level && <Pill tone="slate">{user.level}</Pill>}
        {user.isActive ? <Pill tone="emerald">Actif</Pill> : <Pill tone="red">Désactivé</Pill>}
        {isMe && <Pill tone="violet">C’est toi</Pill>}
      </div>
      <p className="mt-1 text-note text-slate-500">
        {user.email} · inscrit le {date(user.createdAt)}
        {user.lastActivity && <> · dernière activité {when(user.lastActivity)}</>}
      </p>

      <div className="mt-6 grid gap-4 lg:grid-cols-3">
        <div className="space-y-4 lg:col-span-2">
          <Card className="p-4">
            <h2 className="text-lead font-semibold text-slate-900">Activité</h2>
            <dl className="mt-3 grid grid-cols-2 gap-3 sm:grid-cols-4">
              <Figure label="Séances" value={user.conversationCount} />
              <Figure label="Messages" value={user.messageCount} detail={`${user.messages30} sur 30 jours`} />
              <Figure label="Exercices" value={user.exerciseCount} />
              <Figure label="Flashcards" value={user.flashcardCount} />
              <Figure label="Coût IA 30 j" value={dollars(user.cost30)} />
              <Figure label="Coût IA total" value={dollars(user.costTotal)} />
            </dl>
            {user.role === 'Student' && (
              <p className="mt-3 text-note text-slate-500">
                {user.onboardingCompleted
                  ? `Matières : ${user.subjects.length ? user.subjects.join(', ') : '—'}`
                  : 'Questionnaire d’accueil pas encore rempli.'}
              </p>
            )}
          </Card>

          {(user.parents.length > 0 || user.children.length > 0 || user.role !== 'Admin') && (
            <Card className="p-4">
              <h2 className="text-lead font-semibold text-slate-900">{user.role === 'Parent' ? 'Enfants suivis' : 'Parents qui le suivent'}</h2>
              <Linked people={user.role === 'Parent' ? user.children : user.parents} />
            </Card>
          )}

          <Card className="p-4">
            <h2 className="text-lead font-semibold text-slate-900">Dernières séances</h2>
            <p className="text-xs text-slate-400">Les titres seulement : le contenu des échanges reste privé.</p>
            {user.conversations.length === 0 ? (
              <p className="mt-2 text-note text-slate-500">Aucune séance.</p>
            ) : (
              <ul className="mt-2 divide-y divide-slate-100 text-sm">
                {user.conversations.map((c) => (
                  <li key={c.id} className="flex items-center justify-between gap-3 py-2">
                    <span className="min-w-0 truncate">
                      <span className="text-slate-900">{c.title}</span>
                      <span className="text-slate-400"> · {c.mode}</span>
                    </span>
                    <span className="shrink-0 text-xs text-slate-500">
                      {c.messages} msg · {when(c.updatedAt)}
                    </span>
                  </li>
                ))}
              </ul>
            )}
          </Card>

          <Card className="p-4">
            <h2 className="text-lead font-semibold text-slate-900">Journal de ce compte</h2>
            <Journal entries={user.journal} />
          </Card>
        </div>

        <div className="space-y-4">
          <EditCard user={user} onSaved={reload} />
          <PasswordCard user={user} onDone={reload} />
          <AccessCard user={user} isMe={isMe} onDone={reload} />
          {!isMe && <DeleteCard user={user} />}
        </div>
      </div>
    </>
  )
}

function Figure({ label, value, detail }: { label: string; value: ReactNode; detail?: string }) {
  return (
    <div>
      <dt className="text-xs text-slate-500">{label}</dt>
      <dd className="text-xl font-bold tabular-nums text-slate-900">{value}</dd>
      {detail && <dd className="text-xs text-slate-400">{detail}</dd>}
    </div>
  )
}

function Linked({ people }: { people: AdminUserDetail['parents'] }) {
  if (people.length === 0) return <p className="mt-2 text-note text-slate-500">Personne.</p>
  return (
    <ul className="mt-2 space-y-1 text-sm">
      {people.map((p) => (
        <li key={p.id}>
          <Link to={`/admin/comptes/${p.id}`} className="font-medium text-blue-700 hover:underline">
            {p.fullName}
          </Link>
          <span className="text-slate-500"> · {p.email}</span>
        </li>
      ))}
    </ul>
  )
}

export function Journal({ entries, showTarget = false }: { entries: AdminAudit[]; showTarget?: boolean }) {
  if (entries.length === 0) return <p className="mt-2 text-note text-slate-500">Aucune action pour l’instant.</p>
  return (
    <ul className="mt-2 divide-y divide-slate-100 text-sm">
      {entries.map((e) => (
        <li key={e.id} className="py-2">
          <span className="font-medium text-slate-900">{ACTION_LABELS[e.action] ?? e.action}</span>
          {showTarget && e.targetEmail && (
            <>
              {' · '}
              {e.targetUserId && e.action !== 'delete' ? (
                <Link to={`/admin/comptes/${e.targetUserId}`} className="text-blue-700 hover:underline">
                  {e.targetEmail}
                </Link>
              ) : (
                <span className="text-slate-700">{e.targetEmail}</span>
              )}
            </>
          )}
          {e.details && <span className="block text-slate-600">{e.details}</span>}
          <span className="block text-xs text-slate-400">
            {dateTime(e.createdAt)} · par {e.adminEmail}
          </span>
        </li>
      ))}
    </ul>
  )
}

function EditCard({ user, onSaved }: { user: AdminUserDetail; onSaved: () => void }) {
  const [fullName, setFullName] = useState(user.fullName)
  const [email, setEmail] = useState(user.email)
  const [busy, setBusy] = useState(false)
  const [message, setMessage] = useState<{ ok: boolean; text: string } | null>(null)
  const changed = fullName.trim() !== user.fullName || email.trim().toLowerCase() !== user.email.toLowerCase()

  const submit = async (e: FormEvent) => {
    e.preventDefault()
    setBusy(true)
    setMessage(null)
    try {
      await updateUser(user.id, { fullName: fullName.trim(), email: email.trim() })
      setMessage({ ok: true, text: 'Enregistré.' })
      onSaved()
    } catch (err) {
      setMessage({ ok: false, text: adminError(err) })
    } finally {
      setBusy(false)
    }
  }

  return (
    <Card className="p-4">
      <h2 className="text-lead font-semibold text-slate-900">Informations</h2>
      <form onSubmit={submit} className="mt-3 space-y-3">
        <label className="block text-sm font-medium text-slate-700">
          Nom
          <input required value={fullName} onChange={(e) => setFullName(e.target.value)} className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-2" />
        </label>
        <label className="block text-sm font-medium text-slate-700">
          Email (sert à se connecter)
          <input required type="email" value={email} onChange={(e) => setEmail(e.target.value)} className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-2" />
        </label>
        {message && (
          <p className={`text-sm ${message.ok ? 'text-emerald-700' : 'text-red-700'}`} role={message.ok ? 'status' : 'alert'}>
            {message.text}
          </p>
        )}
        <Button type="submit" size="sm" disabled={busy || !changed}>
          Enregistrer
        </Button>
      </form>
    </Card>
  )
}

/** The new password, shown once, to copy and give to the person. */
export function PasswordShown({ password, email }: { password: string; email?: string }) {
  const [copied, setCopied] = useState(false)
  return (
    <div className="mt-2 rounded-lg border border-amber-200 bg-amber-50 p-3 text-sm text-amber-900">
      <p>Nouveau mot de passe, affiché une seule fois{email ? ` (connexion avec ${email})` : ''} :</p>
      <div className="mt-2 flex items-center gap-2">
        <code className="rounded bg-white px-2 py-1 font-mono text-base tracking-wide text-slate-900">{password}</code>
        <Button
          size="sm"
          variant="secondary"
          onClick={() => navigator.clipboard?.writeText(password).then(() => setCopied(true))}
        >
          {copied ? 'Copié' : 'Copier'}
        </Button>
      </div>
      <p className="mt-2 text-xs">Transmets-le à la personne et demande-lui de le changer ensuite.</p>
    </div>
  )
}

function PasswordCard({ user, onDone }: { user: AdminUserDetail; onDone: () => void }) {
  const [password, setPassword] = useState('')
  const [shown, setShown] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')

  const submit = async (e: FormEvent) => {
    e.preventDefault()
    if (!window.confirm(`Changer le mot de passe de ${user.fullName} ? Ses sessions ouvertes seront fermées.`)) return
    setBusy(true)
    setError('')
    try {
      setShown(await resetPassword(user.id, password))
      setPassword('')
      onDone()
    } catch (err) {
      setError(adminError(err))
    } finally {
      setBusy(false)
    }
  }

  return (
    <Card className="p-4">
      <h2 className="text-lead font-semibold text-slate-900">Mot de passe</h2>
      <form onSubmit={submit} className="mt-3 space-y-3">
        <label className="block text-sm font-medium text-slate-700">
          Nouveau mot de passe <span className="font-normal text-slate-400">(vide : un provisoire est généré)</span>
          <input type="text" autoComplete="new-password" minLength={8} value={password} onChange={(e) => setPassword(e.target.value)} className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-2" />
        </label>
        {error && (
          <p className="text-sm text-red-700" role="alert">
            {error}
          </p>
        )}
        <Button type="submit" size="sm" variant="secondary" disabled={busy}>
          {password ? 'Définir ce mot de passe' : 'Générer un mot de passe provisoire'}
        </Button>
      </form>
      {shown && <PasswordShown password={shown} email={user.email} />}
    </Card>
  )
}

function AccessCard({ user, isMe, onDone }: { user: AdminUserDetail; isMe: boolean; onDone: () => void }) {
  const [busy, setBusy] = useState(false)
  const [message, setMessage] = useState<{ ok: boolean; text: string } | null>(null)

  const run = async (question: string, action: () => Promise<void>, done: string) => {
    if (!window.confirm(question)) return
    setBusy(true)
    setMessage(null)
    try {
      await action()
      setMessage({ ok: true, text: done })
      onDone()
    } catch (err) {
      setMessage({ ok: false, text: adminError(err) })
    } finally {
      setBusy(false)
    }
  }

  return (
    <Card className="p-4">
      <h2 className="text-lead font-semibold text-slate-900">Accès</h2>
      <p className="mt-1 text-note text-slate-500">
        {user.sessionsRevokedAt ? `Sessions fermées pour la dernière fois le ${dateTime(user.sessionsRevokedAt)}.` : 'Aucune session fermée par un admin.'}
      </p>
      <div className="mt-3 flex flex-wrap gap-2">
        <Button
          size="sm"
          variant="secondary"
          disabled={busy}
          onClick={() => run(`Déconnecter ${user.fullName} de tous ses appareils ?`, () => revokeSessions(user.id), 'Déconnecté partout.')}
        >
          Déconnecter partout
        </Button>
        {!isMe &&
          (user.isActive ? (
            <Button
              size="sm"
              variant="danger"
              disabled={busy}
              onClick={() =>
                run(
                  `Désactiver le compte de ${user.fullName} ? Il ne pourra plus se connecter, mais rien n’est effacé.`,
                  () => setActive(user.id, false),
                  'Compte désactivé.',
                )
              }
            >
              Désactiver
            </Button>
          ) : (
            <Button size="sm" disabled={busy} onClick={() => run(`Réactiver le compte de ${user.fullName} ?`, () => setActive(user.id, true), 'Compte réactivé.')}>
              Réactiver
            </Button>
          ))}
      </div>
      {message && (
        <p className={`mt-2 text-sm ${message.ok ? 'text-emerald-700' : 'text-red-700'}`} role={message.ok ? 'status' : 'alert'}>
          {message.text}
        </p>
      )}
    </Card>
  )
}

/** Deleting is for good: the admin types the email to confirm. */
function DeleteCard({ user }: { user: AdminUserDetail }) {
  const navigate = useNavigate()
  const [typed, setTyped] = useState('')
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const confirmed = typed.trim().toLowerCase() === user.email.toLowerCase()

  const submit = async (e: FormEvent) => {
    e.preventDefault()
    if (!confirmed) return
    setBusy(true)
    setError('')
    try {
      await deleteUser(user.id)
      navigate('/admin/comptes', { replace: true })
    } catch (err) {
      setError(adminError(err))
      setBusy(false)
    }
  }

  return (
    <Card className="border-red-200 p-4">
      <h2 className="text-lead font-semibold text-red-700">Supprimer le compte</h2>
      <p className="mt-1 text-note text-slate-600">
        Efface le compte et toutes ses données (séances, exercices, flashcards, liens avec les parents). C’est définitif. Pour
        seulement bloquer l’accès, désactive-le plutôt.
      </p>
      <form onSubmit={submit} className="mt-3 space-y-3">
        <label className="block text-sm font-medium text-slate-700">
          Tape <span className="font-mono">{user.email}</span> pour confirmer
          <input value={typed} onChange={(e) => setTyped(e.target.value)} autoComplete="off" className="mt-1 w-full rounded-lg border border-slate-300 px-3 py-2" />
        </label>
        {error && (
          <p className="text-sm text-red-700" role="alert">
            {error}
          </p>
        )}
        <Button type="submit" size="sm" variant="danger" disabled={!confirmed || busy}>
          {busy ? 'Suppression…' : 'Supprimer définitivement'}
        </Button>
      </form>
    </Card>
  )
}
