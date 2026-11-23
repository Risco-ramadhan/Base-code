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

public sealed class HrisCoreTests
{
    private static async Task<(SqliteConnection Conn, AppDbContext Db, FakeUser User, HrisOrgHandlers Org, HrisEmployeeHandlers Emp)> CreateHarnessAsync()
    {
        var conn = new SqliteConnection("Data Source=:memory:");
        await conn.OpenAsync();

        var clientConfig = new ClientConfigurationOptions
        {
            ClientId = "CL-HRIS",
            ClientCode = "MATERIO-HQ",
            ClientName = "HRIS Test Corp",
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
                [ClientModules.HrisCore] = true
            }
        };

        var user = new FakeUser();
        var clientContext = new ClientContext(Options.Create(clientConfig));
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(conn)
            .AddInterceptors(new AuditableEntityInterceptor(user, clientContext))
            .Options;

        var db = new AppDbContext(options);
        var initializer = new DatabaseInitializer(db, Options.Create(clientConfig), new BcryptPasswordHasher(), NullLogger<DatabaseInitializer>.Instance);
        await initializer.InitializeAsync();

        var workflow = new ApprovalWorkflowService(db, user);
        return (conn, db, user, new HrisOrgHandlers(db), new HrisEmployeeHandlers(db, workflow));
    }

    [Fact]
    public async Task MultiCompanyOrg_And_EmployeeUniquenessPerCompany_ShouldWork()
    {
        var (conn, db, _, orgHandlers, empHandlers) = await CreateHarnessAsync();
        await using var _ = conn;
        await using var __ = db;

        var orgOverview = await orgHandlers.HandleAsync(new GetOrganizationOverviewQuery());
        Assert.Equal(2, orgOverview.Companies.Count);
        Assert.True(orgOverview.Departments.Count >= 4);

        var hq = orgOverview.Companies.First(c => c.Code == "MTR-HQ");
        var tech = orgOverview.Companies.First(c => c.Code == "MTR-TECH");

        var hqEmployees = await empHandlers.HandleAsync(new GetEmployeesQuery(CompanyId: hq.Id));
        var techEmployees = await empHandlers.HandleAsync(new GetEmployeesQuery(CompanyId: tech.Id));
        Assert.Equal(2, hqEmployees.TotalCount);
        Assert.Equal(2, techEmployees.TotalCount);

        // Same EmployeeNo allowed in different company, rejected in same company
        var lookups = await orgHandlers.HandleAsync(new GetHrisLookupsQuery());
        var jp = await orgHandlers.HandleAsync(new GetJobPositionOverviewQuery());
        var deptHq = orgOverview.Departments.First(d => d.CompanyId == hq.Id);
        var posHq = jp.Positions.First(p => p.CompanyId == hq.Id);
        var empType = lookups.EmploymentTypes.First();
        var empStatus = lookups.EmploymentStatuses.First(s => s.Code == "ACTIVE");

        await Assert.ThrowsAsync<ConflictException>(() => empHandlers.HandleAsync(new CreateEmployeeCommand(
            hq.Id, "HQ-2023-002", "Duplicate NIK", null, "Male", null, null, null, null, null, null, DateTime.UtcNow, null,
            "dup@hq.local", null, null, null, null, null, null, "TK/0", empType.Id, empStatus.Id, deptHq.Id, posHq.Id, null, null, null)));
    }

    [Fact]
    public async Task ApprovingCareerMovement_ShouldAutoApplyNewCompanyAndPositionToEmployment()
    {
        var (conn, db, user, _, empHandlers) = await CreateHarnessAsync();
        await using var _ = conn;
        await using var __ = db;

        var admin = await db.Users.FirstAsync(u => u.Username == "ops.admin");
        var superAdmin = await db.Users.FirstAsync(u => u.Username == "superadmin");

        // Seeded Pending movement MOV-202611-0002 transfers Budi Santoso from MTR-HQ -> MTR-TECH (Senior Software Engineer)
        var pendingMov = await db.HrisEmployeeMovements.FirstAsync(m => m.DocumentNumber == "MOV-202611-0002");
        Assert.Equal(ApprovalStatus.Pending, pendingMov.ApprovalStatus);
        Assert.False(pendingMov.IsAppliedToEmployment);

        // Step 1: Admin approves
        user.SwitchTo(admin);
        var afterStep1 = await empHandlers.HandleAsync(new ApproveEmployeeMovementCommand(pendingMov.Id, "HR verified transfer"));
        Assert.Equal(ApprovalStatus.Pending, afterStep1.ApprovalStatus);
        Assert.Equal(2, afterStep1.CurrentStepOrder);
        Assert.False(afterStep1.IsAppliedToEmployment);

        // Step 2: SuperAdmin approves -> Final Approved & Auto-Applied!
        user.SwitchTo(superAdmin);
        var afterStep2 = await empHandlers.HandleAsync(new ApproveEmployeeMovementCommand(pendingMov.Id, "Executive approved"));
        Assert.Equal(ApprovalStatus.Approved, afterStep2.ApprovalStatus);
        Assert.True(afterStep2.IsAppliedToEmployment);

        // Confirm Employee 360 now reflects the new Company & Position!
        var updatedEmp360 = await empHandlers.HandleAsync(new GetEmployee360Query(pendingMov.EmployeeId));
        Assert.Equal(pendingMov.ToCompanyId, updatedEmp360.CompanyId);
        Assert.Equal(pendingMov.ToPositionId, updatedEmp360.ActiveEmployment!.PositionId);
        Assert.Equal(pendingMov.ToDepartmentId, updatedEmp360.ActiveEmployment.DepartmentId);
    }

    private sealed class FakeUser : ICurrentUserService
    {
        public Guid? UserId { get; private set; }
        public string? Username { get; private set; }
        public string? Email => "test@materio.local";
        public string? IpAddress => "127.0.0.1";
        public bool IsAuthenticated => UserId.HasValue;
        public IReadOnlyCollection<string> Permissions => [];
        public bool HasPermission(string permissionCode) => true;

        public void SwitchTo(AppUser u)
        {
            UserId = u.Id;
            Username = u.Username;
        }
    }
}
