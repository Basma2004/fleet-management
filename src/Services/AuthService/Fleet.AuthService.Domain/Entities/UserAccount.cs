namespace Fleet.AuthService.Domain.Entities;

public sealed class UserAccount
{
    public Guid Id { get; private set; }
    public Guid TenantId { get; private set; }
    public string FullName { get; private set; } = string.Empty;
    public string Email { get; private set; } = string.Empty;
    public string PasswordHash { get; private set; } = string.Empty;
    public string Role { get; private set; } = string.Empty;
    public bool MfaEnabled { get; private set; }
    public string? MfaSecret { get; private set; }
    public bool IsActive { get; private set; } = true;
    public int FailedLoginAttempts { get; private set; }
    public DateTimeOffset? LockoutEndUtc { get; private set; }
    public DateTimeOffset? LastLoginAt { get; private set; }
    public string? LastLoginIp { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    private UserAccount() { }

    public static UserAccount Create(
        Guid tenantId,
        string fullName,
        string email,
        string passwordHash,
        string role,
        bool isActive = true)
    {
        if (tenantId == Guid.Empty)
            throw new ArgumentException("TenantId is required.", nameof(tenantId));
        if (string.IsNullOrWhiteSpace(fullName))
            throw new ArgumentException("Full name is required.", nameof(fullName));
        if (string.IsNullOrWhiteSpace(email))
            throw new ArgumentException("Email is required.", nameof(email));
        if (string.IsNullOrWhiteSpace(passwordHash))
            throw new ArgumentException("Password hash is required.", nameof(passwordHash));
        if (string.IsNullOrWhiteSpace(role))
            throw new ArgumentException("Role is required.", nameof(role));

        var now = DateTimeOffset.UtcNow;
        return new UserAccount
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            FullName = fullName.Trim(),
            Email = NormalizeEmail(email),
            PasswordHash = passwordHash,
            Role = role.Trim(),
            IsActive = isActive,
            CreatedAt = now,
            UpdatedAt = now
        };
    }

    public static string NormalizeEmail(string email) =>
        email.Trim().ToLowerInvariant();

    public bool IsLockedOut(DateTimeOffset now) =>
        LockoutEndUtc.HasValue && LockoutEndUtc.Value > now;

    public bool RecordFailedLogin(DateTimeOffset now, int maxFailedAttempts, TimeSpan lockoutDuration)
    {
        FailedLoginAttempts++;
        UpdatedAt = now;

        if (FailedLoginAttempts >= maxFailedAttempts)
        {
            LockoutEndUtc = now.Add(lockoutDuration);
            FailedLoginAttempts = 0;
            return true;
        }

        return false;
    }

    public bool RecordSuccessfulLogin(string? ipAddress, DateTimeOffset now)
    {
        var ipChanged = !string.IsNullOrWhiteSpace(LastLoginIp)
            && !string.IsNullOrWhiteSpace(ipAddress)
            && !string.Equals(LastLoginIp, ipAddress, StringComparison.OrdinalIgnoreCase);

        FailedLoginAttempts = 0;
        LockoutEndUtc = null;
        LastLoginAt = now;
        if (!string.IsNullOrWhiteSpace(ipAddress))
            LastLoginIp = ipAddress;
        UpdatedAt = now;

        return ipChanged;
    }

    public void UpdateProfile(string? fullName, string? role, bool? isActive)
    {
        if (!string.IsNullOrWhiteSpace(fullName))
            FullName = fullName.Trim();
        if (!string.IsNullOrWhiteSpace(role))
            Role = role.Trim();
        if (isActive.HasValue)
            IsActive = isActive.Value;
        UpdatedAt = DateTimeOffset.UtcNow;
    }

    public void UpdatePassword(string passwordHash)
    {
        if (string.IsNullOrWhiteSpace(passwordHash))
            throw new ArgumentException("Password hash is required.", nameof(passwordHash));

        PasswordHash = passwordHash;
        FailedLoginAttempts = 0;
        LockoutEndUtc = null;
        UpdatedAt = DateTimeOffset.UtcNow;
    }

    public void SetPendingMfaSecret(string secret)
    {
        if (string.IsNullOrWhiteSpace(secret))
            throw new ArgumentException("MFA secret is required.", nameof(secret));

        MfaSecret = secret;
        UpdatedAt = DateTimeOffset.UtcNow;
    }

    public void EnableMfa(string secret)
    {
        if (string.IsNullOrWhiteSpace(secret))
            throw new ArgumentException("MFA secret is required.", nameof(secret));

        MfaSecret = secret;
        MfaEnabled = true;
        UpdatedAt = DateTimeOffset.UtcNow;
    }

    public void DisableMfa()
    {
        MfaEnabled = false;
        MfaSecret = null;
        UpdatedAt = DateTimeOffset.UtcNow;
    }
}
