import { useEffect } from 'react'
import { Navigate } from 'react-router-dom'
import { useAuthStore } from '../store/authStore'

interface Props {
  children: React.ReactNode
  /** The page is for parents; the others are for students. */
  parent?: boolean
}

export function ProtectedRoute({ children, parent = false }: Props) {
  const isParent = useAuthStore((state) => state.user?.role === 'Parent')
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
  if (isParent !== parent) return <Navigate to={isParent ? '/parent' : '/matiere'} replace />

  return <>{children}</>
}
