#!/usr/bin/env node
/* Keeps the seeded fleet moving along real streets.
   - Each trip gets its road route from OSRM once (cached in dev/.osrm-cache.json).
   - Every 3 s, each vehicle on a trip advances along that route at a realistic speed
     (× SIM_SPEEDUP, default 4, so the movement is visible), heading from the road segment.
     It stops at 90 % of the route, so trips don't auto-complete (arrival radius is 250 m).
   - Parked / idle vehicles send a heartbeat every ~30 s so they don't turn "offline"
     (MSR 1145 stays silent on purpose: it's the demo's offline vehicle).
   - Every 60 s each moving vehicle sends a normal OBD reading.
   Run after `npm run seed`:  npm run simulate   (Ctrl+C to stop) */
import { execFileSync } from 'node:child_process'
import { randomUUID } from 'node:crypto'
import { getAuthToken, mqttAuthArgs } from './auth.mjs'
import { distanceAlong, measure, pointAt, roadRoute } from './osrm.mjs'

const TENANT = process.env.TENANT_ID || '11111111-1111-1111-1111-111111111111'
const HOST = process.env.HOST || 'localhost'
const SPEEDUP = Number(process.env.SIM_SPEEDUP || 4)
const PORT = { vehicle: 5101, gps: 5103, trip: 5104, fuel: 5105 }
const TICK_MS = 3000, OBD_EVERY = 20, HEARTBEAT_EVERY = 10 // ticks

async function call(service, path, init = {}) {
  const token = await getAuthToken()
  const res = await fetch(`http://${HOST}:${PORT[service]}${path}`, {
    ...init, headers: { 'Content-Type': 'application/json', Authorization: `Bearer ${token}` },
  })
  if (!res.ok && res.status !== 207) throw new Error(`${service}${path} → ${res.status}`)
  const t = await res.text(); return t ? JSON.parse(t) : undefined
}
const items = r => (Array.isArray(r) ? r : r?.items ?? [])

/** Publishes many GPS pings with ONE docker exec (a shell script of mosquitto_pub lines). */
function publishAll(pings) {
  if (!pings.length) return
  const authFlags = mqttAuthArgs().map(a => `'${a.replace(/'/g, "'\\''")}'`).join(' ')
  const script = pings.map(({ vehicleId, ...p }) => {
    const msg = JSON.stringify({ messageId: randomUUID(), vehicleId, timestamp: new Date().toISOString(),
      lat: +p.lat.toFixed(6), lon: +p.lon.toFixed(6), speedKph: p.speed, heading: Math.round(p.heading), ignition: p.ignition, odometerKm: +p.odo.toFixed(1) })
    return `mosquitto_pub -h localhost -p 1883 ${authFlags} -q 1 -t 'fleet/${TENANT}/vehicle/${vehicleId}/gps' -m '${msg}'`
  }).join('\n') + '\n'
  execFileSync('docker', ['exec', '-i', 'fleet-mosquitto', 'sh'], { input: script })
}

/* trip id → { route, cum, along (km), odo } */
const state = new Map()
let tick = 0, readingBase = Math.floor(Date.now() / 1000) % 1_000_000_000

async function stateFor(t) {
  const prev = state.get(t.id)
  if (prev && (prev.road || tick < prev.retryAt)) return prev
  const o = { lat: t.origin.lat, lon: t.origin.lon }, d = { lat: t.destination.lat, lon: t.destination.lon }
  const road = await roadRoute(o, d)
  if (prev && !road) { prev.retryAt = tick + 10; return prev } // OSRM still unreachable: retry in ~30 s
  const route = road ?? [o, d] // straight line only until OSRM answers
  const cum = measure(route)
  // keep existing trips: continue from the road point nearest to where the vehicle is now
  const here = await call('gps', `/api/v1/vehicles/${t.vehicleId}/location`).catch(() => null)
  const along = here ? distanceAlong(route, cum, { lat: here.lat, lon: here.lon }) : 0
  const s = { route, cum, along, odo: prev?.odo ?? 50000, speed: prev?.speed ?? 40 + Math.random() * 25, road: !!road, retryAt: tick + 10 }
  state.set(t.id, s)
  return s
}

async function step() {
  tick++
  const trips = items(await call('trip', '/api/v1/trips?status=InProgress&page=1&pageSize=200')).filter(t => t.vehicleId)
  const pings = [], readings = []
  for (const [i, t] of trips.entries()) {
    const s = await stateFor(t)
    const total = s.cum[s.cum.length - 1]
    const moving = s.along < total * 0.9
    // speed drifts between 25 and 75 km/h like city traffic
    s.speed = Math.max(25, Math.min(75, s.speed + (Math.random() - 0.5) * 12))
    const stepKm = moving ? (s.speed * SPEEDUP * TICK_MS) / 3_600_000 : 0
    s.along = Math.min(total * 0.9, s.along + stepKm)
    s.odo += stepKm
    const p = pointAt(s.route, s.cum, s.along)
    pings.push({ vehicleId: t.vehicleId, lat: p.lat, lon: p.lon, speed: moving ? Math.round(s.speed) : 0, heading: p.heading, ignition: true, odo: s.odo })
    if (tick % OBD_EVERY === 0 && moving) {
      const avgSpeed = Math.round(s.speed), idleRatio = 0.1, loadFactor = 0.4
      const lp100 = +(8 + avgSpeed / 25 + loadFactor * 3 + idleRatio * 2).toFixed(1), distanceKm = 3
      readings.push({ readingId: ++readingBase, tenantVehicleId: t.vehicleId, deviceVehicleId: (i % 12) + 1, ts: new Date().toISOString(),
        distanceKm, avgSpeed, idleRatio, loadFactor, ambientTemp: 24, harshEvents: tick % 3, lp100, parkedDropL: 0, fuelUsedL: +(lp100 * distanceKm / 100).toFixed(2) })
    }
  }
  if (tick % HEARTBEAT_EVERY === 1) {
    const onTrip = new Set(trips.map(t => t.vehicleId))
    for (const v of items(await call('vehicle', '/api/v1/vehicles?page=1&pageSize=200'))) {
      if (onTrip.has(v.id) || v.plateNumber === 'MSR 1145') continue
      const loc = await call('gps', `/api/v1/vehicles/${v.id}/location`).catch(() => null)
      if (loc) pings.push({ vehicleId: v.id, lat: loc.lat, lon: loc.lon, speed: 0, heading: loc.heading ?? 0, ignition: !!loc.ignition, odo: Number(v.odometerKm) })
    }
  }
  publishAll(pings)
  if (readings.length) await call('fuel', '/api/v1/obd/readings', { method: 'POST', body: JSON.stringify(readings) })
  const onRoad = [...state.values()].filter(s => s.road).length
  process.stdout.write(`\r${new Date().toLocaleTimeString('en-GB')}  moved ${trips.length} vehicles (${onRoad} on street routes)${readings.length ? `, sent ${readings.length} OBD readings` : ''}      `)
}

console.log(`Simulating tenant ${TENANT} every ${TICK_MS / 1000} s, ${SPEEDUP}× real speed. Ctrl+C to stop.`)
for (;;) {
  const started = Date.now()
  try { await step() } catch (e) { console.error('\n', e.message) }
  await new Promise(r => setTimeout(r, Math.max(200, TICK_MS - (Date.now() - started))))
}
