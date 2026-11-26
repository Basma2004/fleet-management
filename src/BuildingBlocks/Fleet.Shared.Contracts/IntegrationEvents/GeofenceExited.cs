namespace Fleet.Shared.Contracts.IntegrationEvents;

/// <summary>
/// Published when a vehicle exits a tenant geofence boundary.
/// </summary>
public record GeofenceExited(
    Guid VehicleId,
    Guid GeofenceId,
    Guid TenantId,
    double Latitude,
    double Longitude,
    DateTimeOffset Timestamp
);
