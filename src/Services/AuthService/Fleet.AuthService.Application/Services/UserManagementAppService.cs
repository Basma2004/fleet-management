using Fleet.AuthService.Application.DTOs;
using Fleet.AuthService.Application.Security;
using Fleet.AuthService.Domain.Entities;
using Fleet.AuthService.Domain.Repositories;
using Fleet.Shared.Auth;

namespace Fleet.AuthService.Application.Services;

public sealed class UserManagementAppService
{
    private static readonly HashSet<string> AllowedRoles = new(StringComparer.Ordinal)
    {
        Roles.SystemAdmin,
        Roles.CompanyAdmin,
        Roles.FleetManager,
        Roles.MaintenanceManager,
        Roles.Dispatcher,
        Roles.MaintenancePlanner,
        Roles.ComplianceOfficer,
        Roles.Driver
    };

    private readonly IUserAccountRepository _users;
    private readonly IRefreshTokenRepository _refreshTokens;
    private readonly ISecurityEventRepository _securityEvents;
    private readonly IAuditLogRepository _auditLogs;
    private readonly IPasswordHasher _passwordHasher;

    public UserManagementAppService(
        IUserAccountRepository users,
        IRefreshTokenRepository refreshTokens,
        ISecurityEventRepository securityEvents,
        IAuditLogRepository auditLogs,
        IPasswordHasher passwordHasher)
    {
        _users = users;
        _refreshTokens = refreshTokens;
        _securityEvents = securityEvents;
        _auditLogs = auditLogs;
        _passwordHasher = passwordHasher;
    }

    public async Task<IReadOnlyList<AuthUserDto>> ListUsersAsync(Guid tenantId, CancellationToken ct = default)
    {
        var list = await _users.ListByTenantAsync(tenantId, ct);
        return list.Select(AuthAppService.MapUser).ToList();
    }

    public async Task<ServiceOutcome<InviteUserResponse>> InviteUserAsync(
        Guid tenantId,
        string actor,
        bool actorIsSystemAdmin,
        InviteUserRequest request,
        string? ipAddress,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (string.IsNullOrWhiteSpace(request.Name) || string.IsNullOrWhiteSpace(request.Email))
            return ServiceOutcome<InviteUserResponse>.Fail(400, "INVALID_REQUEST", "Name and email are required.");

        var normalizedRole = NormalizeRole(request.Role);
        if (normalizedRole is null)
            return ServiceOutcome<InviteUserResponse>.Fail(400, "INVALID_ROLE", "Unsupported role.");

        if (string.Equals(normalizedRole, Roles.SystemAdmin, StringComparison.Ordinal) && !actorIsSystemAdmin)
            return ServiceOutcome<InviteUserResponse>.Fail(403, "PRIVILEGE_ESCALATION_DENIED", "Only SystemAdmin can invite another SystemAdmin.");

        var normalizedEmail = UserAccount.NormalizeEmail(request.Email);
        var existing = await _users.GetByEmailAsync(normalizedEmail, ct);
        if (existing is not null)
            return ServiceOutcome<InviteUserResponse>.Fail(409, "EMAIL_EXISTS", "A user with this email already exists.");

        string? tempPassword = null;
        string passwordToHash;
        if (string.IsNullOrWhiteSpace(request.Password))
        {
            tempPassword = PasswordPolicy.GenerateStrongTemporaryPassword();
            passwordToHash = tempPassword;
        }
        else
        {
            var policyError = PasswordPolicy.Validate(request.Password);
            if (policyError is not null)
                return ServiceOutcome<InviteUserResponse>.Fail(400, "WEAK_PASSWORD", policyError);
            passwordToHash = request.Password;
        }

        var user = UserAccount.Create(
            tenantId,
            request.Name,
            normalizedEmail,
            _passwordHasher.Hash(passwordToHash),
            normalizedRole);

        await _users.AddAsync(user, ct);
        await _users.SaveChangesAsync(ct);

        await _auditLogs.AddAsync(
            AuditLogEntry.Create(tenantId, actor, "user.invited", $"{user.Email} ({user.Role})", ipAddress),
            ct);
        await _auditLogs.SaveChangesAsync(ct);

        return ServiceOutcome<InviteUserResponse>.Ok(
            new InviteUserResponse(AuthAppService.MapUser(user), tempPassword),
            201);
    }

    public async Task<ServiceOutcome<AuthUserDto>> UpdateUserAsync(
        Guid tenantId,
        Guid actorUserId,
        string actor,
        bool actorIsSystemAdmin,
        Guid targetUserId,
        UpdateUserRequest request,
        string? ipAddress,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var target = await _users.GetByIdAsync(targetUserId, tenantId, ct);
        if (target is null)
            return ServiceOutcome<AuthUserDto>.Fail(404, "USER_NOT_FOUND", "User not found.");

        if (string.Equals(target.Role, Roles.SystemAdmin, StringComparison.Ordinal) && !actorIsSystemAdmin)
            return ServiceOutcome<AuthUserDto>.Fail(403, "PRIVILEGE_ESCALATION_DENIED", "Only SystemAdmin can modify a SystemAdmin account.");

        if (target.Id == actorUserId && request.Active == false)
            return ServiceOutcome<AuthUserDto>.Fail(400, "SELF_DISABLE_DENIED", "You cannot disable your own account.");

        string? normalizedRole = null;
        if (!string.IsNullOrWhiteSpace(request.Role))
        {
            normalizedRole = NormalizeRole(request.Role);
            if (normalizedRole is null)
                return ServiceOutcome<AuthUserDto>.Fail(400, "INVALID_ROLE", "Unsupported role.");

            if (string.Equals(normalizedRole, Roles.SystemAdmin, StringComparison.Ordinal) && !actorIsSystemAdmin)
                return ServiceOutcome<AuthUserDto>.Fail(403, "PRIVILEGE_ESCALATION_DENIED", "Only SystemAdmin can assign SystemAdmin.");
        }

        var previousRole = target.Role;
        var previousMfa = target.MfaEnabled;
        var previousActive = target.IsActive;

        target.UpdateProfile(request.Name, normalizedRole, request.Active);

        if (request.DisableMfa == true && previousMfa)
            target.DisableMfa();

        await _users.SaveChangesAsync(ct);

        if (normalizedRole is not null && !string.Equals(previousRole, normalizedRole, StringComparison.Ordinal))
        {
            await _securityEvents.AddAsync(
                SecurityEvent.Create(
                    tenantId,
                    SecurityEventKinds.RoleChange,
                    SecuritySeverities.Medium,
                    actor,
                    $"Changed role for {target.Email} from {previousRole} to {normalizedRole}."),
                ct);
            await _securityEvents.SaveChangesAsync(ct);
        }

        if (request.DisableMfa == true && previousMfa)
        {
            await _securityEvents.AddAsync(
                SecurityEvent.Create(
                    tenantId,
                    SecurityEventKinds.MfaDisabled,
                    SecuritySeverities.Medium,
                    actor,
                    $"Admin {actor} disabled 2FA for {target.Email}."),
                ct);
            await _securityEvents.SaveChangesAsync(ct);
        }

        if (previousActive && !target.IsActive)
        {
            var now = DateTimeOffset.UtcNow;
            var activeTokens = await _refreshTokens.GetActiveByUserIdAsync(target.Id, ct);
            foreach (var token in activeTokens)
                token.Revoke(now);
            await _refreshTokens.SaveChangesAsync(ct);
        }

        await _auditLogs.AddAsync(
            AuditLogEntry.Create(tenantId, actor, "user.updated", $"{target.Email} (role={target.Role}, active={target.IsActive})", ipAddress),
            ct);
        await _auditLogs.SaveChangesAsync(ct);

        return ServiceOutcome<AuthUserDto>.Ok(AuthAppService.MapUser(target));
    }

    public static string? NormalizeRole(string? role)
    {
        if (string.IsNullOrWhiteSpace(role))
            return null;

        var compact = role.Trim().Replace(" ", string.Empty, StringComparison.Ordinal);
        return AllowedRoles.FirstOrDefault(r => string.Equals(r, compact, StringComparison.OrdinalIgnoreCase));
    }
}
