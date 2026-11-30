import type { Currency, Transaction } from '../api/types.ts'
import { formatDateTime, formatIban, formatMoney } from '../format.ts'
import { Icon } from './Icon.tsx'

const TITLES: Record<Transaction['type'], string> = {
  Deposit: 'Para yatırma',
  Withdrawal: 'Para çekme',
  TransferOut: 'Giden havale',
  TransferIn: 'Gelen havale',
}

const isIncoming = (type: Transaction['type']) => type === 'Deposit' || type === 'TransferIn'

export function TransactionList({ items, currency }: { items: Transaction[]; currency: Currency }) {
  return (
    <table className="transactions">
      <thead>
        <tr>
          <th scope="col">İşlem</th>
          <th scope="col" className="number">
            Tutar
          </th>
          <th scope="col" className="number">
            Kalan bakiye
          </th>
        </tr>
      </thead>
      <tbody>
        {items.map((item) => {
          const incoming = isIncoming(item.type)
          return (
            <tr key={item.id} data-testid="transaction" className={incoming ? 'is-in' : 'is-out'}>
              <td>
                <span className="transaction-what">
                  <span className="transaction-icon">
                    <Icon name={item.transferId ? 'transfer' : incoming ? 'down' : 'up'} />
                  </span>
                  <span>
                    <strong>{TITLES[item.type]}</strong>
                    {item.counterpartyIban && (
                      <span className="transaction-meta">
                        <span className="iban">{formatIban(item.counterpartyIban)}</span>
                        {item.description && ` · ${item.description}`}
                      </span>
                    )}
                    <time dateTime={item.createdAt}>{formatDateTime(item.createdAt)}</time>
                  </span>
                </span>
              </td>
              <td className="number transaction-amount">
                {incoming ? '+' : '−'}
                {formatMoney(item.amount, currency)}
              </td>
              <td className="number transaction-balance">{formatMoney(item.balanceAfter, currency)}</td>
            </tr>
          )
        })}
      </tbody>
    </table>
  )
}
