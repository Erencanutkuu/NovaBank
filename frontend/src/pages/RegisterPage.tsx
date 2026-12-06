import { useState } from 'react'
import { Link, Navigate, useNavigate, useSearchParams } from 'react-router'
import { register } from '../api/novabank.ts'
import { safeNext, useAuth } from '../auth/AuthProvider.tsx'
import { FormError } from '../components/Feedback.tsx'
import { Field } from '../components/Field.tsx'
import { PasswordField } from '../components/PasswordField.tsx'
import { useSubmit } from '../hooks/useSubmit.ts'
import { useTitle } from '../hooks/useTitle.ts'
import { AuthLayout } from './AuthLayout.tsx'

export function RegisterPage() {
  useTitle('Kayıt ol')
  const { me, signedIn } = useAuth()
  const navigate = useNavigate()
  const [params] = useSearchParams()
  const next = safeNext(params.get('next'))
  const [form, setForm] = useState({ firstName: '', lastName: '', email: '', password: '' })
  const { busy, error, submit } = useSubmit()

  if (me) return <Navigate to={next} replace />

  const fields = error?.fields ?? {}
  const hasFieldError = Object.keys(fields).length > 0
  const set = (key: keyof typeof form) => (event: React.ChangeEvent<HTMLInputElement>) =>
    setForm((current) => ({ ...current, [key]: event.target.value }))

  function send() {
    void submit(async () => {
      signedIn(await register(form))
      navigate(next, { replace: true })
    })
  }

  const loginLink = params.get('next') ? `/giris?next=${encodeURIComponent(next)}` : '/giris'

  return (
    <AuthLayout title="Kayıt ol" subtitle="Birkaç bilgiyle hesabını oluştur, hemen ardından hesap açabilirsin.">
      <form
        noValidate
        onSubmit={(event) => {
          event.preventDefault()
          send()
        }}
      >
        {error && !hasFieldError && <FormError>{error.message}</FormError>}
        <div className="field-pair">
          <Field
            label="Ad"
            autoComplete="given-name"
            autoFocus
            value={form.firstName}
            readOnly={busy}
            error={fields.firstName?.[0]}
            onChange={set('firstName')}
          />
          <Field
            label="Soyad"
            autoComplete="family-name"
            value={form.lastName}
            readOnly={busy}
            error={fields.lastName?.[0]}
            onChange={set('lastName')}
          />
        </div>
        <Field
          label="E-posta"
          type="email"
          autoComplete="email"
          value={form.email}
          readOnly={busy}
          error={fields.email?.[0]}
          onChange={set('email')}
        />
        <PasswordField
          label="Şifre"
          autoComplete="new-password"
          value={form.password}
          readOnly={busy}
          hint="En az 12 karakter. Uzun bir cümle hatırlaması kolay ve güçlü bir şifredir."
          error={fields.password?.[0]}
          onChange={set('password')}
        />
        <button type="submit" className="button button-primary auth-submit" disabled={busy}>
          Kayıt ol
        </button>
      </form>
      <p className="auth-switch">
        Zaten hesabın var mı? <Link to={loginLink}>Giriş yap</Link>
      </p>
    </AuthLayout>
  )
}
