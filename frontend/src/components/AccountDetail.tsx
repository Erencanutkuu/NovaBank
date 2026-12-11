import { useState } from 'react'
import {
  freezeAccount,
  listTransactions,
  TRANSACTIONS_PAGE_SIZE,
  transactionsExportUrl,
  unfreezeAccount,
} from '../api/novabank.ts'
import type { Account, Transaction } from '../api/types.ts'
import { useIsStaff } from '../auth/AuthProvider.tsx'
import { formatDate, formatIban, formatMoney } from '../format.ts'
import { useQuery } from '../hooks/useQuery.ts'
import { CloseAccountDialog } from './CloseAccountDialog.tsx'
import { DailyLimitDialog } from './DailyLimitDialog.tsx'
import { Empty, LoadError, SkeletonRows } from './Feedback.tsx'
import { Icon } from './Icon.tsx'
import { MoneyDialog } from './MoneyDialog.tsx'
import { Pager } from './Pager.tsx'
import { useToast } from './Toast.tsx'
import { TransactionList } from './TransactionList.tsx'
import { TransferDialog } from './TransferDialog.tsx'

interface Props {
  account: Account
  onChanged: () => void // Hesap değişti ya da değişmiş olabilir: hesapları yeniden oku.
}

const TYPE_FILTERS: { value: Transaction['type'] | ''; label: string }[] = [
  { value: '', label: 'Tümü' },
  { value: 'Deposit', label: 'Yatırma' },
  { value: 'Withdrawal', label: 'Çekme' },
  { value: 'TransferOut', label: 'Giden havale' },
  { value: 'TransferIn', label: 'Gelen havale' },
]

export function AccountDetail({ account, onChanged }: Props) {
  const [dialog, setDialog] = useState<'deposit' | 'withdraw' | 'transfer' | 'limit' | 'close' | null>(null)
  const [statusBusy, setStatusBusy] = useState(false)
  const [page, setPage] = useState(1)
  const [typeFilter, setTypeFilter] = useState<Transaction['type'] | ''>('')
  const showToast = useToast()
  const transactions = useQuery(`transactions:${account.id}:${page}:${typeFilter}`, (signal) =>
    listTransactions(account.id, page, signal, typeFilter),
  )

  const closed = account.status === 'Closed'
  const frozen = account.status === 'Frozen'
  const inactive = closed || frozen
  const staff = useIsStaff() // Para yatırma ve kilit açma yalnız personelde.

  async function toggleFreeze(freeze: boolean) {
    setStatusBusy(true)
    try {
      if (freeze) {
        await freezeAccount(account.id)
        showToast('Hesap donduruldu.')
      } else {
        await unfreezeAccount(account.id)
        showToast('Hesap kilidi açıldı.')
      }
      refresh()
    } catch (failure: unknown) {
      showToast(failure instanceof Error ? failure.message : 'İşlem yapılamadı.')
    } finally {
      setStatusBusy(false)
    }
  }

  function refresh() {
    setPage(1)
    transactions.reload()
    onChanged()
  }

  function finish(message: string) {
    setDialog(null)
    showToast(message)
    refresh()
  }

  async function copyIban() {
    try {
      await navigator.clipboard.writeText(account.iban)
      showToast('IBAN kopyalandı.')
    } catch {
      showToast('IBAN kopyalanamadı.')
    }
  }

  return (
    <section className="panel detail" aria-label="Seçili hesap">
      <div className="detail-head">
        <div className="detail-summary">
          <h2>
            {account.currency} hesabı
            <span className={`badge ${closed ? 'badge-closed' : frozen ? 'badge-frozen' : 'badge-open'}`}>
              {closed ? 'Kapalı' : frozen ? 'Dondurulmuş' : 'Açık'}
            </span>
          </h2>
          <p className="detail-balance" data-testid="balance">
            {formatMoney(account.balance, account.currency)}
          </p>
          <p className="detail-iban">
            <span>{formatIban(account.iban)}</span>
            <button type="button" className="icon-button" aria-label="IBAN'ı kopyala" onClick={() => void copyIban()}>
              <Icon name="copy" />
            </button>
          </p>
          <p className="detail-date">
            {formatDate(account.openedAt)} tarihinde açıldı
            {account.closedAt && `, ${formatDate(account.closedAt)} tarihinde kapandı`} · Günlük limit:{' '}
            {formatMoney(account.dailyOutgoingLimit, account.currency)}
          </p>
        </div>
        <div className="detail-actions">
          {staff && (
            <button type="button" className="button button-primary" disabled={inactive} onClick={() => setDialog('deposit')}>
              <Icon name="down" />
              Para yatır
            </button>
          )}
          <button type="button" className="button button-outline" disabled={inactive} onClick={() => setDialog('withdraw')}>
            <Icon name="up" />
            Para çek
          </button>
          <button
            type="button"
            className="button button-outline"
            disabled={inactive || account.balance === 0}
            onClick={() => setDialog('transfer')}
          >
            <Icon name="transfer" />
            Havale
          </button>
          <button type="button" className="button button-outline" disabled={inactive} onClick={() => setDialog('limit')}>
            Günlük limit
          </button>
          {!closed && !frozen && (
            <button
              type="button"
              className="button button-outline"
              disabled={statusBusy}
              onClick={() => void toggleFreeze(true)}
            >
              Dondur
            </button>
          )}
          {frozen && staff && (
            <button
              type="button"
              className="button button-primary"
              disabled={statusBusy}
              onClick={() => void toggleFreeze(false)}
            >
              Kilidi aç
            </button>
          )}
          <button type="button" className="button button-quiet" disabled={closed} onClick={() => setDialog('close')}>
            <Icon name="lock" />
            Hesabı kapat
          </button>
        </div>
      </div>

      <div className="section-head">
        <h3 className="section-title">Hareketler</h3>
        <div className="filter-pills" role="group" aria-label="İşlem türü filtresi">
          {TYPE_FILTERS.map((option) => (
            <button
              key={option.value || 'all'}
              type="button"
              className={`filter-pill${typeFilter === option.value ? ' is-active' : ''}`}
              aria-pressed={typeFilter === option.value}
              onClick={() => {
                setTypeFilter(option.value)
                setPage(1)
              }}
            >
              {option.label}
            </button>
          ))}
          {transactions.data && transactions.data.totalCount > 0 && (
            <a className="filter-pill" href={transactionsExportUrl(account.id, typeFilter)} download>
              Ekstre indir (CSV)
            </a>
          )}
        </div>
      </div>
      {transactions.error && <LoadError error={transactions.error} onRetry={transactions.reload} />}
      {!transactions.data && !transactions.error && <SkeletonRows count={4} />}
      {transactions.data?.totalCount === 0 && (
        <Empty title={typeFilter ? 'Bu türde hareket yok' : 'Henüz hareket yok'}>
          <p>
            {typeFilter
              ? 'Filtreyi değiştirerek tüm hareketleri görebilirsin.'
              : closed
                ? 'Bu hesap hareket görmeden kapatılmış.'
                : staff
                  ? 'Para yatırınca burada görünecek.'
                  : 'Hesaba para gelince burada görünecek.'}
          </p>
        </Empty>
      )}
      {transactions.data && transactions.data.items.length > 0 && (
        <TransactionList items={transactions.data.items} currency={account.currency} />
      )}
      {transactions.data && (
        <Pager
          page={page}
          pageSize={TRANSACTIONS_PAGE_SIZE}
          totalCount={transactions.data.totalCount}
          onChange={setPage}
        />
      )}

      {(dialog === 'deposit' || dialog === 'withdraw') && (
        <MoneyDialog
          key={dialog}
          kind={dialog}
          account={account}
          onClose={() => setDialog(null)}
          onDone={() => finish(dialog === 'deposit' ? 'Para yatırıldı.' : 'Para çekildi.')}
          onFailed={refresh}
        />
      )}
      {dialog === 'transfer' && (
        <TransferDialog
          account={account}
          onClose={() => setDialog(null)}
          onDone={() => finish('Havale yapıldı.')}
          onFailed={refresh}
        />
      )}
      {dialog === 'limit' && (
        <DailyLimitDialog
          account={account}
          onClose={() => setDialog(null)}
          onUpdated={() => finish('Günlük limit güncellendi.')}
        />
      )}
      {dialog === 'close' && (
        <CloseAccountDialog
          account={account}
          onClose={() => setDialog(null)}
          onClosed={() => finish('Hesap kapatıldı.')}
          onFailed={refresh}
          onWithdraw={() => setDialog('withdraw')}
        />
      )}
    </section>
  )
}
