/* Frontend domain types.
   Shapes follow the backend (Basma2004/fleet-management) where an endpoint exists,
   so the future src/api/adapters.ts stays thin. Fields marked FUTURE have no
   backend source yet (see backend-analysis.md §9) and stay on mock data. */

export type MotionStatus = 'moving' | 'idle' | 'parked' | 'offline'      // derived from GPS
export type VehicleLifecycle = 'active' | 'maintenance' | 'retired'      // VehicleResponse.status 0|1|2
export type VehicleStatus = MotionStatus

/** Raw OBD-II snapshot. FUTURE: needs GET /telemetry/latest. */
export interface ObdReading {
  ts: string
  speedKmh: number        // PID 0x0D
  rpm: number             // PID 0x0C
  coolantC: number        // PID 0x05
  engineLoadPct: number   // PID 0x04
  throttlePct: number     // PID 0x11
  fuelLevelPct: number    // PID 0x2F
  batteryV: number        // PID 0x42
  odometerKm: number
  dtc: string[]
}

export interface Vehicle {
  id: string
  vin: string
  plate: string           // plateNumber
  make: string
  model: string
  year: number
  type: 'Pickup' | 'Van' | 'Light truck' | 'Minibus'
  lifecycle: VehicleLifecycle
  engineHours: number
  driverId: string | null // from active trip
  status: MotionStatus
  lat: number
  lng: number
  heading: number
  lastServiceKm: number
  serviceIntervalKm: number
  obd: ObdReading
  fuelType: 'Diesel' | 'Petrol' // FUTURE: not in VehicleResponse yet
  registeredAt: string          // YYYY-MM-DD, first registration. FUTURE: not in VehicleResponse yet
}

/** A finished trip (Trip service: TripResponse with status Completed). fuelUsedL is FUTURE (from OBD fuel level). */
export interface PastTrip {
  id: string
  vehicleId: string
  driverId: string | null
  from: string
  to: string
  startedAt: string
  distanceKm: number
  durationMin: number
  fuelUsedL: number
}

/** One upcoming maintenance item, derived from odometer / dates. */
export interface ServiceItem { label: string; detail: string; dueKm?: number; dueDays?: number; overdue: boolean; soon: boolean }

export type DriverStatus = 'Available' | 'OnTrip' | 'OffDuty' | 'Unavailable'

export interface Driver {
  id: string
  name: string            // fullName
  licenseNumber: string
  licenseExpiry: string   // YYYY-MM-DD
  phone: string
  status: DriverStatus
  riskScore: number       // FUTURE: AI team, 0–100
  tripsThisWeek: number
  kmThisWeek: number
  events: { overspeed: number; harshBraking: number; highRpm: number; idleMin: number }
  riskTrend: number[]     // last 8 weeks
  photoUrl?: string       // profile photo; UI falls back to initials
}

/* ---------- AI alerts (Fuel service) ---------- */
export type AlertType = 'possible_fuel_loss' | 'high_consumption' | 'driving_behavior' | 'sensor_check'
export type BehaviorKind = 'overspeed' | 'harsh_braking' | 'high_rpm'
export type Severity = 'low' | 'medium' | 'high'
export type AlertStatus = 'new' | 'under_review' | 'confirmed' | 'dismissed'

export interface Alert {
  alertId: number
  type: AlertType
  behavior?: BehaviorKind             // FUTURE: only for driving_behavior
  vehicleId: string                   // tenantVehicleId
  driverId: string | null             // derived from trip at detectedAt
  detectedAt: string
  severity: Severity
  status: AlertStatus
  anomalyScore: number                // ~0.5–0.95, not a probability
  observedLp100: number
  expectedLp100: number
  parkedDropL: number
  harshEvents?: number
  note: string
  modelVersion: 'rule-v1' | 'iforest_v1'
  reviewedBy: string | null
  reviewedAt: string | null
}

export interface FuelDay { day: string; consumedL: number; expectedL: number }

export interface MaintenanceRecord { id: string; vehicleId: string; serviceDate: string; serviceType: string; cost: number; notes: string }
export interface DtcEvent { code: string; description: string; vehicleId: string; since: string; severity: Severity }

export type Role = 'System Admin' | 'Company Admin' | 'Fleet Manager' | 'Maintenance Manager'
export interface User { id: string; name: string; email: string; role: Role; mfa: boolean; lastLogin: string; active: boolean }

export interface AuditEntry { id: string; at: string; actor: string; action: string; target: string; ip: string }
export interface SecurityEvent {
  id: string; at: string; severity: Severity
  kind: 'failed_login' | 'new_location' | 'permission_denied' | 'bulk_export' | 'role_change' | 'mfa_disabled'
  source: string; detail: string; resolved: boolean
}

/** Trip (Trip service: TripResponse) plus the route drawn on the map. */
export interface Place { name: string; address: string; lat: number; lng: number }
export interface Trip {
  id: string
  vehicleId: string
  driverId: string | null
  status: 'Planned' | 'InProgress' | 'Completed'
  origin: Place
  destination: Place
  actualStart: string | null
  eta: string | null
  distanceKm: number
  progress: number          // 0–1 of distance covered
  cargo: string
  stops: { name: string; at: string; done: boolean }[]
  route: [number, number][] // polyline, origin → destination
  splitAt: number           // index in route where the vehicle is now
}
