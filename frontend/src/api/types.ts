// Backend'in JSON gövdeleri.

export type Currency = 'TRY' | 'USD' | 'EUR'

export interface Customer {
  id: string
  firstName: string
  lastName: string
  email: string
  createdAt: string
}

export interface CurrencyBalance {
  currency: Currency
  accountCount: number
  totalBalance: number
}

export interface CustomerSummary {
  customerId: string
  openAccountCount: number
  closedAccountCount: number
  totalsByCurrency: CurrencyBalance[]
}

export interface Account {
  id: string
  customerId: string
  iban: string
  currency: Currency
  balance: number
  dailyOutgoingLimit: number
  status: 'Open' | 'Frozen' | 'Closed'
  openedAt: string
  closedAt: string | null
}

export interface Transaction {
  id: string
  accountId: string
  type: 'Deposit' | 'Withdrawal' | 'TransferOut' | 'TransferIn'
  amount: number
  balanceAfter: number
  createdAt: string
  // Yalnızca havalede dolu.
  transferId: string | null
  counterpartyIban: string | null
  description: string | null
}

export interface Me {
  id: string
  email: string
  role: 'Customer' | 'Staff'
  customerId: string | null
  firstName: string | null
  lastName: string | null
}

export interface Paged<T> {
  items: T[]
  page: number
  pageSize: number
  totalCount: number
}
