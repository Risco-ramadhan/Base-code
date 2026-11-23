using EnterpriseBase.Application.Common.Interfaces;
using EnterpriseBase.Application.Common.Settings;
using EnterpriseBase.Application.Features.Hris;
using EnterpriseBase.Domain.Constants;
using EnterpriseBase.Domain.Entities;
using EnterpriseBase.Infrastructure.Handlers;
using EnterpriseBase.Infrastructure.Persistence;
using EnterpriseBase.Infrastructure.Persistence.Interceptors;
using EnterpriseBase.Infrastructure.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace EnterpriseBase.UnitTests;

public sealed class HrisPhase5Tests
{
    private static async Task<(SqliteConnection Conn, AppDbContext Db, FakePhase5User User, HrisPhase5Handlers Handlers)> CreateHarnessAsync()
    {
        var conn = new SqliteConnection("Data Source=:memory:");
        await conn.OpenAsync();

        var clientConfig = new ClientConfigurationOptions
        {
            ClientId = "CL-P5",
            ClientCode = "MATERIO-HQ",
            ClientName = "Phase 5 Test Corp",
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
                FullName = "Super Administrator",
                Email = "admin@materio.local",
                Password = "AdminPassword123!"
            },
            Modules = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase)
            {
                [ClientModules.UserManagement] = true,
                [ClientModules.RolePermissionManagement] = true,
                [ClientModules.MenuManagement] = true,
                [ClientModules.AuditTrail] = true,
                [ClientModules.SystemSettings] = true,
                [ClientModules.ApprovalWorkflow] = true,
                [ClientModules.PurchaseRequests] = true,
                [ClientModules.HrisCore] = true,
                [ClientModules.HrisTimeLeave] = true,
                [ClientModules.HrisPayroll] = true,
                [ClientModules.HrisTalent] = true
            }
        };

        var user = new FakePhase5User();
        var clientContext = new ClientContext(Options.Create(clientConfig));
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(conn)
            .AddInterceptors(new AuditableEntityInterceptor(user, clientContext))
            .Options;

        var db = new AppDbContext(options);
        var initializer = new DatabaseInitializer(db, Options.Create(clientConfig), new BcryptPasswordHasher(), NullLogger<DatabaseInitializer>.Instance);
        await initializer.InitializeAsync();

        var workflow = new ApprovalWorkflowService(db, user);
        return (conn, db, user, new HrisPhase5Handlers(db, workflow));
    }

    [Fact]
    public async Task BenefitsEnrollment_ShouldSubmitApproveAndAggregateMonthlyEmployerCost()
    {
        var (conn, db, user, handlers) = await CreateHarnessAsync();
        await using var _ = conn;
        await using var __ = db;

        var staffUser = await db.Users.FirstAsync(u => u.Username == "budi.staff");
        var adminUser = await db.Users.FirstAsync(u => u.Username == "ops.admin");

        var ayu = await db.HrisEmployees.FirstAsync(e => e.EmployeeNo == "TECH-2025-004");
        var wellnessCov = await db.HrisBenefitCoverages.FirstAsync(c => c.Code == "FIT-PRO");

        var before = await handlers.HandleAsync(new GetBenefitsOverviewQuery());
        Assert.Equal(3, before.EnrollmentCounts.Approved);

        user.SwitchTo(staffUser);
        var pending = await handlers.HandleAsync(new CreateBenefitEnrollmentCommand(
            ayu.Id, wellnessCov.Id, new DateTime(2026, 11, 1), new DateTime(2027, 10, 31), 0, "WELL-2026-004", "Gym membership", SubmitImmediately: true));
        Assert.Equal(ApprovalStatus.Pending, pending.ApprovalStatus);

        user.SwitchTo(adminUser);
        var approved = await handlers.HandleAsync(new ApproveBenefitEnrollmentCommand(pending.Id, "Approved wellness benefit"));
        Assert.Equal(ApprovalStatus.Approved, approved.ApprovalStatus);

        var after = await handlers.HandleAsync(new GetBenefitsOverviewQuery());
        Assert.Equal(4, after.EnrollmentCounts.Approved);
        Assert.Equal(before.TotalMonthlyEmployerCost + wellnessCov.MonthlyEmployerCost, after.TotalMonthlyEmployerCost);
    }

    [Fact]
    public async Task HrisAnalytics_ShouldAggregateMultiCompanyMetrics_AndFilterByCompany()
    {
        var (conn, db, _, handlers) = await CreateHarnessAsync();
        await using var _ = conn;
        await using var __ = db;

        var global = await handlers.HandleAsync(new GetHrisAnalyticsQuery());
        Assert.Equal(2, global.TotalCompanies);
        Assert.True(global.TotalActiveEmployees >= 4);
        Assert.True(global.TotalMonthlyFixedPayroll > 0m);
        Assert.True(global.MonthlyBenefitsEmployerCost > 0m);
        Assert.Equal(3, global.ActiveBenefitEnrollments);
        Assert.True(global.OpenJobVacancies >= 1);
        Assert.True(global.AverageAppraisalScore > 80m);
        Assert.True(global.ExpiringSoonDocumentsCount >= 1);
        Assert.Equal(2, global.CompanyMetrics.Count);

        var hq = await db.HrisCompanies.FirstAsync(c => c.Code == "MTR-HQ");
        var scoped = await handlers.HandleAsync(new GetHrisAnalyticsQuery(hq.Id));
        Assert.Equal(1, scoped.TotalCompanies);
        Assert.True(scoped.TotalActiveEmployees < global.TotalActiveEmployees);
    }

    [Fact]
    public async Task ExportPayrollBankCsv_ShouldGenerateRfc4180BankTransferFile()
    {
        var (conn, db, _, handlers) = await CreateHarnessAsync();
        await using var _ = conn;
        await using var __ = db;

        var run = await db.HrisPayrollRuns.FirstAsync();
        var export = await handlers.HandleAsync(new ExportPayrollBankCsvQuery(run.Id));

        Assert.Equal($"BankTransfer_{run.DocumentNumber}.csv", export.FileName);
        Assert.Equal(run.EmployeeCount, export.RowCount);
        Assert.Equal(run.TotalNetTakeHomePay, export.TotalTransferAmount);
        Assert.Contains("EmployeeNo,EmployeeName,BankName,BankAccountNo,NetTakeHomePay,Currency,PaymentReference,PeriodCode,CompanyName", export.CsvContent);
        Assert.Contains("Bank Mandiri", export.CsvContent);
        Assert.Contains("Bank Negara Indonesia", export.CsvContent);
    }

    private sealed class FakePhase5User : ICurrentUserService
    {
        public Guid? UserId { get; private set; }
        public string? Username { get; private set; }
        public string? Email { get; private set; }
        public bool IsAuthenticated => UserId.HasValue;
        public string? IpAddress => "127.0.0.1";
        public string? UserAgent => "xUnit";
        public IReadOnlyCollection<string> Permissions => [];
        public bool HasPermission(string permissionCode) => true;

        public void SwitchTo(AppUser user)
        {
            UserId = user.Id;
            Username = user.Username;
            Email = user.Email;
        }
    }
}
