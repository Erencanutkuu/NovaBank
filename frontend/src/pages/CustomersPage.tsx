import { useState } from 'react'
import { Link, useNavigate, useSearchParams } from 'react-router'
import { CUSTOMERS_PAGE_SIZE, listCustomers } from '../api/novabank.ts'
import { Empty, LoadError, SkeletonRows } from '../components/Feedback.tsx'
import { Icon } from '../components/Icon.tsx'
import { NewCustomerDialog } from '../components/NewCustomerDialog.tsx'
import { Pager } from '../components/Pager.tsx'
import { useToast } from '../components/Toast.tsx'
import { formatDate, initials } from '../format.ts'
import { useQuery } from '../hooks/useQuery.ts'
import { useTitle } from '../hooks/useTitle.ts'

export function CustomersPage() {
  useTitle('Müşteriler')
  const navigate = useNavigate()
  const showToast = useToast()
  const [adding, setAdding] = useState(false)

  // Sayfa numarası ve arama metni adreste durur; geri tuşu aynı görünüme döner.
  const [params, setParams] = useSearchParams()
  const page = readPage(params.get('page'))
  const query = (params.get('q') ?? '').trim()
  const [searchInput, setSearchInput] = useState(query)
  const customers = useQuery(`customers:${page}:${query}`, (signal) => listCustomers(page, signal, query))

  function updateSearch(nextQuery: string, nextPage = 1) {
    const next: Record<string, string> = {}
    if (nextPage > 1) next.page = String(nextPage)
    if (nextQuery.trim()) next.q = nextQuery.trim()
    setParams(next)
  }

  return (
    <main>
      <div className="hero">
        <div className="container hero-inner">
          <div className="hero-text">
            <h1>Müşteriler</h1>
            <p>
              {customers.data ? `${customers.data.totalCount} müşteri` : 'Yükleniyor…'}
            </p>
          </div>
          <button type="button" className="button button-accent" onClick={() => setAdding(true)}>
            <Icon name="plus" />
            Müşteri ekle
          </button>
        </div>
      </div>

      <div className="container overlap">
        <section className="panel" aria-label="Müşteri listesi">
          <form
            className="search-bar"
            role="search"
            onSubmit={(event) => {
              event.preventDefault()
              updateSearch(searchInput, 1)
            }}
          >
            <input
              type="search"
              className="search-input"
              aria-label="Müşteri ara"
              placeholder="Ad, soyad veya e-posta ara…"
              maxLength={100}
              value={searchInput}
              onChange={(event) => setSearchInput(event.target.value)}
            />
            <button type="submit" className="button button-outline">
              Ara
            </button>
            {query && (
              <button
                type="button"
                className="button button-quiet"
                onClick={() => {
                  setSearchInput('')
                  updateSearch('', 1)
                }}
              >
                Temizle
              </button>
            )}
          </form>
          {customers.error && <LoadError error={customers.error} onRetry={customers.reload} />}
          {!customers.data && !customers.error && <SkeletonRows count={5} />}
          {customers.data?.items.length === 0 && (
            <Empty
              title={
                query
                  ? 'Aramanla eşleşen müşteri yok'
                  : page === 1
                    ? 'Henüz müşteri yok'
                    : 'Bu sayfada müşteri yok'
              }
            >
              <p>
                {query
                  ? 'Farklı bir ad veya e-posta dene ya da aramayı temizle.'
                  : page === 1
                    ? 'İlk müşteriyi ekleyerek başla.'
                    : 'Önceki sayfalara göz at.'}
              </p>
            </Empty>
          )}
          {customers.data && customers.data.items.length > 0 && (
            <ul className="customer-list">
              {customers.data.items.map((customer) => (
                <li key={customer.id}>
                  <Link to={`/customers/${customer.id}`} className="customer-row">
                    <span className="avatar" aria-hidden="true">
                      {initials(customer.firstName, customer.lastName)}
                    </span>
                    <span className="customer-name">
                      <strong>
                        {customer.firstName} {customer.lastName}
                      </strong>
                      <span>{customer.email}</span>
                    </span>
                    <span className="customer-date">{formatDate(customer.createdAt)}</span>
                    <Icon name="right" />
                  </Link>
                </li>
              ))}
            </ul>
          )}
          {customers.data && (
            <Pager
              page={page}
              pageSize={CUSTOMERS_PAGE_SIZE}
              totalCount={customers.data.totalCount}
              onChange={(next) => updateSearch(query, next)}
            />
          )}
        </section>
      </div>

      {adding && (
        <NewCustomerDialog
          onClose={() => setAdding(false)}
          onUncertain={customers.reload}
          onCreated={(customer) => {
            setAdding(false)
            showToast('Müşteri oluşturuldu.')
            void navigate(`/customers/${customer.id}`)
          }}
        />
      )}
    </main>
  )
}

function readPage(value: string | null): number {
  const page = Number(value ?? 1)
  return Number.isInteger(page) && page >= 1 && page <= 1_000_000 ? page : 1
}
