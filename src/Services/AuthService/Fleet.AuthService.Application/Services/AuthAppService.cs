using Fleet.AuthService.Application.DTOs;
using Fleet.AuthService.Application.Security;
using Fleet.AuthService.Domain.Entities;
using Fleet.AuthService.Domain.Repositories;
using Microsoft.Extensions.Logging;

namespace Fleet.AuthService.Application.Services;

public sealed class AuthAppService
{
    private const int MaxFailedLoginAttempts = 5;
    private static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan ResetTokenLifetime = TimeSpan.FromMinutes(30);

    private readonly IUserAccountRepository _users;
    private readonly IRefreshTokenRepository _refreshTokens;
    private readonly IPasswordResetTokenRepository _resetTokens;
    private readonly ISecurityEventRepository _securityEvents;
    private readonly IAuditLogRepository _auditLogs;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IJwtTokenGenerator _tokenGenerator;
    private readonly ITotpService _totpService;
    private readonly ILogger<AuthAppService> _logger;

    public AuthAppService(
        IUserAccountRepository users,
        IRefreshTokenRepository refreshTokens,
        IPasswordResetTokenRepository resetTokens,
        ISecurityEventRepository securityEvents,
        IAuditLogRepository auditLogs,
        IPasswordHasher passwordHasher,
        IJwtTokenGenerator tokenGenerator,
        ITotpService totpService,
        ILogger<AuthAppService> logger)
    {
        _users = users;
        _refreshTokens = refreshTokens;
        _resetTokens = resetTokens;
        _securityEvents = securityEvents;
        _auditLogs = auditLogs;
        _passwordHasher = passwordHasher;
        _tokenGenerator = tokenGenerator;
        _totpService = totpService;
        _logger = logger;
    }

    public async Task<ServiceOutcome<LoginResponse>> LoginAsync(
        LoginRequest request,
        string? ipAddress,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Password))
            return ServiceOutcome<LoginResponse>.Fail(400, "INVALID_REQUEST", "Email and password are required.");

        var normalizedEmail = UserAccount.NormalizeEmail(request.Email);
        var user = await _users.GetByEmailAsync(normalizedEmail, ct);
        var now = DateTimeOffset.UtcNow;

        if (user is null)
        {
            Pbkdf2PasswordHasher.PerformDummyVerify(request.Password);
            return ServiceOutcome<LoginResponse>.Fail(401, "INVALID_CREDENTIALS", "Invalid email or password.");
        }

        if (!user.IsActive)
        {
            await RecordEventAndAuditAsync(
                user.TenantId,
                SecurityEventKinds.FailedLogin,
                SecuritySeverities.Medium,
                ipAddress ?? normalizedEmail,
                $"Sign-in attempted on disabled account {user.Email}.",
                user.Email,
                "auth.login_blocked_disabled",
                user.Email,
                ipAddress,
                ct);
            return ServiceOutcome<LoginResponse>.Fail(403, "ACCOUNT_DISABLED", "This account has been disabled.");
        }

        if (user.IsLockedOut(now))
        {
            await RecordEventAndAuditAsync(
                user.TenantId,
                SecurityEventKinds.FailedLogin,
                SecuritySeverities.High,
                ipAddress ?? normalizedEmail,
                $"Sign-in attempted while account {user.Email} is locked out until {user.LockoutEndUtc:u}.",
                user.Email,
                "auth.login_locked_out",
                user.Email,
                ipAddress,
                ct);
            return ServiceOutcome<LoginResponse>.Fail(423, "ACCOUNT_LOCKED", "Account is temporarily locked due to repeated failed sign-in attempts.");
        }

        if (!_passwordHasher.Verify(request.Password, user.PasswordHash))
        {
            var lockedOut = user.RecordFailedLogin(now, MaxFailedLoginAttempts, LockoutDuration);
            await _users.SaveChangesAsync(ct);

            var severity = lockedOut ? SecuritySeverities.High : SecuritySeverities.Medium;
            var detail = lockedOut
                ? $"Account {user.Email} locked for {(int)LockoutDuration.TotalMinutes}m after {MaxFailedLoginAttempts} failed sign-ins."
                : $"Invalid password for {user.Email} (attempt {user.FailedLoginAttempts}/{MaxFailedLoginAttempts}).";

            await RecordEventAndAuditAsync(
                user.TenantId,
                SecurityEventKinds.FailedLogin,
                severity,
                ipAddress ?? normalizedEmail,
                detail,
                user.Email,
                "auth.login_failed",
                user.Email,
                ipAddress,
                ct);

            return ServiceOutcome<LoginResponse>.Fail(
                lockedOut ? 423 : 401,
                lockedOut ? "ACCOUNT_LOCKED" : "INVALID_CREDENTIALS",
                lockedOut
                    ? "Account temporarily locked after too many failed attempts."
                    : "Invalid email or password.");
        }

        if (user.MfaEnabled)
        {
            if (string.IsNullOrWhiteSpace(request.TotpCode))
            {
                return ServiceOutcome<LoginResponse>.Ok(new LoginResponse(
                    AccessToken: string.Empty,
                    RefreshToken: string.Empty,
                    ExpiresAt: now,
                    User: MapUser(user),
                    MfaRequired: true));
            }

            if (string.IsNullOrWhiteSpace(user.MfaSecret) || !_totpService.VerifyCode(user.MfaSecret, request.TotpCode, now))
            {
                await RecordEventAndAuditAsync(
                    user.TenantId,
                    SecurityEventKinds.FailedLogin,
                    SecuritySeverities.High,
                    ipAddress ?? user.Email,
                    $"Invalid 2FA verification code supplied for {user.Email}.",
                    user.Email,
                    "auth.mfa_failed",
                    user.Email,
                    ipAddress,
                    ct);
                return ServiceOutcome<LoginResponse>.Fail(401, "INVALID_MFA_CODE", "Invalid 2FA verification code.");
            }
        }

        var ipChanged = user.RecordSuccessfulLogin(ipAddress, now);
        await _users.SaveChangesAsync(ct);

        if (ipChanged)
        {
            await _securityEvents.AddAsync(
                SecurityEvent.Create(
                    user.TenantId,
                    SecurityEventKinds.NewLocation,
                    SecuritySeverities.Medium,
                    ipAddress ?? "unknown",
                    $"User {user.Email} signed in from a new IP address ({ipAddress}).",
                    now),
                ct);
            await _securityEvents.SaveChangesAsync(ct);
        }

        var (accessToken, expiresAt) = _tokenGenerator.GenerateAccessToken(user, request.RememberMe);
        var (rawRefresh, refreshHash) = _tokenGenerator.GenerateOpaqueToken();
        var refreshTtl = request.RememberMe ? TimeSpan.FromDays(30) : TimeSpan.FromDays(7);

        await _refreshTokens.AddAsync(
            RefreshToken.Create(user.Id, user.TenantId, refreshHash, Guid.NewGuid(), now.Add(refreshTtl), ipAddress),
            ct);
        await _refreshTokens.SaveChangesAsync(ct);

        await _auditLogs.AddAsync(
            AuditLogEntry.Create(user.TenantId, user.Email, "auth.login", $"session:{user.Role}", ipAddress, now),
            ct);
        await _auditLogs.SaveChangesAsync(ct);

        return ServiceOutcome<LoginResponse>.Ok(new LoginResponse(
            AccessToken: accessToken,
            RefreshToken: rawRefresh,
            ExpiresAt: expiresAt,
            User: MapUser(user),
            MfaRequired: false));
    }

    public async Task<ServiceOutcome<LoginResponse>> RefreshAsync(
        RefreshRequest request,
        string? ipAddress,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (string.IsNullOrWhiteSpace(request.RefreshToken))
            return ServiceOutcome<LoginResponse>.Fail(400, "INVALID_TOKEN", "Refresh token is required.");

        var now = DateTimeOffset.UtcNow;
        var hash = _tokenGenerator.HashOpaqueToken(request.RefreshToken);
        var existing = await _refreshTokens.GetByTokenHashAsync(hash, ct);

        if (existing is null)
            return ServiceOutcome<LoginResponse>.Fail(401, "INVALID_TOKEN", "Refresh token is invalid.");

        if (existing.IsRevoked)
        {
            // Reuse detection: revoke entire token family immediately
            var family = await _refreshTokens.GetByFamilyIdAsync(existing.FamilyId, ct);
            foreach (var token in family)
                token.Revoke(now);
            await _refreshTokens.SaveChangesAsync(ct);

            await _securityEvents.AddAsync(
                SecurityEvent.Create(
                    existing.TenantId,
                    SecurityEventKinds.PermissionDenied,
                    SecuritySeverities.High,
                    ipAddress ?? "unknown",
                    $"Revoked refresh token reuse detected for user {existing.UserId}; entire session family revoked.",
                    now),
                ct);
            await _securityEvents.SaveChangesAsync(ct);

            return ServiceOutcome<LoginResponse>.Fail(401, "TOKEN_REUSE_DETECTED", "Session revoked due to suspicious token reuse.");
        }

        if (existing.IsExpired(now))
            return ServiceOutcome<LoginResponse>.Fail(401, "TOKEN_EXPIRED", "Refresh token has expired.");

        var user = await _users.GetByIdAsync(existing.UserId, existing.TenantId, ct);
        if (user is null || !user.IsActive)
            return ServiceOutcome<LoginResponse>.Fail(401, "ACCOUNT_INACTIVE", "User account is no longer active.");

        var (newRawRefresh, newRefreshHash) = _tokenGenerator.GenerateOpaqueToken();
        existing.Revoke(now, newRefreshHash);

        var remaining = existing.ExpiresAt - now;
        var nextExpiry = remaining > TimeSpan.FromDays(7) ? now.AddDays(30) : now.AddDays(7);

        await _refreshTokens.AddAsync(
            RefreshToken.Create(user.Id, user.TenantId, newRefreshHash, existing.FamilyId, nextExpiry, ipAddress),
            ct);
        await _refreshTokens.SaveChangesAsync(ct);

        var (accessToken, expiresAt) = _tokenGenerator.GenerateAccessToken(user, remaining > TimeSpan.FromDays(7));
        return ServiceOutcome<LoginResponse>.Ok(new LoginResponse(
            AccessToken: accessToken,
            RefreshToken: newRawRefresh,
            ExpiresAt: expiresAt,
            User: MapUser(user)));
    }

    public async Task LogoutAsync(
        string? rawRefreshToken,
        Guid tenantId,
        string actor,
        string? ipAddress,
        CancellationToken ct = default)
    {
        var now = DateTimeOffset.UtcNow;

        if (!string.IsNullOrWhiteSpace(rawRefreshToken))
        {
            var hash = _tokenGenerator.HashOpaqueToken(rawRefreshToken);
            var existing = await _refreshTokens.GetByTokenHashAsync(hash, ct);
            if (existing is not null)
            {
                var family = await _refreshTokens.GetByFamilyIdAsync(existing.FamilyId, ct);
                foreach (var token in family)
                    token.Revoke(now);
                await _refreshTokens.SaveChangesAsync(ct);
            }
        }

        if (tenantId != Guid.Empty)
        {
            await _auditLogs.AddAsync(
                AuditLogEntry.Create(tenantId, actor, "auth.logout", "session", ipAddress, now),
                ct);
            await _auditLogs.SaveChangesAsync(ct);
        }
    }

    public async Task<string?> RequestPasswordResetAsync(
        ForgotPasswordRequest request,
        string? ipAddress,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (string.IsNullOrWhiteSpace(request.Email))
            return null;

        var normalizedEmail = UserAccount.NormalizeEmail(request.Email);
        var user = await _users.GetByEmailAsync(normalizedEmail, ct);
        if (user is null || !user.IsActive)
            return null;

        var now = DateTimeOffset.UtcNow;
        var (rawToken, tokenHash) = _tokenGenerator.GenerateOpaqueToken();
        await _resetTokens.AddAsync(
            PasswordResetToken.Create(user.Id, user.TenantId, tokenHash, now.Add(ResetTokenLifetime)),
            ct);
        await _resetTokens.SaveChangesAsync(ct);

        await _auditLogs.AddAsync(
            AuditLogEntry.Create(user.TenantId, user.Email, "auth.password_reset_requested", user.Email, ipAddress, now),
            ct);
        await _auditLogs.SaveChangesAsync(ct);

        _logger.LogInformation("Password reset requested for user {UserId}", user.Id);
        return rawToken;
    }

    public async Task<ServiceOutcome<bool>> ResetPasswordAsync(
        ResetPasswordRequest request,
        string? ipAddress,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var policyError = PasswordPolicy.Validate(request.NewPassword);
        if (policyError is not null)
            return ServiceOutcome<bool>.Fail(400, "WEAK_PASSWORD", policyError);

        if (string.IsNullOrWhiteSpace(request.Token))
            return ServiceOutcome<bool>.Fail(400, "INVALID_TOKEN", "Reset token is required.");

        var now = DateTimeOffset.UtcNow;
        var hash = _tokenGenerator.HashOpaqueToken(request.Token);
        var resetToken = await _resetTokens.GetByTokenHashAsync(hash, ct);

        if (resetToken is null || !resetToken.IsValid(now))
            return ServiceOutcome<bool>.Fail(400, "INVALID_TOKEN", "Password reset token is invalid or expired.");

        var user = await _users.GetByIdAsync(resetToken.UserId, resetToken.TenantId, ct);
        if (user is null)
            return ServiceOutcome<bool>.Fail(400, "INVALID_TOKEN", "Password reset token is invalid.");

        user.UpdatePassword(_passwordHasher.Hash(request.NewPassword));
        resetToken.MarkUsed(now);

        var activeTokens = await _refreshTokens.GetActiveByUserIdAsync(user.Id, ct);
        foreach (var rt in activeTokens)
            rt.Revoke(now);

        await _users.SaveChangesAsync(ct);
        await _resetTokens.SaveChangesAsync(ct);
        await _refreshTokens.SaveChangesAsync(ct);

        await _auditLogs.AddAsync(
            AuditLogEntry.Create(user.TenantId, user.Email, "auth.password_reset_completed", user.Email, ipAddress, now),
            ct);
        await _auditLogs.SaveChangesAsync(ct);

        return ServiceOutcome<bool>.Ok(true);
    }

    public async Task<ServiceOutcome<AuthUserDto>> GetProfileAsync(Guid userId, Guid tenantId, CancellationToken ct = default)
    {
        var user = await _users.GetByIdAsync(userId, tenantId, ct);
        if (user is null)
            return ServiceOutcome<AuthUserDto>.Fail(404, "USER_NOT_FOUND", "User account not found.");

        return ServiceOutcome<AuthUserDto>.Ok(MapUser(user));
    }

    public async Task<ServiceOutcome<MfaSetupResponse>> SetupMfaAsync(Guid userId, Guid tenantId, CancellationToken ct = default)
    {
        var user = await _users.GetByIdAsync(userId, tenantId, ct);
        if (user is null)
            return ServiceOutcome<MfaSetupResponse>.Fail(404, "USER_NOT_FOUND", "User account not found.");

        var secret = _totpService.GenerateSecret();
        user.SetPendingMfaSecret(secret);
        await _users.SaveChangesAsync(ct);

        var uri = _totpService.BuildOtpAuthUri("MeelTech Fleet", user.Email, secret);
        return ServiceOutcome<MfaSetupResponse>.Ok(new MfaSetupResponse(secret, uri));
    }

    public async Task<ServiceOutcome<AuthUserDto>> VerifyAndEnableMfaAsync(
        Guid userId,
        Guid tenantId,
        string code,
        string? ipAddress,
        CancellationToken ct = default)
    {
        var user = await _users.GetByIdAsync(userId, tenantId, ct);
        if (user is null)
            return ServiceOutcome<AuthUserDto>.Fail(404, "USER_NOT_FOUND", "User account not found.");

        if (string.IsNullOrWhiteSpace(user.MfaSecret))
            return ServiceOutcome<AuthUserDto>.Fail(400, "MFA_NOT_INITIALIZED", "Start MFA setup before verifying.");

        if (!_totpService.VerifyCode(user.MfaSecret, code, DateTimeOffset.UtcNow))
            return ServiceOutcome<AuthUserDto>.Fail(400, "INVALID_MFA_CODE", "Invalid 2FA verification code.");

        user.EnableMfa(user.MfaSecret);
        await _users.SaveChangesAsync(ct);

        await _auditLogs.AddAsync(
            AuditLogEntry.Create(user.TenantId, user.Email, "auth.mfa_enabled", user.Email, ipAddress),
            ct);
        await _auditLogs.SaveChangesAsync(ct);

        return ServiceOutcome<AuthUserDto>.Ok(MapUser(user));
    }

    public async Task<ServiceOutcome<AuthUserDto>> DisableMfaAsync(
        Guid userId,
        Guid tenantId,
        string? ipAddress,
        CancellationToken ct = default)
    {
        var user = await _users.GetByIdAsync(userId, tenantId, ct);
        if (user is null)
            return ServiceOutcome<AuthUserDto>.Fail(404, "USER_NOT_FOUND", "User account not found.");

        user.DisableMfa();
        await _users.SaveChangesAsync(ct);

        await RecordEventAndAuditAsync(
            user.TenantId,
            SecurityEventKinds.MfaDisabled,
            SecuritySeverities.Medium,
            user.Email,
            $"Two-factor authentication disabled for {user.Email}.",
            user.Email,
            "auth.mfa_disabled",
            user.Email,
            ipAddress,
            ct);

        return ServiceOutcome<AuthUserDto>.Ok(MapUser(user));
    }

    private async Task RecordEventAndAuditAsync(
        Guid tenantId,
        string kind,
        string severity,
        string source,
        string detail,
        string actor,
        string action,
        string target,
        string? ipAddress,
        CancellationToken ct)
    {
        await _securityEvents.AddAsync(SecurityEvent.Create(tenantId, kind, severity, source, detail), ct);
        await _securityEvents.SaveChangesAsync(ct);
        await _auditLogs.AddAsync(AuditLogEntry.Create(tenantId, actor, action, target, ipAddress), ct);
        await _auditLogs.SaveChangesAsync(ct);
    }

    public static AuthUserDto MapUser(UserAccount user)
    {
        ArgumentNullException.ThrowIfNull(user);
        return new AuthUserDto(
            user.Id,
            user.TenantId,
            user.FullName,
            user.Email,
            user.Role,
            user.MfaEnabled,
            user.IsActive,
            user.LastLoginAt);
    }
}
