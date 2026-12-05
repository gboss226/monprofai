import { Link, NavLink } from 'react-router-dom'

export interface SidebarLink {
  to: string
  label: string
  badge?: number
  /** Only in the row of tabs of a phone (on large screens it sits at the bottom of the menu). */
  mobileOnly?: boolean
}

/**
 * The app's menu, on the left on large screens and as a row of tabs on top of a phone. The student's name and
 * class, settings and logout at the bottom.
 */
export function HomeSidebar({
  links,
  name,
  level,
  onLogout,
}: {
  links: SidebarLink[]
  name: string
  level: string | null
  onLogout: () => void
}) {
  const item = ({ isActive }: { isActive: boolean }) =>
    `flex items-center gap-2 whitespace-nowrap rounded-lg px-3 py-2 text-[15px] ${
      isActive ? 'bg-blue-50 font-semibold text-blue-700' : 'text-slate-700 hover:bg-slate-50'
    }`

  return (
    <aside className="shrink-0 border-b border-slate-200 bg-white lg:sticky lg:top-0 lg:flex lg:h-screen lg:w-60 lg:flex-col lg:border-b-0 lg:border-r">
      <div className="flex items-center justify-between px-4 pt-4 lg:px-6 lg:pt-8">
        <Link to="/dashboard" className="flex items-center gap-2">
          <img src="/logo-mark.png" alt="" width={40} height={40} className="h-10 w-10" />
          <span className="text-xl font-bold text-[#14285a]">MonProfAI</span>
        </Link>
        <button onClick={onLogout} className="text-sm text-slate-500 hover:text-slate-800 lg:hidden">
          Déconnexion
        </button>
      </div>
      <nav className="flex gap-1 overflow-x-auto px-2 py-3 [scrollbar-width:none] lg:mt-6 lg:flex-col lg:px-3" aria-label="Menu">
        {links.map((l) => (
          <NavLink key={l.label} to={l.to} end={l.to === '/dashboard'} className={(state) => `${item(state)} ${l.mobileOnly ? 'lg:hidden' : ''}`}>
            {l.label}
            {l.badge ? (
              <span className="ml-auto min-w-[1.25rem] rounded-full bg-blue-700 px-1.5 text-center text-xs font-semibold text-white" aria-label={`${l.badge} à faire`}>
                {l.badge}
              </span>
            ) : null}
          </NavLink>
        ))}
      </nav>
      <div className="mt-auto hidden border-t border-slate-200 px-6 py-5 lg:block">
        <NavLink to="/parametres" className={({ isActive }) => `block text-[15px] ${isActive ? 'font-semibold text-blue-700' : 'text-slate-700 hover:text-slate-900'}`}>
          Paramètres
        </NavLink>
        <p className="mt-2 truncate text-[13px] text-slate-500">
          {name}
          {level ? ` · ${level}` : ''}
        </p>
        <button onClick={onLogout} className="mt-2 text-[13px] text-slate-500 underline hover:text-slate-800">
          Se déconnecter
        </button>
      </div>
    </aside>
  )
}
