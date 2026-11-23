using EnterpriseBase.Application.Common.Interfaces;
using EnterpriseBase.Application.Common.Settings;
using EnterpriseBase.Application.Features.Hris;
using EnterpriseBase.Domain.Constants;
using EnterpriseBase.Domain.Entities;
using EnterpriseBase.Domain.Exceptions;
using EnterpriseBase.Infrastructure.Handlers;
using EnterpriseBase.Infrastructure.Persistence;
using EnterpriseBase.Infrastructure.Persistence.Interceptors;
using EnterpriseBase.Infrastructure.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace EnterpriseBase.UnitTests;

public sealed class HrisTalentTests
{
    private static async Task<(SqliteConnection Conn, AppDbContext Db, FakeTalentUser User, HrisTalentHandlers Handlers)> CreateHarnessAsync()
    {
        var conn = new SqliteConnection("Data Source=:memory:");
        await conn.OpenAsync();

        var clientConfig = new ClientConfigurationOptions
        {
            ClientId = "CL-TAL",
            ClientCode = "MATERIO-HQ",
            ClientName = "Talent Test Corp",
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

        var user = new FakeTalentUser();
        var clientContext = new ClientContext(Options.Create(clientConfig));
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(conn)
            .AddInterceptors(new AuditableEntityInterceptor(user, clientContext))
            .Options;

        var db = new AppDbContext(options);
        var initializer = new DatabaseInitializer(db, Options.Create(clientConfig), new BcryptPasswordHasher(), NullLogger<DatabaseInitializer>.Instance);
        await initializer.InitializeAsync();

        var workflow = new ApprovalWorkflowService(db, user);
        return (conn, db, user, new HrisTalentHandlers(db, workflow));
    }

    [Fact]
    public async Task Recruitment_HireAndConvert_ShouldCreateEmployeeEmploymentAndCompensation()
    {
        var (conn, db, user, handlers) = await CreateHarnessAsync();
        await using var _ = conn;
        await using var __ = db;

        var adminUser = await db.Users.FirstAsync(u => u.Username == "ops.admin");
        user.SwitchTo(adminUser);

        var applicant = await db.HrisApplicants.FirstAsync(a => a.FullName == "Dimas Pratama");
        Assert.Null(applicant.ConvertedEmployeeId);

        var hired = await handlers.HandleAsync(new ConvertApplicantToEmployeeCommand(
            applicant.Id, "TECH-2026-099", new DateTime(2026, 12, 1), 23_500_000m));

        Assert.Equal("HIRED", hired.StageCode);
        Assert.NotNull(hired.ConvertedEmployeeId);

        var emp = await db.HrisEmployees.AsNoTracking().FirstAsync(e => e.Id == hired.ConvertedEmployeeId.Value);
        Assert.Equal("TECH-2026-099", emp.EmployeeNo);
        Assert.Equal("Dimas Pratama", emp.FullName);

        var comp = await db.HrisEmployeeCompensations.AsNoTracking().FirstAsync(c => c.EmployeeId == emp.Id);
        Assert.Equal(23_500_000m, comp.BasicSalary);

        var vacancy = await db.HrisJobVacancies.AsNoTracking().FirstAsync(v => v.Id == applicant.JobVacancyId);
        Assert.Equal(1, vacancy.HiredCount);

        // Second conversion must fail
        await Assert.ThrowsAsync<ConflictException>(() =>
            handlers.HandleAsync(new ConvertApplicantToEmployeeCommand(applicant.Id, "TECH-2026-100", DateTime.UtcNow.Date, 20_000_000m)));
    }

    [Fact]
    public async Task PerformanceAppraisal_ShouldEnforce100PercentWeight_AndComplete2StepApproval()
    {
        var (conn, db, user, handlers) = await CreateHarnessAsync();
        await using var _ = conn;
        await using var __ = db;

        var adminUser = await db.Users.FirstAsync(u => u.Username == "ops.admin");
        var superAdmin = await db.Users.FirstAsync(u => u.Username == "superadmin");
        user.SwitchTo(adminUser);

        var cycle = await db.HrisAppraisalCycles.FirstAsync();
        var emp = await db.HrisEmployees.FirstAsync(e => e.EmployeeNo == "HQ-2024-003");

        // Non-100% weights rejected
        await Assert.ThrowsAsync<ValidationException>(() =>
            handlers.HandleAsync(new CreatePerformanceAppraisalCommand(
                cycle.Id, emp.Id, "Nadia Kusuma", null, null,
                [new KpiGoalInput(null, "Single KPI", "Operational", 60m, "100%", "90%", 90m, null)],
                SubmitImmediately: false)));

        // Valid 100% weights -> 60% * 95 + 40% * 90 = 57 + 36 = 93 (A - Exceptional)
        var created = await handlers.HandleAsync(new CreatePerformanceAppraisalCommand(
            cycle.Id, emp.Id, "Nadia Kusuma", "Strong Q4 execution", "Top performer",
            [
                new KpiGoalInput(null, "Delivery", "Operational", 60m, "100%", "100%", 95m, null),
                new KpiGoalInput(null, "Quality", "Customer", 40m, "0 bugs", "0 bugs", 90m, null)
            ],
            SubmitImmediately: true));

        Assert.Equal(93m, created.TotalScore);
        Assert.Equal("A - Exceptional", created.FinalRating);
        Assert.Equal(ApprovalStatus.Pending, created.ApprovalStatus);

        var afterStep1 = await handlers.HandleAsync(new ApprovePerformanceAppraisalCommand(created.Id, "HR calibrated"));
        Assert.Equal(ApprovalStatus.Pending, afterStep1.ApprovalStatus);

        user.SwitchTo(superAdmin);
        var approved = await handlers.HandleAsync(new ApprovePerformanceAppraisalCommand(created.Id, "Executive sign-off"));
        Assert.Equal(ApprovalStatus.Approved, approved.ApprovalStatus);
    }

    [Fact]
    public async Task TrainingEnrollment_AndDocumentVault_ShouldApproveCertify_AndFlagExpiringDocs()
    {
        var (conn, db, user, handlers) = await CreateHarnessAsync();
        await using var _ = conn;
        await using var __ = db;

        var staffUser = await db.Users.FirstAsync(u => u.Username == "budi.staff");
        var adminUser = await db.Users.FirstAsync(u => u.Username == "ops.admin");

        var session = await db.HrisTrainingSessions.FirstAsync(s => s.SessionCode == "SES-202611-002");
        var budi = await db.HrisEmployees.FirstAsync(e => e.EmployeeNo == "HQ-2024-003");

        user.SwitchTo(staffUser);
        var submitted = await handlers.HandleAsync(new CreateTrainingEnrollmentCommand(session.Id, budi.Id, "Need PPh 21 TER training", SubmitImmediately: true));
        Assert.Equal(ApprovalStatus.Pending, submitted.ApprovalStatus);

        user.SwitchTo(adminUser);
        var approved = await handlers.HandleAsync(new ApproveTrainingEnrollmentCommand(submitted.Id, "Approved by L&D"));
        Assert.Equal(ApprovalStatus.Approved, approved.ApprovalStatus);
        Assert.Equal("Enrolled", approved.AttendanceStatus);

        var certified = await handlers.HandleAsync(new CompleteTrainingEnrollmentCommand(approved.Id, 96m, "CERT-TER-2026-01"));
        Assert.Equal("Completed", certified.AttendanceStatus);
        Assert.Equal("CERT-TER-2026-01", certified.CertificateNo);

        // Document Vault expiry detection
        var vault = await handlers.HandleAsync(new GetDocumentsOverviewQuery(OnlyExpiringSoon: true));
        Assert.True(vault.ExpiringSoonCount >= 1);
        Assert.Contains(vault.Documents, d => d.DocumentNo == "PKWT-2025-HQ-003" && d.ExpiryStatus == "ExpiringSoon");
    }

    private sealed class FakeTalentUser : ICurrentUserService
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
