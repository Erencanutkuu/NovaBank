import type { ReactNode } from 'react'
import { Navigate, useLocation } from 'react-router'
import { LoadError } from '../components/Feedback.tsx'
import { loginPath, useAuth } from './AuthProvider.tsx'

// Oturum yoksa giriş sayfasına gönderir; girişten sonra aynı sayfaya dönülür.
export function RequireAuth({ children }: { children: ReactNode }) {
  const { me, error, retry } = useAuth()
  const location = useLocation()

  if (error) {
    return (
      <main className="container auth-wait">
        <LoadError error={error} onRetry={retry} />
      </main>
    )
  }

  if (me === undefined) {
    return <main className="auth-wait" aria-busy="true" />
  }

  if (me === null) {
    return <Navigate to={loginPath(`${location.pathname}${location.search}`)} replace />
  }

  return children
}
