namespace Fleet.Shared.Contracts.IntegrationEvents;

/// <summary>
/// Published when a vehicle enters a tenant geofence boundary.
/// </summary>
public record GeofenceEntered(
    Guid VehicleId,
    Guid GeofenceId,
    Guid TenantId,
    double Latitude,
    double Longitude,
    DateTimeOffset Timestamp
);
