namespace Fleet.TripService.Application.DTOs;

public record TripResponse(
    Guid Id,
    Guid TenantId,
    string TripType,
    LocationDto Origin,
    LocationDto Destination,
    DateTimeOffset PlannedStart,
    DateTimeOffset PlannedEnd,
    DateTimeOffset? ActualStart,
    DateTimeOffset? ActualEnd,
    string Status,
    Guid? DriverId,
    Guid? VehicleId,
    string? RequiredVehicleType,
    decimal? DistanceKm,
    int? DurationMinutes,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public record TripConflictResponse(
    Guid TripId,
    DateTimeOffset PlannedStart,
    DateTimeOffset PlannedEnd,
    string Status);

public record DriverSuggestionResponse(
    Guid DriverId,
    string FullName,
    double Score,
    double? DistanceToOriginKm,
    int RecentTripCount,
    IReadOnlyList<string> Reasons);
