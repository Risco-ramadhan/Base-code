using EnterpriseBase.Application.Common.Interfaces;
using EnterpriseBase.Application.Common.Settings;
using EnterpriseBase.Application.Features.Hris;
using EnterpriseBase.Domain.Constants;
using EnterpriseBase.Domain.Entities;
using EnterpriseBase.Domain.Entities.Hris;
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

public sealed class HrisPayrollTests
{
    private static async Task<(SqliteConnection Conn, AppDbContext Db, FakePayrollUser User, HrisPayrollHandlers Handlers)> CreateHarnessAsync()
    {
        var conn = new SqliteConnection("Data Source=:memory:");
        await conn.OpenAsync();

        var clientConfig = new ClientConfigurationOptions
        {
            ClientId = "CL-PAY",
            ClientCode = "MATERIO-HQ",
            ClientName = "Payroll Test Corp",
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
                [ClientModules.HrisPayroll] = true
            }
        };

        var user = new FakePayrollUser();
        var clientContext = new ClientContext(Options.Create(clientConfig));
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(conn)
            .AddInterceptors(new AuditableEntityInterceptor(user, clientContext))
            .Options;

        var db = new AppDbContext(options);
        var initializer = new DatabaseInitializer(db, Options.Create(clientConfig), new BcryptPasswordHasher(), NullLogger<DatabaseInitializer>.Instance);
        await initializer.InitializeAsync();

        var workflow = new ApprovalWorkflowService(db, user);
        return (conn, db, user, new HrisPayrollHandlers(db, workflow));
    }

    [Fact]
    public void IndonesiaPayrollCalculator_ShouldComputePph21TerCategoriesAndBpjsWageCapsAccurately()
    {
        var emp = new HrisEmployee
        {
            Id = Guid.NewGuid(),
            EmployeeNo = "TEST-001",
            FullName = "Test Senior Engineer"
        };
        // Basic + Position = 20,000,000 (above BPJS Kesehatan 12M cap and JP 10.5474M cap)
        var comp = new HrisEmployeeCompensation
        {
            Id = Guid.NewGuid(),
            EmployeeId = emp.Id,
            BasicSalary = 16_000_000m,
            PositionAllowance = 4_000_000m,
            TransportAllowance = 1_000_000m,
            MealAllowance = 500_000m
        };
        var bpjs = new HrisBpjsConfig(); // Defaults: Kes 4%/1% (cap 12M), JKK 0.24%, JKM 0.30%, JHT 3.7%/2%, JP 2%/1% (cap 10.5474M)

        // Category resolution
        Assert.Equal("A", IndonesiaPayrollCalculator.ResolveTerCategory("TK/0"));
        Assert.Equal("B", IndonesiaPayrollCalculator.ResolveTerCategory("K/1"));
        Assert.Equal("C", IndonesiaPayrollCalculator.ResolveTerCategory("K/3"));

        var slip = IndonesiaPayrollCalculator.CalculateSlip(
            Guid.NewGuid(),
            "2026-11",
            new PayrollCalculationInput(
                emp,
                comp,
                bpjs,
                TaxStatus: "K/1",
                OvertimeMinutes: 120,          // 2 hours OT
                ApprovedReimbursements: 1_250_000m, // Non-taxable
                ActiveLoanInstallment: 1_000_000m,
                BankName: "Bank Central Asia",
                BankAccountNo: "1234567890"));

        // Verify BPJS Wage Caps (fixedWage = 16M + 4M + 1M + 0.5M = 21.5M)
        Assert.Equal(120_000m, slip.BpjsKesehatanEmployee); // 1% of 12,000,000 cap
        Assert.Equal(430_000m, slip.BpjsJhtEmployee);       // 2% of 21,500,000 fixed wage
        Assert.Equal(105_474m, slip.BpjsJpEmployee);        // 1% of 10,547,400 cap

        // Verify TER Category B & Taxable Gross (reimbursement excluded!)
        Assert.Equal("B", slip.TerCategory);
        Assert.True(slip.OvertimePay > 0m);
        Assert.Equal(1_250_000m, slip.Reimbursements);
        Assert.True(slip.Pph21Tax > 0m);
        Assert.Equal(1_000_000m, slip.LoanDeduction);

        // Net THP = TotalEarnings - TotalDeductions
        Assert.Equal(slip.TotalEarnings - slip.TotalDeductions, slip.NetTakeHomePay);
        Assert.Contains(slip.Details, d => d.ComponentCode == "PPH21-TER");
        Assert.Contains(slip.Details, d => d.ComponentCode == "REIMB" && !d.IsTaxable);
        Assert.Contains(slip.Details, d => d.ComponentCode == "LOAN-DED");
    }

    [Fact]
    public async Task PayrollRunLifecycle_ShouldLockAttendance_MarkExpensesPaid_DeductLoans_AndRevertAllOnVoid()
    {
        var (conn, db, user, handlers) = await CreateHarnessAsync();
        await using var _ = conn;
        await using var __ = db;

        var adminUser = await db.Users.FirstAsync(u => u.Username == "ops.admin");
        var superAdmin = await db.Users.FirstAsync(u => u.Username == "superadmin");

        // Use the seeded Draft Payroll Run for PT Materio Nusantara
        var draftRun = await db.HrisPayrollRuns.Include(r => r.Slips).FirstAsync(r => r.ApprovalStatus == ApprovalStatus.Draft);
        Assert.False(draftRun.IsFinalizedToLedgers);
        Assert.True(draftRun.TotalReimbursements > 0m);
        Assert.True(draftRun.TotalLoanDeductions > 0m);
        Assert.True(draftRun.TotalPph21Tax > 0m);

        var loanBefore = await db.HrisEmployeeLoans.AsNoTracking().FirstAsync(l => l.ApprovalStatus == ApprovalStatus.Approved);
        var expBefore = await db.HrisExpenseClaims.AsNoTracking().FirstAsync(e => e.ApprovalStatus == ApprovalStatus.Approved);
        Assert.False(expBefore.IsPaidInPayroll);

        // 1. Submit Draft Payroll Run -> Pending (Step 1 of 2)
        user.SwitchTo(adminUser);
        var submitted = await handlers.HandleAsync(new SubmitPayrollRunCommand(draftRun.Id, "Ready for Finance & Executive review"));
        Assert.Equal(ApprovalStatus.Pending, submitted.Summary.ApprovalStatus);
        Assert.Equal(2, submitted.Summary.TotalSteps);

        // 2. Step 1 Admin approves -> still Pending (Step 2 of 2)
        var afterStep1 = await handlers.HandleAsync(new ApprovePayrollRunCommand(draftRun.Id, "HR & Finance verified"));
        Assert.Equal(ApprovalStatus.Pending, afterStep1.Summary.ApprovalStatus);

        // 3. Step 2 SuperAdmin approves -> Approved & Finalized to Ledgers!
        user.SwitchTo(superAdmin);
        var approved = await handlers.HandleAsync(new ApprovePayrollRunCommand(draftRun.Id, "Executive release approved"));
        Assert.Equal(ApprovalStatus.Approved, approved.Summary.ApprovalStatus);
        Assert.True(approved.Summary.IsFinalizedToLedgers);

        // Verify side effects: Expense marked paid, Loan balance deducted, Period closed
        var expAfterApprove = await db.HrisExpenseClaims.AsNoTracking().FirstAsync(e => e.Id == expBefore.Id);
        Assert.True(expAfterApprove.IsPaidInPayroll);
        Assert.Equal(draftRun.Id, expAfterApprove.PaidInPayrollRunId);

        var loanAfterApprove = await db.HrisEmployeeLoans.AsNoTracking().FirstAsync(l => l.Id == loanBefore.Id);
        Assert.Equal(loanBefore.RemainingBalance - loanBefore.MonthlyInstallment, loanAfterApprove.RemainingBalance);
        Assert.Equal(1, await db.HrisLoanInstallments.CountAsync(i => i.PayrollRunId == draftRun.Id));

        var periodAfterApprove = await db.HrisPayrollPeriods.AsNoTracking().FirstAsync(p => p.Id == draftRun.PayrollPeriodId);
        Assert.True(periodAfterApprove.IsClosed);

        // 4. Void Approved Payroll Run -> Final Void + ALL side effects cleanly reverted!
        var voided = await handlers.HandleAsync(new VoidPayrollRunCommand(draftRun.Id, "Bank file revision required"));
        Assert.Equal(ApprovalStatus.Void, voided.Summary.ApprovalStatus);
        Assert.False(voided.Summary.IsFinalizedToLedgers);

        var expAfterVoid = await db.HrisExpenseClaims.AsNoTracking().FirstAsync(e => e.Id == expBefore.Id);
        Assert.False(expAfterVoid.IsPaidInPayroll);
        Assert.Null(expAfterVoid.PaidInPayrollRunId);

        var loanAfterVoid = await db.HrisEmployeeLoans.AsNoTracking().FirstAsync(l => l.Id == loanBefore.Id);
        Assert.Equal(loanBefore.RemainingBalance, loanAfterVoid.RemainingBalance);
        Assert.Equal(0, await db.HrisLoanInstallments.CountAsync(i => i.PayrollRunId == draftRun.Id));

        var periodAfterVoid = await db.HrisPayrollPeriods.AsNoTracking().FirstAsync(p => p.Id == draftRun.PayrollPeriodId);
        Assert.False(periodAfterVoid.IsClosed);
    }

    [Fact]
    public async Task ExpenseClaim_ShouldEnforceCategoryMaxLimit()
    {
        var (conn, db, user, handlers) = await CreateHarnessAsync();
        await using var _ = conn;
        await using var __ = db;

        var staffUser = await db.Users.FirstAsync(u => u.Username == "budi.staff");
        user.SwitchTo(staffUser);

        var emp = await db.HrisEmployees.FirstAsync();
        var limitedCat = await db.HrisExpenseCategories.FirstAsync(c => c.MaxLimitPerClaim != null);

        await Assert.ThrowsAsync<ValidationException>(() =>
            handlers.HandleAsync(new CreateExpenseClaimCommand(
                emp.Id,
                limitedCat.Id,
                DateTime.UtcNow.Date,
                "Excessive claim",
                "Jakarta",
                limitedCat.MaxLimitPerClaim!.Value + 1_000_000m,
                null,
                "Should fail limit check",
                SubmitImmediately: false)));
    }

    private sealed class FakePayrollUser : ICurrentUserService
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
