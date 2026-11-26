namespace Fleet.Shared.Contracts.IntegrationEvents;

public record VehicleAssignedToTrip(
    Guid TripId,
    Guid VehicleId,
    Guid TenantId,
    DateTimeOffset Timestamp
);
