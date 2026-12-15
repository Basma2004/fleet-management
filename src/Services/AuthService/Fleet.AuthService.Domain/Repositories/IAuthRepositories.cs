using Fleet.AuthService.Domain.Entities;

namespace Fleet.AuthService.Domain.Repositories;

public interface IUserAccountRepository
{
    Task<UserAccount?> GetByIdAsync(Guid id, Guid tenantId, CancellationToken ct = default);
    Task<UserAccount?> GetByEmailAsync(string normalizedEmail, CancellationToken ct = default);
    Task<IReadOnlyList<UserAccount>> ListByTenantAsync(Guid tenantId, CancellationToken ct = default);
    Task AddAsync(UserAccount user, CancellationToken ct = default);
    Task SaveChangesAsync(CancellationToken ct = default);
}

public interface IRefreshTokenRepository
{
    Task<RefreshToken?> GetByTokenHashAsync(string tokenHash, CancellationToken ct = default);
    Task<IReadOnlyList<RefreshToken>> GetByFamilyIdAsync(Guid familyId, CancellationToken ct = default);
    Task<IReadOnlyList<RefreshToken>> GetActiveByUserIdAsync(Guid userId, CancellationToken ct = default);
    Task AddAsync(RefreshToken token, CancellationToken ct = default);
    Task SaveChangesAsync(CancellationToken ct = default);
}

public interface IPasswordResetTokenRepository
{
    Task<PasswordResetToken?> GetByTokenHashAsync(string tokenHash, CancellationToken ct = default);
    Task AddAsync(PasswordResetToken token, CancellationToken ct = default);
    Task SaveChangesAsync(CancellationToken ct = default);
}

public interface ISecurityEventRepository
{
    Task<SecurityEvent?> GetByIdAsync(Guid id, Guid tenantId, CancellationToken ct = default);
    Task<IReadOnlyList<SecurityEvent>> ListByTenantAsync(Guid tenantId, bool onlyOpen, int limit = 100, CancellationToken ct = default);
    Task<IReadOnlyList<SecurityEvent>> ListRecentByKindAsync(Guid tenantId, string kind, DateTimeOffset since, CancellationToken ct = default);
    Task AddAsync(SecurityEvent securityEvent, CancellationToken ct = default);
    Task SaveChangesAsync(CancellationToken ct = default);
}

public interface IAuditLogRepository
{
    Task<IReadOnlyList<AuditLogEntry>> ListByTenantAsync(Guid tenantId, int limit = 100, CancellationToken ct = default);
    Task<int> CountSinceAsync(Guid tenantId, DateTimeOffset since, CancellationToken ct = default);
    Task AddAsync(AuditLogEntry entry, CancellationToken ct = default);
    Task SaveChangesAsync(CancellationToken ct = default);
}
