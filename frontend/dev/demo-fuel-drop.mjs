#!/usr/bin/env node
/* Demo trigger: sends OBD readings through the backend API that the AI service must flag,
   then prints the alerts it created and which model raised them (rule-v1 / iforest_v1).

   Usage:  npm run demo:fuel-drop                 (default truck: QTA 5567, parked)
           npm run demo:fuel-drop -- "RBN 6602"   (any plate)
           npm run demo:fuel-drop -- "RBN 6602" --consumption   (also a high-consumption reading)

   Note: the backend has a 4-hour cooldown per vehicle + alert type + model. If you trigger the same
   truck twice within 4 h, the second time no new alert is created; use another plate. */
import { getAuthToken } from './auth.mjs'

const HOST = process.env.HOST || 'localhost'
const args = process.argv.slice(2)
// plate may arrive as one argument ("RBN 6602") or two (RBN 6602) depending on the shell
const askedPlate = args.filter(a => !a.startsWith('--')).join(' ').trim()
const withConsumption = args.includes('--consumption')

async function call(port, path, init = {}) {
  const token = await getAuthToken()
  const res = await fetch(`http://${HOST}:${port}${path}`, {
    ...init,
    headers: { 'Content-Type': 'application/json', Authorization: `Bearer ${token}` },
  })
  const text = await res.text()
  if (!res.ok && res.status !== 207) throw new Error(`${path} → ${res.status} ${text.slice(0, 200)}`)
  return text ? JSON.parse(text) : undefined
}
const typeName = ['Possible fuel loss', 'High consumption', 'Driving behaviour', 'Sensor check']
const sevName = ['low', 'medium', 'HIGH']

try {
  const vehicles = (await call(5101, '/api/v1/vehicles?page=1&pageSize=200')).items
  // trucks that had a "possible fuel loss" alert in the last 4 h won't get another one (backend cooldown)
  const recent = await call(5105, '/api/v1/fuel/alerts?page=1&pageSize=500')
  const since = Date.now() - 4 * 3600_000
  const cooling = new Set(recent.filter(a => a.alertType === 0 && new Date(a.detectedAt).getTime() > since).map(a => a.tenantVehicleId))
  let v
  if (askedPlate) {
    v = vehicles.find(x => x.plateNumber.toLowerCase() === askedPlate.toLowerCase())
    if (!v) {
      console.error(`No vehicle with plate "${askedPlate}". Known plates: ${vehicles.map(x => x.plateNumber).join(', ')}`)
      process.exit(1)
    }
    if (cooling.has(v.id)) {
      const free = vehicles.filter(x => !cooling.has(x.id)).map(x => x.plateNumber)
      console.warn(`Note: ${v.plateNumber} already had a fuel-loss alert in the last 4 h, so the backend may not raise a new one.` +
        (free.length ? ` Trucks without one: ${free.join(', ')}` : ''))
    }
  } else {
    // no plate given: prefer parked demo trucks, then any truck without a recent fuel-loss alert
    const prefer = ['QTA 5567', 'RBN 6602', 'ALX 9012', 'RBN 6602', 'MSR 1145']
    const ordered = [...vehicles].sort((a, b) => (prefer.indexOf(a.plateNumber) + 1 || 99) - (prefer.indexOf(b.plateNumber) + 1 || 99))
    v = ordered.find(x => !cooling.has(x.id)) ?? ordered[0]
    console.log(`No plate given: using ${v.plateNumber} (no fuel-loss alert in the last 4 h).`)
  }
  const now = new Date().toISOString()
  const base = Math.floor(Date.now() / 1000) % 1_000_000_000 // unique reading ids
  const deviceVehicleId = (vehicles.indexOf(v) % 12) + 1
  const readings = [
    // parked overnight, engine off, the tank lost 18.5 L
    { readingId: base, tenantVehicleId: v.id, deviceVehicleId, ts: now, distanceKm: 0.3, avgSpeed: 0, idleRatio: 0.95,
      loadFactor: 0.05, ambientTemp: 25, harshEvents: 0, lp100: 11, parkedDropL: 18.5, fuelUsedL: 18.5 },
  ]
  if (withConsumption) {
    // a trip burning ~1.8× the expected fuel for its speed and load
    readings.push({ readingId: base + 1, tenantVehicleId: v.id, deviceVehicleId, ts: now, distanceKm: 34, avgSpeed: 46,
      idleRatio: 0.18, loadFactor: 0.45, ambientTemp: 27, harshEvents: 1, lp100: 21.8, parkedDropL: 0, fuelUsedL: 7.41 })
  }

  console.log(`Sending ${readings.length} OBD reading(s) for ${v.plateNumber} (${v.make} ${v.model}) to the Fuel & OBD service…`)
  const res = await call(5105, '/api/v1/obd/readings', { method: 'POST', body: JSON.stringify(readings) })
  const ids = res.results.flatMap(r => r.alertIds ?? [])
  for (const r of res.results) if (r.status >= 400) console.error(`  reading ${r.readingId} failed: ${r.error}`)
  if (!ids.length) {
    console.log('No new alert: this truck already had the same alert in the last 4 hours (cooldown). Try another plate.')
    process.exit(0)
  }
  const alerts = await call(5105, '/api/v1/fuel/alerts?page=1&pageSize=200')
  console.log(`\nThe AI service created ${ids.length} alert(s):`)
  for (const a of alerts.filter(x => ids.includes(x.alertId))) {
    const model = a.modelVersion === 'iforest_v1' ? 'iforest_v1 (ML model)' : 'rule-v1 (rules)    '
    console.log(`  #${a.alertId}  ${model}  ${typeName[a.alertType] ?? a.alertType}  severity ${sevName[a.severity] ?? a.severity}` +
      `  score ${a.anomalyScore.toFixed(2)}  observed ${a.observedLp100.toFixed(1)} vs expected ${a.expectedLp100.toFixed(1)} L/100 km` +
      (a.parkedDropL ? `  parked drop ${a.parkedDropL.toFixed(1)} L` : ''))
  }
  console.log('\nOpen http://localhost:5173/alerts : it appears within ~10 s.')
} catch (e) {
  console.error(`Failed: ${e.message}\nIs the backend running?  npm run backend`)
  process.exit(1)
}
