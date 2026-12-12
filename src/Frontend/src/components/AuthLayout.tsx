import { ReactNode } from 'react'
import { Link } from 'react-router-dom'
import { CheckIcon } from './icons'

const BENEFITS = [
  'Des explications adaptées à ton niveau, de la 6e à la Terminale',
  'Des exercices corrigés pas à pas',
  'Un planning de révision qui suit ta progression',
]

/**
 * Shared split layout for the login, register and questionnaire pages: brand panel (desktop) + centred form column.
 * `panel` replaces the panel's benefits (the questionnaire shows its steps there).
 */
export function AuthLayout({
  title,
  subtitle,
  children,
  panel,
  width = 'max-w-sm',
}: {
  title: string
  subtitle?: string
  children: ReactNode
  panel?: ReactNode
  /** Tailwind max width of the form column. */
  width?: string
}) {
  return (
    <div className="flex min-h-screen bg-slate-50">
      <aside className="relative hidden w-[46%] flex-col justify-between overflow-hidden bg-brand p-12 text-white lg:flex">
        <div className="pointer-events-none absolute -right-24 -top-24 h-80 w-80 rounded-full bg-teal-400/20 blur-3xl" />
        <div className="pointer-events-none absolute -bottom-32 -left-20 h-96 w-96 rounded-full bg-orange-400/20 blur-3xl" />

        <p className="relative font-display text-2xl font-bold tracking-tight">MonProfIA</p>

        {panel ?? (
        <div className="relative max-w-md">
          <h2 className="text-4xl font-bold leading-tight">
            Ton prof particulier,
            <br />
            <span className="text-teal-300">disponible à toute heure.</span>
          </h2>
          <ul className="mt-8 space-y-4 text-body text-blue-100">
            {BENEFITS.map((item) => (
              <li key={item} className="flex items-start gap-3">
                <span className="mt-0.5 flex h-6 w-6 shrink-0 items-center justify-center rounded-full bg-teal-400/20 text-teal-300">
                  <CheckIcon size={14} />
                </span>
                {item}
              </li>
            ))}
          </ul>
        </div>
        )}

        <p className="relative text-sm text-blue-200/70">© {new Date().getFullYear()} MonProfIA</p>
      </aside>

      <main className="flex flex-1 items-center justify-center px-5 py-10 sm:px-8">
        <div className={`w-full ${width}`}>
          <div className={`mb-8 ${panel ? 'text-left' : 'text-center'}`}>
            <Link to="/" aria-label="MonProfIA, retour à l’accueil" className={panel ? 'lg:hidden' : ''}>
              <img
                src="/logo.webp"
                alt="MonProfIA"
                width={512}
                height={502}
                className={`transition hover:scale-105 ${panel ? 'mb-6 h-auto w-24' : 'mx-auto mb-6 h-auto w-36 sm:w-40'}`}
              />
            </Link>
            <h1 className="text-2xl font-bold text-slate-900">{title}</h1>
            {subtitle && <p className="mt-2 text-body text-slate-500">{subtitle}</p>}
          </div>
          {children}
        </div>
      </main>
    </div>
  )
}

export const inputClass =
  'w-full rounded-lg border border-slate-300 bg-white px-4 py-2.5 text-slate-900 placeholder:text-slate-400 transition focus:border-blue-600 focus:outline-none focus:ring-4 focus:ring-blue-600/15'

export const labelClass = 'mb-1.5 block text-sm font-medium text-slate-700'

export const submitClass =
  'flex w-full items-center justify-center gap-2 rounded-lg bg-blue-600 py-2.5 font-semibold text-white shadow-sm transition hover:bg-blue-700 focus:outline-none focus-visible:ring-4 focus-visible:ring-blue-600/30 disabled:cursor-not-allowed disabled:opacity-60'

export function Spinner() {
  return <span className="h-4 w-4 animate-spin rounded-full border-2 border-white/40 border-t-white" />
}

export function ErrorBox({ children }: { children: ReactNode }) {
  return (
    <div role="alert" className="mb-5 rounded-lg border border-red-200 bg-red-50 px-4 py-3 text-sm text-red-700">
      {children}
    </div>
  )
}
