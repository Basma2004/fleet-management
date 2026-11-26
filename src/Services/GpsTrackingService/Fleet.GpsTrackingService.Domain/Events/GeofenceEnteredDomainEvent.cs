using Fleet.Shared.Domain;

namespace Fleet.GpsTrackingService.Domain.Events;

public record GeofenceEnteredDomainEvent(
    Guid VehicleId,
    Guid GeofenceId,
    Guid TenantId,
    double Lat,
    double Lon,
    DateTimeOffset Timestamp,
    Guid EventId = default,
    DateTimeOffset OccurredAt = default) : IDomainEvent
{
    public Guid EventId { get; init; } = EventId == default ? Guid.NewGuid() : EventId;
    public DateTimeOffset OccurredAt { get; init; } = OccurredAt == default ? DateTimeOffset.UtcNow : OccurredAt;
    public string EventType => nameof(GeofenceEnteredDomainEvent);
}
