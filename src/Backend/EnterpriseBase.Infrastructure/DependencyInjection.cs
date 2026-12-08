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
using EnterpriseBase.Infrastructure.Persistence.Interceptors;
using EnterpriseBase.Infrastructure.Repositories.ProductMiV2;
using EnterpriseBase.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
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
        services.AddScoped<AuditableEntityInterceptor>();
        services.AddScoped<IClientContext, ClientContext>();
        services.AddSingleton<IPasswordHasher, BcryptPasswordHasher>();
        services.AddScoped<ITokenService, JwtTokenService>();
        services.AddScoped<IClientDashboardEnricher, DefaultClientDashboardEnricher>();
        services.AddScoped<ApprovalWorkflowService>();
        services.AddScoped<DatabaseInitializer>();

        // 100% Dapper + DbUp Infrastructure & Product MI v2 Repositories
        services.AddSingleton<ISqlConnectionFactory, SqlConnectionFactory>();
        services.AddScoped<IDapperUnitOfWork, DapperUnitOfWork>();
        services.AddSingleton<IDapperDocumentSequenceService, DapperDocumentSequenceService>();
        services.AddSingleton<DbUpMigrationRunner>();
        services.AddScoped<DapperApprovalEngine>();

        services.AddScoped<MiCompanyRepository>();
        services.AddScoped<MiDepartmentRepository>();
        services.AddScoped<MiMasterValueRepository>();
        services.AddScoped<MiCurrencyRepository>();
        services.AddScoped<MiCurrencyRateRepository>();
        services.AddScoped<MiMarketRepository>();
        services.AddScoped<MiMarketHolidayRepository>();
        services.AddScoped<MiSinvestSetupRepository>();

        // Product MI v2 — Master Data Sub 2 (Bank & Counterparty)
        services.AddScoped<MiBankCounterpartyLookupRepository>();
        services.AddScoped<MiHoldingRepository>();
        services.AddScoped<MiIssuerRepository>();
        services.AddScoped<MiBankRepository>();
        services.AddScoped<MiBankBranchRepository>();
        services.AddScoped<MiBankInterestSetupRepository>();
        services.AddScoped<MiCounterpartRepository>();
        services.AddScoped<MiCounterpartCommissionRepository>();
        services.AddScoped<MiConsigneeRepository>();

        // Product MI v2 — Master Data Sub 3 (Instruments & Market Data)
        services.AddScoped<MiInstrumentMarketLookupRepository>();
        services.AddScoped<MiClassificationRepository>();
        services.AddScoped<MiInstrumentTypeRepository>();
        services.AddScoped<MiBoardRepository>();
        services.AddScoped<MiInstrumentRepository>();
        services.AddScoped<MiUniverseRepository>();
        services.AddScoped<MiInstrumentSyariahRepository>();
        services.AddScoped<MiBondRatingRepository>();
        services.AddScoped<MiIndexRepository>();
        services.AddScoped<MiInstrumentIndexRepository>();
        services.AddScoped<MiBenchmarkIndexRepository>();
        services.AddScoped<MiClosePriceRepository>();
        services.AddScoped<MiInternalClosePriceRepository>();
        services.AddScoped<MiRangePriceRepository>();
        services.AddScoped<MiBondPriceRepository>();
        services.AddScoped<MiMarketAumRepository>();

        // Product MI v2 — Master Data Sub 4 (Fund & Selling Agent / APERD)
        services.AddScoped<MiFundAgentLookupRepository>();
        services.AddScoped<MiFundRepository>();
        services.AddScoped<MiFundFeeRepository>();
        services.AddScoped<MiBackLoadSetupRepository>();
        services.AddScoped<MiFundIndexRepository>();
        services.AddScoped<MiFundIndexSetupRepository>();
        services.AddScoped<MiFundCashRefRepository>();
        services.AddScoped<MiSwitchingFundRepository>();
        services.AddScoped<MiCutOffDateAperdDscRepository>();
        services.AddScoped<MiAgentRepository>();
        services.AddScoped<MiAgentFeeSetupRepository>();
        services.AddScoped<MiParentAgentMovementRepository>();

        // Product MI v2 — Master Data Sub 5 (Investor/KYC, Org & AML Compliance)
        services.AddScoped<MiClientComplianceLookupRepository>();
        services.AddScoped<MiOfficeRepository>();
        services.AddScoped<MiEmployeeRepository>();
        services.AddScoped<MiSignatureRepository>();
        services.AddScoped<MiFundClientMasterRepository>();
        services.AddScoped<MiFundClientAperdRepository>();
        services.AddScoped<MiFundClientDocumentRepository>();
        services.AddScoped<MiRiskProfileScoreRepository>();
        services.AddScoped<MiKycRiskProfileScoreRepository>();
        services.AddScoped<MiFundRiskProfileRepository>();
        services.AddScoped<MiRiskQuestionnaireRepository>();
        services.AddScoped<MiBlackListNameRepository>();
        services.AddScoped<MiHighRiskValueRepository>();
        services.AddScoped<MiHighRiskAlertPicRepository>();

        services.AddDbContext<AppDbContext>((sp, options) =>
        {
            var interceptor = sp.GetRequiredService<AuditableEntityInterceptor>();
            options.AddInterceptors(interceptor);

            var provider = clientConfig.Database.Provider.Trim();
            var connStr = clientConfig.Database.ConnectionString;

            if (provider.Equals("SqlServer", StringComparison.OrdinalIgnoreCase))
            {
                options.UseSqlServer(connStr, sql =>
                {
                    sql.MigrationsAssembly(typeof(AppDbContext).Assembly.FullName);
                    sql.EnableRetryOnFailure(maxRetryCount: 3);
                });
            }
            else if (provider.Equals("PostgreSql", StringComparison.OrdinalIgnoreCase))
            {
                options.UseNpgsql(connStr, npgsql =>
                {
                    npgsql.MigrationsAssembly(typeof(AppDbContext).Assembly.FullName);
                });
            }
            else if (provider.Equals("Sqlite", StringComparison.OrdinalIgnoreCase))
            {
                EnsureSqliteDirectory(connStr);
                options.UseSqlite(connStr, sqlite =>
                {
                    sqlite.MigrationsAssembly(typeof(AppDbContext).Assembly.FullName);
                });
            }
            else
            {
                throw new InvalidOperationException($"Unsupported database provider '{provider}'. Supported: SqlServer, PostgreSql, Sqlite.");
            }
        });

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

    private static void EnsureSqliteDirectory(string connectionString)
    {
        var parts = connectionString.Split(';', StringSplitOptions.RemoveEmptyEntries);
        var dataSource = parts.FirstOrDefault(p => p.TrimStart().StartsWith("Data Source=", StringComparison.OrdinalIgnoreCase));
        if (dataSource is null) return;

        var path = dataSource.Split('=', 2)[1].Trim();
        if (path.Equals(":memory:", StringComparison.OrdinalIgnoreCase)) return;

        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }
    }
}
