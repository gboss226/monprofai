import { ReactNode } from 'react'
import { Link, useNavigate } from 'react-router-dom'
import client from '../../api/client'
import { useAuthStore } from '../../store/authStore'
import { LogoutIcon } from '../icons'
import { Pill } from '../ui'

/**
 * The frame of the parent's pages (and of the admin's): the logo, what the page adds next to it (the choice of the
 * child), and logout.
 */
export function ParentFrame({
  bar,
  children,
  home = '/parent',
  label = 'Parent',
}: {
  bar?: ReactNode
  children: ReactNode
  home?: string
  label?: string
}) {
  const logout = useAuthStore((s) => s.logout)
  const navigate = useNavigate()

  const handleLogout = async () => {
    try {
      await client.post('/auth/logout')
    } catch {
      // logged out locally anyway
    }
    logout()
    navigate('/login')
  }

  return (
    <div className="min-h-screen bg-slate-50">
      <header className="border-b border-slate-200 bg-white">
        <div className="mx-auto flex max-w-5xl flex-wrap items-center gap-x-6 gap-y-3 px-4 py-3 sm:px-6">
          <Link to={home} className="flex items-center gap-2.5">
            <img src="/logo-mark.png" alt="" width={36} height={36} className="h-9 w-9" />
            <span className="text-lg font-display font-bold tracking-tight text-brand">MonProfIA</span>
            <Pill tone="slate">{label}</Pill>
          </Link>
          <div className="order-last w-full min-w-0 sm:order-none sm:w-auto sm:flex-1">{bar}</div>
          <button
            onClick={handleLogout}
            aria-label="Se déconnecter"
            title="Se déconnecter"
            className="ml-auto rounded-lg p-2 text-slate-400 hover:bg-slate-100 hover:text-slate-700"
          >
            <LogoutIcon size={18} />
          </button>
        </div>
      </header>
      <main className="mx-auto max-w-5xl px-4 pb-16 pt-6 sm:px-6 sm:pt-8">{children}</main>
    </div>
  )
}

export const firstName = (name: string) => name.trim().split(/\s+/)[0] ?? name
