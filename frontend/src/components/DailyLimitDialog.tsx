import { useState } from 'react'
import { updateDailyLimit } from '../api/novabank.ts'
import type { Account } from '../api/types.ts'
import { formatMoney, parseAmount } from '../format.ts'
import { useSubmit } from '../hooks/useSubmit.ts'
import { Dialog } from './Dialog.tsx'
import { FormError } from './Feedback.tsx'
import { Field } from './Field.tsx'

interface Props {
  account: Account
  onClose: () => void
  onUpdated: () => void
}

const PRESETS = [5_000, 25_000, 100_000, 1_000_000]

export function DailyLimitDialog({ account, onClose, onUpdated }: Props) {
  const [text, setText] = useState(
    account.dailyOutgoingLimit.toLocaleString('tr-TR', { maximumFractionDigits: 2 }),
  )
  const [localError, setLocalError] = useState<string | null>(null)
  const { busy, error, submit } = useSubmit()

  function send() {
    const parsed = parseAmount(text)
    if (parsed === null || parsed <= 0 || parsed > 1_000_000) {
      setLocalError("Geçerli bir tutar girin (0'dan büyük, en çok 1.000.000).")
      return
    }
    setLocalError(null)
    void submit(async () => {
      await updateDailyLimit(account.id, parsed)
      onUpdated()
    })
  }

  return (
    <Dialog title="Günlük işlem limiti" busy={busy} onClose={onClose}>
      <form
        noValidate
        onSubmit={(event) => {
          event.preventDefault()
          send()
        }}
      >
        <p className="dialog-text">
          Para çekme ve giden havalelerin günlük (UTC) toplam sınırı. Mevcut limit:{' '}
          <strong>{formatMoney(account.dailyOutgoingLimit, account.currency)}</strong>.
        </p>
        {error && <FormError>{error.message}</FormError>}
        <Field
          label={`Yeni limit (${account.currency})`}
          inputMode="decimal"
          data-autofocus
          value={text}
          readOnly={busy}
          error={localError ?? error?.fields.dailyOutgoingLimit?.[0]}
          onChange={(event) => {
            setLocalError(null)
            setText(event.target.value)
          }}
        />
        <div className="chips">
          {PRESETS.map((amount) => (
            <button
              key={amount}
              type="button"
              className="chip"
              disabled={busy}
              onClick={() => {
                setLocalError(null)
                setText(amount.toLocaleString('tr-TR'))
              }}
            >
              {amount.toLocaleString('tr-TR')}
            </button>
          ))}
        </div>
        <div className="dialog-actions">
          <button type="button" className="button button-secondary" disabled={busy} onClick={onClose}>
            Vazgeç
          </button>
          <button type="submit" className="button button-primary" disabled={busy}>
            Limiti güncelle
          </button>
        </div>
      </form>
    </Dialog>
  )
}
