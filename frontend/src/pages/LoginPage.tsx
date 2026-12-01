import { useState } from 'react'
import { Link, Navigate, useNavigate, useSearchParams } from 'react-router'
import { login } from '../api/novabank.ts'
import { safeNext, useAuth } from '../auth/AuthProvider.tsx'
import { FormError } from '../components/Feedback.tsx'
import { Field } from '../components/Field.tsx'
import { Icon } from '../components/Icon.tsx'
import { PasswordField } from '../components/PasswordField.tsx'
import { useSubmit } from '../hooks/useSubmit.ts'
import { useTitle } from '../hooks/useTitle.ts'
import { AuthLayout } from './AuthLayout.tsx'

export function LoginPage() {
  useTitle('Giriş yap')
  const { me, sessionExpired, signedIn } = useAuth()
  const navigate = useNavigate()
  const [params] = useSearchParams()
  const next = safeNext(params.get('next'))
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const { busy, error, submit } = useSubmit()

  if (me) return <Navigate to={next} replace />

  function send() {
    void submit(async () => {
      signedIn(await login({ email, password }))
      navigate(next, { replace: true })
    })
  }

  const registerLink = params.get('next') ? `/kayit?next=${encodeURIComponent(next)}` : '/kayit'

  return (
    <AuthLayout title="Giriş yap" subtitle="Hesaplarına ulaşmak için e-posta adresin ve şifrenle giriş yap.">
      {sessionExpired && !error && (
        <div className="notice notice-warning" role="alert">
          <Icon name="warning" />
          <p>Oturumun sona erdi, tekrar giriş yap.</p>
        </div>
      )}
      <form
        noValidate
        onSubmit={(event) => {
          event.preventDefault()
          send()
        }}
      >
        {error && <FormError>{error.message}</FormError>}
        <Field
          label="E-posta"
          type="email"
          autoComplete="username"
          autoFocus
          value={email}
          readOnly={busy}
          error={error?.fields.email?.[0]}
          onChange={(event) => setEmail(event.target.value)}
        />
        <PasswordField
          label="Şifre"
          autoComplete="current-password"
          value={password}
          readOnly={busy}
          error={error?.fields.password?.[0]}
          onChange={(event) => setPassword(event.target.value)}
        />
        <button type="submit" className="button button-primary auth-submit" disabled={busy}>
          Giriş yap
        </button>
      </form>
      <p className="auth-switch">
        Hesabın yok mu? <Link to={registerLink}>Kayıt ol</Link>
      </p>
    </AuthLayout>
  )
}
