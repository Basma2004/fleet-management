using Fleet.Shared.Domain;

namespace Fleet.TripService.Domain.Events;

public record TripCompletedDomainEvent(
    Guid TripId,
    Guid? DriverId,
    Guid VehicleId,
    Guid TenantId,
    decimal? DistanceKm,
    int DurationMinutes,
    Guid EventId = default,
    DateTimeOffset OccurredAt = default) : IDomainEvent
{
    public Guid EventId { get; init; } = EventId == default ? Guid.NewGuid() : EventId;
    public DateTimeOffset OccurredAt { get; init; } = OccurredAt == default ? DateTimeOffset.UtcNow : OccurredAt;
    public string EventType => nameof(TripCompletedDomainEvent);
}
