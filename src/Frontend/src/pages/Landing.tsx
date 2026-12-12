import { MouseEvent, ReactNode, useEffect, useState } from 'react'
import { Link, Navigate } from 'react-router-dom'
import { ButtonLink } from '../components/ui'
import { CountUp, Reveal, usePrefersReducedMotion } from '../components/motion'
import { HeroChatDemo } from '../components/landing/HeroChatDemo'
import { SubjectMarquee } from '../components/landing/SubjectMarquee'
import { ParentPreview } from '../components/landing/ParentPreview'
import {
  CalendarIcon,
  CameraIcon,
  CardsIcon,
  CheckIcon,
  ChevronRightIcon,
  HelpIcon,
  MapIcon,
  SparkIcon,
} from '../components/icons'
import { homePath } from '../components/ProtectedRoute'
import { useAuthStore } from '../store/authStore'

const ROTATING_WORDS = ['comprendre', 'réviser', 'progresser', 'prendre confiance']

const STATS: { value: number; prefix?: string; suffix?: string; label: string }[] = [
  { value: 7, label: 'classes, de la 6ème à la Terminale' },
  { value: 8, label: 'matières du programme' },
  { value: 3000, prefix: '+', label: 'notions expliquées pas à pas' },
  { value: 24, suffix: 'h/24', label: 'un prof disponible, même le dimanche soir' },
]

const STEPS = [
  {
    title: 'Dis-nous qui tu es',
    text: 'Quatre questions : ta classe, les matières qui te posent problème, ton objectif et ta façon d’apprendre.',
  },
  {
    title: 'Travaille avec Paul',
    text: 'Il t’explique le cours, te pose des questions et te donne des indices, sans jamais faire l’exercice à ta place.',
  },
  {
    title: 'Regarde-toi progresser',
    text: 'Chaque notion travaillée remplit ta carte de progression, et ton planning s’adapte à ce qu’il te reste à revoir.',
  },
]

const FEATURES: { Icon: (p: { size?: number }) => JSX.Element; title: string; text: string; tone: string }[] = [
  {
    Icon: SparkIcon,
    title: 'Un tuteur qui fait réfléchir',
    text: 'Paul guide par questions et indices progressifs. La solution se mérite : c’est comme ça qu’on retient.',
    tone: 'bg-blue-600',
  },
  {
    Icon: CameraIcon,
    title: 'Ton exercice en photo',
    text: 'Photographie l’exercice donné par ton prof : Paul le lit et t’accompagne étape par étape.',
    tone: 'bg-violet-500',
  },
  {
    Icon: HelpIcon,
    title: 'Des exercices corrigés',
    text: 'Des exercices à ton niveau, trois indices avant la solution, et une correction détaillée.',
    tone: 'bg-emerald-500',
  },
  {
    Icon: CardsIcon,
    title: 'Des flashcards malines',
    text: 'Les notions fragiles reviennent au bon moment pour s’ancrer pour de bon.',
    tone: 'bg-amber-500',
  },
  {
    Icon: MapIcon,
    title: 'La carte de tes notions',
    text: 'Vois d’un coup d’œil ce que tu maîtrises, et les lacunes des années passées qui te bloquent.',
    tone: 'bg-rose-500',
  },
  {
    Icon: CalendarIcon,
    title: 'Un planning qui te suit',
    text: 'Ton emploi du temps, tes contrôles et un plan de révision qui se recalcule tout seul.',
    tone: 'bg-teal-500',
  },
]

const PARENT_POINTS = [
  'La maîtrise de chaque notion, mise à jour après chaque séance',
  'Le temps de travail et la série de jours d’affilée',
  'Les lacunes repérées, et ce qui est prévu pour les combler',
]

/** Public home page: what MonProfIA is, for students and parents who are not logged in. */
export function Landing() {
  const status = useAuthStore((s) => s.status)
  const role = useAuthStore((s) => s.user?.role)
  const restoreSession = useAuthStore((s) => s.restoreSession)

  useEffect(() => {
    if (status === 'unknown') restoreSession()
  }, [status, restoreSession])

  // Already logged in: straight to their space.
  if (status === 'authenticated') return <Navigate to={homePath(role)} replace />

  return (
    <div className="min-h-screen overflow-x-hidden bg-white text-slate-900">
      <LandingHeader />
      <Hero />
      <Stats />

      <Section id="matieres" className="bg-slate-50">
        <SectionTitle
          eyebrow="Tout le programme"
          title="Toutes tes matières, de la 6ème à la Terminale"
          text="Des chapitres découpés en notions courtes, reliées entre elles : on sait toujours quoi revoir avant d’avancer."
        />
        <div className="mt-12">
          <SubjectMarquee />
        </div>
      </Section>

      <Section id="fonctionnement">
        <SectionTitle eyebrow="Comment ça marche" title="Trois étapes pour reprendre confiance" />
        <ol className="relative mt-14 grid gap-10 md:grid-cols-3 md:gap-8">
          {/* The dotted line that joins the steps on large screens. */}
          <div className="absolute left-[16%] right-[16%] top-7 hidden border-t-2 border-dashed border-blue-200 md:block" />
          {STEPS.map((step, index) => (
            <Reveal key={step.title} as="li" delay={index * 150} className="relative text-center">
              <span className="relative mx-auto flex h-14 w-14 items-center justify-center rounded-2xl bg-blue-600 font-display text-xl font-bold text-white shadow-lg shadow-blue-600/30 ring-8 ring-white">
                {index + 1}
              </span>
              <h3 className="mt-5 text-xl font-bold">{step.title}</h3>
              <p className="mx-auto mt-2 max-w-xs text-body text-slate-600">{step.text}</p>
            </Reveal>
          ))}
        </ol>
      </Section>

      <Section className="bg-slate-50">
        <SectionTitle
          eyebrow="Fonctionnalités"
          title="Tout pour apprendre, au même endroit"
          text="Un prof particulier, des exercices, des révisions et un planning qui travaillent ensemble."
        />
        <div className="mt-12 grid gap-5 sm:grid-cols-2 lg:grid-cols-3">
          {FEATURES.map((feature, index) => (
            <Reveal key={feature.title} delay={(index % 3) * 100}>
              <FeatureCard {...feature} />
            </Reveal>
          ))}
        </div>
      </Section>

      <Section id="parents">
        <div className="grid items-center gap-12 lg:grid-cols-2 lg:gap-16">
          <Reveal variant="left">
            <p className="text-sm font-semibold uppercase tracking-wider text-blue-600">Pour les parents</p>
            <h2 className="mt-3 text-3xl font-bold leading-tight sm:text-4xl">
              Suivez ses progrès, <span className="text-blue-600">sans être derrière son dos</span>
            </h2>
            <p className="mt-4 text-lead text-slate-600">
              Votre enfant travaille en autonomie. Vous, vous voyez ce qui compte, depuis votre propre espace.
            </p>
            <ul className="mt-6 space-y-3">
              {PARENT_POINTS.map((point) => (
                <li key={point} className="flex items-start gap-3 text-body text-slate-700">
                  <span className="mt-0.5 flex h-6 w-6 shrink-0 items-center justify-center rounded-full bg-emerald-100 text-emerald-600">
                    <CheckIcon size={14} />
                  </span>
                  {point}
                </li>
              ))}
            </ul>
          </Reveal>
          <Reveal variant="right" delay={150}>
            <ParentPreview />
          </Reveal>
        </div>
      </Section>

      <FinalCta />
      <LandingFooter />
    </div>
  )
}

function LandingHeader() {
  const [scrolled, setScrolled] = useState(false)

  useEffect(() => {
    const onScroll = () => setScrolled(window.scrollY > 12)
    onScroll()
    window.addEventListener('scroll', onScroll, { passive: true })
    return () => window.removeEventListener('scroll', onScroll)
  }, [])

  return (
    <header
      className={`fixed inset-x-0 top-0 z-50 transition-all duration-300 ${
        scrolled ? 'border-b border-slate-200/80 bg-white/85 shadow-sm backdrop-blur-md' : 'bg-transparent'
      }`}
    >
      <div className="mx-auto flex h-16 max-w-6xl items-center gap-6 px-4 sm:px-6">
        <Link to="/" className="flex items-center gap-2" aria-label="MonProfIA, accueil">
          <img src="/logo-mark.png" alt="" className="h-8 w-8" />
          <span className="font-display text-lg font-bold tracking-tight text-brand">MonProfIA</span>
        </Link>
        <nav className="hidden items-center gap-6 text-sm font-medium text-slate-600 md:flex" aria-label="Sections">
          <a href="#fonctionnement" className="transition hover:text-blue-600">Comment ça marche</a>
          <a href="#matieres" className="transition hover:text-blue-600">Matières</a>
          <a href="#parents" className="transition hover:text-blue-600">Parents</a>
        </nav>
        <div className="ml-auto flex items-center gap-2">
          <Link to="/login" className="rounded-lg px-3 py-2 text-sm font-semibold text-slate-700 transition hover:bg-slate-100">
            Se connecter
          </Link>
          <ButtonLink to="/register" size="sm" className="hidden sm:inline-flex">
            Commencer gratuitement
          </ButtonLink>
        </div>
      </div>
    </header>
  )
}

function RotatingWord() {
  const reduced = usePrefersReducedMotion()
  const [index, setIndex] = useState(0)

  useEffect(() => {
    if (reduced) return
    const timer = window.setInterval(() => setIndex((i) => (i + 1) % ROTATING_WORDS.length), 2400)
    return () => window.clearInterval(timer)
  }, [reduced])

  return (
    <span className="relative inline-block">
      {/* The longest word keeps the line from jumping when the word changes. */}
      <span className="invisible" aria-hidden="true">prendre confiance</span>
      <span
        key={index}
        className="word-in absolute inset-0 whitespace-nowrap bg-gradient-to-r from-blue-600 to-teal-500 bg-clip-text text-transparent"
      >
        {ROTATING_WORDS[index]}
      </span>
    </span>
  )
}

function Hero() {
  return (
    <section className="relative overflow-hidden pb-20 pt-28 sm:pt-32 lg:pb-28">
      {/* Soft coloured shapes drifting behind the content. */}
      <div className="blob pointer-events-none absolute -right-32 -top-24 h-96 w-96 rounded-full bg-blue-400/20 blur-3xl" />
      <div
        className="blob pointer-events-none absolute -left-40 top-1/2 h-96 w-96 rounded-full bg-teal-300/20 blur-3xl"
        style={{ animationDelay: '-6s' }}
      />

      <div className="relative mx-auto grid max-w-6xl items-center gap-14 px-4 sm:px-6 lg:grid-cols-[1.1fr_1fr]">
        <div className="text-center lg:text-left">
          <Reveal>
            <span className="inline-flex items-center gap-2 rounded-full border border-blue-100 bg-blue-50 px-3 py-1 text-sm font-medium text-blue-700">
              <SparkIcon size={14} /> Ton prof particulier IA, de la 6ème à la Terminale
            </span>
          </Reveal>
          <Reveal delay={100}>
            <h1 className="mt-6 text-4xl font-extrabold leading-[1.1] tracking-tight sm:text-5xl lg:text-6xl">
              <span className="sr-only">Un prof qui t’aide à comprendre, réviser, progresser et prendre confiance</span>
              <span aria-hidden="true">
                Un prof qui t’aide à
                <br />
                <RotatingWord />
              </span>
            </h1>
          </Reveal>
          <Reveal delay={200}>
            <p className="mx-auto mt-6 max-w-xl text-lead text-slate-600 lg:mx-0">
              Paul t’explique ton cours, te fait travailler avec des indices plutôt qu’avec la réponse, et adapte tes révisions
              à ce que tu maîtrises vraiment.
            </p>
          </Reveal>
          <Reveal delay={300}>
            <div className="mt-8 flex flex-col items-center gap-3 sm:flex-row sm:justify-center lg:justify-start">
              <ButtonLink to="/register" size="lg" className="group w-full px-7 py-3 shadow-lg shadow-blue-600/25 sm:w-auto">
                Créer mon compte
                <ChevronRightIcon size={18} className="transition-transform group-hover:translate-x-1" />
              </ButtonLink>
              <ButtonLink to="/login" variant="secondary" size="lg" className="w-full px-7 py-3 sm:w-auto">
                J’ai déjà un compte
              </ButtonLink>
            </div>
          </Reveal>
        </div>

        <Reveal variant="zoom" delay={250} className="mx-auto w-full max-w-md">
          <HeroChatDemo />
        </Reveal>
      </div>
    </section>
  )
}

function Stats() {
  return (
    <section className="border-y border-slate-100 bg-white">
      <dl className="mx-auto grid max-w-6xl grid-cols-2 gap-y-10 px-4 py-12 sm:px-6 lg:grid-cols-4">
        {STATS.map((stat, index) => (
          <Reveal key={stat.label} delay={index * 100} className="px-3 text-center">
            <dt className="sr-only">{stat.label}</dt>
            <dd>
              <CountUp
                to={stat.value}
                prefix={stat.prefix}
                suffix={stat.suffix}
                className="font-display text-4xl font-extrabold text-brand sm:text-5xl"
              />
              <p className="mx-auto mt-2 max-w-[14rem] text-sm text-slate-500">{stat.label}</p>
            </dd>
          </Reveal>
        ))}
      </dl>
    </section>
  )
}

function FeatureCard({ Icon, title, text, tone }: (typeof FEATURES)[number]) {
  // The light under the mouse follows it across the card.
  const onMouseMove = (event: MouseEvent<HTMLElement>) => {
    const rect = event.currentTarget.getBoundingClientRect()
    event.currentTarget.style.setProperty('--x', `${event.clientX - rect.left}px`)
    event.currentTarget.style.setProperty('--y', `${event.clientY - rect.top}px`)
  }

  return (
    <article
      onMouseMove={onMouseMove}
      className="spotlight group h-full rounded-2xl border border-slate-200 bg-white p-6 shadow-sm transition duration-300 hover:-translate-y-1.5 hover:border-blue-200 hover:shadow-xl hover:shadow-blue-900/5"
    >
      <span
        className={`flex h-12 w-12 items-center justify-center rounded-xl text-white shadow-md transition-transform duration-300 group-hover:-rotate-6 group-hover:scale-110 ${tone}`}
      >
        <Icon size={22} />
      </span>
      <h3 className="mt-5 text-lg font-bold">{title}</h3>
      <p className="mt-2 text-body leading-relaxed text-slate-600">{text}</p>
    </article>
  )
}

function FinalCta() {
  return (
    <section className="px-4 py-20 sm:px-6">
      <Reveal variant="zoom" className="relative mx-auto max-w-5xl overflow-hidden rounded-3xl bg-brand px-6 py-16 text-center text-white sm:px-12">
        <div className="blob pointer-events-none absolute -right-20 -top-20 h-72 w-72 rounded-full bg-teal-400/25 blur-3xl" />
        <div
          className="blob pointer-events-none absolute -bottom-24 -left-16 h-80 w-80 rounded-full bg-orange-400/20 blur-3xl"
          style={{ animationDelay: '-8s' }}
        />
        <h2 className="relative text-3xl font-bold leading-tight sm:text-4xl">
          Prêt à comprendre <span className="text-teal-300">pour de vrai</span> ?
        </h2>
        <p className="relative mx-auto mt-4 max-w-xl text-lead text-blue-100">
          Crée ton compte en une minute et pose ta première question à Paul dès ce soir.
        </p>
        <div className="relative mt-8 flex flex-col items-center justify-center gap-3 sm:flex-row">
          <Link
            to="/register"
            className="group inline-flex items-center gap-2 rounded-lg bg-white px-7 py-3 font-semibold text-brand shadow-lg transition hover:bg-blue-50"
          >
            Commencer maintenant
            <ChevronRightIcon size={18} className="transition-transform group-hover:translate-x-1" />
          </Link>
          <Link to="/login" className="rounded-lg px-5 py-3 font-semibold text-blue-100 transition hover:text-white">
            Se connecter
          </Link>
        </div>
      </Reveal>
    </section>
  )
}

function LandingFooter() {
  return (
    <footer className="border-t border-slate-100 py-8">
      <div className="mx-auto flex max-w-6xl flex-col items-center justify-between gap-3 px-4 text-sm text-slate-500 sm:flex-row sm:px-6">
        <span className="flex items-center gap-2">
          <img src="/logo-mark.png" alt="" className="h-6 w-6" />© {new Date().getFullYear()} MonProfIA
        </span>
        <span>Fait pour les collégiens et les lycéens · données réduites au strict nécessaire</span>
      </div>
    </footer>
  )
}

function Section({ id, className = '', children }: { id?: string; className?: string; children: ReactNode }) {
  return (
    <section id={id} className={`scroll-mt-16 px-4 py-20 sm:px-6 lg:py-24 ${className}`}>
      <div className="mx-auto max-w-6xl">{children}</div>
    </section>
  )
}

function SectionTitle({ eyebrow, title, text }: { eyebrow: string; title: string; text?: string }) {
  return (
    <Reveal className="mx-auto max-w-2xl text-center">
      <p className="text-sm font-semibold uppercase tracking-wider text-blue-600">{eyebrow}</p>
      <h2 className="mt-3 text-3xl font-bold leading-tight sm:text-4xl">{title}</h2>
      {text && <p className="mt-4 text-lead text-slate-600">{text}</p>}
    </Reveal>
  )
}
