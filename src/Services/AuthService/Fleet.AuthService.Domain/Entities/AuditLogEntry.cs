namespace Fleet.AuthService.Domain.Entities;

/// <summary>
/// Append-only audit trail entry recording security-relevant actions.
/// </summary>
public sealed class AuditLogEntry
{
    public Guid Id { get; private set; }
    public Guid TenantId { get; private set; }
    public string Actor { get; private set; } = string.Empty;
    public string Action { get; private set; } = string.Empty;
    public string Target { get; private set; } = string.Empty;
    public string IpAddress { get; private set; } = string.Empty;
    public DateTimeOffset OccurredAt { get; private set; }

    private AuditLogEntry() { }

    public static AuditLogEntry Create(
        Guid tenantId,
        string actor,
        string action,
        string target,
        string? ipAddress,
        DateTimeOffset? occurredAt = null)
    {
        return new AuditLogEntry
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Actor = string.IsNullOrWhiteSpace(actor) ? "system" : actor.Trim(),
            Action = action.Trim(),
            Target = target.Trim(),
            IpAddress = string.IsNullOrWhiteSpace(ipAddress) ? "unknown" : ipAddress.Trim(),
            OccurredAt = occurredAt ?? DateTimeOffset.UtcNow
        };
    }
}
