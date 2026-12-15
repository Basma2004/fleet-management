using System.Security.Claims;
using System.Text;
using Fleet.AuthService.Application.DTOs;
using Fleet.AuthService.Application.Security;
using Fleet.AuthService.Application.Services;
using Fleet.AuthService.Domain.Entities;
using Fleet.AuthService.Domain.Repositories;
using Fleet.Shared.Auth;
using Fleet.Shared.Auth.Extensions;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace AuthService.UnitTests;

public sealed class AuthSecurityTests
{
    private static readonly Guid TenantA = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid TenantB = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private static IConfiguration BuildJwtConfig() =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Issuer"] = "https://auth.fleet.test",
                ["Jwt:Audience"] = "fleet-api",
                ["Jwt:SigningKey"] = "unit-test-super-secret-signing-key-at-least-32-bytes!"
            })
            .Build();

    [Fact]
    public void PasswordHasher_HashesWithRandomSalt_AndVerifiesCorrectly()
    {
        var hasher = new Pbkdf2PasswordHasher();
        var hash1 = hasher.Hash("MeelTech!2026");
        var hash2 = hasher.Hash("MeelTech!2026");

        hash1.Should().NotBe(hash2);
        hasher.Verify("MeelTech!2026", hash1).Should().BeTrue();
        hasher.Verify("WrongPass!2026", hash1).Should().BeFalse();
    }

    [Fact]
    public void TotpService_GeneratesAndVerifiesCode()
    {
        var totp = new TotpService();
        var secret = totp.GenerateSecret();
        var now = DateTimeOffset.UtcNow;
        var code = totp.ComputeCode(secret, now);

        code.Should().HaveLength(6);
        totp.VerifyCode(secret, code, now).Should().BeTrue();
        totp.VerifyCode(secret, "000000", now).Should().BeFalse();
    }

    [Fact]
    public async Task Login_LocksAccountAfterFiveFailedAttempts_AndRecordsSecurityEvents()
    {
        var harness = CreateHarness();
        var user = UserAccount.Create(TenantA, "Ganna", "ganna@meeltech.io", harness.Hasher.Hash("MeelTech!2026"), Roles.SystemAdmin);
        await harness.Users.AddAsync(user);

        for (var i = 0; i < 4; i++)
        {
            var attempt = await harness.Auth.LoginAsync(new LoginRequest("ganna@meeltech.io", "Wrong!1234"), "10.0.0.5");
            attempt.IsSuccess.Should().BeFalse();
            attempt.StatusCode.Should().Be(401);
        }

        var fifth = await harness.Auth.LoginAsync(new LoginRequest("ganna@meeltech.io", "Wrong!1234"), "10.0.0.5");
        fifth.IsSuccess.Should().BeFalse();
        fifth.StatusCode.Should().Be(423);
        fifth.ErrorCode.Should().Be("ACCOUNT_LOCKED");

        // Even correct password is rejected during lockout
        var locked = await harness.Auth.LoginAsync(new LoginRequest("ganna@meeltech.io", "MeelTech!2026"), "10.0.0.5");
        locked.IsSuccess.Should().BeFalse();
        locked.StatusCode.Should().Be(423);

        harness.Events.Items.Should().Contain(e => e.Kind == SecurityEventKinds.FailedLogin && e.Severity == SecuritySeverities.High);
    }

    [Fact]
    public async Task RefreshTokenReuse_RevokesEntireSessionFamily_AndRaisesHighSeverityEvent()
    {
        var harness = CreateHarness();
        var user = UserAccount.Create(TenantA, "Yara", "yara@meeltech.io", harness.Hasher.Hash("MeelTech!2026"), Roles.CompanyAdmin);
        await harness.Users.AddAsync(user);

        var login = await harness.Auth.LoginAsync(new LoginRequest("yara@meeltech.io", "MeelTech!2026"), "10.0.0.10");
        login.IsSuccess.Should().BeTrue();
        var firstRefresh = login.Value!.RefreshToken;

        // Legitimate rotation
        var rotated = await harness.Auth.RefreshAsync(new RefreshRequest(firstRefresh), "10.0.0.10");
        rotated.IsSuccess.Should().BeTrue();
        var secondRefresh = rotated.Value!.RefreshToken;

        // Attacker replays firstRefresh -> must revoke family including secondRefresh
        var replay = await harness.Auth.RefreshAsync(new RefreshRequest(firstRefresh), "198.51.100.7");
        replay.IsSuccess.Should().BeFalse();
        replay.ErrorCode.Should().Be("TOKEN_REUSE_DETECTED");

        // Legitimate user's secondRefresh is now also revoked
        var afterReplay = await harness.Auth.RefreshAsync(new RefreshRequest(secondRefresh), "10.0.0.10");
        afterReplay.IsSuccess.Should().BeFalse();

        harness.Events.Items.Should().Contain(e => e.Kind == SecurityEventKinds.PermissionDenied && e.Severity == SecuritySeverities.High);
    }

    [Fact]
    public async Task Login_WithMfaEnabled_RequiresValidTotpCode()
    {
        var harness = CreateHarness();
        var user = UserAccount.Create(TenantA, "Basma", "basma@meeltech.io", harness.Hasher.Hash("MeelTech!2026"), Roles.FleetManager);
        await harness.Users.AddAsync(user);

        var setup = await harness.Auth.SetupMfaAsync(user.Id, TenantA);
        setup.IsSuccess.Should().BeTrue();

        var validCode = harness.Totp.ComputeCode(setup.Value!.Secret, DateTimeOffset.UtcNow);
        var enable = await harness.Auth.VerifyAndEnableMfaAsync(user.Id, TenantA, validCode, "10.0.0.1");
        enable.IsSuccess.Should().BeTrue();
        enable.Value!.Mfa.Should().BeTrue();

        // Password alone prompts for MFA without issuing JWT
        var step1 = await harness.Auth.LoginAsync(new LoginRequest("basma@meeltech.io", "MeelTech!2026"), "10.0.0.1");
        step1.IsSuccess.Should().BeTrue();
        step1.Value!.MfaRequired.Should().BeTrue();
        step1.Value.AccessToken.Should().BeEmpty();

        // Password + valid TOTP succeeds
        var step2 = await harness.Auth.LoginAsync(new LoginRequest("basma@meeltech.io", "MeelTech!2026", validCode), "10.0.0.1");
        step2.IsSuccess.Should().BeTrue();
        step2.Value!.MfaRequired.Should().BeFalse();
        step2.Value.AccessToken.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public async Task UserManagement_PreventsPrivilegeEscalation_AndEnforcesTenantIsolation()
    {
        var harness = CreateHarness();
        var tenantBUser = UserAccount.Create(TenantB, "Other", "other@tenantb.io", harness.Hasher.Hash("MeelTech!2026"), Roles.FleetManager);
        await harness.Users.AddAsync(tenantBUser);

        // CompanyAdmin cannot invite a SystemAdmin
        var escalate = await harness.UserMgmt.InviteUserAsync(
            TenantA, "company-admin@meeltech.io", actorIsSystemAdmin: false,
            new InviteUserRequest("Evil", "evil@meeltech.io", Roles.SystemAdmin), "10.0.0.2");
        escalate.IsSuccess.Should().BeFalse();
        escalate.StatusCode.Should().Be(403);

        // Tenant A admin cannot update Tenant B user
        var crossTenant = await harness.UserMgmt.UpdateUserAsync(
            TenantA, Guid.NewGuid(), "admin@meeltech.io", actorIsSystemAdmin: true,
            tenantBUser.Id, new UpdateUserRequest(Active: false), "10.0.0.2");
        crossTenant.IsSuccess.Should().BeFalse();
        crossTenant.StatusCode.Should().Be(404);
    }

    [Fact]
    public async Task SecurityExport_RecordsBulkExportEvent_AndNeutralizesCsvFormulas()
    {
        var harness = CreateHarness();
        await harness.Events.AddAsync(SecurityEvent.Create(TenantA, SecurityEventKinds.FailedLogin, SecuritySeverities.Medium, "1.2.3.4", "=CMD|' /C calc'!A0"));

        var (contentType, fileName, content) = await harness.Security.ExportSiemAsync(TenantA, "admin@meeltech.io", "csv", "127.0.0.1");

        contentType.Should().Contain("text/csv");
        fileName.Should().EndWith(".csv");
        var csv = Encoding.UTF8.GetString(content);
        csv.Should().Contain("\"'=CMD");
        harness.Events.Items.Should().Contain(e => e.Kind == SecurityEventKinds.BulkExport);
    }

    [Theory]
    [InlineData(ClaimTypes.Role, "MaintenanceManager", true)]
    [InlineData("role", "maintenancemanager", true)]
    [InlineData("roles", "FleetManager", true)]
    [InlineData("role", "Driver", false)]
    public void HasAnyRole_MatchesStandardRoleClaimTypes_CaseInsensitively(string claimType, string claimValue, bool expected)
    {
        var principal = new ClaimsPrincipal(new ClaimsIdentity([new Claim(claimType, claimValue)], "Bearer"));
        var matched = AuthServiceExtensions.HasAnyRole(
            principal,
            Roles.SystemAdmin,
            Roles.CompanyAdmin,
            Roles.FleetManager,
            Roles.MaintenanceManager);

        matched.Should().Be(expected);
    }

    private static TestHarness CreateHarness()
    {
        var users = new InMemoryUserRepo();
        var refresh = new InMemoryRefreshRepo();
        var resets = new InMemoryResetRepo();
        var events = new InMemorySecurityEventRepo();
        var audits = new InMemoryAuditRepo();
        var hasher = new Pbkdf2PasswordHasher();
        var totp = new TotpService();
        var jwt = new JwtTokenGenerator(BuildJwtConfig());

        return new TestHarness(
            users,
            events,
            hasher,
            totp,
            new AuthAppService(users, refresh, resets, events, audits, hasher, jwt, totp, NullLogger<AuthAppService>.Instance),
            new UserManagementAppService(users, refresh, events, audits, hasher),
            new SecurityAuditAppService(events, audits, users));
    }

    private sealed record TestHarness(
        InMemoryUserRepo Users,
        InMemorySecurityEventRepo Events,
        Pbkdf2PasswordHasher Hasher,
        TotpService Totp,
        AuthAppService Auth,
        UserManagementAppService UserMgmt,
        SecurityAuditAppService Security);

    private sealed class InMemoryUserRepo : IUserAccountRepository
    {
        public List<UserAccount> Items { get; } = [];
        public Task<UserAccount?> GetByIdAsync(Guid id, Guid tenantId, CancellationToken ct = default) =>
            Task.FromResult(Items.FirstOrDefault(u => u.Id == id && u.TenantId == tenantId));
        public Task<UserAccount?> GetByEmailAsync(string normalizedEmail, CancellationToken ct = default) =>
            Task.FromResult(Items.FirstOrDefault(u => u.Email == normalizedEmail));
        public Task<IReadOnlyList<UserAccount>> ListByTenantAsync(Guid tenantId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<UserAccount>>(Items.Where(u => u.TenantId == tenantId).ToList());
        public Task AddAsync(UserAccount user, CancellationToken ct = default) { Items.Add(user); return Task.CompletedTask; }
        public Task SaveChangesAsync(CancellationToken ct = default) => Task.CompletedTask;
    }

    private sealed class InMemoryRefreshRepo : IRefreshTokenRepository
    {
        public List<RefreshToken> Items { get; } = [];
        public Task<RefreshToken?> GetByTokenHashAsync(string tokenHash, CancellationToken ct = default) =>
            Task.FromResult(Items.FirstOrDefault(t => t.TokenHash == tokenHash));
        public Task<IReadOnlyList<RefreshToken>> GetByFamilyIdAsync(Guid familyId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<RefreshToken>>(Items.Where(t => t.FamilyId == familyId).ToList());
        public Task<IReadOnlyList<RefreshToken>> GetActiveByUserIdAsync(Guid userId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<RefreshToken>>(Items.Where(t => t.UserId == userId && !t.IsRevoked).ToList());
        public Task AddAsync(RefreshToken token, CancellationToken ct = default) { Items.Add(token); return Task.CompletedTask; }
        public Task SaveChangesAsync(CancellationToken ct = default) => Task.CompletedTask;
    }

    private sealed class InMemoryResetRepo : IPasswordResetTokenRepository
    {
        public List<PasswordResetToken> Items { get; } = [];
        public Task<PasswordResetToken?> GetByTokenHashAsync(string tokenHash, CancellationToken ct = default) =>
            Task.FromResult(Items.FirstOrDefault(t => t.TokenHash == tokenHash));
        public Task AddAsync(PasswordResetToken token, CancellationToken ct = default) { Items.Add(token); return Task.CompletedTask; }
        public Task SaveChangesAsync(CancellationToken ct = default) => Task.CompletedTask;
    }

    private sealed class InMemorySecurityEventRepo : ISecurityEventRepository
    {
        public List<SecurityEvent> Items { get; } = [];
        public Task<SecurityEvent?> GetByIdAsync(Guid id, Guid tenantId, CancellationToken ct = default) =>
            Task.FromResult(Items.FirstOrDefault(e => e.Id == id && e.TenantId == tenantId));
        public Task<IReadOnlyList<SecurityEvent>> ListByTenantAsync(Guid tenantId, bool onlyOpen, int limit = 100, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<SecurityEvent>>(Items.Where(e => e.TenantId == tenantId && (!onlyOpen || !e.Resolved)).Take(limit).ToList());
        public Task<IReadOnlyList<SecurityEvent>> ListRecentByKindAsync(Guid tenantId, string kind, DateTimeOffset since, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<SecurityEvent>>(Items.Where(e => e.TenantId == tenantId && e.Kind == kind && e.OccurredAt >= since).ToList());
        public Task AddAsync(SecurityEvent securityEvent, CancellationToken ct = default) { Items.Add(securityEvent); return Task.CompletedTask; }
        public Task SaveChangesAsync(CancellationToken ct = default) => Task.CompletedTask;
    }

    private sealed class InMemoryAuditRepo : IAuditLogRepository
    {
        public List<AuditLogEntry> Items { get; } = [];
        public Task<IReadOnlyList<AuditLogEntry>> ListByTenantAsync(Guid tenantId, int limit = 100, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<AuditLogEntry>>(Items.Where(a => a.TenantId == tenantId).Take(limit).ToList());
        public Task<int> CountSinceAsync(Guid tenantId, DateTimeOffset since, CancellationToken ct = default) =>
            Task.FromResult(Items.Count(a => a.TenantId == tenantId && a.OccurredAt >= since));
        public Task AddAsync(AuditLogEntry entry, CancellationToken ct = default) { Items.Add(entry); return Task.CompletedTask; }
        public Task SaveChangesAsync(CancellationToken ct = default) => Task.CompletedTask;
    }
}
