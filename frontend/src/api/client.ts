/* Thin fetch wrapper for the backend services (through the Vite dev proxy, see vite.config.ts). */
import { clearSession, getAccessToken, refreshSession } from './auth'

export const TENANT_ID = (import.meta.env.VITE_TENANT_ID as string | undefined) || '11111111-1111-1111-1111-111111111111'

export type Service = 'auth' | 'vehicle' | 'driver' | 'gps' | 'trip' | 'fuel'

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

function buildHeaders(initHeaders: HeadersInit | undefined, token: string | null): Record<string, string> {
  const headers: Record<string, string> = { 'Content-Type': 'application/json' }
  if (token) {
    headers.Authorization = `Bearer ${token}`
  }
  if (initHeaders) {
    const extra = new Headers(initHeaders)
    extra.forEach((value, key) => { headers[key] = value })
  }
  return headers
}

async function fetchWithAuth(service: Service, path: string, init: RequestInit & { timeoutMs?: number } = {}): Promise<Response> {
  const execute = async (token: string | null) => {
    const ctrl = new AbortController()
    const timer = setTimeout(() => ctrl.abort(), init.timeoutMs ?? 6000)
    try {
      return await fetch(`/svc/${service}${path}`, {
        ...init,
        signal: ctrl.signal,
        headers: buildHeaders(init.headers, token),
      })
    } finally {
      clearTimeout(timer)
    }
  }

  let res = await execute(getAccessToken())
  if (res.status === 401 && service !== 'auth') {
    const refreshed = await refreshSession()
    if (refreshed?.accessToken) {
      res = await execute(refreshed.accessToken)
    } else if (getAccessToken()) {
      clearSession()
    }
  }
  return res
}

export async function api<T>(service: Service, path: string, init: RequestInit & { timeoutMs?: number } = {}): Promise<T> {
  try {
    const res = await fetchWithAuth(service, path, init)
    if (!res.ok) throw new ApiError(res.status, await errorMessage(res))
    if (res.status === 204) return undefined as T
    const text = await res.text()
    return (text ? JSON.parse(text) : undefined) as T
  } catch (e) {
    if (e instanceof ApiError) throw e
    throw new ApiError(0, e instanceof Error ? e.message : String(e)) // network / proxy / timeout
  }
}

export async function apiBlob(service: Service, path: string, init: RequestInit & { timeoutMs?: number } = {}): Promise<{ blob: Blob; filename: string | null }> {
  try {
    const res = await fetchWithAuth(service, path, init)
    if (!res.ok) throw new ApiError(res.status, await errorMessage(res))
    const cd = res.headers.get('content-disposition') ?? ''
    const match = cd.match(/filename="?([^"]+)"?/i)
    return { blob: await res.blob(), filename: match?.[1] ?? null }
  } catch (e) {
    if (e instanceof ApiError) throw e
    throw new ApiError(0, e instanceof Error ? e.message : String(e))
  }
}
