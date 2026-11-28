namespace Fleet.Shared.Contracts.IntegrationEvents;

/// <summary>
/// Published when raw vehicle telemetry arrives over MQTT and is forwarded to RabbitMQ
/// for consumption by the Predictive Maintenance module.
/// </summary>
public record TelemetryReceived(
    Guid TenantId,
    Guid VehicleId,
    string RawPayload,
    DateTimeOffset ReceivedAt
);
