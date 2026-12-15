namespace Fleet.AuthService.Domain.Entities;

public static class SecurityEventKinds
{
    public const string FailedLogin = "failed_login";
    public const string NewLocation = "new_location";
    public const string PermissionDenied = "permission_denied";
    public const string BulkExport = "bulk_export";
    public const string RoleChange = "role_change";
    public const string MfaDisabled = "mfa_disabled";
}

public static class SecuritySeverities
{
    public const string High = "high";
    public const string Medium = "medium";
    public const string Low = "low";
}

public sealed class SecurityEvent
{
    public Guid Id { get; private set; }
    public Guid TenantId { get; private set; }
    public string Kind { get; private set; } = string.Empty;
    public string Severity { get; private set; } = string.Empty;
    public string Source { get; private set; } = string.Empty;
    public string Detail { get; private set; } = string.Empty;
    public DateTimeOffset OccurredAt { get; private set; }
    public bool Resolved { get; private set; }
    public string? ResolvedBy { get; private set; }
    public DateTimeOffset? ResolvedAt { get; private set; }

    private SecurityEvent() { }

    public static SecurityEvent Create(
        Guid tenantId,
        string kind,
        string severity,
        string source,
        string detail,
        DateTimeOffset? occurredAt = null)
    {
        return new SecurityEvent
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Kind = kind,
            Severity = severity,
            Source = string.IsNullOrWhiteSpace(source) ? "unknown" : source.Trim(),
            Detail = detail.Trim(),
            OccurredAt = occurredAt ?? DateTimeOffset.UtcNow,
            Resolved = false
        };
    }

    public void MarkResolved(string actor, DateTimeOffset now)
    {
        Resolved = true;
        ResolvedBy = actor;
        ResolvedAt = now;
    }
}
