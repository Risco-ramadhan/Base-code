using Dapper;
using EnterpriseBase.Application.Common.CQRS;
using EnterpriseBase.Application.Common.Interfaces;
using EnterpriseBase.Application.Common.Models;
using EnterpriseBase.Application.Features.AuditLogs;
using EnterpriseBase.Application.Features.SystemInfo;
using EnterpriseBase.Infrastructure.ClientCustomizations;
using EnterpriseBase.Infrastructure.Persistence.Dapper;

namespace EnterpriseBase.Infrastructure.Handlers;

public sealed class AuditAndSystemHandlers(
    ISqlConnectionFactory connectionFactory,
    IClientContext clientContext,
    IClientDashboardEnricher dashboardEnricher,
    ActiveClientCustomizations activeCustomizations) :
    IQueryHandler<GetAuditLogsQuery, PagedResponse<AuditLogItemDto>>,
    IQueryHandler<GetPublicClientInfoQuery, PublicClientInfoDto>,
    IQueryHandler<GetServerDetailsQuery, PublicClientInfoDto>,
    IQueryHandler<GetDashboardStatsQuery, DashboardStatsDto>
{
    public async Task<PagedResponse<AuditLogItemDto>> HandleAsync(GetAuditLogsQuery query, CancellationToken cancellationToken = default)
    {
        var page = query.Page < 1 ? 1 : query.Page;
        var pageSize = Math.Clamp(query.PageSize, 1, 100);
        var offset = (page - 1) * pageSize;

        await using var lease = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var where = "1 = 1";
        var param = new DynamicParameters();

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            where += " AND (LOWER(COALESCE(a.UserName, '')) LIKE @Term OR LOWER(a.EntityName) LIKE @Term OR LOWER(a.EntityId) LIKE @Term OR LOWER(COALESCE(a.AffectedColumns, '')) LIKE @Term)";
            param.Add("Term", $"%{query.Search.Trim().ToLowerInvariant()}%");
        }

        if (!string.IsNullOrWhiteSpace(query.Action))
        {
            where += " AND a.Action = @Action";
            param.Add("Action", query.Action.Trim());
        }

        if (!string.IsNullOrWhiteSpace(query.EntityName))
        {
            where += " AND a.EntityName = @EntityName";
            param.Add("EntityName", query.EntityName.Trim());
        }

        param.Add("Offset", offset);
        param.Add("PageSize", pageSize);

        var totalCount = await lease.Connection.ExecuteScalarAsync<int>(new CommandDefinition(
            $"SELECT COUNT(1) FROM AuditLogs a WHERE {where};", param, cancellationToken: cancellationToken));

        var items = (await lease.Connection.QueryAsync<EnterpriseBase.Domain.Entities.AuditLog>(new CommandDefinition($"""
            SELECT a.Id, a.ClientCode, a.UserId, a.UserName, a.Action, a.EntityName, a.EntityId,
                   a.OldValues, a.NewValues, a.AffectedColumns, a.IpAddress, a.CreatedAt
            FROM AuditLogs a
            WHERE {where}
            {lease.Dialect.Paginate("ORDER BY a.CreatedAt DESC")};
            """, param, cancellationToken: cancellationToken)))
            .Select(a => new AuditLogItemDto(
                a.Id, a.ClientCode, a.UserId, a.UserName, a.Action, a.EntityName, a.EntityId,
                a.OldValues, a.NewValues, a.AffectedColumns, a.IpAddress, a.CreatedAt))
            .ToList();

        return new PagedResponse<AuditLogItemDto>
        {
            Items = items,
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount
        };
    }

    public Task<PublicClientInfoDto> HandleAsync(GetPublicClientInfoQuery query, CancellationToken cancellationToken = default)
    {
        var cfg = clientContext.Config;
        return Task.FromResult(new PublicClientInfoDto(
            cfg.ClientId,
            cfg.ClientCode,
            cfg.ClientName,
            cfg.Edition,
            cfg.EnvironmentLabel,
            string.Empty,
            cfg.Branding,
            cfg.Modules,
            cfg.FeatureFlags,
            []));
    }

    public Task<PublicClientInfoDto> HandleAsync(GetServerDetailsQuery query, CancellationToken cancellationToken = default)
    {
        var cfg = clientContext.Config;
        return Task.FromResult(new PublicClientInfoDto(
            cfg.ClientId,
            cfg.ClientCode,
            cfg.ClientName,
            cfg.Edition,
            cfg.EnvironmentLabel,
            cfg.Database.Provider,
            cfg.Branding,
            cfg.Modules,
            cfg.FeatureFlags,
            activeCustomizations.LoadedNames));
    }

    public async Task<DashboardStatsDto> HandleAsync(GetDashboardStatsQuery query, CancellationToken cancellationToken = default)
    {
        var cfg = clientContext.Config;
        var since = DateTime.UtcNow.AddHours(-24);

        await using var lease = await connectionFactory.OpenConnectionAsync(cancellationToken);
        var conn = lease.Connection;

        var totalUsers = await conn.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM AppUsers WHERE IsDeleted = 0;", cancellationToken: cancellationToken));
        var activeUsers = await conn.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM AppUsers WHERE IsDeleted = 0 AND IsActive = 1;", cancellationToken: cancellationToken));
        var totalRoles = await conn.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM AppRoles WHERE IsDeleted = 0;", cancellationToken: cancellationToken));
        var totalPermissions = await conn.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM AppPermissions;", cancellationToken: cancellationToken));
        var totalMenus = await conn.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM AppMenus WHERE IsDeleted = 0;", cancellationToken: cancellationToken));
        var auditLast24h = await conn.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM AuditLogs WHERE CreatedAt >= @Since;", new { Since = since }, cancellationToken: cancellationToken));

        var recentSql = lease.Dialect.LimitTop(6, "Id, Action, EntityName, UserName, CreatedAt FROM AuditLogs ORDER BY CreatedAt DESC");
        var recentActivities = (await conn.QueryAsync<EnterpriseBase.Domain.Entities.AuditLog>(new CommandDefinition(
            recentSql, cancellationToken: cancellationToken)))
            .Select(a => new RecentActivityDto(a.Id, a.Action, a.EntityName, a.UserName, a.CreatedAt))
            .ToList();

        var roleDistribution = (await conn.QueryAsync<RoleDistributionRow>(new CommandDefinition("""
            SELECT r.Name AS RoleName,
                   r.AccentColor AS AccentColor,
                   COUNT(u.Id) AS UserCount
            FROM AppRoles r
            LEFT JOIN AppUserRoles ur ON ur.RoleId = r.Id
            LEFT JOIN AppUsers u ON u.Id = ur.UserId AND u.IsDeleted = 0
            WHERE r.IsDeleted = 0
            GROUP BY r.Id, r.Name, r.AccentColor, r.IsSystemRole
            ORDER BY r.IsSystemRole DESC, r.Name ASC;
            """, cancellationToken: cancellationToken)))
            .Select(r => new RoleDistributionDto(r.RoleName, r.AccentColor, r.UserCount))
            .ToList();

        return new DashboardStatsDto(
            totalUsers,
            activeUsers,
            totalRoles,
            totalPermissions,
            totalMenus,
            cfg.Modules.Count(m => m.Value),
            cfg.Modules.Count,
            auditLast24h,
            dashboardEnricher.GetWelcomeSubtitle(cfg),
            dashboardEnricher.GetClientHighlights(cfg),
            recentActivities,
            roleDistribution);
    }

    private sealed class RoleDistributionRow
    {
        public string RoleName { get; init; } = string.Empty;
        public string AccentColor { get; init; } = string.Empty;
        public int UserCount { get; init; }
    }
}
