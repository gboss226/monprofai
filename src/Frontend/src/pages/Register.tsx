import { useState } from 'react'
import { useNavigate, Link } from 'react-router-dom'
import client from '../api/client'
import { AccountType, RegisterRequest } from '../types/auth'
import { AuthLayout, ErrorBox, Spinner, inputClass, labelClass, submitClass } from '../components/AuthLayout'
import { PasswordInput } from '../components/PasswordInput'
import { CheckIcon } from '../components/icons'

const PASSWORD_RULES: { label: string; test: (p: string) => boolean }[] = [
  { label: '8 caractères minimum', test: (p) => p.length >= 8 },
  { label: 'Une majuscule', test: (p) => /[A-Z]/.test(p) },
  { label: 'Une minuscule', test: (p) => /[a-z]/.test(p) },
  { label: 'Un chiffre', test: (p) => /\d/.test(p) },
]

export function Register() {
  const [formData, setFormData] = useState({
    email: '',
    fullName: '',
    password: '',
    passwordConfirm: '',
  })
  const [role, setRole] = useState<AccountType>('Student')
  const [error, setError] = useState('')
  const [loading, setLoading] = useState(false)
  const navigate = useNavigate()

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault()
    setError('')

    if (!PASSWORD_RULES.every((r) => r.test(formData.password))) {
      setError('Le mot de passe ne respecte pas tous les critères')
      return
    }

    if (formData.password !== formData.passwordConfirm) {
      setError('Les mots de passe ne correspondent pas')
      return
    }

    setLoading(true)

    try {
      await client.post('/auth/register', {
        email: formData.email,
        fullName: formData.fullName,
        password: formData.password,
        role,
      } as RegisterRequest)

      navigate('/login?registered=true')
    } catch (err: any) {
      setError(err.response?.data?.message || 'Inscription échouée')
    } finally {
      setLoading(false)
    }
  }

  const handleChange = (e: React.ChangeEvent<HTMLInputElement>) => {
    const { name, value } = e.target
    setFormData((prev) => ({ ...prev, [name]: value }))
  }

  const confirmMismatch =
    formData.passwordConfirm.length > 0 && formData.password !== formData.passwordConfirm

  return (
    <AuthLayout title="Crée ton compte" subtitle={role === 'Parent' ? 'Pour suivre le travail de ton enfant.' : 'Quelques secondes suffisent pour démarrer.'}>
      {error && <ErrorBox>{error}</ErrorBox>}

      <form onSubmit={handleSubmit} className="space-y-5">
        <fieldset className="grid grid-cols-2 gap-2">
          <legend className="sr-only">Type de compte</legend>
          {(
            [
              ['Student', 'Je suis un élève'],
              ['Parent', 'Je suis un parent'],
            ] as const
          ).map(([value, label]) => (
            <button
              type="button"
              key={value}
              aria-pressed={role === value}
              onClick={() => setRole(value)}
              className={`rounded-lg border-2 px-3 py-2.5 text-[15px] font-semibold transition focus:outline-none focus-visible:ring-4 focus-visible:ring-blue-600/20 ${
                role === value ? 'border-blue-600 bg-blue-50 text-blue-800' : 'border-slate-200 bg-white text-slate-600 hover:border-slate-300'
              }`}
            >
              {label}
            </button>
          ))}
        </fieldset>

        <div>
          <label htmlFor="fullName" className={labelClass}>
            Prénom et nom
          </label>
          <input
            id="fullName"
            type="text"
            name="fullName"
            autoComplete="name"
            autoFocus
            placeholder="Camille Martin"
            value={formData.fullName}
            onChange={handleChange}
            className={inputClass}
            required
          />
        </div>

        <div>
          <label htmlFor="email" className={labelClass}>
            Adresse email
          </label>
          <input
            id="email"
            type="email"
            name="email"
            autoComplete="email"
            inputMode="email"
            placeholder="prenom@exemple.fr"
            value={formData.email}
            onChange={handleChange}
            className={inputClass}
            required
          />
        </div>

        <div>
          <label htmlFor="password" className={labelClass}>
            Mot de passe
          </label>
          <PasswordInput
            id="password"
            name="password"
            autoComplete="new-password"
            aria-describedby="password-rules"
            value={formData.password}
            onChange={handleChange}
            required
          />
          <ul id="password-rules" className="mt-2.5 grid grid-cols-2 gap-x-3 gap-y-1.5 text-[13px]">
            {PASSWORD_RULES.map((rule) => {
              const ok = rule.test(formData.password)
              return (
                <li
                  key={rule.label}
                  className={`flex items-center gap-1.5 transition-colors ${ok ? 'text-teal-700' : 'text-slate-500'}`}
                >
                  <span
                    className={`flex h-4 w-4 shrink-0 items-center justify-center rounded-full ${
                      ok ? 'bg-teal-500 text-white' : 'border border-slate-300'
                    }`}
                  >
                    {ok && <CheckIcon size={10} strokeWidth={3} />}
                  </span>
                  {rule.label}
                </li>
              )
            })}
          </ul>
        </div>

        <div>
          <label htmlFor="passwordConfirm" className={labelClass}>
            Confirme le mot de passe
          </label>
          <PasswordInput
            id="passwordConfirm"
            name="passwordConfirm"
            autoComplete="new-password"
            aria-invalid={confirmMismatch}
            value={formData.passwordConfirm}
            onChange={handleChange}
            required
          />
          {confirmMismatch && (
            <p className="mt-1.5 text-[13px] text-red-600">Les mots de passe ne correspondent pas.</p>
          )}
        </div>

        <button type="submit" disabled={loading} className={submitClass}>
          {loading && <Spinner />}
          {loading ? 'Création du compte…' : 'Créer mon compte'}
        </button>
      </form>

      <p className="mt-8 text-center text-sm text-slate-600">
        Déjà un compte ?{' '}
        <Link to="/login" className="font-semibold text-blue-600 hover:text-blue-700 hover:underline">
          Se connecter
        </Link>
      </p>
    </AuthLayout>
  )
}
