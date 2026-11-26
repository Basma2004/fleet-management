namespace Fleet.TripService.Application.Clients;

public record DriverAvailabilityInfo(
    bool IsAvailable,
    bool IsLicenseValid,
    string Status);

public record AvailableDriverInfo(
    Guid Id,
    string FullName,
    string Status);

public record VehiclePositionInfo(
    double Lat,
    double Lon,
    DateTimeOffset LastUpdated,
    bool IsStale);

public record VehicleInfo(
    Guid Id,
    string Status,
    string? Type,
    string? DeviceId);
