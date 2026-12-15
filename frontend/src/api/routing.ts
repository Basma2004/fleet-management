/* Road routes from OSRM, so trips follow the streets instead of a straight line.
   - Base URL: VITE_OSRM_URL, default the public OSRM demo server (fine for dev/demo only; production
     should self-host OSRM or use a keyed provider; see dev/BACKEND.md).
   - Cached in memory and in localStorage, keyed by rounded origin/destination; one request per route, ever. */
import type { Trip, Vehicle } from '../data/types'

export const OSRM_URL = ((import.meta.env.VITE_OSRM_URL as string | undefined) || 'https://router.project-osrm.org').replace(/\/$/, '')

type LatLng = [number, number]
type Pt = { lat: number; lng: number }

const mem = new Map<string, LatLng[] | null>()
const inflight = new Map<string, Promise<LatLng[] | null>>()
const key = (o: Pt, d: Pt) => [o.lat, o.lng, d.lat, d.lng].map(n => n.toFixed(4)).join(',')
const LS = 'meeltech.route.'

/** Road polyline [lat, lng][] from origin to destination, or null if OSRM can't be reached. */
export function getRoute(o: Pt, d: Pt): Promise<LatLng[] | null> {
  const k = key(o, d)
  if (mem.has(k)) return Promise.resolve(mem.get(k)!)
  try {
    const saved = localStorage.getItem(LS + k)
    if (saved) { const r = JSON.parse(saved) as LatLng[]; mem.set(k, r); return Promise.resolve(r) }
  } catch { /* storage unavailable or full */ }
  if (inflight.has(k)) return inflight.get(k)!
  const p = (async () => {
    try {
      const ctrl = new AbortController()
      const t = setTimeout(() => ctrl.abort(), 8000)
      const res = await fetch(`${OSRM_URL}/route/v1/driving/${o.lng},${o.lat};${d.lng},${d.lat}?overview=full&geometries=geojson`, { signal: ctrl.signal })
      clearTimeout(t)
      if (!res.ok) throw new Error(`OSRM ${res.status}`)
      const body = await res.json() as { code: string; routes?: { geometry: { coordinates: [number, number][] } }[] }
      const coords = body.code === 'Ok' ? body.routes?.[0]?.geometry.coordinates : undefined
      if (!coords?.length) throw new Error('no route')
      const route = coords.map(([lng, lat]) => [lat, lng] as LatLng)
      mem.set(k, route)
      try { localStorage.setItem(LS + k, JSON.stringify(route)) } catch { /* quota: keep in memory only */ }
      return route
    } catch {
      return null // unreachable / rate limited: caller keeps its fallback line; retried on a later refresh
    } finally {
      inflight.delete(k)
    }
  })()
  inflight.set(k, p)
  return p
}

/* ---------- polyline helpers ---------- */
const R = 6371
const rad = Math.PI / 180
export const distKm = (a: LatLng, b: LatLng) => {
  const dLat = (b[0] - a[0]) * rad, dLng = (b[1] - a[1]) * rad
  const h = Math.sin(dLat / 2) ** 2 + Math.cos(a[0] * rad) * Math.cos(b[0] * rad) * Math.sin(dLng / 2) ** 2
  return 2 * R * Math.asin(Math.sqrt(h))
}
const bearing = (a: LatLng, b: LatLng) => (Math.atan2((b[1] - a[1]) * Math.cos(a[0] * rad), b[0] - a[0]) / rad + 360) % 360

/** Index of the route vertex nearest to p. */
export function nearestIndex(route: LatLng[], p: LatLng) {
  let best = 0, bestD = Infinity
  for (let i = 0; i < route.length; i++) {
    const dx = route[i][0] - p[0], dy = (route[i][1] - p[1]) * Math.cos(p[0] * rad)
    const d = dx * dx + dy * dy
    if (d < bestD) { bestD = d; best = i }
  }
  return best
}

/** Index where `fraction` of the route's length has been covered. */
export function indexAtFraction(route: LatLng[], fraction: number) {
  const total = route.slice(1).reduce((s, p, i) => s + distKm(route[i], p), 0)
  let acc = 0
  for (let i = 1; i < route.length; i++) {
    acc += distKm(route[i - 1], route[i])
    if (acc >= total * fraction) return i
  }
  return route.length - 1
}

const lengthKm = (route: LatLng[], to = route.length - 1) => {
  let s = 0
  for (let i = 1; i <= to; i++) s += distKm(route[i - 1], route[i])
  return s
}

/**
 * Puts a trip on the road network: route = OSRM geometry, split at the vehicle.
 * - live data: split at the route point nearest to the vehicle's GPS position (vehicle is not moved)
 * - demo data: split at the trip's progress and move the vehicle onto the road there
 * Returns false (trip untouched) if OSRM isn't reachable.
 */
export async function snapTrip(trip: Trip, vehicle: Vehicle | undefined, mode: 'live' | 'demo'): Promise<boolean> {
  const road = await getRoute(trip.origin, trip.destination)
  if (!road || road.length < 2) return false
  const splitAt = mode === 'live' && vehicle
    ? nearestIndex(road, [vehicle.lat, vehicle.lng])
    : indexAtFraction(road, trip.progress)
  trip.route = road
  trip.splitAt = Math.max(0, Math.min(splitAt, road.length - 1))
  const total = lengthKm(road)
  trip.distanceKm = Math.max(1, Math.round(total))
  if (mode === 'live') trip.progress = total ? Math.min(0.99, lengthKm(road, trip.splitAt) / total) : 0
  if (mode === 'demo' && vehicle) {
    const here = road[trip.splitAt], next = road[Math.min(trip.splitAt + 1, road.length - 1)]
    vehicle.lat = here[0]; vehicle.lng = here[1]
    vehicle.heading = bearing(here, next)
  }
  return true
}
