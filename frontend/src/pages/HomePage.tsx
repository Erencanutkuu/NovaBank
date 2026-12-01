import { Navigate } from 'react-router'
import { useAuth } from '../auth/AuthProvider.tsx'
import { CustomersPage } from './CustomersPage.tsx'

// Personel müşteri listesini, müşteri kendi sayfasını görür.
export function HomePage() {
  const { me } = useAuth()

  if (me?.role === 'Customer' && me.customerId) {
    return <Navigate to={`/customers/${me.customerId}`} replace />
  }

  return <CustomersPage />
}
