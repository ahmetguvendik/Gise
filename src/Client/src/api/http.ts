import type { ProblemDetails } from '../types'

export class ApiError extends Error {
  readonly status: number
  readonly fieldErrors: Record<string, string[]>
  /** Ayrıntı, ör. "Fiyatı olmayan bölümler: Balkon." */
  readonly detail?: string
  /** Merkezi hata kodu, ör. "TICKET_WRONG_EVENT"; aynı HTTP durumundaki hataları ayırmak için. */
  readonly code?: string

  constructor(status: number, message: string, fieldErrors: Record<string, string[]> = {}, detail?: string, code?: string) {
    super(message)
    this.name = 'ApiError'
    this.status = status
    this.fieldErrors = fieldErrors
    this.detail = detail
    this.code = code
  }
}

export const toApiError = (err: unknown) =>
  err instanceof ApiError ? err : new ApiError(0, 'Beklenmeyen bir hata oluştu.')

interface RequestOptions {
  method?: string
  body?: unknown
  token?: string
  /** "Cache-Control: no-cache": sunucudaki kısa süreli önbelleğin eski sonucu yetmez (ör. koltuk haritası). */
  noCache?: boolean
}

export async function request<T>(path: string, { method = 'GET', body, token, noCache }: RequestOptions = {}): Promise<T> {
  let response: Response
  try {
    response = await fetch(path, {
      method,
      headers: {
        ...(body !== undefined ? { 'Content-Type': 'application/json' } : {}),
        ...(token ? { Authorization: `Bearer ${token}` } : {}),
        ...(noCache ? { 'Cache-Control': 'no-cache' } : {}),
      },
      body: body !== undefined ? JSON.stringify(body) : undefined,
    })
  } catch {
    throw new ApiError(0, 'Sunucuya ulaşılamıyor. Biraz sonra tekrar deneyin.')
  }

  if (!response.ok) {
    const problem: ProblemDetails = await response.json().catch(() => ({}))
    throw new ApiError(
      response.status,
      problem.title ?? `İstek başarısız oldu (HTTP ${response.status}).`,
      problem.errors,
      problem.detail,
      problem.errorCode,
    )
  }

  // Gövdesiz başarılı yanıtlar (204 ya da sipariş iptalindeki gibi boş 202) JSON değildir: önce metin okunur,
  // yalnızca doluysa ayrıştırılır; boşsa undefined döner.
  const text = await response.text()
  return (text ? JSON.parse(text) : undefined) as T
}
