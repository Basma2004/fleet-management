namespace Fleet.Shared.Contracts.IntegrationEvents;

public record TripCancelled(
    Guid TripId,
    Guid TenantId,
    Guid? DriverId,
    Guid? VehicleId,
    string? Reason,
    DateTimeOffset CancelledAt
);
