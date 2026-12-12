import { useEffect } from 'react'
import { Navigate } from 'react-router-dom'
import { useAuthStore } from '../store/authStore'

interface Props {
  children: React.ReactNode
  /** The page is for parents; the others are for students. */
  parent?: boolean
  /** The page is for the administrator. */
  admin?: boolean
}

type Space = 'student' | 'parent' | 'admin'
const HOME: Record<Space, string> = { student: '/matiere', parent: '/parent', admin: '/admin' }

/** The first page of an account's own space, from its role. */
export function homePath(role?: string) {
  return HOME[role === 'Parent' ? 'parent' : role === 'Admin' ? 'admin' : 'student']
}

export function ProtectedRoute({ children, parent = false, admin = false }: Props) {
  const role = useAuthStore((state) => state.user?.role)
  const status = useAuthStore((state) => state.status)
  const restoreSession = useAuthStore((state) => state.restoreSession)

  useEffect(() => {
    if (status === 'unknown') restoreSession()
  }, [status, restoreSession])

  if (status === 'unknown') {
    return (
      <div className="min-h-screen flex items-center justify-center bg-white" role="status" aria-label="Chargement">
        <span className="h-6 w-6 rounded-full border-2 border-blue-600 border-t-transparent animate-spin" />
      </div>
    )
  }

  if (status === 'anonymous') {
    return <Navigate to="/login" replace />
  }

  // Each account has its own pages.
  const space: Space = role === 'Parent' ? 'parent' : role === 'Admin' ? 'admin' : 'student'
  const wanted: Space = admin ? 'admin' : parent ? 'parent' : 'student'
  if (space !== wanted) return <Navigate to={HOME[space]} replace />

  return <>{children}</>
}
