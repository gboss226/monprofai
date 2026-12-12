import { useState } from 'react'
import { useNavigate, Link, useSearchParams } from 'react-router-dom'
import client from '../api/client'
import { getMyProfile } from '../api/learnerProfile'
import { useAuthStore } from '../store/authStore'
import { useSubjectStore } from '../store/subjectStore'
import { LoginRequest, User } from '../types/auth'
import { AuthLayout, ErrorBox, Spinner, inputClass, labelClass, submitClass } from '../components/AuthLayout'
import { PasswordInput } from '../components/PasswordInput'

export function Login() {
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [error, setError] = useState('')
  const [loading, setLoading] = useState(false)
  const [searchParams] = useSearchParams()
  const justRegistered = searchParams.get('registered') === 'true'
  const navigate = useNavigate()
  const login = useAuthStore((state) => state.login)
  const setProfile = useAuthStore((state) => state.setProfile)

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault()
    setError('')
    setLoading(true)

    try {
      const response = await client.post<{ user: User }>('/auth/login', {
        email,
        password,
      } as LoginRequest)

      login(response.data.user)
      useSubjectStore.getState().setSubject(null)
      // A parent has no questionnaire and no subject to pick.
      if (response.data.user.role === 'Parent') {
        navigate('/parent')
        return
      }
      if (response.data.user.role === 'Admin') {
        navigate('/admin')
        return
      }
    } catch (err: any) {
      setError(err.response?.data?.message || 'Connexion échouée')
      setLoading(false)
      return
    }

    // Login succeeded — fetching the profile only decides where to redirect,
    // so a failure here must not be reported as a failed login.
    try {
      const profile = await getMyProfile()
      setProfile(profile)
      navigate(profile.onboardingCompleted ? '/matiere' : '/onboarding')
    } catch {
      navigate('/matiere')
    } finally {
      setLoading(false)
    }
  }

  return (
    <AuthLayout title="Bon retour parmi nous" subtitle="Connecte-toi pour continuer.">
      {justRegistered && !error && (
        <div role="status" className="mb-5 rounded-lg border border-teal-200 bg-teal-50 px-4 py-3 text-sm text-teal-800">
          Ton compte est créé ! Connecte-toi pour commencer.
        </div>
      )}
      {error && <ErrorBox>{error}</ErrorBox>}

      <form onSubmit={handleSubmit} className="space-y-5">
        <div>
          <label htmlFor="email" className={labelClass}>
            Adresse email
          </label>
          <input
            id="email"
            type="email"
            autoComplete="email"
            inputMode="email"
            autoFocus
            placeholder="prenom@exemple.fr"
            value={email}
            onChange={(e) => setEmail(e.target.value)}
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
            autoComplete="current-password"
            value={password}
            onChange={(e) => setPassword(e.target.value)}
            required
          />
        </div>

        <button type="submit" disabled={loading} className={submitClass}>
          {loading && <Spinner />}
          {loading ? 'Connexion…' : 'Se connecter'}
        </button>
      </form>

      <p className="mt-8 text-center text-sm text-slate-600">
        Pas encore de compte ?{' '}
        <Link to="/register" className="font-semibold text-blue-600 hover:text-blue-700 hover:underline">
          Créer un compte
        </Link>
      </p>
    </AuthLayout>
  )
}
