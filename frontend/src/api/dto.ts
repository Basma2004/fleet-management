/* Raw backend DTOs, exactly as the services return them (camelCase JSON).
   Source: Basma2004/fleet-management (Phase 6). Enums arrive as numbers unless noted. */

export interface PagedResult<T> {
  items: T[]
  totalCount: number
  page: number
  pageSize: number
  totalPages?: number
}

/** Vehicle service: VehicleResponse. status: 0 Active, 1 Maintenance, 2 Retired. */
export interface VehicleDto {
  id: string
  tenantId: string
  vin: string
  plateNumber: string
  make: string | null
  model: string | null
  year: number | null
  type: string | null
  status: number | string
  odometerKm: number
  engineHours: number
  deviceId: string | null
  createdAt: string
  updatedAt: string
}

export interface MaintenanceRecordDto {
  id: string
  vehicleId: string
  serviceDate: string // YYYY-MM-DD
  serviceType: string
  cost: number | null
  notes: string | null
  createdAt: string
}

/** Driver service: DriverResponse. status is a string: Available | OnTrip | OffDuty | Unavailable. */
export interface DriverDto {
  id: string
  tenantId: string
  fullName: string
  licenseNumber: string
  licenseExpiry: string // YYYY-MM-DD
  phone: string | null
  email: string | null
  status: string
  isActive: boolean
  isLicenseValid: boolean
  createdAt: string
  updatedAt: string
}

/** GPS service: GET /api/v1/vehicles/{id}/location */
export interface LocationDto {
  lat: number
  lon: number
  speedKph: number | null
  heading: number | null
  ignition: boolean | null
  lastUpdated: string
  isStale: boolean
}

/** GPS service: GET /api/v1/vehicles/nearby */
export interface NearbyDto {
  vehicleId: string
  lat: number
  lon: number
  distanceMeters: number
  speedKph: number | null
  lastUpdated: string
}

/** GPS service: GET /api/v1/vehicles/{id}/track (PagedResult of these) */
export interface TrackPointDto { time: string; lat: number; lon: number; speedKph: number | null; heading: number | null }

/** Trip service: TripResponse. status/tripType are strings (Planned | Assigned | InProgress | Completed | Cancelled). */
export interface TripDto {
  id: string
  tenantId: string
  tripType: string
  origin: { lat: number; lon: number; address?: string | null }
  destination: { lat: number; lon: number; address?: string | null }
  plannedStart: string
  plannedEnd: string
  actualStart: string | null
  actualEnd: string | null
  status: string
  driverId: string | null
  vehicleId: string | null
  requiredVehicleType: string | null
  distanceKm: number | null
  durationMinutes: number | null
  createdAt: string
  updatedAt: string
}

/** Fuel service: FuelAlert entity, returned raw (plain array, not paged).
    alertType 0 PossibleFuelLoss, 1 HighConsumption, 2 DrivingBehavior, 3 SensorCheck
    severity 0 Low, 1 Medium, 2 High · status 0 New, 1 UnderReview, 2 Confirmed, 3 Dismissed */
export interface FuelAlertDto {
  alertId: number
  tenantVehicleId: string
  deviceVehicleId: number
  tenantId: string
  readingId: number
  detectedAt: string
  alertType: number | string
  severity: number | string
  anomalyScore: number
  observedLp100: number
  expectedLp100: number
  parkedDropL: number
  status: number | string
  note: string | null
  modelVersion: string
  reviewedBy: string | null
  reviewedAt: string | null
}

export type ReviewAction = 'start_review' | 'confirm' | 'dismiss'
