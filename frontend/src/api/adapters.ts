/* Backend DTOs → the app's domain types (src/data/types.ts), plus the live-data loader.
   Fields the backend doesn't have yet are filled from the demo data (matched by plate / name)
   or with neutral defaults; the UI marks those widgets with <SampleBadge />. */
import { api } from './client'
import { snapTrip } from './routing'
import type { DriverDto, FuelAlertDto, LocationDto, MaintenanceRecordDto, PagedResult, TrackPointDto, TripDto, VehicleDto } from './dto'
import { demoDataset, seedOf, type Dataset } from '../data/mock'
import type {
  Alert, AlertStatus, AlertType, Driver, DriverStatus, MaintenanceRecord, MotionStatus, Severity, Trip, Vehicle, VehicleLifecycle,
} from '../data/types'

const CAIRO = { lat: 30.0444, lng: 31.2357 }

/* ---------- enums ---------- */
const enumName = (v: number | string, names: string[]) => (typeof v === 'number' ? names[v] : v) ?? String(v)

export const toLifecycle = (s: number | string): VehicleLifecycle =>
  ({ Active: 'active', Maintenance: 'maintenance', Retired: 'retired' } as const)[enumName(s, ['Active', 'Maintenance', 'Retired']) as 'Active'] ?? 'active'

export const toAlertType = (t: number | string): AlertType =>
  ({ PossibleFuelLoss: 'possible_fuel_loss', HighConsumption: 'high_consumption', DrivingBehavior: 'driving_behavior', SensorCheck: 'sensor_check' } as const)[
    enumName(t, ['PossibleFuelLoss', 'HighConsumption', 'DrivingBehavior', 'SensorCheck']) as 'PossibleFuelLoss'] ?? 'high_consumption'

export const toSeverity = (s: number | string): Severity =>
  ({ Low: 'low', Medium: 'medium', High: 'high' } as const)[enumName(s, ['Low', 'Medium', 'High']) as 'Low'] ?? 'low'

export const toAlertStatus = (s: number | string): AlertStatus =>
  ({ New: 'new', UnderReview: 'under_review', Confirmed: 'confirmed', Dismissed: 'dismissed' } as const)[
    enumName(s, ['New', 'UnderReview', 'Confirmed', 'Dismissed']) as 'New'] ?? 'new'

const toDriverStatus = (s: string): DriverStatus =>
  (['Available', 'OnTrip', 'OffDuty', 'Unavailable'] as const).find(x => x.toLowerCase() === s.toLowerCase()) ?? 'Unavailable'

const toVehicleType = (t: string | null): Vehicle['type'] => {
  const s = (t ?? '').toLowerCase()
  if (s.includes('pick')) return 'Pickup'
  if (s.includes('mini') || s.includes('bus')) return 'Minibus'
  if (s.includes('van')) return 'Van'
  return 'Light truck'
}

/** Motion status from the last GPS fix. */
export function motionStatus(loc?: LocationDto): MotionStatus {
  if (!loc || loc.isStale) return 'offline'
  if ((loc.speedKph ?? 0) > 5) return 'moving'
  if (loc.ignition) return 'idle'
  return 'parked'
}

/* ---------- geometry ---------- */
const km = (a: { lat: number; lng: number }, b: { lat: number; lng: number }) => {
  const R = 6371, r = Math.PI / 180
  const dLat = (b.lat - a.lat) * r, dLng = (b.lng - a.lng) * r
  const h = Math.sin(dLat / 2) ** 2 + Math.cos(a.lat * r) * Math.cos(b.lat * r) * Math.sin(dLng / 2) ** 2
  return 2 * R * Math.asin(Math.sqrt(h))
}

/* ---------- entities ---------- */
export function toVehicle(dto: VehicleDto, loc: LocationDto | undefined, activeTrip: TripDto | undefined): Vehicle {
  const demo = demoDataset().vehicles.find(v => v.plate === dto.plateNumber) // sample OBD values, matched by plate
  const status = motionStatus(loc)
  const odo = Math.round(dto.odometerKm)
  const type = toVehicleType(dto.type)
  const speed = status === 'moving' ? Math.round(loc?.speedKph ?? 0) : 0
  const rpm = status === 'moving' ? 1400 + speed * 22 : status === 'idle' ? 800 : 0
  const sampleObd = demo?.obd
  return {
    id: dto.id,
    vin: dto.vin,
    plate: dto.plateNumber,
    make: dto.make ?? '—',
    model: dto.model ?? '',
    year: dto.year ?? 0,
    type,
    lifecycle: toLifecycle(dto.status),
    engineHours: Math.round(dto.engineHours),
    driverId: activeTrip?.driverId ?? null,
    status,
    lat: loc?.lat ?? CAIRO.lat,
    lng: loc?.lon ?? CAIRO.lng,
    heading: loc?.heading ?? 0,
    // FUTURE: the backend stores service records but not the odometer at service time
    lastServiceKm: Math.floor(odo / 10000) * 10000 - (seedOf(dto.id) % 3) * 1500,
    serviceIntervalKm: 10000,
    obd: {
      // speed + odometer are real (GPS / vehicle service); the rest is sample until GET /telemetry/latest exists
      ts: loc?.lastUpdated ?? dto.updatedAt,
      speedKmh: speed,
      rpm, // estimated from speed until real PIDs are stored
      coolantC: status === 'parked' || status === 'offline' ? 31 : sampleObd?.coolantC ?? 88,
      engineLoadPct: status === 'moving' ? sampleObd?.engineLoadPct || 36 : status === 'idle' ? 14 : 0,
      throttlePct: status === 'moving' ? 22 : 0,
      fuelLevelPct: sampleObd?.fuelLevelPct ?? 60,
      batteryV: status === 'moving' || status === 'idle' ? 13.9 : 12.5,
      odometerKm: odo,
      dtc: sampleObd?.dtc ?? [],
    },
    fuelType: type === 'Pickup' ? 'Petrol' : 'Diesel', // FUTURE: not in VehicleResponse
    registeredAt: dto.year ? `${dto.year}-01-01` : dto.createdAt.slice(0, 10), // FUTURE
  }
}

export function toDriver(dto: DriverDto): Driver {
  const demo = demoDataset().drivers.find(d => d.name.toLowerCase() === dto.fullName.toLowerCase())
  const s = seedOf(dto.id)
  return {
    id: dto.id,
    name: dto.fullName,
    licenseNumber: dto.licenseNumber,
    licenseExpiry: dto.licenseExpiry,
    phone: dto.phone ?? '—',
    status: toDriverStatus(dto.status),
    // FUTURE (AI team): risk score and behaviour events have no endpoint yet → sample, matched by name
    riskScore: demo?.riskScore ?? 20 + (s % 50),
    tripsThisWeek: demo?.tripsThisWeek ?? 5 + (s % 9),
    kmThisWeek: demo?.kmThisWeek ?? 400 + (s % 700),
    events: demo?.events ?? { overspeed: s % 4, harshBraking: s % 3, highRpm: s % 5, idleMin: 30 + (s % 90) },
    riskTrend: demo?.riskTrend ?? Array.from({ length: 8 }, (_, k) => 20 + ((s + k * 3) % 50)),
    photoUrl: demo?.photoUrl, // real drivers have no photo: reuse the demo portrait when the name matches
  }
}

export function toMaintenance(dto: MaintenanceRecordDto): MaintenanceRecord {
  return { id: dto.id, vehicleId: dto.vehicleId, serviceDate: dto.serviceDate, serviceType: dto.serviceType, cost: dto.cost ?? 0, notes: dto.notes ?? '' }
}

const placeName = (p: TripDto['origin']) => p.address?.split(',')[0]?.trim() || `${p.lat.toFixed(3)}, ${p.lon.toFixed(3)}`

export function toTrip(dto: TripDto, vehicle: Vehicle | undefined, track: TrackPointDto[]): Trip {
  const origin = { name: placeName(dto.origin), address: dto.origin.address ?? '', lat: dto.origin.lat, lng: dto.origin.lon }
  const destination = { name: placeName(dto.destination), address: dto.destination.address ?? '', lat: dto.destination.lat, lng: dto.destination.lon }
  const here = vehicle ? { lat: vehicle.lat, lng: vehicle.lng } : origin
  // route = GPS track so far (real) + straight line to the destination (no road routing yet)
  const done: [number, number][] = track.length
    ? track.map(p => [p.lat, p.lon] as [number, number])
    : [[origin.lat, origin.lng], [here.lat, here.lng]]
  const route: [number, number][] = [...done, [destination.lat, destination.lng]]
  const total = km(origin, destination)
  const left = km(here, destination)
  const progress = total > 0 ? Math.min(0.99, Math.max(0, 1 - left / total)) : 0
  return {
    id: `T-${dto.id.slice(0, 6).toUpperCase()}`,
    vehicleId: dto.vehicleId ?? '',
    driverId: dto.driverId,
    status: dto.status === 'InProgress' ? 'InProgress' : dto.status === 'Completed' ? 'Completed' : 'Planned',
    origin, destination,
    actualStart: dto.actualStart,
    eta: dto.plannedEnd,
    distanceKm: Math.max(1, Math.round(dto.distanceKm ?? total * 1.25)), // road distance ≈ 1.25 × straight line
    progress,
    cargo: dto.requiredVehicleType ? `${dto.requiredVehicleType} load` : 'Cargo not recorded', // FUTURE: no cargo field
    stops: [
      { name: `Picked up · ${origin.name}`, at: dto.actualStart ?? dto.plannedStart, done: true },
      { name: `Drop-off · ${destination.name}`, at: dto.plannedEnd, done: false },
    ],
    route,
    splitAt: done.length - 1,
  }
}

export function toAlert(dto: FuelAlertDto, driverIdByVehicle: Map<string, string | null>): Alert {
  return {
    alertId: dto.alertId,
    type: toAlertType(dto.alertType),
    // backend has no behaviour kind (overspeed / braking / RPM); the UI shows "Driving behavior"
    vehicleId: dto.tenantVehicleId,
    driverId: driverIdByVehicle.get(dto.tenantVehicleId) ?? null, // from the active trip (no historic link yet)
    detectedAt: dto.detectedAt,
    severity: toSeverity(dto.severity),
    status: toAlertStatus(dto.status),
    anomalyScore: dto.anomalyScore,
    observedLp100: dto.observedLp100,
    expectedLp100: dto.expectedLp100,
    parkedDropL: dto.parkedDropL,
    note: dto.note ?? '',
    modelVersion: dto.modelVersion === 'iforest_v1' ? 'iforest_v1' : 'rule-v1',
    reviewedBy: dto.reviewedBy,
    reviewedAt: dto.reviewedAt,
  }
}

/* ---------- loader ---------- */
const list = async <T,>(p: Promise<PagedResult<T> | T[]>) => { const r = await p; return Array.isArray(r) ? r : r.items }
const optional = <T,>(p: Promise<T>) => p.catch(() => undefined)

/** Loads everything the dashboard needs from the 5 services. Throws if a core service is down. */
export async function loadLiveDataset(withTracks = true): Promise<Dataset> {
  const [vDtos, dDtos, tDtos, aDtos] = await Promise.all([
    list(api<PagedResult<VehicleDto>>('vehicle', '/api/v1/vehicles?page=1&pageSize=200')),
    list(api<PagedResult<DriverDto>>('driver', '/api/v1/drivers?page=1&pageSize=200')),
    list(api<PagedResult<TripDto>>('trip', '/api/v1/trips?status=InProgress&page=1&pageSize=200')),
    api<FuelAlertDto[]>('fuel', '/api/v1/fuel/alerts?page=1&pageSize=200'),
  ])
  const locs = await Promise.all(vDtos.map(v => optional(api<LocationDto>('gps', `/api/v1/vehicles/${v.id}/location`))))
  const tripByVehicle = new Map(tDtos.filter(t => t.vehicleId).map(t => [t.vehicleId!, t]))
  const vehicles = vDtos.map((v, i) => toVehicle(v, locs[i], tripByVehicle.get(v.id)))

  const now = new Date()
  const tracks = withTracks
    ? await Promise.all(tDtos.map(t => !t.vehicleId ? Promise.resolve([] as TrackPointDto[]) : optional(list(api<PagedResult<TrackPointDto>>('gps',
        `/api/v1/vehicles/${t.vehicleId}/track?from=${encodeURIComponent(t.actualStart ?? t.plannedStart)}&to=${encodeURIComponent(now.toISOString())}&page=1&pageSize=500`)))
        .then(x => x ?? [])))
    : tDtos.map(() => [] as TrackPointDto[])
  const tripDtos = tDtos.filter(t => t.vehicleId)
  const trips = tripDtos.map(t => toTrip(t, vehicles.find(v => v.id === t.vehicleId), tracks[tDtos.indexOf(t)]))
  // follow the streets: OSRM route split at the vehicle (cached, so only the first load waits for it)
  await Promise.all(trips.map(t => snapTrip(t, vehicles.find(v => v.id === t.vehicleId), 'live')))

  const maint = await Promise.all(vDtos.map(v => optional(list(api<PagedResult<MaintenanceRecordDto>>('vehicle', `/api/v1/vehicles/${v.id}/maintenance?page=1&pageSize=50`)))))
  const driverIdByVehicle = new Map(vehicles.map(v => [v.id, v.driverId]))

  return {
    vehicles,
    drivers: dDtos.filter(d => d.isActive !== false).map(toDriver),
    trips,
    alerts: aDtos.map(a => toAlert(a, driverIdByVehicle)).sort((a, b) => b.detectedAt.localeCompare(a.detectedAt)),
    dtcEvents: [], // FUTURE: no DTC endpoint (raw OBD-II PIDs are not stored)
    maintenanceRecords: maint.flatMap(m => (m ?? []).map(toMaintenance)),
  }
}

/** Review workflow: confirm/dismiss are only allowed from UnderReview, so start the review first. */
export async function reviewAlert(alertId: number, action: 'start_review' | 'confirm' | 'dismiss', note?: string, currentStatus?: AlertStatus) {
  if (action !== 'start_review' && currentStatus === 'new') {
    await api('fuel', `/api/v1/fuel/alerts/${alertId}/status`, { method: 'PATCH', body: JSON.stringify({ action: 'start_review' }) })
  }
  return api<{ alertId: number; status: string }>('fuel', `/api/v1/fuel/alerts/${alertId}/status`, {
    method: 'PATCH', body: JSON.stringify({ action, note: note || undefined }),
  })
}
