/* Auth session storage & JWT helpers for MeelTech Fleet Dashboard. */
import type { Role } from '../data/types'

export interface AuthUser {
  id: string
  tenantId: string
  name: string
  email: string
  role: string
  mfa: boolean
  active: boolean
  lastLogin: string | null
}

export interface AuthSession {
  accessToken: string
  refreshToken: string
  expiresAt: string
  user: AuthUser
}

export interface LoginResult {
  mfaRequired?: boolean
  session?: AuthSession
}

const SESSION_KEY = 'meeltech.auth.session'
const listeners = new Set<() => void>()

function emitChange() {
  for (const fn of listeners) fn()
}

export function subscribeAuth(fn: () => void): () => void {
  listeners.add(fn)
  return () => listeners.delete(fn)
}

export function getSession(): AuthSession | null {
  try {
    const raw = localStorage.getItem(SESSION_KEY) ?? sessionStorage.getItem(SESSION_KEY)
    if (!raw) return null
    const parsed = JSON.parse(raw) as AuthSession
    if (!parsed?.accessToken || !parsed?.user) return null
    return parsed
  } catch {
    return null
  }
}

export function getAccessToken(): string | null {
  return getSession()?.accessToken ?? null
}

export function getCurrentUser(): AuthUser | null {
  return getSession()?.user ?? null
}

export function setSession(session: AuthSession, remember: boolean) {
  localStorage.removeItem(SESSION_KEY)
  sessionStorage.removeItem(SESSION_KEY)
  const store = remember ? localStorage : sessionStorage
  store.setItem(SESSION_KEY, JSON.stringify(session))
  emitChange()
}

export function clearSession() {
  localStorage.removeItem(SESSION_KEY)
  sessionStorage.removeItem(SESSION_KEY)
  emitChange()
}

const ROLE_DISPLAY: Record<string, Role> = {
  SystemAdmin: 'System Admin',
  CompanyAdmin: 'Company Admin',
  FleetManager: 'Fleet Manager',
  MaintenanceManager: 'Maintenance Manager',
  MaintenancePlanner: 'Maintenance Manager',
}

const ROLE_API: Record<string, string> = {
  'System Admin': 'SystemAdmin',
  'Company Admin': 'CompanyAdmin',
  'Fleet Manager': 'FleetManager',
  'Maintenance Manager': 'MaintenanceManager',
}

export function formatRoleLabel(role: string): Role {
  return ROLE_DISPLAY[role] ?? 'Fleet Manager'
}

export function toApiRole(role: string): string {
  return ROLE_API[role] ?? role
}

let refreshInFlight: Promise<AuthSession | null> | null = null

export async function refreshSession(): Promise<AuthSession | null> {
  if (refreshInFlight) return refreshInFlight
  const current = getSession()
  if (!current?.refreshToken) return null

  const wasPersistent = localStorage.getItem(SESSION_KEY) !== null
  refreshInFlight = (async () => {
    try {
      const res = await fetch('/svc/auth/api/v1/auth/refresh', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ refreshToken: current.refreshToken }),
      })
      if (!res.ok) {
        clearSession()
        return null
      }
      const next = (await res.json()) as AuthSession
      if (!next?.accessToken) {
        clearSession()
        return null
      }
      setSession(next, wasPersistent)
      return next
    } catch {
      return null
    } finally {
      refreshInFlight = null
    }
  })()

  return refreshInFlight
}

export async function loginWithCredentials(
  email: string,
  password: string,
  options: { totpCode?: string; rememberMe: boolean },
): Promise<LoginResult> {
  const res = await fetch('/svc/auth/api/v1/auth/login', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({
      email,
      password,
      totpCode: options.totpCode || null,
      rememberMe: options.rememberMe,
    }),
  })
  const text = await res.text()
  const body = text ? JSON.parse(text) : {}
  if (!res.ok) {
    throw new Error(body?.detail || body?.title || `Sign-in failed (HTTP ${res.status})`)
  }
  if (body?.mfaRequired) {
    return { mfaRequired: true }
  }
  const session: AuthSession = {
    accessToken: body.accessToken,
    refreshToken: body.refreshToken,
    expiresAt: body.expiresAt,
    user: body.user,
  }
  setSession(session, options.rememberMe)
  return { session }
}

export async function logoutSession(): Promise<void> {
  const current = getSession()
  clearSession()
  if (!current?.accessToken) return
  try {
    await fetch('/svc/auth/api/v1/auth/logout', {
      method: 'POST',
      headers: {
        'Content-Type': 'application/json',
        Authorization: `Bearer ${current.accessToken}`,
      },
      body: JSON.stringify({ refreshToken: current.refreshToken }),
    })
  } catch {
    // Best-effort revocation when offline
  }
}

export async function requestPasswordReset(email: string): Promise<void> {
  const res = await fetch('/svc/auth/api/v1/auth/forgot-password', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ email }),
  })
  if (!res.ok) {
    const text = await res.text()
    let detail = `HTTP ${res.status}`
    try { detail = JSON.parse(text)?.detail || detail } catch { /* ignore */ }
    throw new Error(detail)
  }
}
