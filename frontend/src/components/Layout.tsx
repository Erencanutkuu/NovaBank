import { useState } from 'react'
import { Link, NavLink, Outlet } from 'react-router'
import { useAuth } from '../auth/AuthProvider.tsx'
import { initials } from '../format.ts'
import { ChangePasswordDialog } from './ChangePasswordDialog.tsx'
import { Icon, Star } from './Icon.tsx'

export function Layout() {
  const { me, logout } = useAuth()
  const [changingPassword, setChangingPassword] = useState(false)
  const staff = me?.role === 'Staff'
  const name = me?.firstName ? `${me.firstName} ${me.lastName ?? ''}`.trim() : me?.email

  return (
    <div className="shell">
      <header className="topbar">
        <div className="container topbar-inner">
          <Link to="/" className="brand">
            <Star />
            NovaBank
          </Link>
          <div className="topbar-end">
            {staff && (
              <nav aria-label="Ana menü">
                <NavLink to="/" end className="nav-link">
                  Müşteriler
                </NavLink>
              </nav>
            )}
            {me && (
              <div className="user-chip">
                <span className="avatar avatar-small" aria-hidden="true">
                  {me.firstName ? initials(me.firstName, me.lastName ?? '') : me.email.charAt(0).toUpperCase()}
                </span>
                <span className="user-chip-text">
                  <span className="user-chip-name">{name}</span>
                  <span className={`role-badge ${staff ? 'role-staff' : 'role-customer'}`}>
                    {staff ? 'Personel' : 'Müşteri'}
                  </span>
                </span>
                <button
                  type="button"
                  className="icon-button topbar-logout"
                  onClick={() => setChangingPassword(true)}
                >
                  <span className="topbar-logout-text">Şifre değiştir</span>
                </button>
                <button type="button" className="icon-button topbar-logout" onClick={() => void logout()}>
                  <Icon name="logout" />
                  <span className="topbar-logout-text">Çıkış yap</span>
                </button>
              </div>
            )}
          </div>
        </div>
      </header>
      <Outlet />
      {changingPassword && <ChangePasswordDialog onClose={() => setChangingPassword(false)} />}
      <footer className="container footer">NovaBank bir öğrenme projesidir; gerçek para ve gerçek IBAN içermez.</footer>
    </div>
  )
}
