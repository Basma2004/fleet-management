namespace Fleet.Shared.Contracts.IntegrationEvents;

/// <summary>
/// Published when a driver's availability or duty status changes.
/// Consumed by Trip Service to keep dispatch availability in sync.
/// </summary>
public record DriverStatusChanged(
    Guid DriverId,
    Guid TenantId,
    string PreviousStatus,
    string NewStatus,
    DateTimeOffset Timestamp
);
