/* Road routes for the dev scripts (seed / simulate), from OSRM.
   OSRM_URL env, default the public demo server (dev/demo only; production should self-host OSRM).
   Results are cached in dev/.osrm-cache.json, so each route is requested once. */
import { existsSync, readFileSync, writeFileSync } from 'node:fs'
import { dirname, join } from 'node:path'
import { fileURLToPath } from 'node:url'

const OSRM_URL = (process.env.OSRM_URL || 'https://router.project-osrm.org').replace(/\/$/, '')
const CACHE = join(dirname(fileURLToPath(import.meta.url)), '.osrm-cache.json')
let cache = {}
try { if (existsSync(CACHE)) cache = JSON.parse(readFileSync(CACHE, 'utf8')) } catch { cache = {} }

const key = (o, d) => [o.lat, o.lon, d.lat, d.lon].map(n => n.toFixed(4)).join(',')

/** [{lat, lon}] along the roads from o to d, or null if OSRM can't be reached. */
export async function roadRoute(o, d) {
  const k = key(o, d)
  if (cache[k]) return cache[k]
  try {
    const res = await fetch(`${OSRM_URL}/route/v1/driving/${o.lon},${o.lat};${d.lon},${d.lat}?overview=full&geometries=geojson`, { signal: AbortSignal.timeout(10000) })
    const body = await res.json()
    const coords = body?.routes?.[0]?.geometry?.coordinates
    if (!res.ok || body.code !== 'Ok' || !coords?.length) return null
    cache[k] = coords.map(([lon, lat]) => ({ lat, lon }))
    writeFileSync(CACHE, JSON.stringify(cache))
    return cache[k]
  } catch {
    return null
  }
}

/* ---------- polyline helpers (km, degrees) ---------- */
const rad = Math.PI / 180
export const km = (a, b) => {
  const dLat = (b.lat - a.lat) * rad, dLon = (b.lon - a.lon) * rad
  const h = Math.sin(dLat / 2) ** 2 + Math.cos(a.lat * rad) * Math.cos(b.lat * rad) * Math.sin(dLon / 2) ** 2
  return 2 * 6371 * Math.asin(Math.sqrt(h))
}
export const bearing = (a, b) => (Math.atan2((b.lon - a.lon) * Math.cos(a.lat * rad), b.lat - a.lat) / rad + 360) % 360

/** Cumulative distance (km) at each vertex. */
export function measure(route) {
  const cum = [0]
  for (let i = 1; i < route.length; i++) cum.push(cum[i - 1] + km(route[i - 1], route[i]))
  return cum
}

/** Point, heading and segment index at `distKm` along the route. */
export function pointAt(route, cum, distKm) {
  const total = cum[cum.length - 1]
  const d = Math.max(0, Math.min(total, distKm))
  let i = 1
  while (i < cum.length - 1 && cum[i] < d) i++
  const a = route[i - 1], b = route[i]
  const seg = cum[i] - cum[i - 1] || 1e-9
  const t = (d - cum[i - 1]) / seg
  return { lat: a.lat + (b.lat - a.lat) * t, lon: a.lon + (b.lon - a.lon) * t, heading: bearing(a, b), index: i }
}

/** Distance along the route (km) of the vertex nearest to p. */
export function distanceAlong(route, cum, p) {
  let best = 0, bestD = Infinity
  for (let i = 0; i < route.length; i++) {
    const d = km(route[i], p)
    if (d < bestD) { bestD = d; best = i }
  }
  return cum[best]
}
