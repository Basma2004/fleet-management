import type {
  Alert, AuditEntry, Driver, DtcEvent, Trip, FuelDay, MaintenanceRecord, MotionStatus, SecurityEvent, User, Vehicle,
} from './types'

/* Sample data. "Now" is fixed so screenshots are stable. */
export const NOW = new Date('2026-11-27T11:58:00Z')
const ago = (min: number) => new Date(NOW.getTime() - min * 60000).toISOString()
const daysAgo = (d: number) => ago(d * 1440)

export const kpiTrend = {
  active: [29, 31, 30, 33, 32, 33, 35],
  alerts: [1, 2, 1, 4, 2, 1, 3],
  fuel:   [412, 455, 438, 497, 421, 466, 288],
  risk:   [55, 54, 53, 54, 51, 50, 49],
}

/* Driver portraits: free-licence Unsplash photos (see CREDITS.md). Hotlinked for the demo. */
const photo = (id: string) => `https://images.unsplash.com/${id}?w=192&h=192&fit=crop&crop=faces&q=72&fm=jpg`

export const drivers: Driver[] = [
  { id: 'd1', name: 'Ahmed Hassan',    licenseNumber: 'EG-LIC-58213', licenseExpiry: '2027-03-14', phone: '+20 100 214 5521', status: 'OnTrip',      riskScore: 82, tripsThisWeek: 14, kmThisWeek: 1240, events: { overspeed: 11, harshBraking: 7, highRpm: 9, idleMin: 96 },  riskTrend: [61, 64, 70, 68, 74, 77, 80, 82], photoUrl: photo('photo-1758874574397-e56dfcfc116d') },
  { id: 'd2', name: 'Mahmoud Saeed',   licenseNumber: 'EG-LIC-44102', licenseExpiry: '2026-12-20', phone: '+20 111 870 3390', status: 'OnTrip',      riskScore: 71, tripsThisWeek: 11, kmThisWeek: 980,  events: { overspeed: 4, harshBraking: 12, highRpm: 3, idleMin: 140 }, riskTrend: [66, 65, 69, 72, 70, 73, 72, 71], photoUrl: photo('photo-1672335468275-e79517ae9f95') },
  { id: 'd3', name: 'Omar Khaled',     licenseNumber: 'EG-LIC-77340', licenseExpiry: '2028-06-01', phone: '+20 122 455 0912', status: 'OnTrip',      riskScore: 58, tripsThisWeek: 16, kmThisWeek: 1410, events: { overspeed: 3, harshBraking: 4, highRpm: 10, idleMin: 70 },  riskTrend: [49, 52, 55, 53, 57, 56, 60, 58], photoUrl: photo('photo-1660776949947-6c368479a303') },
  { id: 'd4', name: 'Youssef Adel',    licenseNumber: 'EG-LIC-12095', licenseExpiry: '2027-09-30', phone: '+20 109 332 7718', status: 'OnTrip',      riskScore: 34, tripsThisWeek: 12, kmThisWeek: 860,  events: { overspeed: 1, harshBraking: 2, highRpm: 2, idleMin: 55 },   riskTrend: [40, 38, 37, 36, 35, 36, 33, 34], photoUrl: photo('photo-1791732604698-6fe653ecccdf') },
  { id: 'd5', name: 'Karim Mostafa',   licenseNumber: 'EG-LIC-66871', licenseExpiry: '2029-01-12', phone: '+20 115 908 2201', status: 'Available',   riskScore: 22, tripsThisWeek: 18, kmThisWeek: 1530, events: { overspeed: 0, harshBraking: 1, highRpm: 1, idleMin: 40 },   riskTrend: [28, 27, 25, 26, 24, 23, 22, 22], photoUrl: photo('photo-1770096951056-c94a812e9fd4') },
  { id: 'd6', name: 'Mostafa Ibrahim', licenseNumber: 'EG-LIC-30558', licenseExpiry: '2026-12-05', phone: '+20 101 667 4480', status: 'OnTrip',      riskScore: 47, tripsThisWeek: 9,  kmThisWeek: 640,  events: { overspeed: 2, harshBraking: 3, highRpm: 4, idleMin: 180 },  riskTrend: [42, 44, 41, 45, 46, 44, 48, 47], photoUrl: photo('photo-1630961008918-e80a4ef37354') },
  { id: 'd7', name: 'Tarek Fathy',     licenseNumber: 'EG-LIC-90412', licenseExpiry: '2028-11-23', phone: '+20 128 120 6635', status: 'OnTrip',      riskScore: 15, tripsThisWeek: 13, kmThisWeek: 1020, events: { overspeed: 0, harshBraking: 0, highRpm: 1, idleMin: 35 },   riskTrend: [20, 19, 18, 18, 17, 16, 15, 15], photoUrl: photo('photo-1548337116-2a03a2587190') },
  { id: 'd8', name: 'Hany Samir',      licenseNumber: 'EG-LIC-25780', licenseExpiry: '2027-05-08', phone: '+20 106 543 9187', status: 'OffDuty',     riskScore: 63, tripsThisWeek: 10, kmThisWeek: 790,  events: { overspeed: 6, harshBraking: 5, highRpm: 5, idleMin: 210 },  riskTrend: [58, 60, 59, 61, 63, 62, 64, 63], photoUrl: photo('photo-1790597037801-547c3eb30a7e') },
  { id: 'd9', name: 'Sherif Nabil',    licenseNumber: 'EG-LIC-51130', licenseExpiry: '2027-02-17', phone: '+20 112 004 7765', status: 'Unavailable', riskScore: 29, tripsThisWeek: 0,  kmThisWeek: 0,    events: { overspeed: 0, harshBraking: 0, highRpm: 0, idleMin: 0 },    riskTrend: [31, 30, 30, 29, 29, 29, 29, 29], photoUrl: photo('photo-1768565422698-2faaefa61fcc') },
]

const base = { lat: 30.0444, lng: 31.2357 } // Cairo

function obd(speed: number, rpm: number, fuel: number, odo: number, extra: Partial<Vehicle['obd']> = {}): Vehicle['obd'] {
  return {
    ts: NOW.toISOString(), speedKmh: speed, rpm, coolantC: speed ? 89 : rpm ? 84 : 31,
    engineLoadPct: speed ? 38 : rpm ? 14 : 0, throttlePct: speed ? 22 : 0, fuelLevelPct: fuel,
    batteryV: rpm ? 13.9 : 12.5, odometerKm: odo, dtc: [], ...extra,
  }
}

type VSeed = [string, string, string, number, Vehicle['type'], string | null, MotionStatus, number, number, Vehicle['obd'], Partial<Vehicle>?]
const seeds: VSeed[] = [
  ['QTA 4821', 'Toyota', 'Hilux', 2022, 'Pickup', 'd1', 'moving', 0.031, 0.042, obd(118, 3900, 46, 84210, { coolantC: 97 })],
  ['RBN 1290', 'Hyundai', 'H100', 2021, 'Van', 'd2', 'moving', -0.022, 0.061, obd(64, 2300, 31, 121400)],
  ['MSR 7734', 'Isuzu', 'NPR', 2020, 'Light truck', 'd3', 'idle', 0.012, -0.035, obd(0, 820, 58, 164880)],
  ['GZA 3310', 'Mitsubishi', 'L200', 2023, 'Pickup', 'd4', 'moving', -0.041, -0.018, obd(52, 2100, 72, 38020)],
  ['ALX 9012', 'Toyota', 'Hiace', 2022, 'Minibus', null, 'parked', 0.048, -0.064, obd(0, 0, 88, 67350)],
  ['QTA 5567', 'Nissan', 'Navara', 2021, 'Pickup', 'd6', 'parked', 0.006, 0.088, obd(0, 0, 19, 98760, { dtc: ['P0171'] })],
  ['CAI 2201', 'Isuzu', 'D-Max', 2023, 'Pickup', 'd7', 'moving', -0.058, 0.022, obd(44, 1800, 64, 29870)],
  ['GZA 8890', 'Hyundai', 'H100', 2019, 'Van', 'd8', 'idle', 0.025, 0.012, obd(0, 790, 27, 188300, { dtc: ['P0301'] }), { lifecycle: 'maintenance' }],
  ['MSR 1145', 'Toyota', 'Hilux', 2020, 'Pickup', null, 'offline', -0.012, -0.079, obd(0, 0, 54, 142100)],
  ['RBN 6602', 'Mitsubishi', 'Canter', 2021, 'Light truck', null, 'parked', -0.033, 0.101, obd(0, 0, 81, 110560)],
  ['CAI 4478', 'Nissan', 'Urvan', 2022, 'Minibus', 'd3', 'moving', 0.064, 0.028, obd(89, 2700, 49, 72440)],
  ['ALX 3021', 'Toyota', 'Hiace', 2021, 'Minibus', 'd5', 'moving', -0.004, -0.052, obd(38, 1600, 66, 90210, { dtc: ['P0420'] })],
]

export const vehicles: Vehicle[] = seeds.map(([plate, make, model, year, type, driverId, status, dLat, dLng, o, extra], idx) => {
  const i = idx + 1
  return {
    id: `v${i}`, vin: `JTF${String(4800000 + i * 7919).padStart(8, '0')}EG${i}`, plate, make, model, year, type,
    lifecycle: 'active', engineHours: Math.round(o.odometerKm / 38), driverId, status,
    lat: base.lat + dLat, lng: base.lng + dLng, heading: (i * 67) % 360,
    lastServiceKm: Math.floor(o.odometerKm / 10000) * 10000 - (i % 3) * 1500, serviceIntervalKm: 10000,
    obd: o,
    fuelType: type === 'Pickup' ? 'Petrol' : 'Diesel',                                         // mock-only
    registeredAt: `${year}-${String(((i * 5) % 12) + 1).padStart(2, '0')}-${String(((i * 7) % 27) + 1).padStart(2, '0')}`, // mock-only
    ...extra,
  }
})

/* Fleet-wide totals. Demo: a 50-vehicle fleet (only 12 are modelled). Live API: counted from the
   real vehicles in applyDataset(). `let` so importers see the update (ES live binding). */
export let fleetTotal = 50
export const fleetCounts: Record<MotionStatus, number> = { moving: 27, idle: 8, parked: 11, offline: 4 }

export const alerts: Alert[] = [
  { alertId: 1042, type: 'possible_fuel_loss', vehicleId: 'v6', driverId: 'd6', detectedAt: ago(4), severity: 'high', status: 'new',
    anomalyScore: 0.91, observedLp100: 0, expectedLp100: 0, parkedDropL: 12.6, note: 'Parked fuel drop of 12.6 L detected with engine off. Please inspect the vehicle.',
    modelVersion: 'rule-v1', reviewedBy: null, reviewedAt: null },
  { alertId: 1041, type: 'driving_behavior', behavior: 'overspeed', vehicleId: 'v1', driverId: 'd1', detectedAt: ago(7), severity: 'high', status: 'new',
    anomalyScore: 0.88, observedLp100: 14.9, expectedLp100: 11.2, parkedDropL: 0, harshEvents: 7, note: '118 km/h in a 90 km/h zone for 2 min 40 s.',
    modelVersion: 'rule-v1', reviewedBy: null, reviewedAt: null },
  { alertId: 1040, type: 'driving_behavior', behavior: 'harsh_braking', vehicleId: 'v2', driverId: 'd2', detectedAt: ago(16), severity: 'medium', status: 'under_review',
    anomalyScore: 0.74, observedLp100: 12.1, expectedLp100: 11.0, parkedDropL: 0, harshEvents: 6, note: '6 harsh braking events in 40 min. Speed 72 → 18 km/h in 1.9 s.',
    modelVersion: 'rule-v1', reviewedBy: 'Ganna', reviewedAt: ago(10) },
  { alertId: 1039, type: 'high_consumption', vehicleId: 'v11', driverId: 'd3', detectedAt: ago(48), severity: 'medium', status: 'new',
    anomalyScore: 0.69, observedLp100: 17.8, expectedLp100: 11.4, parkedDropL: 0, note: 'Consumption 1.56× the expected rate for this speed and load.',
    modelVersion: 'iforest_v1', reviewedBy: null, reviewedAt: null },
  { alertId: 1038, type: 'sensor_check', vehicleId: 'v8', driverId: 'd8', detectedAt: ago(95), severity: 'low', status: 'new',
    anomalyScore: 0.58, observedLp100: 4.1, expectedLp100: 10.8, parkedDropL: 0, note: 'Reported consumption is below 0.5× expected. Fuel level sensor may need a check.',
    modelVersion: 'rule-v1', reviewedBy: null, reviewedAt: null },
  { alertId: 1037, type: 'driving_behavior', behavior: 'high_rpm', vehicleId: 'v11', driverId: 'd3', detectedAt: ago(130), severity: 'low', status: 'new',
    anomalyScore: 0.62, observedLp100: 13.2, expectedLp100: 11.4, parkedDropL: 0, harshEvents: 2, note: 'RPM above 4,200 for 45 s in low gear.',
    modelVersion: 'rule-v1', reviewedBy: null, reviewedAt: null },
  { alertId: 1036, type: 'possible_fuel_loss', vehicleId: 'v2', driverId: 'd2', detectedAt: daysAgo(1.2), severity: 'high', status: 'confirmed',
    anomalyScore: 0.86, observedLp100: 0, expectedLp100: 0, parkedDropL: 8.4, note: 'Parked fuel drop of 8.4 L detected overnight.',
    modelVersion: 'rule-v1', reviewedBy: 'Ganna', reviewedAt: daysAgo(1) },
  { alertId: 1035, type: 'high_consumption', vehicleId: 'v3', driverId: 'd3', detectedAt: daysAgo(2.1), severity: 'medium', status: 'dismissed',
    anomalyScore: 0.66, observedLp100: 16.2, expectedLp100: 10.9, parkedDropL: 0, note: 'Consumption 1.49× expected. (Dismissed: loaded with 2 t cargo)',
    modelVersion: 'iforest_v1', reviewedBy: 'Basma', reviewedAt: daysAgo(2) },
  { alertId: 1034, type: 'driving_behavior', behavior: 'overspeed', vehicleId: 'v1', driverId: 'd1', detectedAt: daysAgo(3), severity: 'medium', status: 'confirmed',
    anomalyScore: 0.81, observedLp100: 13.9, expectedLp100: 11.0, parkedDropL: 0, harshEvents: 4, note: '104 km/h in a 80 km/h zone for 4 min.',
    modelVersion: 'rule-v1', reviewedBy: 'Ganna', reviewedAt: daysAgo(2.9) },
]

export const fuelWeek: FuelDay[] = [
  { day: 'Sat', consumedL: 412, expectedL: 398 },
  { day: 'Sun', consumedL: 455, expectedL: 441 },
  { day: 'Mon', consumedL: 438, expectedL: 430 },
  { day: 'Tue', consumedL: 497, expectedL: 446 },
  { day: 'Wed', consumedL: 421, expectedL: 417 },
  { day: 'Thu', consumedL: 466, expectedL: 452 },
  { day: 'Fri', consumedL: 288, expectedL: 284 },
]

/** Stable small number per vehicle id: v12 → 12 for the demo ids, a hash for backend GUIDs. */
export function seedOf(id: string): number {
  const m = /^v(\d+)$/.exec(id)
  if (m) return Number(m[1])
  let h = 0
  for (const c of id) h = (h * 31 + c.charCodeAt(0)) >>> 0
  return (h % 997) + 13
}

/** Per-vehicle consumption this week (sample). FUTURE: needs a fuel summary endpoint. */
type FuelRow = { vehicleId: string; km: number; observedLp100: number; expectedLp100: number; litres: number }
function fuelRow(v: Vehicle): FuelRow {
  const i = (seedOf(v.id) - 1) % 12
  const km = v.status === 'offline' ? 0 : [610, 540, 380, 470, 120, 300, 520, 210, 0, 90, 650, 480][i]
  const expected = [11.2, 11.0, 13.8, 10.4, 10.9, 10.8, 10.1, 11.5, 10.8, 14.2, 11.4, 10.9][i]
  const factor = [1.18, 1.07, 1.03, 0.98, 1.0, 1.31, 0.97, 0.6, 1, 1.02, 1.42, 1.01][i]
  const observed = +(expected * factor).toFixed(1)
  return { vehicleId: v.id, km, observedLp100: observed, expectedLp100: expected, litres: Math.round((observed * km) / 100) }
}
export const fuelByVehicle: FuelRow[] = vehicles.map(fuelRow)

export const dtcEvents: DtcEvent[] = [
  { code: 'P0301', description: 'Cylinder 1 misfire detected', vehicleId: 'v8', since: ago(32), severity: 'high' },
  { code: 'P0171', description: 'System too lean (bank 1)', vehicleId: 'v6', since: daysAgo(1.5), severity: 'medium' },
  { code: 'P0420', description: 'Catalyst efficiency below threshold', vehicleId: 'v12', since: daysAgo(4), severity: 'low' },
]

export const maintenanceRecords: MaintenanceRecord[] = [
  { id: 'm1', vehicleId: 'v8', serviceDate: '2026-11-20', serviceType: 'Spark plugs + coils', cost: 2850, notes: 'Misfire persisted, re-check ignition' },
  { id: 'm2', vehicleId: 'v3', serviceDate: '2026-11-14', serviceType: 'Oil & filter change', cost: 1450, notes: '' },
  { id: 'm3', vehicleId: 'v1', serviceDate: '2026-11-02', serviceType: 'Brake pads (front)', cost: 2100, notes: 'Wear consistent with harsh braking' },
  { id: 'm4', vehicleId: 'v11', serviceDate: '2026-10-28', serviceType: 'Oil & filter change', cost: 1380, notes: '' },
  { id: 'm5', vehicleId: 'v5', serviceDate: '2026-10-19', serviceType: 'Tyres ×4', cost: 9600, notes: '' },
  // older history (before the last 30 days)
  { id: 'm6',  vehicleId: 'v1',  serviceDate: '2026-08-21', serviceType: 'Oil & filter change', cost: 1350, notes: '' },
  { id: 'm7',  vehicleId: 'v1',  serviceDate: '2026-05-09', serviceType: 'Tyre rotation + alignment', cost: 650, notes: '' },
  { id: 'm8',  vehicleId: 'v1',  serviceDate: '2026-02-14', serviceType: 'Air & cabin filters', cost: 480, notes: '' },
  { id: 'm9',  vehicleId: 'v2',  serviceDate: '2026-09-30', serviceType: 'Oil & filter change', cost: 1420, notes: '' },
  { id: 'm10', vehicleId: 'v2',  serviceDate: '2026-06-12', serviceType: 'Brake discs (rear)', cost: 3200, notes: '' },
  { id: 'm11', vehicleId: 'v3',  serviceDate: '2026-07-03', serviceType: 'Clutch kit', cost: 7800, notes: 'Heavy loads' },
  { id: 'm12', vehicleId: 'v4',  serviceDate: '2026-09-18', serviceType: 'First service (10,000 km)', cost: 0, notes: 'Under warranty' },
  { id: 'm13', vehicleId: 'v5',  serviceDate: '2026-04-02', serviceType: 'Oil & filter change', cost: 1500, notes: '' },
  { id: 'm14', vehicleId: 'v6',  serviceDate: '2026-08-11', serviceType: 'Fuel injector cleaning', cost: 1900, notes: '' },
  { id: 'm15', vehicleId: 'v7',  serviceDate: '2026-10-02', serviceType: 'Oil & filter change', cost: 1300, notes: '' },
  { id: 'm16', vehicleId: 'v8',  serviceDate: '2026-09-07', serviceType: 'Timing belt', cost: 4600, notes: '' },
  { id: 'm17', vehicleId: 'v9',  serviceDate: '2026-06-25', serviceType: 'Battery replacement', cost: 2400, notes: '' },
  { id: 'm18', vehicleId: 'v10', serviceDate: '2026-07-19', serviceType: 'Oil & filter change', cost: 1650, notes: '' },
  { id: 'm19', vehicleId: 'v12', serviceDate: '2026-09-12', serviceType: 'Oil & filter change', cost: 1450, notes: '' },
]

export const users: User[] = [
  { id: 'u1', name: 'Ganna', email: 'ganna@meeltech.app', role: 'Company Admin', mfa: true, lastLogin: ago(3), active: true },
  { id: 'u2', name: 'Basma', email: 'basma@meeltech.app', role: 'System Admin', mfa: true, lastLogin: ago(42), active: true },
  { id: 'u3', name: 'Jana', email: 'jana@meeltech.app', role: 'Fleet Manager', mfa: false, lastLogin: ago(300), active: true },
  { id: 'u4', name: 'Raghad', email: 'raghad@meeltech.app', role: 'Fleet Manager', mfa: true, lastLogin: daysAgo(1), active: true },
  { id: 'u5', name: 'Islam Fawzy', email: 'islam@meeltech.app', role: 'Maintenance Manager', mfa: false, lastLogin: daysAgo(3), active: true },
  { id: 'u6', name: 'Nour Ali', email: 'nour@meeltech.app', role: 'Fleet Manager', mfa: false, lastLogin: daysAgo(40), active: false },
]

export const auditLog: AuditEntry[] = [
  { id: 'l1', at: ago(2),    actor: 'Ganna',  action: 'alert.start_review', target: 'Alert #1040', ip: '41.65.12.8' },
  { id: 'l2', at: ago(10),   actor: 'Ganna',  action: 'login.success',      target: 'Web',          ip: '41.65.12.8' },
  { id: 'l3', at: ago(42),   actor: 'Basma',  action: 'trip.assign_driver',  target: 'Trip #T-2291 → Karim Mostafa', ip: '156.204.3.77' },
  { id: 'l4', at: ago(130),  actor: 'Basma',  action: 'user.role_change',   target: 'Jana: Viewer → Fleet Manager', ip: '156.204.3.77' },
  { id: 'l5', at: ago(300),  actor: 'Jana',   action: 'vehicle.update',     target: 'GZA 8890 status → Maintenance', ip: '197.38.90.14' },
  { id: 'l6', at: daysAgo(1),actor: 'Ganna',  action: 'alert.confirm',      target: 'Alert #1036', ip: '41.65.12.8' },
  { id: 'l7', at: daysAgo(2),actor: 'Basma',  action: 'alert.dismiss',      target: 'Alert #1035', ip: '156.204.3.77' },
  { id: 'l8', at: daysAgo(3),actor: 'Islam Fawzy', action: 'maintenance.create', target: 'GZA 8890 · Spark plugs', ip: '102.41.7.201' },
]

export const securityEvents: SecurityEvent[] = [
  { id: 's1', at: ago(18),  severity: 'high',   kind: 'failed_login',      source: 'Web login', detail: '9 failed logins for nour@meeltech.app from 185.220.101.4. Account is disabled; IP blocked for 1 h', resolved: false },
  { id: 's2', at: ago(55),  severity: 'medium', kind: 'new_location',      source: 'Jana',      detail: 'Login from a new country (Germany) on a new browser', resolved: false },
  { id: 's3', at: ago(95),  severity: 'medium', kind: 'permission_denied', source: 'Islam Fawzy', detail: 'Tried to open Users & roles 4 times without permission', resolved: false },
  { id: 's4', at: ago(240), severity: 'low',    kind: 'mfa_disabled',      source: 'Jana',      detail: 'Two-factor authentication is still off for a Fleet Manager account', resolved: false },
  { id: 's5', at: daysAgo(1),severity: 'medium',kind: 'bulk_export',       source: 'Raghad',    detail: 'Exported 3,412 trip records to CSV', resolved: true },
  { id: 's6', at: daysAgo(1.1),severity: 'low', kind: 'role_change',       source: 'Basma',     detail: 'Jana promoted to Fleet Manager', resolved: true },
]

/* Getters so they follow the current dataset (demo or live API). */
export const kpis = {
  get activeNow() { return dataSource.current === 'api' ? fleetCounts.moving + fleetCounts.idle : 35 },
  get openCritical() { return alerts.filter(a => a.severity === 'high' && (a.status === 'new' || a.status === 'under_review')).length },
  fuelTodayL: 288,        // FUTURE: no fuel summary endpoint yet
  fuelVsExpectedPct: 1.4, // FUTURE
  get avgRisk() { return drivers.length ? Math.round(drivers.reduce((s, d) => s + d.riskScore, 0) / drivers.length) : 0 },
}

export const driverById = (id: string | null) => drivers.find(d => d.id === id)
/** Never undefined: an alert can point at a vehicle that isn't in the list (e.g. deleted), so fall back to a placeholder. */
export const vehicleById = (id: string | null) => vehicles.find(x => x.id === id) ?? unknownVehicle(id ?? '?')
function unknownVehicle(id: string): Vehicle {
  return {
    id, vin: '—', plate: id.slice(0, 8).toUpperCase(), make: 'Unknown', model: 'vehicle', year: 0, type: 'Pickup', lifecycle: 'active',
    engineHours: 0, driverId: null, status: 'offline', lat: base.lat, lng: base.lng, heading: 0, lastServiceKm: 0, serviceIntervalKm: 10000,
    obd: obd(0, 0, 0, 0), fuelType: 'Diesel', registeredAt: '2020-01-01',
  }
}
/** Demo data is pinned to NOW (stable screenshots); live data is measured against the real clock. */
export const minutesSince = (iso: string) =>
  Math.max(0, Math.round(((dataSource.current === 'api' ? Date.now() : NOW.getTime()) - new Date(iso).getTime()) / 60000))

/* ---------- trips (sample) ---------- */

const places: Record<string, { address: string; dLat: number; dLng: number }> = {
  'Obour City':       { address: 'Industrial Zone A, Obour',           dLat: 0.155,  dLng: 0.24 },
  'Nasr City':        { address: 'Makram Ebeid St, Nasr City',         dLat: 0.02,   dLng: 0.10 },
  'Maadi':            { address: 'Road 9, Maadi',                      dLat: -0.085, dLng: 0.025 },
  '6th of October':   { address: '2nd Industrial Zone, 6th of October',dLat: -0.06,  dLng: -0.27 },
  'Sheikh Zayed':     { address: 'Arkan Plaza, Sheikh Zayed',          dLat: 0.0,    dLng: -0.22 },
  'New Cairo':        { address: '90th Street, New Cairo',             dLat: -0.03,  dLng: 0.22 },
  'Heliopolis':       { address: 'El Merghany St, Heliopolis',         dLat: 0.055,  dLng: 0.09 },
  'Giza':             { address: 'Pyramids Rd, Giza',                  dLat: -0.03,  dLng: -0.08 },
  'Shubra':           { address: 'Shubra St, Shubra',                  dLat: 0.07,   dLng: 0.0 },
  'Mokattam':         { address: 'Street 9, Mokattam',                 dLat: -0.03,  dLng: 0.07 },
  'Downtown':         { address: 'Talaat Harb St, Downtown',           dLat: 0.005,  dLng: -0.005 },
}
const place = (name: string) => ({ name, address: places[name].address, lat: base.lat + places[name].dLat, lng: base.lng + places[name].dLng })

/* Route = origin → gentle curve → destination (no real road routing yet). */
function curvedRoute(o: { lat: number; lng: number }, d: { lat: number; lng: number }, bendSign: number): [number, number][] {
  const pts: [number, number][] = []
  const n = 24
  for (let k = 0; k <= n; k++) {
    const t = k / n
    const bend = Math.sin(t * Math.PI) * 0.18 * bendSign + Math.sin(t * Math.PI * 3) * 0.03
    pts.push([o.lat + (d.lat - o.lat) * t + bend * (d.lng - o.lng), o.lng + (d.lng - o.lng) * t - bend * (d.lat - o.lat)])
  }
  return pts
}

const tripSeed: [string, string, string, string, number, string][] = [
  // vehicleId, origin, destination, cargo, distanceKm, eta (min from now)
  ['v1',  'Obour City', '6th of October', 'Building materials · 3.2 t', 64, '42'],
  ['v2',  'Nasr City', 'Giza', 'Retail parcels · 118 boxes', 26, '18'],
  ['v3',  'Shubra', 'New Cairo', 'Furniture · 1.8 t', 38, '55'],
  ['v4',  'Maadi', 'Sheikh Zayed', 'Spare parts · 640 kg', 41, '34'],
  ['v7',  'Heliopolis', 'Mokattam', 'Medical supplies · 22 crates', 19, '12'],
  ['v11', 'Downtown', 'Obour City', 'Staff shuttle · 12 seats', 33, '27'],
  ['v12', '6th of October', 'Maadi', 'Food boxes · 300 units', 47, '39'],
  ['v8',  'Giza', 'Nasr City', 'Electronics · 90 boxes', 29, '—'],
]

export const trips: Trip[] = tripSeed.map(([vid, from, to, cargo, km, eta], i) => {
  const v = vehicles.find(x => x.id === vid)!
  const o = place(from), d = place(to)
  const route = curvedRoute(o, d, i % 2 ? 1 : -1)
  const progress = [0.62, 0.41, 0.18, 0.55, 0.7, 0.36, 0.48, 0.3][i]
  const splitAt = Math.round(progress * (route.length - 1))
  v.lat = route[splitAt][0]; v.lng = route[splitAt][1]
  return {
    id: `T-${2280 + i}`, vehicleId: vid, driverId: v.driverId, status: 'InProgress',
    origin: o, destination: d, actualStart: ago(30 + i * 9), eta: eta === '—' ? null : ago(-Number(eta)),
    distanceKm: km, progress, cargo,
    stops: [
      { name: `Picked up · ${from}`, at: ago(30 + i * 9), done: true },
      { name: 'Checkpoint · Ring Road', at: ago(10 + i * 3), done: progress > 0.4 },
      { name: `Drop-off · ${to}`, at: eta === '—' ? ago(-60) : ago(-Number(eta)), done: false },
    ],
    route, splitAt,
  }
})

/* Put each vehicle's heading along its route, so the truck icon faces where it is going. */
for (const t of trips) {
  const v = vehicles.find(x => x.id === t.vehicleId)!
  const a = t.route[t.splitAt], b = t.route[Math.min(t.splitAt + 1, t.route.length - 1)]
  v.heading = (Math.atan2(b[1] - a[1], b[0] - a[0]) * 180) / Math.PI
}

export const tripByVehicle = (id: string) => trips.find(t => t.vehicleId === id)

/* ---------- per-vehicle history (sample) ----------
   Deterministic: seeded from the vehicle index so screenshots stay stable. */

/** Small deterministic pseudo-random in [0, 1). */
const rnd = (seed: number) => { const x = Math.sin(seed * 9301 + 49297) * 233280; return x - Math.floor(x) }
const vIndex = (id: string) => seedOf(id)

/** Fuel price used for cost per km (EGP / litre, Nov 2026 sample). mock-only */
export const fuelPriceEgp = { Diesel: 15.5, Petrol: 17.25 } as const

/** Daily km driven, oldest first (last `days` days, today last). FUTURE: from GPS trip summaries. */
export function dailyKmForVehicle(id: string, days: 7 | 30): { date: string; km: number }[] {
  const i = vIndex(id)
  const weekKm = fuelByVehicle.find(f => f.vehicleId === id)?.km ?? 0
  return Array.from({ length: days }, (_, k) => {
    const back = days - 1 - k
    const date = new Date(NOW.getTime() - back * 86400000).toISOString().slice(0, 10)
    const weekday = new Date(date).getUTCDay()
    const off = weekday === 5 ? 0.25 : 1 // Friday is light
    const km = weekKm === 0 ? 0 : Math.round((weekKm / 7) * off * (0.55 + rnd(i * 100 + back) * 0.9))
    return { date, km }
  })
}

const routePairs: [string, string][] = [
  ['Obour City', 'Nasr City'], ['Nasr City', 'Maadi'], ['Maadi', 'Giza'], ['Giza', '6th of October'], ['6th of October', 'Sheikh Zayed'],
  ['Heliopolis', 'New Cairo'], ['Shubra', 'Downtown'], ['Downtown', 'Mokattam'], ['New Cairo', 'Obour City'], ['Mokattam', 'Heliopolis'],
]
const distKm = (a: string, b: string) => {
  const p = places[a], q = places[b]
  return Math.max(6, Math.round(Math.hypot(p.dLat - q.dLat, p.dLng - q.dLng) * 118)) // ~straight line × road factor
}

/** Recent completed trips per vehicle, newest first. */
export function tripsForVehicle(id: string, count = 6): import('./types').PastTrip[] {
  const v = vehicles.find(x => x.id === id)
  if (!v || (fuelByVehicle.find(f => f.vehicleId === id)?.km ?? 0) === 0) return []
  const i = vIndex(id)
  const lp100 = fuelByVehicle.find(f => f.vehicleId === id)!.observedLp100
  return Array.from({ length: count }, (_, k) => {
    const [from, to] = routePairs[(i * 3 + k * 7) % routePairs.length]
    const km = distKm(from, to)
    const hoursBack = 5 + k * 19 + Math.round(rnd(i * 31 + k) * 6)
    return {
      id: `T-${2200 - i * 10 - k}`, vehicleId: id, driverId: v.driverId ?? drivers[(i + k) % drivers.length].id,
      from, to, startedAt: ago(hoursBack * 60), distanceKm: km,
      durationMin: Math.round(km * (2.1 + rnd(i * 7 + k) * 0.9)),
      fuelUsedL: +((km * lp100) / 100).toFixed(1),
    }
  })
}

export const maintenanceForVehicle = (id: string) =>
  maintenanceRecords.filter(r => r.vehicleId === id).sort((a, b) => b.serviceDate.localeCompare(a.serviceDate))
export const dtcForVehicle = (id: string) => dtcEvents.filter(d => d.vehicleId === id)
export const alertsForVehicle = (id: string) => alerts.filter(a => a.vehicleId === id).sort((a, b) => b.detectedAt.localeCompare(a.detectedAt))

/** Upcoming maintenance, derived from odometer and registration date. */
export function serviceScheduleForVehicle(v: Vehicle): import('./types').ServiceItem[] {
  const odo = v.obd.odometerKm
  const serviceLeft = v.serviceIntervalKm - (odo - v.lastServiceKm)
  const tyreEvery = 20000, lastTyreKm = v.lastServiceKm - 6000 // mock-only: last rotation 6,000 km before last service
  const tyreLeft = tyreEvery - (odo - lastTyreKm)
  // annual licence inspection on the registration anniversary
  const reg = new Date(v.registeredAt + 'T00:00:00Z')
  const next = new Date(Date.UTC(NOW.getUTCFullYear(), reg.getUTCMonth(), reg.getUTCDate()))
  if (next < NOW) next.setUTCFullYear(next.getUTCFullYear() + 1)
  const inspDays = Math.ceil((next.getTime() - NOW.getTime()) / 86400000)
  const kmItem = (label: string, left: number, every: number) => ({
    label, dueKm: left, overdue: left < 0, soon: left >= 0 && left <= 1500,
    detail: `Every ${fmtKm(every)} km`,
  })
  return [
    kmItem('Oil & filter service', serviceLeft, v.serviceIntervalKm),
    kmItem('Tyre rotation', tyreLeft, tyreEvery),
    { label: 'Licence inspection', dueDays: inspDays, overdue: false, soon: inspDays <= 30, detail: `Annual · ${next.toISOString().slice(0, 10)}` },
  ]
}
const fmtKm = (n: number) => n.toLocaleString('en-US')

/** Vehicle health 0–100: DTCs, service status, open alerts, coolant. */
export function healthForVehicle(v: Vehicle) {
  const reasons: string[] = []
  let score = 100
  for (const d of dtcForVehicle(v.id)) { const p = { high: 18, medium: 10, low: 5 }[d.severity]; score -= p; reasons.push(`${d.code} fault code`) }
  const left = v.serviceIntervalKm - (v.obd.odometerKm - v.lastServiceKm)
  if (left < 0) { score -= 15; reasons.push('Service overdue') } else if (left <= 1500) { score -= 5; reasons.push('Service due soon') }
  for (const a of alertsForVehicle(v.id).filter(a => a.status === 'new' || a.status === 'under_review')) {
    score -= { high: 10, medium: 6, low: 3 }[a.severity]
  }
  if (v.obd.coolantC > 95) { score -= 5; reasons.push('Coolant running hot') }
  if (v.lifecycle === 'maintenance') { score -= 5; reasons.push('In the workshop') }
  score = Math.max(0, Math.min(100, score))
  const label = score >= 80 ? 'Good' : score >= 60 ? 'Watch' : 'Poor'
  const tone = score >= 80 ? 'ok' : score >= 60 ? 'warn' : 'danger'
  return { score, label, tone: tone as 'ok' | 'warn' | 'danger', reasons }
}

/* ---------- per-driver helpers ---------- */

/** Display id, e.g. d1 → DRV-001. mock-only: the backend uses GUIDs. */
export const driverCode = (id: string) =>
  /^d\d+$/.test(id) ? `DRV-${id.slice(1).padStart(3, '0')}` : `DRV-${id.slice(0, 6).toUpperCase()}` // backend: first 6 chars of the GUID

/** The vehicle a driver is assigned to (prefers one on a trip). */
export const vehicleForDriver = (driverId: string) => {
  const mine = vehicles.filter(v => v.driverId === driverId)
  return mine.find(v => tripByVehicle(v.id)) ?? mine[0]
}
export const tripForDriver = (driverId: string) => trips.find(t => t.driverId === driverId)
export const alertsForDriver = (driverId: string) =>
  alerts.filter(a => a.driverId === driverId).sort((a, b) => b.detectedAt.localeCompare(a.detectedAt))

/** km per day this week (Sat → Fri), summing to kmThisWeek. FUTURE: from trip summaries. */
export function weeklyKmForDriver(d: Driver): { day: string; km: number }[] {
  const days = ['Sat', 'Sun', 'Mon', 'Tue', 'Wed', 'Thu', 'Fri']
  const i = seedOf(d.id.replace(/^d/, 'v'))
  const w = days.map((day, k) => (day === 'Fri' ? 0.3 : 0.6 + rnd(i * 50 + k) * 0.8))
  const sum = w.reduce((s, x) => s + x, 0)
  const km = w.map(x => Math.round((x / sum) * d.kmThisWeek))
  km[km.length - 2] += d.kmThisWeek - km.reduce((s, x) => s + x, 0) // rounding remainder
  return days.map((day, k) => ({ day, km: km[k] }))
}

/** Headline numbers for the vehicle detail page. */
export function vehicleKpis(v: Vehicle) {
  const i = vIndex(v.id)
  const fuel = fuelByVehicle.find(f => f.vehicleId === v.id)!
  const week = dailyKmForVehicle(v.id, 7)
  const tripsWeek = fuel.km === 0 ? 0 : Math.round(fuel.km / 42) + (i % 3)
  const activeDays = week.filter(d => d.km > 0).length
  // utilization: share of 10 working hours per day the engine was on (sample, deterministic)
  const utilization = fuel.km === 0 ? 0 : Math.min(96, Math.round((activeDays / 7) * 70 + rnd(i * 13) * 22))
  const fuelCostPerKm = (fuel.observedLp100 / 100) * fuelPriceEgp[v.fuelType]
  const serviceCostPerKm = 0.42 + (i % 4) * 0.06 // mock-only: maintenance spend spread per km
  return {
    lp100: fuel.observedLp100, expectedLp100: fuel.expectedLp100,
    tripsWeek, utilization, costPerKm: +(fuelCostPerKm + serviceCostPerKm).toFixed(2),
    weekKm: week.map(d => d.km),
  }
}

/* ---------- dataset switch: demo data ↔ live API ----------
   Pages and helpers read the exported arrays above. The data provider (src/api/DataProvider.tsx)
   swaps their contents in place, so every helper (tripByVehicle, driverById, …) follows along. */

export type DataSourceState = { current: 'mock' | 'api' }
export const dataSource: DataSourceState = { current: 'mock' }

export interface Dataset {
  vehicles: Vehicle[]
  drivers: Driver[]
  trips: Trip[]
  alerts: Alert[]
  dtcEvents: DtcEvent[]
  maintenanceRecords: MaintenanceRecord[]
}

const demo: Dataset & { fuelByVehicle: FuelRow[]; fleetCounts: Record<MotionStatus, number> } = {
  vehicles: vehicles.slice(), drivers: drivers.slice(), trips: trips.slice(), alerts: alerts.slice(),
  dtcEvents: dtcEvents.slice(), maintenanceRecords: maintenanceRecords.slice(),
  fuelByVehicle: fuelByVehicle.slice(), fleetCounts: { ...fleetCounts },
}
export const demoDataset = (): Dataset => demo

const replace = <T,>(target: T[], next: T[]) => { target.splice(0, target.length, ...next) }

export function applyDataset(ds: Dataset, source: 'mock' | 'api') {
  dataSource.current = source
  replace(vehicles, ds.vehicles)
  replace(drivers, ds.drivers)
  replace(trips, ds.trips)
  replace(alerts, ds.alerts)
  replace(dtcEvents, ds.dtcEvents)
  replace(maintenanceRecords, ds.maintenanceRecords)
  if (source === 'mock') {
    replace(fuelByVehicle, demo.fuelByVehicle)
    Object.assign(fleetCounts, demo.fleetCounts)
    fleetTotal = 50
  } else {
    replace(fuelByVehicle, ds.vehicles.map(fuelRow))
    const c: Record<MotionStatus, number> = { moving: 0, idle: 0, parked: 0, offline: 0 }
    for (const v of ds.vehicles) c[v.status]++
    Object.assign(fleetCounts, c)
    fleetTotal = ds.vehicles.length
  }
}

export function appendVehicle(v: Vehicle) {
  vehicles.unshift(v)
  demo.vehicles.unshift(v)
  const fr = fuelRow(v)
  fuelByVehicle.unshift(fr)
  demo.fuelByVehicle.unshift(fr)
  fleetCounts[v.status] = (fleetCounts[v.status] ?? 0) + 1
  demo.fleetCounts[v.status] = (demo.fleetCounts[v.status] ?? 0) + 1
  fleetTotal += 1
}

export function appendDriver(d: Driver) {
  drivers.unshift(d)
  demo.drivers.unshift(d)
}
