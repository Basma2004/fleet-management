using System.Globalization;
using System.Text;
using System.Text.Json;
using Fleet.AuthService.Application.DTOs;
using Fleet.AuthService.Domain.Entities;
using Fleet.AuthService.Domain.Repositories;

namespace Fleet.AuthService.Application.Services;

public sealed class SecurityAuditAppService
{
    private static readonly JsonSerializerOptions IndentedJson = new() { WriteIndented = true };

    private readonly ISecurityEventRepository _securityEvents;
    private readonly IAuditLogRepository _auditLogs;
    private readonly IUserAccountRepository _users;

    public SecurityAuditAppService(
        ISecurityEventRepository securityEvents,
        IAuditLogRepository auditLogs,
        IUserAccountRepository users)
    {
        _securityEvents = securityEvents;
        _auditLogs = auditLogs;
        _users = users;
    }

    public async Task<SecuritySummaryResponse> GetSummaryAsync(Guid tenantId, CancellationToken ct = default)
    {
        var now = DateTimeOffset.UtcNow;
        var openEvents = await _securityEvents.ListByTenantAsync(tenantId, onlyOpen: true, limit: 500, ct);
        var failed24h = await _securityEvents.ListRecentByKindAsync(tenantId, SecurityEventKinds.FailedLogin, now.AddHours(-24), ct);
        var users = await _users.ListByTenantAsync(tenantId, ct);
        var auditCount7d = await _auditLogs.CountSinceAsync(tenantId, now.AddDays(-7), ct);

        var blockedSources = failed24h
            .Where(e => string.Equals(e.Severity, SecuritySeverities.High, StringComparison.Ordinal))
            .Select(e => e.Source)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Count();

        return new SecuritySummaryResponse(
            OpenEvents: openEvents.Count,
            HighSeverityOpen: openEvents.Count(e => string.Equals(e.Severity, SecuritySeverities.High, StringComparison.Ordinal)),
            FailedLogins24h: failed24h.Count,
            BlockedSources24h: blockedSources,
            AccountsWithoutMfa: users.Count(u => u.IsActive && !u.MfaEnabled),
            TotalAccounts: users.Count,
            AuditEntries7d: auditCount7d);
    }

    public async Task<IReadOnlyList<SecurityEventDto>> ListEventsAsync(
        Guid tenantId,
        bool onlyOpen,
        int limit = 100,
        CancellationToken ct = default)
    {
        var clamped = Math.Clamp(limit, 1, 500);
        var events = await _securityEvents.ListByTenantAsync(tenantId, onlyOpen, clamped, ct);
        return events.Select(MapEvent).ToList();
    }

    public async Task<ServiceOutcome<SecurityEventDto>> ResolveEventAsync(
        Guid tenantId,
        Guid eventId,
        string actor,
        string? ipAddress,
        CancellationToken ct = default)
    {
        var ev = await _securityEvents.GetByIdAsync(eventId, tenantId, ct);
        if (ev is null)
            return ServiceOutcome<SecurityEventDto>.Fail(404, "EVENT_NOT_FOUND", "Security event not found.");

        ev.MarkResolved(actor, DateTimeOffset.UtcNow);
        await _securityEvents.SaveChangesAsync(ct);

        await _auditLogs.AddAsync(
            AuditLogEntry.Create(tenantId, actor, "security.event_resolved", $"{ev.Kind}:{ev.Id}", ipAddress),
            ct);
        await _auditLogs.SaveChangesAsync(ct);

        return ServiceOutcome<SecurityEventDto>.Ok(MapEvent(ev));
    }

    public async Task<IReadOnlyList<AuditLogDto>> ListAuditLogsAsync(
        Guid tenantId,
        int limit = 100,
        CancellationToken ct = default)
    {
        var clamped = Math.Clamp(limit, 1, 500);
        var logs = await _auditLogs.ListByTenantAsync(tenantId, clamped, ct);
        return logs.Select(MapAudit).ToList();
    }

    public async Task<(string ContentType, string FileName, byte[] Content)> ExportSiemAsync(
        Guid tenantId,
        string actor,
        string? format,
        string? ipAddress,
        CancellationToken ct = default)
    {
        var events = await _securityEvents.ListByTenantAsync(tenantId, onlyOpen: false, limit: 500, ct);
        var logs = await _auditLogs.ListByTenantAsync(tenantId, limit: 500, ct);

        await _securityEvents.AddAsync(
            SecurityEvent.Create(
                tenantId,
                SecurityEventKinds.BulkExport,
                SecuritySeverities.Low,
                actor,
                $"Exported SIEM bundle ({events.Count} security events, {logs.Count} audit entries)."),
            ct);
        await _securityEvents.SaveChangesAsync(ct);

        await _auditLogs.AddAsync(
            AuditLogEntry.Create(tenantId, actor, "security.siem_export", $"format={format ?? "json"}", ipAddress),
            ct);
        await _auditLogs.SaveChangesAsync(ct);

        var stamp = DateTimeOffset.UtcNow.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);

        if (string.Equals(format, "csv", StringComparison.OrdinalIgnoreCase))
        {
            var sb = new StringBuilder();
            sb.AppendLine("type,timestamp,severity_or_action,actor_or_source,target_or_detail,ip_or_status");
            foreach (var e in events)
            {
                sb.AppendLine(string.Join(',',
                    "security_event",
                    CsvEscape(e.OccurredAt.ToString("O", CultureInfo.InvariantCulture)),
                    CsvEscape($"{e.Kind}:{e.Severity}"),
                    CsvEscape(e.Source),
                    CsvEscape(e.Detail),
                    CsvEscape(e.Resolved ? "resolved" : "open")));
            }
            foreach (var l in logs)
            {
                sb.AppendLine(string.Join(',',
                    "audit_log",
                    CsvEscape(l.OccurredAt.ToString("O", CultureInfo.InvariantCulture)),
                    CsvEscape(l.Action),
                    CsvEscape(l.Actor),
                    CsvEscape(l.Target),
                    CsvEscape(l.IpAddress)));
            }

            return ("text/csv; charset=utf-8", $"fleet-siem-{stamp}.csv", Encoding.UTF8.GetBytes(sb.ToString()));
        }

        var payload = new
        {
            exportedAt = DateTimeOffset.UtcNow,
            tenantId,
            securityEvents = events.Select(MapEvent),
            auditLogs = logs.Select(MapAudit)
        };
        var json = JsonSerializer.SerializeToUtf8Bytes(payload, IndentedJson);
        return ("application/json; charset=utf-8", $"fleet-siem-{stamp}.json", json);
    }

    public async Task IngestInternalEventAsync(IngestSecurityEventRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        await _securityEvents.AddAsync(
            SecurityEvent.Create(request.TenantId, request.Kind, request.Severity, request.Source, request.Detail),
            ct);
        await _securityEvents.SaveChangesAsync(ct);
    }

    public async Task IngestInternalAuditAsync(IngestAuditLogRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        await _auditLogs.AddAsync(
            AuditLogEntry.Create(request.TenantId, request.Actor, request.Action, request.Target, request.Ip),
            ct);
        await _auditLogs.SaveChangesAsync(ct);
    }

    private static SecurityEventDto MapEvent(SecurityEvent ev) =>
        new(ev.Id, ev.Kind, ev.Severity, ev.Source, ev.Detail, ev.OccurredAt, ev.Resolved, ev.ResolvedBy, ev.ResolvedAt);

    private static AuditLogDto MapAudit(AuditLogEntry entry) =>
        new(entry.Id, entry.OccurredAt, entry.Actor, entry.Action, entry.Target, entry.IpAddress);

    private static string CsvEscape(string value)
    {
        var safe = value.Replace("\"", "\"\"", StringComparison.Ordinal);
        // Prevent CSV formula injection when opened in spreadsheet tools
        if (safe.Length > 0 && (safe[0] is '=' or '+' or '-' or '@'))
            safe = "'" + safe;
        return $"\"{safe}\"";
    }
}
