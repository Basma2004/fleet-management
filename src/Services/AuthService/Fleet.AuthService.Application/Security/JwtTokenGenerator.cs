using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Fleet.AuthService.Domain.Entities;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;

namespace Fleet.AuthService.Application.Security;

public interface IJwtTokenGenerator
{
    (string Token, DateTimeOffset ExpiresAt) GenerateAccessToken(UserAccount user, bool extendedLifetime);
    (string RawToken, string TokenHash) GenerateOpaqueToken();
    string HashOpaqueToken(string rawToken);
}

public sealed class JwtTokenGenerator : IJwtTokenGenerator
{
    private readonly string _issuer;
    private readonly string _audience;
    private readonly SymmetricSecurityKey _signingKey;
    private readonly int _accessTokenMinutes;
    private readonly int _extendedAccessTokenMinutes;

    public JwtTokenGenerator(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var jwtSection = configuration.GetSection("Jwt");
        _issuer = jwtSection["Issuer"] ?? throw new InvalidOperationException("Jwt:Issuer is required.");
        _audience = jwtSection["Audience"] ?? throw new InvalidOperationException("Jwt:Audience is required.");
        var key = jwtSection["SigningKey"];
        if (string.IsNullOrWhiteSpace(key) || Encoding.UTF8.GetByteCount(key) < 32)
            throw new InvalidOperationException("Jwt:SigningKey must be at least 32 bytes (256 bits).");

        _signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key));
        _accessTokenMinutes = int.TryParse(jwtSection["AccessTokenMinutes"], out var mins) && mins > 0 ? mins : 30;
        _extendedAccessTokenMinutes = int.TryParse(jwtSection["ExtendedAccessTokenMinutes"], out var ext) && ext > 0 ? ext : 480;
    }

    public (string Token, DateTimeOffset ExpiresAt) GenerateAccessToken(UserAccount user, bool extendedLifetime)
    {
        ArgumentNullException.ThrowIfNull(user);

        var now = DateTimeOffset.UtcNow;
        var expiresAt = now.AddMinutes(extendedLifetime ? _extendedAccessTokenMinutes : _accessTokenMinutes);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new(JwtRegisteredClaimNames.Email, user.Email),
            new("name", user.FullName),
            new("tenant_id", user.TenantId.ToString()),
            new("role", user.Role),
            new("mfa", user.MfaEnabled ? "true" : "false"),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N"))
        };

        var creds = new SigningCredentials(_signingKey, SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(
            issuer: _issuer,
            audience: _audience,
            claims: claims,
            notBefore: now.UtcDateTime,
            expires: expiresAt.UtcDateTime,
            signingCredentials: creds);

        return (new JwtSecurityTokenHandler().WriteToken(token), expiresAt);
    }

    public (string RawToken, string TokenHash) GenerateOpaqueToken()
    {
        var bytes = RandomNumberGenerator.GetBytes(48);
        var raw = Convert.ToBase64String(bytes)
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');
        return (raw, HashOpaqueToken(raw));
    }

    public string HashOpaqueToken(string rawToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rawToken);
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(rawToken));
        return Convert.ToHexString(hash);
    }
}
