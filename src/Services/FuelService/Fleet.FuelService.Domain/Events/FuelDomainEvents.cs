using Fleet.FuelService.Domain.Entities;
using Fleet.FuelService.Domain.Enums;
using Fleet.Shared.Domain;

namespace Fleet.FuelService.Domain.Events;

public sealed record FuelAlertCreatedDomainEvent(FuelAlert Alert) : IDomainEvent
{
    public Guid EventId { get; } = Guid.NewGuid();
    public DateTimeOffset OccurredAt { get; } = DateTimeOffset.UtcNow;
    public string EventType => nameof(FuelAlertCreatedDomainEvent);
}

public sealed record AlertStatusChangedDomainEvent(FuelAlert Alert, AlertStatus PreviousStatus) : IDomainEvent
{
    public Guid EventId { get; } = Guid.NewGuid();
    public DateTimeOffset OccurredAt { get; } = DateTimeOffset.UtcNow;
    public string EventType => nameof(AlertStatusChangedDomainEvent);
}
