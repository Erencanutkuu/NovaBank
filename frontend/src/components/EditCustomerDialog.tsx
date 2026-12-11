import { useState } from 'react'
import { updateCustomer } from '../api/novabank.ts'
import type { Customer } from '../api/types.ts'
import { useSubmit } from '../hooks/useSubmit.ts'
import { Dialog } from './Dialog.tsx'
import { FormError } from './Feedback.tsx'
import { Field } from './Field.tsx'

interface Props {
  customer: Customer
  onClose: () => void
  onUpdated: (customer: Customer) => void
}

export function EditCustomerDialog({ customer, onClose, onUpdated }: Props) {
  const [firstName, setFirstName] = useState(customer.firstName)
  const [lastName, setLastName] = useState(customer.lastName)
  const [email, setEmail] = useState(customer.email)
  const { busy, error, submit } = useSubmit()

  function send() {
    void submit(async () => {
      const updated = await updateCustomer(customer.id, { firstName, lastName, email })
      onUpdated(updated)
    })
  }

  return (
    <Dialog title="Müşteriyi düzenle" busy={busy} onClose={onClose}>
      <form
        noValidate
        onSubmit={(event) => {
          event.preventDefault()
          send()
        }}
      >
        {error && <FormError>{error.message}</FormError>}
        <div className="field-pair">
          <Field
            label="Ad"
            data-autofocus
            maxLength={100}
            value={firstName}
            readOnly={busy}
            error={error?.fields.firstName?.[0]}
            onChange={(event) => setFirstName(event.target.value)}
          />
          <Field
            label="Soyad"
            maxLength={100}
            value={lastName}
            readOnly={busy}
            error={error?.fields.lastName?.[0]}
            onChange={(event) => setLastName(event.target.value)}
          />
        </div>
        <Field
          label="E-posta"
          type="email"
          maxLength={254}
          value={email}
          readOnly={busy}
          error={error?.fields.email?.[0]}
          onChange={(event) => setEmail(event.target.value)}
        />
        <div className="dialog-actions">
          <button type="button" className="button button-secondary" disabled={busy} onClick={onClose}>
            Vazgeç
          </button>
          <button type="submit" className="button button-primary" disabled={busy}>
            Kaydet
          </button>
        </div>
      </form>
    </Dialog>
  )
}
