import { useRef, useState } from 'react'
import { transfer } from '../api/novabank.ts'
import type { Account } from '../api/types.ts'
import { formatMoney, MAX_AMOUNT, parseAmount } from '../format.ts'
import { useIdempotencyKey } from '../hooks/useIdempotencyKey.ts'
import { useSubmit } from '../hooks/useSubmit.ts'
import { Dialog } from './Dialog.tsx'
import { FormError, Uncertain } from './Feedback.tsx'
import { Field } from './Field.tsx'

const MAX_DESCRIPTION = 140
const IBAN_MESSAGE = 'IBAN TR ile başlayan 26 karakter olmalı.'

interface Props {
  account: Account
  onClose: () => void
  onDone: () => void
  onFailed: () => void
}

type Problems = { iban?: string; amount?: string }

// Kullanıcı IBAN'ı boşluklu ya da küçük harfle yazabilir.
const normalizeIban = (text: string) => text.replace(/\s/g, '').toUpperCase()

export function TransferDialog({ account, onClose, onDone, onFailed }: Props) {
  const [ibanText, setIbanText] = useState('')
  const [amountText, setAmountText] = useState('')
  const [description, setDescription] = useState('')
  const [problems, setProblems] = useState<Problems>({})
  const ibanInput = useRef<HTMLInputElement>(null)
  const amountInput = useRef<HTMLInputElement>(null)
  const { busy, error, submit } = useSubmit()

  const toIban = normalizeIban(ibanText)
  const amount = parseAmount(amountText)
  const trimmedDescription = description.trim()
  const idempotencyKey = useIdempotencyKey(toIban, amount, trimmedDescription)

  const serverFields = error?.fields ?? {}
  const ibanError = problems.iban ?? serverFields.toIban?.[0]
  const amountError = problems.amount ?? serverFields.amount?.[0]
  const descriptionError = serverFields.description?.[0]
  const hasFieldError = Boolean(ibanError || amountError || descriptionError)

  function send() {
    const found: Problems = {
      iban: /^TR\d{24}$/.test(toIban) ? undefined : IBAN_MESSAGE,
      amount: findAmountProblem(amount),
    }
    setProblems(found)
    if (found.iban) {
      ibanInput.current?.focus()
      return
    }
    if (found.amount || amount === null) {
      amountInput.current?.focus()
      return
    }

    void submit(async () => {
      await transfer(account.id, { toIban, amount, description: trimmedDescription || null }, idempotencyKey)
      onDone()
    }, onFailed)
  }

  return (
    <Dialog title="Havale" busy={busy} onClose={onClose}>
      {error?.uncertain ? (
        <Uncertain action="Hareketleri kontrol et" onClose={onClose} onRetry={send} />
      ) : (
        <form
          noValidate
          onSubmit={(event) => {
            event.preventDefault()
            send()
          }}
        >
          {error && !hasFieldError && <FormError>{error.message}</FormError>}
          <Field
            label="Alıcı IBAN"
            inputRef={ibanInput}
            autoComplete="off"
            spellCheck={false}
            data-autofocus
            placeholder="TR00 0000 0000 0000 0000 0000 00"
            value={ibanText}
            readOnly={busy}
            error={ibanError}
            onChange={(event) => {
              setIbanText(event.target.value)
              setProblems((current) => ({ ...current, iban: undefined }))
            }}
          />
          <Field
            className="amount-field"
            label="Tutar"
            inputRef={amountInput}
            inputMode="decimal"
            autoComplete="off"
            placeholder="0,00"
            suffix={account.currency}
            value={amountText}
            readOnly={busy}
            error={amountError}
            hint={<span data-testid="amount-preview">{describe(account, amount)}</span>}
            onChange={(event) => {
              setAmountText(event.target.value)
              setProblems((current) => ({ ...current, amount: undefined }))
            }}
          />
          <Field
            label="Açıklama (isteğe bağlı)"
            autoComplete="off"
            maxLength={MAX_DESCRIPTION}
            value={description}
            readOnly={busy}
            error={descriptionError}
            hint={`${trimmedDescription.length}/${MAX_DESCRIPTION}`}
            onChange={(event) => setDescription(event.target.value)}
          />
          <div className="dialog-actions">
            <button type="button" className="button button-quiet" disabled={busy} onClick={onClose}>
              Vazgeç
            </button>
            <button type="submit" className="button button-primary" disabled={busy}>
              Havale yap
            </button>
          </div>
        </form>
      )}
    </Dialog>
  )
}

function findAmountProblem(amount: number | null): string | undefined {
  if (amount === null) return 'Tutarı 1.250,50 biçiminde yaz.'
  if (amount <= 0 || amount > MAX_AMOUNT) return "Tutar 0'dan büyük, en çok 1.000.000 olmalıdır."
  return undefined
}

function describe(account: Account, amount: number | null): string {
  if (amount === null || findAmountProblem(amount) !== undefined) {
    return `Bakiye: ${formatMoney(account.balance, account.currency)}`
  }

  return `${formatMoney(amount, account.currency)} gönderilecek`
}
