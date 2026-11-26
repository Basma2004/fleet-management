namespace Fleet.DriverService.Application.DTOs;

public record CreateDriverRequest(
    string FullName,
    string LicenseNumber,
    DateOnly LicenseExpiry,
    string? Phone,
    string? Email
);

public record UpdateDriverRequest(
    string FullName,
    string LicenseNumber,
    DateOnly LicenseExpiry,
    string? Phone,
    string? Email
);

public record ChangeDriverStatusRequest(
    string Status
);
