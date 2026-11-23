using EnterpriseBase.Application.Common.CQRS;
using EnterpriseBase.Application.Common.Interfaces;
using EnterpriseBase.Application.Common.Models;
using EnterpriseBase.Application.Features.AuditLogs;
using EnterpriseBase.Application.Features.SystemInfo;
using EnterpriseBase.Infrastructure.ClientCustomizations;
using EnterpriseBase.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EnterpriseBase.Infrastructure.Handlers;

public sealed class AuditAndSystemHandlers(
    AppDbContext dbContext,
    IClientContext clientContext,
    IClientDashboardEnricher dashboardEnricher,
    ActiveClientCustomizations activeCustomizations) :
    IQueryHandler<GetAuditLogsQuery, PagedResponse<AuditLogItemDto>>,
    IQueryHandler<GetPublicClientInfoQuery, PublicClientInfoDto>,
    IQueryHandler<GetDashboardStatsQuery, DashboardStatsDto>
{
    public async Task<PagedResponse<AuditLogItemDto>> HandleAsync(GetAuditLogsQuery query, CancellationToken cancellationToken = default)
    {
        var page = query.Page < 1 ? 1 : query.Page;
        var pageSize = Math.Clamp(query.PageSize, 1, 100);

        var logsQuery = dbContext.AuditLogs.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLowerInvariant();
            logsQuery = logsQuery.Where(a =>
                (a.UserName != null && a.UserName.ToLower().Contains(term)) ||
                a.EntityName.ToLower().Contains(term) ||
                a.EntityId.ToLower().Contains(term) ||
                (a.AffectedColumns != null && a.AffectedColumns.ToLower().Contains(term)));
        }

        if (!string.IsNullOrWhiteSpace(query.Action))
        {
            logsQuery = logsQuery.Where(a => a.Action == query.Action);
        }

        if (!string.IsNullOrWhiteSpace(query.EntityName))
        {
            logsQuery = logsQuery.Where(a => a.EntityName == query.EntityName);
        }

        var totalCount = await logsQuery.CountAsync(cancellationToken);
        var items = await logsQuery
            .OrderByDescending(a => a.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(a => new AuditLogItemDto(
                a.Id,
                a.ClientCode,
                a.UserId,
                a.UserName,
                a.Action,
                a.EntityName,
                a.EntityId,
                a.OldValues,
                a.NewValues,
                a.AffectedColumns,
                a.IpAddress,
                a.CreatedAt))
            .ToListAsync(cancellationToken);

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
        var dto = new PublicClientInfoDto(
            cfg.ClientId,
            cfg.ClientCode,
            cfg.ClientName,
            cfg.Edition,
            cfg.EnvironmentLabel,
            cfg.Database.Provider,
            cfg.Branding,
            cfg.Modules,
            cfg.FeatureFlags,
            activeCustomizations.LoadedNames);

        return Task.FromResult(dto);
    }

    public async Task<DashboardStatsDto> HandleAsync(GetDashboardStatsQuery query, CancellationToken cancellationToken = default)
    {
        var cfg = clientContext.Config;
        var since = DateTime.UtcNow.AddHours(-24);

        var totalUsers = await dbContext.Users.CountAsync(cancellationToken);
        var activeUsers = await dbContext.Users.CountAsync(u => u.IsActive, cancellationToken);
        var totalRoles = await dbContext.Roles.CountAsync(cancellationToken);
        var totalPermissions = await dbContext.Permissions.CountAsync(cancellationToken);
        var totalMenus = await dbContext.Menus.CountAsync(cancellationToken);
        var auditLast24h = await dbContext.AuditLogs.CountAsync(a => a.CreatedAt >= since, cancellationToken);

        var recentActivities = await dbContext.AuditLogs
            .AsNoTracking()
            .OrderByDescending(a => a.CreatedAt)
            .Take(6)
            .Select(a => new RecentActivityDto(a.Id, a.Action, a.EntityName, a.UserName, a.CreatedAt))
            .ToListAsync(cancellationToken);

        var roleDistribution = await dbContext.Roles
            .AsNoTracking()
            .Select(r => new RoleDistributionDto(
                r.Name,
                r.AccentColor,
                r.UserRoles.Count(ur => !ur.User.IsDeleted)))
            .ToListAsync(cancellationToken);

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
}
