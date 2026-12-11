const TIMEOUT_MS = 15_000

// Oturum düştüğünde (giriş dışındaki bir istek 401 aldığında) yayınlanır; AuthProvider dinler.
export const UNAUTHORIZED_EVENT = 'novabank:unauthorized'
const UNREACHABLE = 'Sunucuya ulaşılamıyor. API çalışıyor mu, kontrol et.'

export class ApiError extends Error {
  constructor(
    message: string,
    readonly status: number,
    // Backend'in hata kodu; cevap backend'den gelmediyse boştur.
    readonly code: string | null,
    readonly fields: Record<string, string[]> = {},
  ) {
    super(message)
  }

  // Sunucu isteği açıkça reddetmediyse işlemin yapılıp yapılmadığı bilinemez.
  get uncertain(): boolean {
    return this.code === null || this.status >= 500
  }
}

interface RequestOptions {
  method?: 'GET' | 'POST' | 'PUT'
  body?: unknown
  signal?: AbortSignal
  // Para hareketlerinde zorunlu. Aynı anahtarla tekrar gönderilen istek sunucuda ikinci kez işlenmez.
  idempotencyKey?: string
}

// Başarılı cevabın "data" alanını döner; diğer her durumda ApiError fırlatır. İsteği asla kendiliğinden tekrarlamaz.
export async function request<T>(
  path: string,
  { method = 'GET', body, signal, idempotencyKey }: RequestOptions = {},
): Promise<T> {
  const timeout = AbortSignal.timeout(TIMEOUT_MS)

  let response: Response
  let json: unknown
  try {
    response = await fetch(`/api${path}`, {
      method,
      headers: {
        ...(body === undefined ? {} : { 'Content-Type': 'application/json' }),
        // Sunucu, veri değiştiren isteklerde bu başlığı ister (CSRF koruması).
        ...(method === 'GET' ? {} : { 'X-NovaBank-Csrf': '1' }),
        ...(idempotencyKey === undefined ? {} : { 'Idempotency-Key': idempotencyKey }),
      },
      body: body === undefined ? undefined : JSON.stringify(body),
      signal: signal ? AbortSignal.any([signal, timeout]) : timeout,
    })
    // 204 gibi gövdesiz cevaplar.
    json = response.status === 204 ? { data: undefined } : await response.json()
  } catch (error) {
    if (signal?.aborted) throw error
    throw new ApiError(UNREACHABLE, 0, null)
  }

  if (response.ok && isObject(json) && 'data' in json) {
    return json.data as T
  }

  if (response.status === 401 && !path.startsWith('/auth/')) {
    window.dispatchEvent(new Event(UNAUTHORIZED_EVENT))
  }

  if (!response.ok && isObject(json) && typeof json.errorCode === 'string') {
    const title = typeof json.title === 'string' ? json.title : 'İşlem yapılamadı.'
    const fields = isObject(json.errors) ? (json.errors as Record<string, string[]>) : {}
    throw new ApiError(title, response.status, json.errorCode, fields)
  }

  throw new ApiError(UNREACHABLE, response.status, null)
}

function isObject(value: unknown): value is Record<string, unknown> {
  return typeof value === 'object' && value !== null
}
