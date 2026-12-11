import { ComponentType, SVGProps } from 'react'
import { Link, NavLink } from 'react-router-dom'
import { ChevronRightIcon, LogoutIcon, SettingsIcon } from '../icons'
import { subjectLook } from '../../store/subjectStore'

export interface SidebarLink {
  to: string
  label: string
  icon?: ComponentType<SVGProps<SVGSVGElement> & { size?: number }>
  badge?: number
  /** Only in the row of tabs of a phone (on large screens it sits at the bottom of the menu). */
  mobileOnly?: boolean
}

function initials(name: string) {
  const parts = name.trim().split(/\s+/).filter(Boolean)
  if (parts.length === 0) return '?'
  return ((parts[0][0] ?? '') + (parts.length > 1 ? parts[parts.length - 1][0] : '')).toUpperCase()
}

/**
 * The app's menu, on the left on large screens and as a row of tabs on top of a phone. The student's name and
 * class, settings and logout at the bottom.
 */
export function HomeSidebar({
  links,
  name,
  level,
  subject,
  onLogout,
}: {
  links: SidebarLink[]
  name: string
  level: string | null
  /** The subject of the space; null: every subject. */
  subject?: string | null
  onLogout: () => void
}) {
  const item = ({ isActive }: { isActive: boolean }) =>
    `group relative flex items-center gap-3 whitespace-nowrap rounded-lg px-3 py-2 text-[15px] transition-colors ${
      isActive
        ? 'bg-blue-50 font-semibold text-blue-700 lg:before:absolute lg:before:-left-3 lg:before:top-1.5 lg:before:bottom-1.5 lg:before:w-1 lg:before:rounded-r-full lg:before:bg-blue-600'
        : 'text-slate-600 hover:bg-slate-100 hover:text-slate-900'
    }`

  return (
    <aside className="shrink-0 border-b border-slate-200 bg-white lg:sticky lg:top-0 lg:flex lg:h-screen lg:h-[100dvh] lg:w-64 lg:flex-col lg:border-b-0 lg:border-r">
      <div className="flex items-center justify-between px-4 pt-4 lg:px-5 lg:pt-7">
        <Link to="/dashboard" className="flex items-center gap-2.5 rounded-lg focus:outline-none focus-visible:ring-2 focus-visible:ring-blue-600">
          <img src="/logo-mark.png" alt="" width={40} height={40} className="h-10 w-10" />
          <span className="text-xl font-bold tracking-tight text-[#14285a]">MonProfIA</span>
        </Link>
        <button
          onClick={onLogout}
          aria-label="Se déconnecter"
          className="rounded-lg p-2 text-slate-500 hover:bg-slate-100 hover:text-slate-800 lg:hidden"
        >
          <LogoutIcon />
        </button>
      </div>

      {subject && (() => {
        const look = subjectLook(subject)
        return (
          <div className="px-3 pt-3 lg:pt-6">
            <Link
              to="/matiere"
              title="Changer de matière"
              className="group flex items-center gap-2.5 rounded-xl border border-slate-200 bg-slate-50 px-3 py-2 transition hover:border-slate-300 hover:bg-white"
            >
              <span className={`flex h-8 w-8 shrink-0 items-center justify-center rounded-lg ${look.tile}`} aria-hidden>
                <look.Icon size={17} />
              </span>
              <span className="min-w-0 flex-1 leading-tight">
                <span className="block truncate text-[14px] font-semibold text-slate-900">{look.label}</span>
                <span className="block text-[12px] text-slate-500 group-hover:text-blue-600">Changer de matière</span>
              </span>
              <ChevronRightIcon size={16} className="shrink-0 text-slate-400" />
            </Link>
          </div>
        )
      })()}

      <nav
        className="flex gap-1 overflow-x-auto px-2 py-3 [scrollbar-width:none] lg:mt-4 lg:min-h-0 lg:flex-1 lg:flex-col lg:gap-0.5 lg:overflow-y-auto lg:px-3"
        aria-label="Menu"
      >
        {links.map((l) => {
          const LinkIcon = l.icon
          return (
            <NavLink
              key={l.label}
              to={l.to}
              end={l.to === '/dashboard'}
              className={(state) => `${item(state)} ${l.mobileOnly ? 'lg:hidden' : ''}`}
            >
              {({ isActive }) => (
                <>
                  {LinkIcon && (
                    <LinkIcon
                      size={19}
                      className={isActive ? 'text-blue-600' : 'text-slate-400 group-hover:text-slate-600'}
                    />
                  )}
                  {l.label}
                  {l.badge ? (
                    <span
                      className="ml-auto min-w-[1.375rem] rounded-full bg-orange-500 px-1.5 py-px text-center text-xs font-semibold tabular-nums text-white"
                      aria-label={`${l.badge} à réviser`}
                    >
                      {l.badge > 99 ? '99+' : l.badge}
                    </span>
                  ) : null}
                </>
              )}
            </NavLink>
          )
        })}
      </nav>

      <div className="hidden shrink-0 border-t border-slate-200 px-3 pb-6 pt-3 lg:block">
        <NavLink to="/parametres" className={item}>
          {({ isActive }) => (
            <>
              <SettingsIcon size={19} className={isActive ? 'text-blue-600' : 'text-slate-400 group-hover:text-slate-600'} />
              Paramètres
            </>
          )}
        </NavLink>

        <div className="mt-2 flex items-center gap-3 rounded-lg bg-slate-50 px-3 py-2.5">
          <span
            aria-hidden
            className="flex h-9 w-9 shrink-0 items-center justify-center rounded-full bg-[#14285a] text-sm font-semibold text-white"
          >
            {initials(name)}
          </span>
          <div className="min-w-0 flex-1">
            <p className="truncate text-sm font-semibold text-slate-900">{name || 'Élève'}</p>
            {level && <p className="truncate text-[13px] text-slate-500">{level}</p>}
          </div>
          <button
            onClick={onLogout}
            aria-label="Se déconnecter"
            title="Se déconnecter"
            className="rounded-md p-1.5 text-slate-400 transition hover:bg-white hover:text-red-600 focus:outline-none focus-visible:ring-2 focus-visible:ring-blue-600"
          >
            <LogoutIcon size={18} />
          </button>
        </div>
      </div>
    </aside>
  )
}
