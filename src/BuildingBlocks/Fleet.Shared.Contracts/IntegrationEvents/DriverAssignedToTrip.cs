namespace Fleet.Shared.Contracts.IntegrationEvents;

public record DriverAssignedToTrip(
    Guid TripId,
    Guid DriverId,
    Guid TenantId,
    DateTimeOffset Timestamp
);
