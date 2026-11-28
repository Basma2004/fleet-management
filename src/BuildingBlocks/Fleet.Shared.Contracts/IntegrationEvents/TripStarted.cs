namespace Fleet.Shared.Contracts.IntegrationEvents;

public record TripStarted(
    Guid TripId,
    Guid TenantId,
    Guid? DriverId,
    Guid VehicleId,
    string TripType,
    DateTimeOffset StartedAt
);
