using EnterpriseBase.Application.Common.Interfaces;
using EnterpriseBase.Application.Common.Settings;
using EnterpriseBase.Application.Features.Auth;
using EnterpriseBase.Application.Features.Roles;
using EnterpriseBase.Application.Features.Users;
using EnterpriseBase.Domain.Constants;
using EnterpriseBase.Infrastructure;
using EnterpriseBase.Infrastructure.ClientCustomizations;
using EnterpriseBase.Infrastructure.ClientCustomizations.Clients.MaterioHq;
using EnterpriseBase.Infrastructure.Handlers;
using EnterpriseBase.Infrastructure.Persistence;
using EnterpriseBase.Infrastructure.Persistence.Interceptors;
using EnterpriseBase.Infrastructure.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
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
    public async Task DatabaseInitializer_AuthLogin_And_AuditInterceptor_ShouldWorkEndToEnd()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var clientConfig = CreateSampleClientConfig("MATERIO-HQ", auditEnabled: true, menuEnabled: false);
        var clientContext = new ClientContext(Options.Create(clientConfig));
        var currentUser = new FakeCurrentUserService();
        var interceptor = new AuditableEntityInterceptor(currentUser, clientContext);

        var dbOptions = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(connection)
            .AddInterceptors(interceptor)
            .Options;

        await using var db = new AppDbContext(dbOptions);
        var hasher = new BcryptPasswordHasher();
        var initializer = new DatabaseInitializer(db, Options.Create(clientConfig), hasher, NullLogger<DatabaseInitializer>.Instance);

        await initializer.InitializeAsync();
        // Run twice to confirm idempotency
        await initializer.InitializeAsync();

        Assert.Equal(Permissions.All.Count, await db.Permissions.CountAsync());
        Assert.Equal(3, await db.Roles.CountAsync());
        Assert.Equal(3, await db.Users.CountAsync());

        var jwtSettings = Options.Create(new JwtSettings
        {
            SecretKey = "UnitTest_SuperSecret_SigningKey_AtLeast32Chars!",
            Issuer = "Test",
            Audience = "Test",
            AccessTokenExpirationMinutes = 60,
            RefreshTokenExpirationDays = 7
        });
        var tokenService = new JwtTokenService(jwtSettings, clientContext);
        var authHandlers = new AuthHandlers(db, hasher, tokenService, clientContext);

        var authResult = await authHandlers.HandleAsync(new LoginCommand("admin@test.local", "AdminPassword123!"));
        Assert.False(string.IsNullOrWhiteSpace(authResult.AccessToken));
        Assert.Contains("Super Administrator", authResult.User.Roles);
        // Because MenuManagement module is disabled in this test clientConfig, Menus permissions & menu item must be filtered out!
        Assert.DoesNotContain(authResult.User.Permissions, p => p.StartsWith("System.Menus."));
        Assert.DoesNotContain(authResult.User.Menus, m => m.Code == "MENUS");

        // Create a custom role and verify AuditLog records it automatically
        currentUser.SetUser(authResult.User.Id, authResult.User.Username);
        var roleHandlers = new RoleHandlers(db, clientContext);
        var createdRole = await roleHandlers.HandleAsync(new CreateRoleCommand(
            "AUDITOR",
            "Internal Auditor",
            "Read-only audit review",
            "#FFB400",
            false,
            [],
            []));

        Assert.Equal("AUDITOR", createdRole.Code);
        var auditEntry = await db.AuditLogs.FirstOrDefaultAsync(a => a.EntityName == "AppRole" && a.Action == "CREATE" && a.UserName == "superadmin");
        Assert.NotNull(auditEntry);
        Assert.Equal("MATERIO-HQ", auditEntry.ClientCode);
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
