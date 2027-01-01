using EnterpriseBase.Application.Common.CQRS;
using EnterpriseBase.Application.Common.Settings;

namespace EnterpriseBase.Application.Features.SystemInfo;

public sealed record GetPublicClientInfoQuery : IQuery<PublicClientInfoDto>;
public sealed record GetServerDetailsQuery : IQuery<PublicClientInfoDto>;
public sealed record GetDashboardStatsQuery : IQuery<DashboardStatsDto>;

public sealed record PublicClientInfoDto(
    string ClientId,
    string ClientCode,
    string ClientName,
    string Edition,
    string EnvironmentLabel,
    string DatabaseProvider,
    ClientBrandingOptions Branding,
    IReadOnlyDictionary<string, bool> Modules,
    IReadOnlyDictionary<string, bool> FeatureFlags,
    IReadOnlyList<string> ActiveCustomizations);

public sealed record DashboardStatsDto(
    int TotalUsers,
    int ActiveUsers,
    int TotalRoles,
    int TotalPermissions,
    int TotalMenus,
    int EnabledModulesCount,
    int TotalModulesCount,
    int AuditEventsLast24Hours,
    string WelcomeSubtitle,
    IReadOnlyList<string> ClientHighlights,
    IReadOnlyList<RecentActivityDto> RecentActivities,
    IReadOnlyList<RoleDistributionDto> RoleDistribution);

public sealed record RecentActivityDto(
    Guid Id,
    string Action,
    string EntityName,
    string? UserName,
    DateTime CreatedAt);

public sealed record RoleDistributionDto(
    string RoleName,
    string? AccentColor,
    int UserCount);
