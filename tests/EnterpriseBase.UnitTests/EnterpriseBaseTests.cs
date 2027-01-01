using Dapper;
using EnterpriseBase.Application.Common.Interfaces;
using EnterpriseBase.Application.Common.Settings;
using EnterpriseBase.Application.Features.AuditLogs;
using EnterpriseBase.Application.Features.Auth;
using EnterpriseBase.Application.Features.Menus;
using EnterpriseBase.Application.Features.Roles;
using EnterpriseBase.Application.Features.SystemInfo;
using EnterpriseBase.Application.Features.Users;
using EnterpriseBase.Domain.Constants;
using EnterpriseBase.Infrastructure;
using EnterpriseBase.Infrastructure.ClientCustomizations;
using EnterpriseBase.Infrastructure.ClientCustomizations.Clients.MaterioHq;
using EnterpriseBase.Infrastructure.Handlers;
using EnterpriseBase.Infrastructure.Persistence;
using EnterpriseBase.Infrastructure.Persistence.Dapper;
using EnterpriseBase.Infrastructure.Services;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace EnterpriseBase.UnitTests;

public sealed class EnterpriseBaseTests
{
    private static ClientConfigurationOptions CreateSampleClientConfig(
        string clientCode = "MATERIO-HQ",
        bool auditEnabled = true,
        bool menuEnabled = true) => new()
    {
        ClientId = "CL-TEST",
        ClientCode = clientCode,
        ClientName = "Test Corp",
        Edition = "Enterprise",
        Database = new ClientDatabaseOptions
        {
            Provider = "Sqlite",
            ConnectionString = "Data Source=:memory:",
            AutoMigrateOnStartup = true,
            AutoSeedOnStartup = true
        },
        InitialSuperAdmin = new InitialSuperAdminOptions
        {
            Username = "superadmin",
            FullName = "Test SuperAdmin",
            Email = "admin@test.local",
            Password = "AdminPassword123!"
        },
        Modules = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase)
        {
            [ClientModules.UserManagement] = true,
            [ClientModules.RolePermissionManagement] = true,
            [ClientModules.MenuManagement] = menuEnabled,
            [ClientModules.AuditTrail] = auditEnabled,
            [ClientModules.SystemSettings] = true
        }
    };

    [Fact]
    public void ClientConfigurationValidator_ShouldValidateProvidersAndRequiredFields()
    {
        var validator = new ClientConfigurationValidator();

        var validSqlServer = CreateSampleClientConfig();
        validSqlServer.Database.Provider = "SqlServer";
        validSqlServer.Database.ConnectionString = "Server=localhost;Database=TestDb;Trusted_Connection=True;";
        Assert.True(validator.Validate(null, validSqlServer).Succeeded);

        var validSqlite = CreateSampleClientConfig();
        Assert.True(validator.Validate(null, validSqlite).Succeeded);

        var invalidProvider = CreateSampleClientConfig();
        invalidProvider.Database.Provider = "Oracle";
        var failed = validator.Validate(null, invalidProvider);
        Assert.True(failed.Failed);
        Assert.Contains(failed.Failures!, f => f.Contains("Provider"));
    }

    [Fact]
    public void ClientCustomizationRegistry_ShouldActivateInstallerOnlyForMatchingClientCode()
    {
        var emptyConfig = new ConfigurationBuilder().Build();

        // Client A: MATERIO-HQ -> activates MaterioHqDashboardEnricher override
        var servicesA = new ServiceCollection();
        servicesA.AddScoped<IClientDashboardEnricher, DefaultClientDashboardEnricher>();
        servicesA.RegisterClientCustomizations(emptyConfig, CreateSampleClientConfig("MATERIO-HQ"));
        using var providerA = servicesA.BuildServiceProvider();
        Assert.IsType<MaterioHqDashboardEnricher>(providerA.GetRequiredService<IClientDashboardEnricher>());
        Assert.Contains(providerA.GetRequiredService<ActiveClientCustomizations>().LoadedNames, n => n.Contains("MaterioHQ"));

        // Client B: EMERALD-CORP -> stays on DefaultClientDashboardEnricher
        var servicesB = new ServiceCollection();
        servicesB.AddScoped<IClientDashboardEnricher, DefaultClientDashboardEnricher>();
        servicesB.RegisterClientCustomizations(emptyConfig, CreateSampleClientConfig("EMERALD-CORP"));
        using var providerB = servicesB.BuildServiceProvider();
        Assert.IsType<DefaultClientDashboardEnricher>(providerB.GetRequiredService<IClientDashboardEnricher>());
        Assert.Empty(providerB.GetRequiredService<ActiveClientCustomizations>().LoadedNames);
    }

    [Fact]
    public async Task DapperInitializer_AuthLogin_AuditTrail_And_CrudHandlers_ShouldWorkEndToEnd()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var factory = new SqlConnectionFactory(connection);
        var uow = new DapperUnitOfWork(factory);
        var migrationRunner = new DatabaseMigrationRunner(factory, NullLogger<DatabaseMigrationRunner>.Instance);

        var clientConfig = CreateSampleClientConfig("MATERIO-HQ", auditEnabled: true, menuEnabled: false);
        var clientContext = new ClientContext(Options.Create(clientConfig));
        var currentUser = new FakeCurrentUserService();
        var auditService = new DapperAuditService(currentUser, clientContext);
        var hasher = new BcryptPasswordHasher();

        var recalcService = new AttendanceRecalculationService(new ShiftRosterEngine());
        var initializer = new DatabaseInitializer(
            uow, migrationRunner, Options.Create(clientConfig), hasher, recalcService, NullLogger<DatabaseInitializer>.Instance);

        await initializer.InitializeAsync();
        // Run twice to confirm idempotency
        await initializer.InitializeAsync();

        Assert.Equal(Permissions.All.Count, await connection.ExecuteScalarAsync<int>("SELECT COUNT(1) FROM AppPermissions;"));
        Assert.Equal(3, await connection.ExecuteScalarAsync<int>("SELECT COUNT(1) FROM AppRoles WHERE IsDeleted = 0;"));
        Assert.Equal(3, await connection.ExecuteScalarAsync<int>("SELECT COUNT(1) FROM AppUsers WHERE IsDeleted = 0;"));

        var jwtSettings = Options.Create(new JwtSettings
        {
            SecretKey = "UnitTest_SuperSecret_SigningKey_AtLeast32Chars!",
            Issuer = "Test",
            Audience = "Test",
            AccessTokenExpirationMinutes = 60,
            RefreshTokenExpirationDays = 7
        });
        var tokenService = new JwtTokenService(jwtSettings, clientContext);
        var authHandlers = new AuthHandlers(factory, hasher, tokenService, clientContext, auditService);

        var authResult = await authHandlers.HandleAsync(new LoginCommand("admin@test.local", "AdminPassword123!"));
        Assert.False(string.IsNullOrWhiteSpace(authResult.AccessToken));
        Assert.Contains("Super Administrator", authResult.User.Roles);
        // Because MenuManagement module is disabled in this test clientConfig, Menus permissions & menu item must be filtered out!
        Assert.DoesNotContain(authResult.User.Permissions, p => p.StartsWith("System.Menus."));
        Assert.DoesNotContain(authResult.User.Menus, m => m.Code == "MENUS");

        // Create a custom role and verify DapperAuditService logs it
        currentUser.SetUser(authResult.User.Id, authResult.User.Username);
        var roleHandlers = new RoleHandlers(factory, uow, auditService, clientContext);
        var createdRole = await roleHandlers.HandleAsync(new CreateRoleCommand(
            "AUDITOR",
            "Internal Auditor",
            "Read-only audit review",
            "#FFB400",
            false,
            [],
            []));

        Assert.Equal("AUDITOR", createdRole.Code);
        var auditEntry = await connection.QueryFirstOrDefaultAsync<(string EntityName, string Action, string UserName, string ClientCode)>(
            "SELECT EntityName, Action, UserName, ClientCode FROM AuditLogs WHERE EntityName = 'AppRole' AND Action = 'CREATE' AND UserName = 'superadmin';");
        Assert.Equal("AppRole", auditEntry.EntityName);
        Assert.Equal("MATERIO-HQ", auditEntry.ClientCode);

        // Verify User, Menu, AuditLog & Dashboard handlers via Dapper
        var userHandlers = new UserHandlers(factory, uow, auditService, hasher);
        var usersPage = await userHandlers.HandleAsync(new GetUsersQuery(1, 10, "budi", null, true));
        Assert.Single(usersPage.Items);
        Assert.Equal("budi.staff", usersPage.Items[0].Username);

        var menuHandlers = new MenuHandlers(factory, uow, auditService, clientContext);
        var menusTree = await menuHandlers.HandleAsync(new GetAllMenusQuery());
        Assert.True(menusTree.Count >= 8);

        var auditSystemHandlers = new AuditAndSystemHandlers(
            factory, clientContext, new DefaultClientDashboardEnricher(), new ActiveClientCustomizations(["MaterioHQ.DashboardEnricher"]));
        var logs = await auditSystemHandlers.HandleAsync(new GetAuditLogsQuery(1, 10, null, "CREATE", "AppRole"));
        Assert.Single(logs.Items);

        var stats = await auditSystemHandlers.HandleAsync(new GetDashboardStatsQuery());
        Assert.Equal(3, stats.TotalUsers);
        Assert.Equal(4, stats.TotalRoles);
    }

    private sealed class FakeCurrentUserService : ICurrentUserService
    {
        public Guid? UserId { get; private set; }
        public string? Username { get; private set; }
        public string? Email => "admin@test.local";
        public string? IpAddress => "127.0.0.1";
        public bool IsAuthenticated => UserId.HasValue;
        public IReadOnlyCollection<string> Permissions => [];
        public bool HasPermission(string permissionCode) => true;

        public void SetUser(Guid userId, string username)
        {
            UserId = userId;
            Username = username;
        }
    }
}
