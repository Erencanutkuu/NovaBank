import { useRef } from 'react'

// Gönderilecek değerler değişmedikçe aynı anahtarı döner; değişince yenisini üretir.
// Böylece "Tekrar dene" aynı isteği aynı anahtarla gönderir, düzeltilmiş form ise yeni bir istek sayılır.
export function useIdempotencyKey(...values: unknown[]): string {
  const signature = JSON.stringify(values)
  const current = useRef<{ signature: string; key: string } | null>(null)

  if (current.current?.signature !== signature) {
    current.current = { signature, key: crypto.randomUUID() }
  }

  return current.current.key
}
