using Fleet.TripService.Domain.Enums;

namespace Fleet.TripService.Domain.Models;

public record TripFilter(
    TripStatus? Status = null,
    TripType? TripType = null,
    Guid? DriverId = null,
    Guid? VehicleId = null,
    DateTimeOffset? From = null,
    DateTimeOffset? To = null);
