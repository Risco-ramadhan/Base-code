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

public sealed class HrisTimeLeaveTests
{
    private static async Task<(SqliteConnection Conn, AppDbContext Db, FakeUser User, HrisTimeLeaveHandlers Handlers)> CreateHarnessAsync()
    {
        var conn = new SqliteConnection("Data Source=:memory:");
        await conn.OpenAsync();

        var clientConfig = new ClientConfigurationOptions
        {
            ClientId = "CL-TL",
            ClientCode = "MATERIO-HQ",
            ClientName = "TimeLeave Test Corp",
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
                [ClientModules.HrisTimeLeave] = true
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
        return (conn, db, user, new HrisTimeLeaveHandlers(db, user, workflow));
    }

    [Fact]
    public async Task LeaveLifecycle_ShouldReserveOnSubmit_CommitOnApprove_AndAutoRefundOnVoid()
    {
        var (conn, db, user, handlers) = await CreateHarnessAsync();
        await using var _ = conn;
        await using var __ = db;

        var staffUser = await db.Users.FirstAsync(u => u.Username == "budi.staff");
        var adminUser = await db.Users.FirstAsync(u => u.Username == "ops.admin");
        var superAdmin = await db.Users.FirstAsync(u => u.Username == "superadmin");

        var emp = await db.HrisEmployees.FirstAsync(e => e.EmployeeNo == "TECH-2025-004");
        var annualType = await db.HrisLeaveTypes.FirstAsync(t => t.Code == "ANNUAL");

        var initialBal = await db.HrisLeaveBalances.FirstAsync(b => b.EmployeeId == emp.Id && b.LeaveTypeId == annualType.Id);
        Assert.Equal(14m, initialBal.AvailableBalance); // 12 entitlement + 2 carryForward

        // Pick next Monday..Wednesday (3 working days)
        var monday = new DateTime(DateTime.UtcNow.Year, 11, 30);
        while (monday.DayOfWeek != DayOfWeek.Monday) monday = monday.AddDays(1);
        var wednesday = monday.AddDays(2);

        // 1. Submit Leave Request -> reserves 3 days
        user.SwitchTo(staffUser);
        var submitted = await handlers.HandleAsync(new CreateLeaveRequestCommand(
            emp.Id, annualType.Id, monday, wednesday, "FullDay", "Family event", null, SubmitImmediately: true));
        Assert.Equal(ApprovalStatus.Pending, submitted.ApprovalStatus);
        Assert.Equal(3m, submitted.TotalDays);
        Assert.True(submitted.IsBalanceReserved);

        var balAfterSubmit = await db.HrisLeaveBalances.AsNoTracking().FirstAsync(b => b.Id == initialBal.Id);
        Assert.Equal(3m, balAfterSubmit.PendingReserved);
        Assert.Equal(11m, balAfterSubmit.AvailableBalance);

        // 2. Step 1 Admin approves -> still Pending (2/2)
        user.SwitchTo(adminUser);
        var afterStep1 = await handlers.HandleAsync(new ApproveLeaveRequestCommand(submitted.Id, "OK step 1"));
        Assert.Equal(ApprovalStatus.Pending, afterStep1.ApprovalStatus);

        // 3. Step 2 SuperAdmin approves -> Approved, Taken = 3, Reserved = 0, DailyAttendance marked Leave
        user.SwitchTo(superAdmin);
        var approved = await handlers.HandleAsync(new ApproveLeaveRequestCommand(submitted.Id, "Final approved"));
        Assert.Equal(ApprovalStatus.Approved, approved.ApprovalStatus);
        Assert.True(approved.IsBalanceCommitted);

        var balAfterApprove = await db.HrisLeaveBalances.AsNoTracking().FirstAsync(b => b.Id == initialBal.Id);
        Assert.Equal(0m, balAfterApprove.PendingReserved);
        Assert.Equal(3m, balAfterApprove.Taken);
        Assert.Equal(11m, balAfterApprove.AvailableBalance);
        Assert.Equal(3, await db.HrisDailyAttendances.CountAsync(d => d.EmployeeId == emp.Id && d.AttendanceStatus == "Leave"));

        // 4. Void Approved Leave -> Final Void + Auto-Refund 3 days back to 14 available!
        var voided = await handlers.HandleAsync(new VoidLeaveRequestCommand(submitted.Id, "Trip cancelled"));
        Assert.Equal(ApprovalStatus.Void, voided.ApprovalStatus);

        var balAfterVoid = await db.HrisLeaveBalances.AsNoTracking().FirstAsync(b => b.Id == initialBal.Id);
        Assert.Equal(0m, balAfterVoid.Taken);
        Assert.Equal(14m, balAfterVoid.AvailableBalance);

        var ledger = await handlers.HandleAsync(new GetLeaveLedgerQuery(initialBal.Id));
        Assert.Contains(ledger, l => l.EntryType == "RESERVE_ON_SUBMIT");
        Assert.Contains(ledger, l => l.EntryType == "COMMIT_ON_APPROVE");
        Assert.Contains(ledger, l => l.EntryType == "REFUND_ON_VOID");
    }

    [Fact]
    public async Task OvertimeApproveAndVoid_ShouldSyncAndRevertDailyAttendance()
    {
        var (conn, db, user, handlers) = await CreateHarnessAsync();
        await using var _ = conn;
        await using var __ = db;

        var admin = await db.Users.FirstAsync(u => u.Username == "ops.admin");
        var emp = await db.HrisEmployees.FirstAsync(e => e.EmployeeNo == "HQ-2024-003");
        var workDate = DateTime.UtcNow.Date;

        user.SwitchTo(admin);
        var ot = await handlers.HandleAsync(new CreateOvertimeRequestCommand(
            emp.Id, workDate, "18:00", "20:00", "Workday", "Production release", SubmitImmediately: true));
        Assert.Equal(ApprovalStatus.Pending, ot.ApprovalStatus);
        Assert.Equal(2m, ot.DurationHours);

        var approved = await handlers.HandleAsync(new ApproveOvertimeRequestCommand(ot.Id, "Approved"));
        Assert.Equal(ApprovalStatus.Approved, approved.ApprovalStatus);
        Assert.True(approved.IsAppliedToAttendance);

        var dailyAfterApprove = await db.HrisDailyAttendances.AsNoTracking().FirstAsync(d => d.EmployeeId == emp.Id && d.WorkDate == workDate);
        Assert.Equal(120, dailyAfterApprove.OvertimeMinutes);

        var voided = await handlers.HandleAsync(new VoidOvertimeRequestCommand(ot.Id, "Duplicate entry"));
        Assert.Equal(ApprovalStatus.Void, voided.ApprovalStatus);

        var dailyAfterVoid = await db.HrisDailyAttendances.AsNoTracking().FirstAsync(d => d.EmployeeId == emp.Id && d.WorkDate == workDate);
        Assert.Equal(0, dailyAfterVoid.OvertimeMinutes);
    }

    [Fact]
    public async Task ClockIn_ShouldValidateGeofenceAndCreateDailyAttendance()
    {
        var (conn, db, user, handlers) = await CreateHarnessAsync();
        await using var _ = conn;
        await using var __ = db;

        var superAdmin = await db.Users.FirstAsync(u => u.IsSystemUser);
        user.SwitchTo(superAdmin);

        // Inside Bandung Tech Hub geofence (-6.8851, 107.6131)
        var dailyInZone = await handlers.HandleAsync(new RecordAttendanceClockCommand(
            null, "ClockIn", -6.8851m, 107.6131m, "WebESS", "On-site check-in"));
        Assert.NotNull(dailyInZone.ActualIn);
        Assert.True(dailyInZone.IsWithinGeofence);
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
