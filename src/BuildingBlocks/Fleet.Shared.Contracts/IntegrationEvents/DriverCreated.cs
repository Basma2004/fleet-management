namespace Fleet.Shared.Contracts.IntegrationEvents;

/// <summary>
/// Published when a new driver profile is created.
/// </summary>
public record DriverCreated(
    Guid DriverId,
    Guid TenantId,
    string FullName,
    DateOnly LicenseExpiry,
    DateTimeOffset Timestamp
);
