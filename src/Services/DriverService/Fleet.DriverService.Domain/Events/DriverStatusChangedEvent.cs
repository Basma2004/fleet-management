using Fleet.DriverService.Domain.Enums;
using Fleet.Shared.Domain;

namespace Fleet.DriverService.Domain.Events;

public record DriverStatusChangedEvent(
    Guid DriverId,
    Guid TenantId,
    DriverStatus PreviousStatus,
    DriverStatus NewStatus,
    Guid EventId = default,
    DateTimeOffset OccurredAt = default) : IDomainEvent
{
    public Guid EventId { get; init; } = EventId == default ? Guid.NewGuid() : EventId;
    public DateTimeOffset OccurredAt { get; init; } = OccurredAt == default ? DateTimeOffset.UtcNow : OccurredAt;
    public string EventType => nameof(DriverStatusChangedEvent);
}
