import { request } from './client.ts'
import type { Account, Currency, Customer, CustomerSummary, Me, Paged, Transaction } from './types.ts'

export const CUSTOMERS_PAGE_SIZE = 20
export const TRANSACTIONS_PAGE_SIZE = 10

export const listCustomers = (page: number, signal?: AbortSignal, q?: string) => {
  const query = q?.trim() ? `&q=${encodeURIComponent(q.trim())}` : ''
  return request<Paged<Customer>>(`/customers?page=${page}&pageSize=${CUSTOMERS_PAGE_SIZE}${query}`, { signal })
}

export const getCustomer = (id: string, signal?: AbortSignal) => request<Customer>(`/customers/${id}`, { signal })

export const createCustomer = (body: { firstName: string; lastName: string; email: string }) =>
  request<Customer>('/customers', { method: 'POST', body })

export const updateCustomer = (id: string, body: { firstName: string; lastName: string; email: string }) =>
  request<Customer>(`/customers/${id}`, { method: 'PUT', body })

export const listAccounts = (customerId: string, signal?: AbortSignal) =>
  request<Account[]>(`/customers/${customerId}/accounts`, { signal })

export const getCustomerSummary = (customerId: string, signal?: AbortSignal) =>
  request<CustomerSummary>(`/customers/${customerId}/summary`, { signal })

export const openAccount = (customerId: string, currency: Currency) =>
  request<Account>(`/customers/${customerId}/accounts`, { method: 'POST', body: { currency } })

export const closeAccount = (id: string) => request<Account>(`/accounts/${id}/close`, { method: 'POST' })

export const freezeAccount = (id: string) => request<Account>(`/accounts/${id}/freeze`, { method: 'POST' })

export const unfreezeAccount = (id: string) => request<Account>(`/accounts/${id}/unfreeze`, { method: 'POST' })

export const updateDailyLimit = (id: string, dailyOutgoingLimit: number) =>
  request<Account>(`/accounts/${id}/daily-limit`, { method: 'PUT', body: { dailyOutgoingLimit } })

export const deposit = (id: string, amount: number, idempotencyKey: string) =>
  request<Transaction>(`/accounts/${id}/deposit`, { method: 'POST', body: { amount }, idempotencyKey })

export const withdraw = (id: string, amount: number, idempotencyKey: string) =>
  request<Transaction>(`/accounts/${id}/withdraw`, { method: 'POST', body: { amount }, idempotencyKey })

export const transfer = (
  id: string,
  body: { toIban: string; amount: number; description: string | null },
  idempotencyKey: string,
) => request<Transaction>(`/accounts/${id}/transfers`, { method: 'POST', body, idempotencyKey })

export const listTransactions = (
  accountId: string,
  page: number,
  signal?: AbortSignal,
  type?: Transaction['type'] | '',
) => {
  const typeParam = type ? `&type=${encodeURIComponent(type)}` : ''
  return request<Paged<Transaction>>(
    `/accounts/${accountId}/transactions?page=${page}&pageSize=${TRANSACTIONS_PAGE_SIZE}${typeParam}`,
    { signal },
  )
}

export const transactionsExportUrl = (accountId: string, type?: Transaction['type'] | '') => {
  const typeParam = type ? `?type=${encodeURIComponent(type)}` : ''
  return `/api/accounts/${accountId}/transactions/export${typeParam}`
}

export const getMe = (signal?: AbortSignal) => request<Me>('/auth/me', { signal })

export const login = (body: { email: string; password: string }) =>
  request<Me>('/auth/login', { method: 'POST', body })

export const register = (body: { firstName: string; lastName: string; email: string; password: string }) =>
  request<Me>('/auth/register', { method: 'POST', body })

export const logout = () => request<void>('/auth/logout', { method: 'POST' })

export const changePassword = (body: { currentPassword: string; newPassword: string }) =>
  request<Me>('/auth/change-password', { method: 'POST', body })
