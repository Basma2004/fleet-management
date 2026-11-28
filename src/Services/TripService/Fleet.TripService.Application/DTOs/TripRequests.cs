namespace Fleet.TripService.Application.DTOs;

public record LocationDto(double Lat, double Lon, string? Address = null);

public record CreateTripRequest(
    LocationDto Origin,
    LocationDto Destination,
    DateTimeOffset PlannedStart,
    DateTimeOffset PlannedEnd,
    string? RequiredVehicleType = null);

public record AssignDriverRequest(Guid DriverId);

public record AssignVehicleRequest(Guid VehicleId);

public record CompleteTripRequest(decimal? DistanceKm = null);

public record CancelTripRequest(string? Reason = null);
