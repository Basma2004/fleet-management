namespace Fleet.DriverService.Application.DTOs;

public record DriverResponse(
    Guid Id,
    Guid TenantId,
    string FullName,
    string LicenseNumber,
    DateOnly LicenseExpiry,
    string? Phone,
    string? Email,
    string Status,
    bool IsActive,
    bool IsLicenseValid,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt
);

public record AvailableDriverResponse(
    Guid Id,
    string FullName,
    string Status,
    DateOnly LicenseExpiry
);

public record DriverAvailabilityCheckResponse(
    bool IsAvailable,
    bool IsLicenseValid,
    string Status
);
