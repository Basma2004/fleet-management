using Fleet.AuthService.Application.Security;
using Fleet.AuthService.Domain.Entities;
using Fleet.Shared.Auth;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Fleet.AuthService.Infrastructure.Persistence;

/// <summary>
/// Seeds default MeelTech development tenant users when running in Development
/// and the database has no users yet. Never runs in Production.
/// </summary>
public static class AuthDbSeeder
{
    public static readonly Guid DevTenantId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    public static async Task SeedDevelopmentAsync(
        AuthDbContext db,
        IPasswordHasher passwordHasher,
        IConfiguration configuration,
        ILogger logger,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(passwordHasher);
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(logger);

        if (await db.Users.AnyAsync(ct))
            return;

        var defaultPassword = configuration["AuthSeed:DefaultPassword"];
        if (string.IsNullOrWhiteSpace(defaultPassword))
            defaultPassword = "MeelTech!2026";

        var hash = passwordHasher.Hash(defaultPassword);
        var now = DateTimeOffset.UtcNow;

        var users = new[]
        {
            UserAccount.Create(DevTenantId, "Ganna Mahdy", "ganna@meeltech.io", hash, Roles.SystemAdmin),
            UserAccount.Create(DevTenantId, "Yara Ahmed", "yara@meeltech.io", hash, Roles.CompanyAdmin),
            UserAccount.Create(DevTenantId, "Basma Khaled", "basma@meeltech.io", hash, Roles.FleetManager),
            UserAccount.Create(DevTenantId, "Omar Tarek", "maintenance@meeltech.io", hash, Roles.MaintenanceManager),
            UserAccount.Create(DevTenantId, "Fleet Seeder", "seeder@meeltech.io", hash, Roles.SystemAdmin)
        };

        await db.Users.AddRangeAsync(users, ct);

        await db.AuditLogs.AddRangeAsync(
        [
            AuditLogEntry.Create(DevTenantId, "system", "auth.tenant_initialized", "MeelTech Fleet Dev Tenant", "127.0.0.1", now.AddMinutes(-10))
        ], ct);

        await db.SaveChangesAsync(ct);
        logger.LogInformation("Seeded {Count} development accounts for tenant {TenantId}.", users.Length, DevTenantId);
    }
}
