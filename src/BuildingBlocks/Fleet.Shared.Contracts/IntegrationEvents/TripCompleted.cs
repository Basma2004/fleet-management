namespace Fleet.Shared.Contracts.IntegrationEvents;

/// <summary>
/// Published when a Scheduled or AutoRecorded trip completes.
/// Consumed by Driver Service (returns driver to Available), Maintenance, and Audit Service.
/// </summary>
public record TripCompleted(
    Guid TripId,
    Guid TenantId,
    Guid? DriverId,
    Guid VehicleId,
    string TripType,
    decimal? DistanceKm,
    int DurationMinutes,
    DateTimeOffset CompletedAt
);
