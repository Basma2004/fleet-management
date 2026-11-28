namespace Fleet.Shared.Contracts.IntegrationEvents;

/// <summary>
/// Published when a driver's profile details (name, license, contact info) are updated.
/// </summary>
public record DriverUpdated(
    Guid DriverId,
    Guid TenantId,
    string FullName,
    DateOnly LicenseExpiry,
    DateTimeOffset Timestamp
);
