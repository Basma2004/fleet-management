namespace Fleet.Shared.Contracts.IntegrationEvents;

/// <summary>
/// Published whenever a vehicle reports a new GPS ping.
/// Consumed by Trip Service (Hybrid Trip Lifecycle) and real-time tracking consumers.
/// </summary>
public record VehiclePositionUpdated(
    Guid VehicleId,
    Guid TenantId,
    double Latitude,
    double Longitude,
    double? SpeedKph,
    double? Heading,
    bool? Ignition,
    float? OdometerKm,
    DateTimeOffset Timestamp
);
