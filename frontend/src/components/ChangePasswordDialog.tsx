import { useState } from 'react'
import { changePassword } from '../api/novabank.ts'
import { useSubmit } from '../hooks/useSubmit.ts'
import { Dialog } from './Dialog.tsx'
import { FormError } from './Feedback.tsx'
import { PasswordField } from './PasswordField.tsx'
import { useToast } from './Toast.tsx'

interface Props {
  onClose: () => void
}

export function ChangePasswordDialog({ onClose }: Props) {
  const toast = useToast()
  const [currentPassword, setCurrentPassword] = useState('')
  const [newPassword, setNewPassword] = useState('')
  const { busy, error, submit } = useSubmit()

  function send() {
    void submit(async () => {
      await changePassword({ currentPassword, newPassword })
      toast('Şifre değiştirildi.')
      onClose()
    })
  }

  return (
    <Dialog title="Şifre değiştir" busy={busy} onClose={onClose}>
      <form
        noValidate
        onSubmit={(event) => {
          event.preventDefault()
          send()
        }}
      >
        {error && <FormError>{error.message}</FormError>}
        <PasswordField
          label="Mevcut şifre"
          autoComplete="current-password"
          data-autofocus
          value={currentPassword}
          readOnly={busy}
          error={error?.fields.currentPassword?.[0]}
          onChange={(event) => setCurrentPassword(event.target.value)}
        />
        <PasswordField
          label="Yeni şifre"
          autoComplete="new-password"
          hint="En az 12 karakter. Diğer cihazlardaki oturumlar kapanır."
          value={newPassword}
          readOnly={busy}
          error={error?.fields.newPassword?.[0]}
          onChange={(event) => setNewPassword(event.target.value)}
        />
        <div className="dialog-actions">
          <button type="button" className="button button-secondary" disabled={busy} onClick={onClose}>
            Vazgeç
          </button>
          <button type="submit" className="button button-primary" disabled={busy}>
            Şifreyi güncelle
          </button>
        </div>
      </form>
    </Dialog>
  )
}
