import { ReactNode } from 'react'
import { NavLink } from 'react-router-dom'
import { ParentFrame } from '../parent/ParentFrame'

const LINKS = [
  { to: '/admin', label: 'Statistiques', end: true },
  { to: '/admin/comptes', label: 'Comptes', end: false },
  { to: '/admin/journal', label: 'Journal', end: false },
]

/** The admin's pages: the frame of the parent space, with the admin's sections next to the logo. */
export function AdminFrame({ children }: { children: ReactNode }) {
  return (
    <ParentFrame
      home="/admin"
      label="Admin"
      bar={
        <nav aria-label="Administration" className="flex gap-1">
          {LINKS.map((l) => (
            <NavLink
              key={l.to}
              to={l.to}
              end={l.end}
              className={({ isActive }) =>
                `rounded-lg px-3 py-1.5 text-sm font-semibold transition ${
                  isActive ? 'bg-blue-50 text-blue-700' : 'text-slate-500 hover:bg-slate-100 hover:text-slate-800'
                }`
              }
            >
              {l.label}
            </NavLink>
          ))}
        </nav>
      }
    >
      {children}
    </ParentFrame>
  )
}

export const ROLE_LABELS: Record<string, string> = { Student: 'Élève', Parent: 'Parent', Admin: 'Admin', Teacher: 'Professeur' }

export const ACTION_LABELS: Record<string, string> = {
  create: 'Compte créé',
  update: 'Compte modifié',
  'reset-password': 'Mot de passe réinitialisé',
  deactivate: 'Compte désactivé',
  activate: 'Compte réactivé',
  'revoke-sessions': 'Déconnecté partout',
  delete: 'Compte supprimé',
}

export const dateTime = (iso: string) =>
  new Date(iso).toLocaleString('fr-FR', { day: 'numeric', month: 'short', year: 'numeric', hour: '2-digit', minute: '2-digit' })

export const date = (iso: string) => new Date(iso).toLocaleDateString('fr-FR', { day: 'numeric', month: 'short', year: 'numeric' })

export function dollars(value: number) {
  const digits = value !== 0 && Math.abs(value) < 1 ? 3 : 2
  return `${value.toLocaleString('fr-FR', { minimumFractionDigits: 2, maximumFractionDigits: digits })} $`
}
