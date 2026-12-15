/* Thin fetch wrapper for the backend services (through the Vite dev proxy, see vite.config.ts). */

export const TENANT_ID = (import.meta.env.VITE_TENANT_ID as string | undefined) || '11111111-1111-1111-1111-111111111111'

export type Service = 'vehicle' | 'driver' | 'gps' | 'trip' | 'fuel'

export class ApiError extends Error {
  status: number
  constructor(status: number, message: string) { super(message); this.status = status }
}

/** Reads RFC 7807 ProblemDetails ({title, detail, errors}) or the fuel service's {error}. */
async function errorMessage(res: Response): Promise<string> {
  try {
    const body = await res.json()
    if (body?.errors && typeof body.errors === 'object') {
      const first = Object.values(body.errors as Record<string, string[]>).flat()[0]
      if (first) return first
    }
    return body?.detail || body?.error || body?.title || `HTTP ${res.status}`
  } catch {
    return `HTTP ${res.status}`
  }
}

export async function api<T>(service: Service, path: string, init: RequestInit & { timeoutMs?: number } = {}): Promise<T> {
  const ctrl = new AbortController()
  const timer = setTimeout(() => ctrl.abort(), init.timeoutMs ?? 6000)
  try {
    const res = await fetch(`/svc/${service}${path}`, {
      ...init,
      signal: ctrl.signal,
      headers: { 'Content-Type': 'application/json', 'X-Tenant-ID': TENANT_ID, ...init.headers },
    })
    if (!res.ok) throw new ApiError(res.status, await errorMessage(res))
    if (res.status === 204) return undefined as T
    const text = await res.text()
    return (text ? JSON.parse(text) : undefined) as T
  } catch (e) {
    if (e instanceof ApiError) throw e
    throw new ApiError(0, e instanceof Error ? e.message : String(e)) // network / proxy / timeout
  } finally {
    clearTimeout(timer)
  }
}
