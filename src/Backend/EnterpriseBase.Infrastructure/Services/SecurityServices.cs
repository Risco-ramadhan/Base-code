using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using EnterpriseBase.Application.Common.Interfaces;
using EnterpriseBase.Application.Common.Settings;
using EnterpriseBase.Domain.Entities;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace EnterpriseBase.Infrastructure.Services;

public sealed class BcryptPasswordHasher : IPasswordHasher
{
    public string HashPassword(string password) => BCrypt.Net.BCrypt.HashPassword(password, workFactor: 11);
    public bool VerifyPassword(string password, string passwordHash) => BCrypt.Net.BCrypt.Verify(password, passwordHash);
}

public sealed class ClientContext(IOptions<ClientConfigurationOptions> options) : IClientContext
{
    public ClientConfigurationOptions Config => options.Value;
    public string ClientCode => options.Value.ClientCode;
    public string ClientName => options.Value.ClientName;
    public bool IsModuleEnabled(string? moduleName) => options.Value.IsModuleEnabled(moduleName);
    public bool IsFeatureEnabled(string featureName, bool defaultValue = false) =>
        options.Value.IsFeatureEnabled(featureName, defaultValue);
}

public sealed class DefaultClientDashboardEnricher : IClientDashboardEnricher
{
    public string GetWelcomeSubtitle(ClientConfigurationOptions config) =>
        $"Isolated server instance configured for {config.ClientName} ({config.ClientCode}) on {config.Database.Provider}.";

    public IReadOnlyList<string> GetClientHighlights(ClientConfigurationOptions config) =>
    [
        $"Edition: {config.Edition} ({config.EnvironmentLabel})",
        $"Active Database Provider: {config.Database.Provider}",
        "Core EnterpriseBase services active (no client override registered)"
    ];
}

public sealed class JwtTokenService(
    IOptions<JwtSettings> jwtOptions,
    IClientContext clientContext) : ITokenService
{
    public string GenerateAccessToken(AppUser user, IEnumerable<string> roles, IEnumerable<string> permissions)
    {
        var settings = jwtOptions.Value;
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(settings.SecretKey));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.Username),
            new(ClaimTypes.Email, user.Email),
            new("full_name", user.FullName),
            new("client_code", clientContext.ClientCode),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };

        foreach (var role in roles.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            claims.Add(new Claim(ClaimTypes.Role, role));
        }

        foreach (var permission in permissions.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            claims.Add(new Claim("permission", permission));
        }

        var token = new JwtSecurityToken(
            issuer: settings.Issuer,
            audience: settings.Audience,
            claims: claims,
            expires: GetAccessTokenExpirationUtc(),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    public string GenerateRefreshToken()
    {
        var randomBytes = RandomNumberGenerator.GetBytes(64);
        return Convert.ToBase64String(randomBytes);
    }

    public DateTime GetAccessTokenExpirationUtc() =>
        DateTime.UtcNow.AddMinutes(jwtOptions.Value.AccessTokenExpirationMinutes);

    public DateTime GetRefreshTokenExpirationUtc() =>
        DateTime.UtcNow.AddDays(jwtOptions.Value.RefreshTokenExpirationDays);
}
