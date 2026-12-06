import { createContext, useCallback, useContext, useEffect, useState, type ReactNode } from 'react'
import { useNavigate } from 'react-router'
import { ApiError, UNAUTHORIZED_EVENT } from '../api/client.ts'
import { getMe, logout as logoutRequest } from '../api/novabank.ts'
import type { Me } from '../api/types.ts'

interface AuthState {
  // undefined: henüz bilinmiyor (ilk kontrol sürüyor); null: oturum yok.
  me: Me | null | undefined
  // Kontrol başarısız olduysa (sunucuya ulaşılamadı) hata.
  error: ApiError | null
  // Oturum kullanım sırasında düştü (giriş sayfası bunu söyler).
  sessionExpired: boolean
  signedIn: (me: Me) => void
  logout: () => Promise<void>
  retry: () => void
}

const AuthContext = createContext<AuthState | null>(null)

export function useAuth(): AuthState {
  const state = useContext(AuthContext)
  if (!state) throw new Error('useAuth, AuthProvider içinde kullanılmalı.')
  return state
}

// Giriş yapmış kullanıcının bilgisi (personel ya da müşteri). Personel her şeyi görür.
export const useIsStaff = () => useAuth().me?.role === 'Staff'

// Yalnız bu sitenin içindeki bir yola dönülür; "//site", "https://..." ya da kontrol karakterli değerler reddedilir.
export function safeNext(next: string | null): string {
  if (!next || !next.startsWith('/') || next.startsWith('//') || next.startsWith('/\\')) return '/'
  for (let i = 0; i < next.length; i++) {
    const code = next.charCodeAt(i)
    if (code <= 0x1f || code === 0x7f) return '/'
  }
  return next
}

export function loginPath(next: string): string {
  return next === '/' ? '/giris' : `/giris?next=${encodeURIComponent(next)}`
}

export function AuthProvider({ children }: { children: ReactNode }) {
  const [me, setMe] = useState<Me | null | undefined>(undefined)
  const [error, setError] = useState<ApiError | null>(null)
  const [version, setVersion] = useState(0)
  const [sessionExpired, setSessionExpired] = useState(false)
  const navigate = useNavigate()

  useEffect(() => {
    const controller = new AbortController()
    getMe(controller.signal).then(
      (current) => setMe(current),
      (failure: unknown) => {
        if (controller.signal.aborted) return
        if (failure instanceof ApiError && failure.status === 401) {
          setMe(null)
        } else {
          setError(failure instanceof ApiError ? failure : new ApiError('Beklenmeyen bir hata oluştu.', 0, null))
        }
      },
    )
    return () => controller.abort()
  }, [version])

  // Oturum süresi doldu. Yönlendirmeyi RequireAuth yapar (bulunulan sayfaya geri dönülecek şekilde).
  useEffect(() => {
    function expired() {
      setSessionExpired(true)
      setMe(null)
    }
    window.addEventListener(UNAUTHORIZED_EVENT, expired)
    return () => window.removeEventListener(UNAUTHORIZED_EVENT, expired)
  }, [])

  const signedIn = useCallback((current: Me) => {
    setError(null)
    setSessionExpired(false)
    setMe(current)
  }, [])

  const logout = useCallback(async () => {
    try {
      await logoutRequest()
    } finally {
      setSessionExpired(false)
      setMe(null)
      navigate('/giris', { replace: true })
    }
  }, [navigate])

  const retry = useCallback(() => {
    setError(null)
    setVersion((current) => current + 1)
  }, [])

  return <AuthContext value={{ me, error, sessionExpired, signedIn, logout, retry }}>{children}</AuthContext>
}
