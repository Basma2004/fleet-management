#!/usr/bin/env node
/* Seeds the local backend (Basma2004/fleet-management) with the same fleet as the demo data:
   vehicles, drivers, trips in progress, GPS pings around Cairo and OBD readings (some anomalous,
   so the rule engine rule-v1 and the AI model iforest_v1 raise alerts).
   Safe to run again: existing plates / names / trips / readings are skipped.

   Usage:  npm run seed              (backend must be running, see dev/BACKEND.md)
   Env:    TENANT_ID (default 11111111-1111-1111-1111-111111111111), HOST (default localhost) */
import { execFileSync } from 'node:child_process'
import { randomUUID } from 'node:crypto'
import { getAuthToken, mqttAuthArgs } from './auth.mjs'
import { measure, pointAt, roadRoute } from './osrm.mjs'

const TENANT = process.env.TENANT_ID || '11111111-1111-1111-1111-111111111111'
const HOST = process.env.HOST || 'localhost'
const PORT = { vehicle: 5101, driver: 5102, gps: 5103, trip: 5104, fuel: 5105 }
const CAIRO = { lat: 30.0444, lng: 31.2357 }

/* ---------- http ---------- */
async function call(service, path, { method = 'GET', body } = {}) {
  const token = await getAuthToken()
  const res = await fetch(`http://${HOST}:${PORT[service]}${path}`, {
    method,
    headers: { 'Content-Type': 'application/json', Authorization: `Bearer ${token}` },
    body: body === undefined ? undefined : JSON.stringify(body),
  })
  const text = await res.text()
  let json; try { json = text ? JSON.parse(text) : undefined } catch { json = text }
  if (!res.ok && res.status !== 207) {
    const msg = json?.detail || json?.title || json?.error || (json?.errors && Object.values(json.errors).flat()[0]) || text
    throw new Error(`${method} ${service}${path} → ${res.status} ${msg}`)
  }
  return json
}
const items = r => (Array.isArray(r) ? r : r?.items ?? [])
const log = (...a) => console.log(...a)
const warn = (...a) => console.warn('  !', ...a)

/* ---------- data (mirrors src/data/mock.ts) ---------- */
const drivers = [
  ['Ahmed Hassan', 'EG-LIC-58213', '2027-03-14', '+20 100 214 5521'],
  ['Mahmoud Saeed', 'EG-LIC-44102', '2026-12-20', '+20 111 870 3390'],
  ['Omar Khaled', 'EG-LIC-77340', '2028-06-01', '+20 122 455 0912'],
  ['Youssef Adel', 'EG-LIC-12095', '2027-09-30', '+20 109 332 7718'],
  ['Karim Mostafa', 'EG-LIC-66871', '2029-01-12', '+20 115 908 2201'],
  ['Mostafa Ibrahim', 'EG-LIC-30558', '2026-12-05', '+20 101 667 4480'],
  ['Tarek Fathy', 'EG-LIC-90412', '2028-11-23', '+20 128 120 6635'],
  ['Hany Samir', 'EG-LIC-25780', '2027-05-08', '+20 106 543 9187'],
  ['Sherif Nabil', 'EG-LIC-51130', '2027-02-17', '+20 112 004 7765'],
]
// plate, make, model, year, type, odometer, motion (for GPS), offset from Cairo centre
const vehicles = [
  ['QTA 4821', 'Toyota', 'Hilux', 2022, 'Pickup', 84210, 'moving', 0.031, 0.042],
  ['RBN 1290', 'Hyundai', 'H100', 2021, 'Van', 121400, 'moving', -0.022, 0.061],
  ['MSR 7734', 'Isuzu', 'NPR', 2020, 'Light truck', 164880, 'moving', 0.012, -0.035],
  ['GZA 3310', 'Mitsubishi', 'L200', 2023, 'Pickup', 38020, 'moving', -0.041, -0.018],
  ['ALX 9012', 'Toyota', 'Hiace', 2022, 'Minibus', 67350, 'parked', 0.048, -0.064],
  ['QTA 5567', 'Nissan', 'Navara', 2021, 'Pickup', 98760, 'parked', 0.006, 0.088],
  ['CAI 2201', 'Isuzu', 'D-Max', 2023, 'Pickup', 29870, 'moving', -0.058, 0.022],
  ['GZA 8890', 'Hyundai', 'H100', 2019, 'Van', 188300, 'idle', 0.025, 0.012],
  ['MSR 1145', 'Toyota', 'Hilux', 2020, 'Pickup', 142100, 'offline', -0.012, -0.079],
  ['RBN 6602', 'Mitsubishi', 'Canter', 2021, 'Light truck', 110560, 'parked', -0.033, 0.101],
  ['CAI 4478', 'Nissan', 'Urvan', 2022, 'Minibus', 72440, 'moving', 0.064, 0.028],
  ['ALX 3021', 'Toyota', 'Hiace', 2021, 'Minibus', 90210, 'moving', -0.004, -0.052],
]
const places = {
  'Obour City': [0.155, 0.24, 'Industrial Zone A, Obour'], 'Nasr City': [0.02, 0.10, 'Makram Ebeid St, Nasr City'],
  Maadi: [-0.085, 0.025, 'Road 9, Maadi'], '6th of October': [-0.06, -0.27, '2nd Industrial Zone, 6th of October'],
  'Sheikh Zayed': [0.0, -0.22, 'Arkan Plaza, Sheikh Zayed'], 'New Cairo': [-0.03, 0.22, '90th Street, New Cairo'],
  Heliopolis: [0.055, 0.09, 'El Merghany St, Heliopolis'], Giza: [-0.03, -0.08, 'Pyramids Rd, Giza'],
  Shubra: [0.07, 0.0, 'Shubra St, Shubra'], Mokattam: [-0.03, 0.07, 'Street 9, Mokattam'], Downtown: [0.005, -0.005, 'Talaat Harb St, Downtown'],
}
const place = n => ({ lat: CAIRO.lat + places[n][0], lon: CAIRO.lng + places[n][1], address: `${n}, ${places[n][2]}` })
// plate → [driver, from, to, progress, minutes since start]
const tripPlan = {
  'QTA 4821': ['Ahmed Hassan', 'Obour City', '6th of October', 0.62, 30],
  'RBN 1290': ['Mahmoud Saeed', 'Nasr City', 'Giza', 0.41, 39],
  'MSR 7734': ['Omar Khaled', 'Shubra', 'New Cairo', 0.18, 48],
  'GZA 3310': ['Youssef Adel', 'Maadi', 'Sheikh Zayed', 0.55, 57],
  'CAI 2201': ['Tarek Fathy', 'Heliopolis', 'Mokattam', 0.7, 66],
  'GZA 8890': ['Hany Samir', 'Giza', 'Nasr City', 0.3, 75],
  'ALX 3021': ['Karim Mostafa', '6th of October', 'Maadi', 0.48, 84],
  'CAI 4478': ['Mostafa Ibrahim', 'Downtown', 'Obour City', 0.36, 93],
}
const maintenance = {
  'QTA 4821': [['2026-11-02', 'Brake pads (front)', 2100, 'Wear consistent with harsh braking'], ['2026-08-21', 'Oil & filter change', 1350, '']],
  'MSR 7734': [['2026-11-14', 'Oil & filter change', 1450, '']],
  'GZA 8890': [['2026-11-20', 'Spark plugs + coils', 2850, 'Misfire persisted, re-check ignition'], ['2026-09-07', 'Timing belt', 4600, '']],
  'ALX 9012': [['2026-10-19', 'Tyres ×4', 9600, '']],
  'CAI 4478': [['2026-10-28', 'Oil & filter change', 1380, '']],
}

/** Valid 17-char VIN (no I, O, Q) derived from the plate, so re-runs give the same VIN. */
function vinFor(plate, i) {
  const alphabet = 'ABCDEFGHJKLMNPRSTUVWXYZ0123456789'
  let h = 7
  for (const c of plate) h = (h * 31 + c.charCodeAt(0)) >>> 0
  let s = 'JTF'
  for (let k = 0; s.length < 17; k++) { h = (h * 1103515245 + 12345 + k) >>> 0; s += alphabet[h % alphabet.length] }
  return s.slice(0, 15) + String(i + 10).padStart(2, '0')
}

/* ---------- MQTT (GPS) via the mosquitto container, like scripts/simulate-gps.ps1 ---------- */
function publishGps(vehicleId, pings) {
  const topic = `fleet/${TENANT}/vehicle/${vehicleId}/gps`
  const lines = pings.map(p => JSON.stringify({
    messageId: randomUUID(), vehicleId, timestamp: p.ts, lat: +p.lat.toFixed(6), lon: +p.lon.toFixed(6),
    speedKph: p.speed, heading: p.heading ?? 0, ignition: p.ignition, odometerKm: p.odo,
  })).join('\n') + '\n'
  execFileSync('docker', ['exec', '-i', 'fleet-mosquitto', 'mosquitto_pub', '-h', 'localhost', '-p', '1883', ...mqttAuthArgs(), '-q', '1', '-t', topic, '-l'], { input: lines })
}


/* ---------- main ---------- */
async function main() {
  log(`Seeding tenant ${TENANT} on ${HOST}…`)

  // 1. vehicles
  const existingV = items(await call('vehicle', '/api/v1/vehicles?page=1&pageSize=200'))
  const vByPlate = new Map(existingV.map(v => [v.plateNumber, v]))
  for (const [i, [plate, make, model, year, type]] of vehicles.entries()) {
    if (vByPlate.has(plate)) continue
    const v = await call('vehicle', '/api/v1/vehicles', { method: 'POST', body: { vin: vinFor(plate, i), plateNumber: plate, make, model, year, type } })
    vByPlate.set(plate, v)
    log(`  + vehicle ${plate}`)
  }
  for (const [i, [plate, , , , , odo]] of vehicles.entries()) {
    const v = vByPlate.get(plate)
    if (v && Number(v.odometerKm) < odo) {
      await call('vehicle', `/api/v1/vehicles/${v.id}/odometer`, { method: 'PATCH', body: { odometerKm: odo, source: 'manual' } }).catch(e => warn(e.message))
    }
    void i
  }
  log(`  vehicles: ${vByPlate.size}`)

  // 2. maintenance records
  for (const [plate, recs] of Object.entries(maintenance)) {
    const v = vByPlate.get(plate); if (!v) continue
    const have = items(await call('vehicle', `/api/v1/vehicles/${v.id}/maintenance?page=1&pageSize=50`))
    for (const [serviceDate, serviceType, cost, notes] of recs) {
      if (have.some(r => r.serviceType === serviceType && r.serviceDate === serviceDate)) continue
      await call('vehicle', `/api/v1/vehicles/${v.id}/maintenance`, { method: 'POST', body: { serviceDate, serviceType, cost, notes } }).catch(e => warn(e.message))
    }
  }

  // 3. drivers
  const existingD = items(await call('driver', '/api/v1/drivers?page=1&pageSize=200'))
  const dByName = new Map(existingD.map(d => [d.fullName, d]))
  for (const [fullName, licenseNumber, licenseExpiry, phone] of drivers) {
    if (dByName.has(fullName)) continue
    const d = await call('driver', '/api/v1/drivers', { method: 'POST', body: { fullName, licenseNumber, licenseExpiry, phone, email: null } })
    dByName.set(fullName, d)
    log(`  + driver ${fullName}`)
  }
  log(`  drivers: ${dByName.size}`)

  // 4. trips in progress (the only link between drivers and vehicles in the backend)
  const active = items(await call('trip', '/api/v1/trips?status=InProgress&page=1&pageSize=200'))
  const now = Date.now()
  const tripFor = new Map()
  for (const [plate, [driverName, from, to, , minutes]] of Object.entries(tripPlan)) {
    const v = vByPlate.get(plate), d = dByName.get(driverName)
    if (!v || !d) continue
    const existing = active.find(t => t.vehicleId === v.id)
    if (existing) { tripFor.set(plate, existing); continue }
    try {
      const start = new Date(now - minutes * 60000), end = new Date(now + 60 * 60000)
      let t = await call('trip', '/api/v1/trips', { method: 'POST', body: {
        origin: place(from), destination: place(to), plannedStart: start.toISOString(), plannedEnd: end.toISOString(),
        requiredVehicleType: vehicles.find(x => x[0] === plate)[4] } })
      t = await call('trip', `/api/v1/trips/${t.id}/assign-driver`, { method: 'POST', body: { driverId: d.id } })
      t = await call('trip', `/api/v1/trips/${t.id}/assign-vehicle`, { method: 'POST', body: { vehicleId: v.id } })
      t = await call('trip', `/api/v1/trips/${t.id}/start`, { method: 'POST' })
      tripFor.set(plate, t)
      log(`  + trip ${from} → ${to} (${plate}, ${driverName})`)
    } catch (e) { warn(`trip for ${plate}: ${e.message}`) }
  }
  log(`  trips in progress: ${tripFor.size}`)

  // 5. GPS pings (MQTT → GPS service)
  let pinged = 0
  for (const [plate, , , , , odo, motion, dLat, dLng] of vehicles) {
    const v = vByPlate.get(plate); if (!v) continue
    const t = tripFor.get(plate), plan = tripPlan[plate]
    try {
      if (t && plan) {
        const o = { lat: t.origin.lat, lon: t.origin.lon }, dst = { lat: t.destination.lat, lon: t.destination.lon }
        const [, , , progress, minutes] = plan
        // follow the streets (OSRM, cached in dev/.osrm-cache.json); straight line only if OSRM is unreachable
        const road = (await roadRoute(o, dst)) ?? [o, dst]
        const cum = measure(road), total = cum[cum.length - 1]
        const steps = 24
        const pings = Array.from({ length: steps + 1 }, (_, k) => {
          const f = (k / steps) * progress
          const p = pointAt(road, cum, total * f)
          const moving = motion !== 'idle' || k < steps
          return { lat: p.lat, lon: p.lon, ts: new Date(now - (1 - k / steps) * minutes * 60000).toISOString(),
            speed: moving ? 38 + ((k * 7 + plate.length) % 35) : 0, heading: p.heading, ignition: true, odo: odo - (1 - f) * total }
        })
        publishGps(v.id, pings)
      } else {
        const p = { lat: CAIRO.lat + dLat, lon: CAIRO.lng + dLng }
        const ts = new Date(now - (motion === 'offline' ? 95 : 1) * 60000).toISOString()
        publishGps(v.id, [{ ...p, ts, speed: 0, ignition: motion === 'idle', odo }])
      }
      pinged++
    } catch (e) { warn(`GPS for ${plate}: ${e.message}`) }
  }
  log(`  GPS: pinged ${pinged} vehicles`)

  // 6. OBD readings → rule-v1 + iforest_v1 (fuel service). reading ids are fixed, so re-runs are no-ops.
  const readings = []
  for (const [i, [plate, , , , type]] of vehicles.entries()) {
    const v = vByPlate.get(plate); if (!v) continue
    const heavy = type === 'Light truck' || type === 'Minibus'
    const base = { tenantVehicleId: v.id, deviceVehicleId: i + 1, ambientTemp: 24, parkedDropL: 0 }
    // two normal readings per vehicle (yesterday, this morning)
    for (const [k, hoursAgo] of [[0, 26], [1, 3]].values()) {
      const avgSpeed = 42 + ((i * 7 + k * 5) % 25), idleRatio = 0.12, loadFactor = heavy ? 0.55 : 0.35
      const expected = 8 + (avgSpeed / 100) * 4 + loadFactor * 3 + idleRatio * 2
      const lp100 = +(expected * (0.97 + ((i + k) % 5) / 100)).toFixed(1), distanceKm = 35 + ((i * 11 + k * 3) % 40)
      readings.push({ ...base, readingId: 880000 + i * 10 + k, ts: new Date(now - hoursAgo * 3600000).toISOString(),
        distanceKm, avgSpeed, idleRatio, loadFactor, harshEvents: (i + k) % 3, lp100, fuelUsedL: +(lp100 * distanceKm / 100).toFixed(2) })
    }
  }
  const anomaly = (plate, k, minutesAgo, r) => {
    const i = vehicles.findIndex(x => x[0] === plate), v = vByPlate.get(plate); if (!v) return
    readings.push({ tenantVehicleId: v.id, deviceVehicleId: i + 1, ambientTemp: 26, readingId: 880500 + i * 10 + k,
      ts: new Date(now - minutesAgo * 60000).toISOString(), distanceKm: 0, avgSpeed: 0, idleRatio: 0, loadFactor: 0,
      harshEvents: 0, lp100: 0, parkedDropL: 0, fuelUsedL: 0, ...r })
  }
  // parked overnight fuel drop (engine off)
  anomaly('QTA 5567', 0, 4, { distanceKm: 0.2, avgSpeed: 0, idleRatio: 0.9, loadFactor: 0.05, lp100: 10.5, parkedDropL: 12.6, fuelUsedL: 12.6 })
  // high consumption: ~1.6× the expected rate
  anomaly('CAI 4478', 0, 48, { distanceKm: 33, avgSpeed: 48, idleRatio: 0.2, loadFactor: 0.5, lp100: 19.6, fuelUsedL: 6.47 })
  // harsh driving
  anomaly('RBN 1290', 0, 16, { distanceKm: 26, avgSpeed: 44, idleRatio: 0.15, loadFactor: 0.4, lp100: 12.4, harshEvents: 9, fuelUsedL: 3.22 })
  anomaly('QTA 4821', 0, 7, { distanceKm: 40, avgSpeed: 92, idleRatio: 0.05, loadFactor: 0.45, lp100: 15.8, harshEvents: 7, fuelUsedL: 6.32 })
  // fuel sensor reading far below expected
  anomaly('GZA 8890', 0, 95, { distanceKm: 29, avgSpeed: 40, idleRatio: 0.3, loadFactor: 0.4, lp100: 4.1, fuelUsedL: 1.19 })

  const res = await call('fuel', '/api/v1/obd/readings', { method: 'POST', body: readings })
  const results = res?.results ?? []
  const created = results.filter(r => r.status === 201).length, dup = results.filter(r => r.status === 200).length
  const failed = results.filter(r => r.status >= 400)
  const alertIds = results.flatMap(r => r.alertIds ?? [])
  log(`  OBD: ${created} new readings, ${dup} already there, ${failed.length} failed, ${alertIds.length} alerts raised`)
  for (const f of failed.slice(0, 5)) warn(`reading ${f.readingId}: ${f.error}`)

  const alerts = await call('fuel', '/api/v1/fuel/alerts?page=1&pageSize=200')
  const byModel = alerts.reduce((m, a) => ({ ...m, [a.modelVersion]: (m[a.modelVersion] ?? 0) + 1 }), {})
  log(`  alerts in the fuel service: ${alerts.length} ${JSON.stringify(byModel)}`)
  log('Done. Open http://localhost:5173 and switch the top bar to "Live API".')
}

main().catch(e => { console.error('Seed failed:', e.message); process.exit(1) })
