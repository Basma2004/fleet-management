namespace Fleet.Shared.Contracts.IntegrationEvents;

/// <summary>
/// Published when a driver profile is soft-deleted (deactivated).
/// </summary>
public record DriverDeleted(
    Guid DriverId,
    Guid TenantId,
    DateTimeOffset Timestamp
);
