using System.Diagnostics.CodeAnalysis;

namespace Fleet.AuthService.Application.DTOs;

public sealed record LoginRequest(
    string Email,
    string Password,
    string? TotpCode = null,
    bool RememberMe = false);

public sealed record AuthUserDto(
    Guid Id,
    Guid TenantId,
    string Name,
    string Email,
    string Role,
    bool Mfa,
    bool Active,
    DateTimeOffset? LastLogin);

public sealed record LoginResponse(
    string AccessToken,
    string RefreshToken,
    DateTimeOffset ExpiresAt,
    AuthUserDto User,
    bool MfaRequired = false);

public sealed record RefreshRequest(string RefreshToken);

public sealed record LogoutRequest(string? RefreshToken);

public sealed record ForgotPasswordRequest(string Email);

public sealed record ResetPasswordRequest(string Token, string NewPassword);

public sealed record MfaSetupResponse(string Secret, string OtpAuthUri);

public sealed record MfaVerifyRequest(string Code);

public sealed record InviteUserRequest(
    string Name,
    string Email,
    string Role,
    string? Password = null);

public sealed record InviteUserResponse(
    AuthUserDto User,
    string? TemporaryPassword);

public sealed record UpdateUserRequest(
    string? Name = null,
    string? Role = null,
    bool? Active = null,
    bool? DisableMfa = null);

public sealed record SecuritySummaryResponse(
    int OpenEvents,
    int HighSeverityOpen,
    int FailedLogins24h,
    int BlockedSources24h,
    int AccountsWithoutMfa,
    int TotalAccounts,
    int AuditEntries7d);

public sealed record SecurityEventDto(
    Guid Id,
    string Kind,
    string Severity,
    string Source,
    string Detail,
    DateTimeOffset At,
    bool Resolved,
    string? ResolvedBy,
    DateTimeOffset? ResolvedAt);

public sealed record AuditLogDto(
    Guid Id,
    DateTimeOffset At,
    string Actor,
    string Action,
    string Target,
    string Ip);

public sealed record IngestSecurityEventRequest(
    Guid TenantId,
    string Kind,
    string Severity,
    string Source,
    string Detail);

public sealed record IngestAuditLogRequest(
    Guid TenantId,
    string Actor,
    string Action,
    string Target,
    string? Ip);

public sealed record ServiceOutcome<T>(
    bool IsSuccess,
    T? Value,
    int StatusCode,
    string? ErrorCode,
    string? ErrorMessage)
{
    [SuppressMessage("Design", "CA1000:Do not declare static members on generic types", Justification = "Intentional generic result factory.")]
    public static ServiceOutcome<T> Ok(T value, int statusCode = 200) =>
        new(true, value, statusCode, null, null);

    [SuppressMessage("Design", "CA1000:Do not declare static members on generic types", Justification = "Intentional generic result factory.")]
    public static ServiceOutcome<T> Fail(int statusCode, string errorCode, string errorMessage) =>
        new(false, default, statusCode, errorCode, errorMessage);
}
