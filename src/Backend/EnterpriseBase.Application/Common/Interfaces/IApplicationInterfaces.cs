using EnterpriseBase.Application.Common.Settings;
using EnterpriseBase.Domain.Entities;

namespace EnterpriseBase.Application.Common.Interfaces;

public interface ICurrentUserService
{
    Guid? UserId { get; }
    string? Username { get; }
    string? Email { get; }
    string? IpAddress { get; }
    bool IsAuthenticated { get; }
    IReadOnlyCollection<string> Permissions { get; }
    bool HasPermission(string permissionCode);
}

public interface IClientContext
{
    ClientConfigurationOptions Config { get; }
    string ClientCode { get; }
    string ClientName { get; }
    bool IsModuleEnabled(string? moduleName);
    bool IsFeatureEnabled(string featureName, bool defaultValue = false);
}

public interface IPasswordHasher
{
    string HashPassword(string password);
    bool VerifyPassword(string password, string passwordHash);
}

public interface ITokenService
{
    string GenerateAccessToken(AppUser user, IEnumerable<string> roles, IEnumerable<string> permissions);
    string GenerateRefreshToken();
    DateTime GetAccessTokenExpirationUtc();
    DateTime GetRefreshTokenExpirationUtc();
}

/// <summary>
/// Example client-extensible hook. Individual clients in ClientCustomizations/Clients/{Code}
/// can override this service via IClientServiceInstaller without modifying core code.
/// </summary>
public interface IClientDashboardEnricher
{
    string GetWelcomeSubtitle(ClientConfigurationOptions config);
    IReadOnlyList<string> GetClientHighlights(ClientConfigurationOptions config);
}
