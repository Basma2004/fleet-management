using Fleet.AuthService.Domain.Entities;
using Fleet.AuthService.Domain.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Fleet.AuthService.Infrastructure.Persistence;

public sealed class UserAccountRepository : IUserAccountRepository
{
    private readonly AuthDbContext _db;

    public UserAccountRepository(AuthDbContext db) => _db = db;

    public Task<UserAccount?> GetByIdAsync(Guid id, Guid tenantId, CancellationToken ct = default) =>
        _db.Users.FirstOrDefaultAsync(u => u.Id == id && u.TenantId == tenantId, ct);

    public Task<UserAccount?> GetByEmailAsync(string normalizedEmail, CancellationToken ct = default) =>
        _db.Users.FirstOrDefaultAsync(u => u.Email == normalizedEmail, ct);

    public async Task<IReadOnlyList<UserAccount>> ListByTenantAsync(Guid tenantId, CancellationToken ct = default) =>
        await _db.Users
            .Where(u => u.TenantId == tenantId)
            .OrderBy(u => u.FullName)
            .ToListAsync(ct);

    public async Task AddAsync(UserAccount user, CancellationToken ct = default) =>
        await _db.Users.AddAsync(user, ct);

    public Task SaveChangesAsync(CancellationToken ct = default) =>
        _db.SaveChangesAsync(ct);
}

public sealed class RefreshTokenRepository : IRefreshTokenRepository
{
    private readonly AuthDbContext _db;

    public RefreshTokenRepository(AuthDbContext db) => _db = db;

    public Task<RefreshToken?> GetByTokenHashAsync(string tokenHash, CancellationToken ct = default) =>
        _db.RefreshTokens.FirstOrDefaultAsync(t => t.TokenHash == tokenHash, ct);

    public async Task<IReadOnlyList<RefreshToken>> GetByFamilyIdAsync(Guid familyId, CancellationToken ct = default) =>
        await _db.RefreshTokens.Where(t => t.FamilyId == familyId).ToListAsync(ct);

    public async Task<IReadOnlyList<RefreshToken>> GetActiveByUserIdAsync(Guid userId, CancellationToken ct = default) =>
        await _db.RefreshTokens
            .Where(t => t.UserId == userId && t.RevokedAt == null)
            .ToListAsync(ct);

    public async Task AddAsync(RefreshToken token, CancellationToken ct = default) =>
        await _db.RefreshTokens.AddAsync(token, ct);

    public Task SaveChangesAsync(CancellationToken ct = default) =>
        _db.SaveChangesAsync(ct);
}

public sealed class PasswordResetTokenRepository : IPasswordResetTokenRepository
{
    private readonly AuthDbContext _db;

    public PasswordResetTokenRepository(AuthDbContext db) => _db = db;

    public Task<PasswordResetToken?> GetByTokenHashAsync(string tokenHash, CancellationToken ct = default) =>
        _db.PasswordResetTokens.FirstOrDefaultAsync(t => t.TokenHash == tokenHash, ct);

    public async Task AddAsync(PasswordResetToken token, CancellationToken ct = default) =>
        await _db.PasswordResetTokens.AddAsync(token, ct);

    public Task SaveChangesAsync(CancellationToken ct = default) =>
        _db.SaveChangesAsync(ct);
}

public sealed class SecurityEventRepository : ISecurityEventRepository
{
    private readonly AuthDbContext _db;

    public SecurityEventRepository(AuthDbContext db) => _db = db;

    public Task<SecurityEvent?> GetByIdAsync(Guid id, Guid tenantId, CancellationToken ct = default) =>
        _db.SecurityEvents.FirstOrDefaultAsync(e => e.Id == id && e.TenantId == tenantId, ct);

    public async Task<IReadOnlyList<SecurityEvent>> ListByTenantAsync(Guid tenantId, bool onlyOpen, int limit = 100, CancellationToken ct = default)
    {
        var query = _db.SecurityEvents.Where(e => e.TenantId == tenantId);
        if (onlyOpen)
            query = query.Where(e => !e.Resolved);

        return await query
            .OrderByDescending(e => e.OccurredAt)
            .Take(limit)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<SecurityEvent>> ListRecentByKindAsync(Guid tenantId, string kind, DateTimeOffset since, CancellationToken ct = default) =>
        await _db.SecurityEvents
            .Where(e => e.TenantId == tenantId && e.Kind == kind && e.OccurredAt >= since)
            .OrderByDescending(e => e.OccurredAt)
            .ToListAsync(ct);

    public async Task AddAsync(SecurityEvent securityEvent, CancellationToken ct = default) =>
        await _db.SecurityEvents.AddAsync(securityEvent, ct);

    public Task SaveChangesAsync(CancellationToken ct = default) =>
        _db.SaveChangesAsync(ct);
}

public sealed class AuditLogRepository : IAuditLogRepository
{
    private readonly AuthDbContext _db;

    public AuditLogRepository(AuthDbContext db) => _db = db;

    public async Task<IReadOnlyList<AuditLogEntry>> ListByTenantAsync(Guid tenantId, int limit = 100, CancellationToken ct = default) =>
        await _db.AuditLogs
            .Where(a => a.TenantId == tenantId)
            .OrderByDescending(a => a.OccurredAt)
            .Take(limit)
            .ToListAsync(ct);

    public Task<int> CountSinceAsync(Guid tenantId, DateTimeOffset since, CancellationToken ct = default) =>
        _db.AuditLogs.CountAsync(a => a.TenantId == tenantId && a.OccurredAt >= since, ct);

    public async Task AddAsync(AuditLogEntry entry, CancellationToken ct = default) =>
        await _db.AuditLogs.AddAsync(entry, ct);

    public Task SaveChangesAsync(CancellationToken ct = default) =>
        _db.SaveChangesAsync(ct);
}
