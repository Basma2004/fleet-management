/* Shared JWT authentication + MQTT auth helper for local dev scripts (seed, simulate, demo-fuel-drop). */

const HOST = process.env.HOST || 'localhost'
const AUTH_PORT = Number(process.env.AUTH_PORT || 5106)
const EMAIL = process.env.AUTH_EMAIL || 'seeder@meeltech.io'
const PASSWORD = process.env.AUTH_PASSWORD || 'MeelTech!2026'

let cachedToken = process.env.FLEET_JWT || null

export async function getAuthToken() {
  if (cachedToken) return cachedToken
  const res = await fetch(`http://${HOST}:${AUTH_PORT}/api/v1/auth/login`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ email: EMAIL, password: PASSWORD, rememberMe: true }),
  })
  const text = await res.text()
  if (!res.ok) {
    throw new Error(`Auth login (${EMAIL}) failed → ${res.status} ${text.slice(0, 200)}`)
  }
  const data = JSON.parse(text)
  if (!data?.accessToken) {
    throw new Error('Auth login did not return an accessToken.')
  }
  cachedToken = data.accessToken
  return cachedToken
}

export function mqttAuthArgs() {
  const user = process.env.MQTT_USERNAME
  const pass = process.env.MQTT_PASSWORD
  if (!user) return []
  return pass ? ['-u', user, '-P', pass] : ['-u', user]
}
