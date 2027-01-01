using EnterpriseBase.Application.Common.CQRS;
using EnterpriseBase.Application.Common.Interfaces;
using EnterpriseBase.Application.Common.Models;
using EnterpriseBase.Application.Common.Settings;
using EnterpriseBase.Application.Features.Approvals;
using EnterpriseBase.Application.Features.AuditLogs;
using EnterpriseBase.Application.Features.Auth;
using EnterpriseBase.Application.Features.Menus;
using EnterpriseBase.Application.Features.Roles;
using EnterpriseBase.Application.Features.SystemInfo;
using EnterpriseBase.Application.Features.Users;
using EnterpriseBase.Infrastructure.ClientCustomizations;
using EnterpriseBase.Infrastructure.Handlers;
using EnterpriseBase.Infrastructure.Persistence;
using EnterpriseBase.Infrastructure.Persistence.Dapper;
using EnterpriseBase.Infrastructure.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace EnterpriseBase.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration,
        ClientConfigurationOptions clientConfig)
    {
        services.AddScoped<IClientContext, ClientContext>();
        services.AddSingleton<IPasswordHasher, BcryptPasswordHasher>();
        services.AddScoped<ITokenService, JwtTokenService>();
        services.AddScoped<IClientDashboardEnricher, DefaultClientDashboardEnricher>();

        // 100% Raw SQL via Dapper + DbUp Migration Infrastructure
        DapperTypeHandlers.EnsureRegistered();
        services.AddSingleton<ISqlConnectionFactory, SqlConnectionFactory>();
        services.AddScoped<IDapperUnitOfWork, DapperUnitOfWork>();
        services.AddScoped<IDapperAuditService, DapperAuditService>();
        services.AddSingleton<DatabaseMigrationRunner>();
        services.AddScoped<ApprovalWorkflowService>();
        services.AddScoped<DatabaseInitializer>();

        // Register CQRS-lite Handlers
        services.AddScoped<AuthHandlers>();
        services.AddScoped<ICommandHandler<LoginCommand, AuthResponse>>(sp => sp.GetRequiredService<AuthHandlers>());
        services.AddScoped<ICommandHandler<RefreshTokenCommand, AuthResponse>>(sp => sp.GetRequiredService<AuthHandlers>());
        services.AddScoped<ICommandHandler<LogoutCommand, bool>>(sp => sp.GetRequiredService<AuthHandlers>());
        services.AddScoped<IQueryHandler<GetCurrentUserQuery, CurrentUserSessionDto>>(sp => sp.GetRequiredService<AuthHandlers>());

        services.AddScoped<UserHandlers>();
        services.AddScoped<IQueryHandler<GetUsersQuery, PagedResponse<UserListItemDto>>>(sp => sp.GetRequiredService<UserHandlers>());
        services.AddScoped<IQueryHandler<GetUserByIdQuery, UserListItemDto>>(sp => sp.GetRequiredService<UserHandlers>());
        services.AddScoped<ICommandHandler<CreateUserCommand, UserListItemDto>>(sp => sp.GetRequiredService<UserHandlers>());
        services.AddScoped<ICommandHandler<UpdateUserCommand, UserListItemDto>>(sp => sp.GetRequiredService<UserHandlers>());
        services.AddScoped<ICommandHandler<ToggleUserStatusCommand, UserListItemDto>>(sp => sp.GetRequiredService<UserHandlers>());
        services.AddScoped<ICommandHandler<DeleteUserCommand, bool>>(sp => sp.GetRequiredService<UserHandlers>());

        services.AddScoped<RoleHandlers>();
        services.AddScoped<IQueryHandler<GetRolesQuery, IReadOnlyList<RoleSummaryDto>>>(sp => sp.GetRequiredService<RoleHandlers>());
        services.AddScoped<IQueryHandler<GetRoleDetailQuery, RoleDetailDto>>(sp => sp.GetRequiredService<RoleHandlers>());
        services.AddScoped<IQueryHandler<GetPermissionCatalogQuery, IReadOnlyList<PermissionGroupDto>>>(sp => sp.GetRequiredService<RoleHandlers>());
        services.AddScoped<ICommandHandler<CreateRoleCommand, RoleDetailDto>>(sp => sp.GetRequiredService<RoleHandlers>());
        services.AddScoped<ICommandHandler<UpdateRoleCommand, RoleDetailDto>>(sp => sp.GetRequiredService<RoleHandlers>());
        services.AddScoped<ICommandHandler<UpdateRoleAccessCommand, RoleDetailDto>>(sp => sp.GetRequiredService<RoleHandlers>());
        services.AddScoped<ICommandHandler<DeleteRoleCommand, bool>>(sp => sp.GetRequiredService<RoleHandlers>());

        services.AddScoped<MenuHandlers>();
        services.AddScoped<IQueryHandler<GetAllMenusQuery, IReadOnlyList<MenuManageDto>>>(sp => sp.GetRequiredService<MenuHandlers>());
        services.AddScoped<ICommandHandler<CreateMenuCommand, MenuManageDto>>(sp => sp.GetRequiredService<MenuHandlers>());
        services.AddScoped<ICommandHandler<UpdateMenuCommand, MenuManageDto>>(sp => sp.GetRequiredService<MenuHandlers>());
        services.AddScoped<ICommandHandler<DeleteMenuCommand, bool>>(sp => sp.GetRequiredService<MenuHandlers>());

        services.AddScoped<AuditAndSystemHandlers>();
        services.AddScoped<IQueryHandler<GetAuditLogsQuery, PagedResponse<AuditLogItemDto>>>(sp => sp.GetRequiredService<AuditAndSystemHandlers>());
        services.AddScoped<IQueryHandler<GetPublicClientInfoQuery, PublicClientInfoDto>>(sp => sp.GetRequiredService<AuditAndSystemHandlers>());
        services.AddScoped<IQueryHandler<GetServerDetailsQuery, PublicClientInfoDto>>(sp => sp.GetRequiredService<AuditAndSystemHandlers>());
        services.AddScoped<IQueryHandler<GetDashboardStatsQuery, DashboardStatsDto>>(sp => sp.GetRequiredService<AuditAndSystemHandlers>());

        services.AddScoped<ApprovalHandlers>();
        services.AddScoped<IQueryHandler<GetMenuApprovalRuleQuery, MenuApprovalRuleDto>>(sp => sp.GetRequiredService<ApprovalHandlers>());
        services.AddScoped<ICommandHandler<SaveMenuApprovalRuleCommand, MenuApprovalRuleDto>>(sp => sp.GetRequiredService<ApprovalHandlers>());
        services.AddScoped<IQueryHandler<GetApprovalInboxQuery, PagedResponse<ApprovalInboxItemDto>>>(sp => sp.GetRequiredService<ApprovalHandlers>());
        services.AddScoped<IQueryHandler<GetApprovalInstanceDetailQuery, ApprovalInstanceDetailDto>>(sp => sp.GetRequiredService<ApprovalHandlers>());
        services.AddScoped<ICommandHandler<ActOnApprovalInstanceCommand, ApprovalInstanceDetailDto>>(sp => sp.GetRequiredService<ApprovalHandlers>());
        services.AddScoped<IQueryHandler<GetPurchaseRequestsQuery, PurchaseRequestListResultDto>>(sp => sp.GetRequiredService<ApprovalHandlers>());
        services.AddScoped<ICommandHandler<CreatePurchaseRequestCommand, PurchaseRequestItemDto>>(sp => sp.GetRequiredService<ApprovalHandlers>());
        services.AddScoped<ICommandHandler<UpdatePurchaseRequestCommand, PurchaseRequestItemDto>>(sp => sp.GetRequiredService<ApprovalHandlers>());
        services.AddScoped<ICommandHandler<DeletePurchaseRequestCommand, bool>>(sp => sp.GetRequiredService<ApprovalHandlers>());
        services.AddScoped<ICommandHandler<SubmitPurchaseRequestCommand, PurchaseRequestItemDto>>(sp => sp.GetRequiredService<ApprovalHandlers>());
        services.AddScoped<ICommandHandler<ApprovePurchaseRequestCommand, PurchaseRequestItemDto>>(sp => sp.GetRequiredService<ApprovalHandlers>());
        services.AddScoped<ICommandHandler<RejectPurchaseRequestCommand, PurchaseRequestItemDto>>(sp => sp.GetRequiredService<ApprovalHandlers>());
        services.AddScoped<ICommandHandler<VoidPurchaseRequestCommand, PurchaseRequestItemDto>>(sp => sp.GetRequiredService<ApprovalHandlers>());

        // Apply Client-Specific Overrides matching ClientConfiguration:ClientCode
        services.RegisterClientCustomizations(configuration, clientConfig);

        return services;
    }
}
