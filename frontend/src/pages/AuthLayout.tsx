import type { ReactNode } from 'react'
import { Link } from 'react-router'
import { Star } from '../components/Icon.tsx'

// Giriş ve kayıt sayfalarının ortak çerçevesi: koyu zemin üzerinde ortada bir kart.
export function AuthLayout({ title, subtitle, children }: { title: string; subtitle: string; children: ReactNode }) {
  return (
    <div className="auth">
      <div className="auth-inner">
        <Link to="/" className="brand auth-brand">
          <Star />
          NovaBank
        </Link>
        <main className="auth-card">
          <h1>{title}</h1>
          <p className="auth-subtitle">{subtitle}</p>
          {children}
        </main>
        <p className="auth-footer">NovaBank bir öğrenme projesidir; gerçek para ve gerçek IBAN içermez.</p>
      </div>
    </div>
  )
}
