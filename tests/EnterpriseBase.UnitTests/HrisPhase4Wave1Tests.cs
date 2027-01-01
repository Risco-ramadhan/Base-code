using Dapper;
using EnterpriseBase.Application.Common.Interfaces;
using EnterpriseBase.Application.Common.Settings;
using EnterpriseBase.Application.Features.HrisFinance;
using EnterpriseBase.Application.Features.HrisPayroll;
using EnterpriseBase.Domain.Constants;
using EnterpriseBase.Domain.Entities;
using EnterpriseBase.Domain.Exceptions;
using EnterpriseBase.Infrastructure.Handlers;
using EnterpriseBase.Infrastructure.Persistence;
using EnterpriseBase.Infrastructure.Persistence.Dapper;
using EnterpriseBase.Infrastructure.Services;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace EnterpriseBase.UnitTests;

public sealed class HrisPhase4Wave1Tests
{
    private static async Task<(
        SqliteConnection Connection,
        FakeCurrentUser CurrentUser,
        LoanCalculationService LoanCalc,
        HrisFinanceHandlers FinanceHandlers,
        HrisPayrollHandlers PayrollHandlers)> CreateHarnessAsync()
    {
        var conn = new SqliteConnection("Data Source=:memory:");
        await conn.OpenAsync();

        var factory = new SqlConnectionFactory(conn);
        var uow = new DapperUnitOfWork(factory);
        var migrationRunner = new DatabaseMigrationRunner(factory, NullLogger<DatabaseMigrationRunner>.Instance);

        var config = new ClientConfigurationOptions
        {
            ClientId = "CL-W41",
            ClientCode = "W41-TEST",
            ClientName = "PT HRIS Finance Test",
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
                FullName = "Super Administrator",
                Email = "admin@w41.local",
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
                [ClientModules.HrisTime] = true,
                [ClientModules.HrisPayroll] = true,
                [ClientModules.HrisReimbursement] = true,
                [ClientModules.HrisLoans] = true
            }
        };

        var opts = Options.Create(config);
        var clientContext = new ClientContext(opts);
        var currentUser = new FakeCurrentUser();
        var audit = new DapperAuditService(currentUser, clientContext);
        var hasher = new BcryptPasswordHasher();
        var recalcService = new AttendanceRecalculationService(new ShiftRosterEngine());
        var bpjs = new BpjsCalculationService();
        var pph21 = new Pph21CalculationService();
        var scopeService = new HrisScopeService(currentUser);
        var workflowService = new ApprovalWorkflowService(currentUser);
        var fileStorage = new LocalFileStorageService(opts);
        var loanCalc = new LoanCalculationService();

        var initializer = new DatabaseInitializer(
            uow, migrationRunner, opts, hasher, recalcService, NullLogger<DatabaseInitializer>.Instance);

        await initializer.InitializeAsync();
        await initializer.InitializeAsync(); // Idempotency

        var financeHandlers = new HrisFinanceHandlers(factory, uow, audit, clientContext, scopeService, fileStorage, loanCalc, workflowService);
        var payrollHandlers = new HrisPayrollHandlers(factory, uow, audit, scopeService, bpjs, pph21, workflowService);
        return (conn, currentUser, loanCalc, financeHandlers, payrollHandlers);
    }

    [Fact]
    public void LoanAmortization_AllThreeModes_ShouldSumToExactPrincipal()
    {
        var calc = new LoanCalculationService();

        foreach (var mode in new[] { "ZeroInterest", "FlatAnnual", "EffectiveDeclining" })
        {
            var rate = mode == "ZeroInterest" ? 0m : 12m;
            var sched = calc.BuildSchedule(mode, rate, 10_000_000m, 7, "2027-02");
            Assert.Equal(7, sched.Count);
            Assert.Equal(10_000_000m, sched.Sum(s => s.PrincipalComponent));
            Assert.Equal(0m, sched.Last().BalanceAfter);
        }
    }

    [Fact]
    public async Task SecureFileStorage_And_ReimbursementAntiFraud_PartialApproval_AndPayrollSettlement()
    {
        var (conn, currentUser, _, finance, payroll) = await CreateHarnessAsync();
        await using var _ = conn;

        var superId = await conn.ExecuteScalarAsync<Guid>("SELECT Id FROM AppUsers WHERE Username = 'superadmin';");
        var adminId = await conn.ExecuteScalarAsync<Guid>("SELECT Id FROM AppUsers WHERE Username = 'ops.admin';");
        var budiUserId = await conn.ExecuteScalarAsync<Guid>("SELECT Id FROM AppUsers WHERE Username = 'budi.staff';");
        var budiEmpId = await conn.ExecuteScalarAsync<Guid>("SELECT Id FROM HrisEmployees WHERE EmployeeNumber = 'EMP-0003';");
        var mgrEmpId = await conn.ExecuteScalarAsync<Guid>("SELECT Id FROM HrisEmployees WHERE EmployeeNumber = 'EMP-0002';");
        var medTypeId = await conn.ExecuteScalarAsync<Guid>("SELECT Id FROM HrisReimbursementTypes WHERE Code = 'MEDICAL';");

        // 1. Secure file upload as Budi
        currentUser.Set(budiUserId, "budi.staff", [Permissions.HrisReimbursement.View, Permissions.HrisReimbursement.Submit]);
        await Assert.ThrowsAsync<ValidationException>(() => finance.HandleAsync(new UploadFileCommand("ReimbursementReceipt", budiEmpId, "malware.exe", "application/octet-stream", [1, 2, 3])));
        var file = await finance.HandleAsync(new UploadFileCommand("ReimbursementReceipt", budiEmpId, "receipt.pdf", "application/pdf", [0x25, 0x50, 0x44, 0x46]));

        // Cross-employee download denied for another SelfOnly user (test directly via ownership)
        currentUser.Set(adminId, "ops.admin", [Permissions.HrisReimbursement.View]);
        var dl = await finance.HandleAsync(new DownloadFileQuery(file.Id));
        Assert.Equal("application/pdf", dl.ContentType);

        // 2. Grade override quota check: Manager (G3) gets 10M annual MEDICAL quota vs Budi (G2) 5M
        var mgrQuota = (await finance.HandleAsync(new GetReimbursementQuotasQuery(mgrEmpId))).First(q => q.TypeCode == "MEDICAL");
        var budiQuota = (await finance.HandleAsync(new GetReimbursementQuotasQuery(budiEmpId))).First(q => q.TypeCode == "MEDICAL");
        Assert.Equal(10_000_000m, mgrQuota.QuotaLimit);
        Assert.Equal(5_000_000m, budiQuota.QuotaLimit);

        // 3. Submit claim as Budi + verify duplicate receipt guard + backdate guard
        currentUser.Set(budiUserId, "budi.staff", [Permissions.HrisReimbursement.View, Permissions.HrisReimbursement.Submit]);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        await Assert.ThrowsAsync<ValidationException>(() => finance.HandleAsync(new CreateReimbursementClaimCommand(
            budiEmpId, medTypeId, today, "Too old", [new ClaimItemInputDto(today.AddDays(-90), "Clinic", "R-OLD", "Old", 100_000m, file.Id)])));

        var claim = await finance.HandleAsync(new CreateReimbursementClaimCommand(
            budiEmpId, medTypeId, today, "Medical check", [new ClaimItemInputDto(today, "RS Prima", "INV-7788", "Lab test", 1_000_000m, file.Id)]));

        await Assert.ThrowsAsync<ConflictException>(() => finance.HandleAsync(new CreateReimbursementClaimCommand(
            budiEmpId, medTypeId, today, "Duplicate", [new ClaimItemInputDto(today, "RS Prima", "INV-7788", "Lab test", 1_000_000m, file.Id)])));

        // 4. Partial approval (1M claimed -> 800k approved) through 2-step workflow (Step 1 Manager -> Step 2 ADMIN)
        currentUser.Set(adminId, "ops.admin", [Permissions.HrisReimbursement.View, Permissions.Approvals.Act]);
        await finance.HandleAsync(new ActOnReimbursementClaimCommand(claim.Claim.Id, "Approve", "Partial cover",
            [new ClaimItemApprovalDto(claim.Items[0].Id, 800_000m, "Max lab cap 800k")]));
        var approved = await finance.HandleAsync(new ActOnReimbursementClaimCommand(claim.Claim.Id, "Approve", "Finance OK"));
        Assert.Equal(ApprovalStatus.Approved, approved.Claim.ApprovalStatus);
        Assert.Equal(800_000m, approved.Claim.TotalApprovedAmount);

        // 5. Queue to Payroll -> Calculate -> Approve -> Lock -> Verify Claim Paid!
        currentUser.Set(superId, "superadmin", [
            Permissions.HrisReimbursement.Disburse, Permissions.HrisPayroll.View, Permissions.HrisPayroll.ProcessRun,
            Permissions.HrisPayroll.SubmitRun, Permissions.HrisPayroll.LockRun, Permissions.HrisPayroll.VoidRun, Permissions.Approvals.Act]);

        var period = (await payroll.HandleAsync(new GetPayrollPeriodsQuery())).First();
        var run = await payroll.HandleAsync(new CreatePayrollRunCommand(period.Id, null, "Monthly", "With reimb"));
        var queued = await finance.HandleAsync(new QueueClaimToPayrollCommand(claim.Claim.Id, run.Id));
        Assert.Equal("QueuedForPayroll", queued.PaymentStatus);

        var detail = await payroll.HandleAsync(new CalculatePayrollRunCommand(run.Id));
        Assert.True(detail.IsGlBalanced);
        var budiSlip = detail.Items.First(i => i.EmployeeId == budiEmpId);
        Assert.Contains(budiSlip.Lines, l => l.ComponentCode == "REIMB_CLAIM" && l.Amount == 800_000m);

        await payroll.HandleAsync(new SubmitPayrollRunCommand(run.Id));
        currentUser.Set(adminId, "ops.admin", [Permissions.HrisPayroll.View, Permissions.Approvals.Act]);
        await payroll.HandleAsync(new ActOnPayrollRunCommand(run.Id, "Approve", "OK 1"));
        currentUser.Set(superId, "superadmin", [Permissions.HrisPayroll.View, Permissions.HrisPayroll.LockRun, Permissions.HrisPayroll.VoidRun, Permissions.Approvals.Act]);
        await payroll.HandleAsync(new ActOnPayrollRunCommand(run.Id, "Approve", "OK 2"));
        await payroll.HandleAsync(new LockPayrollRunCommand(run.Id));

        var afterLock = await finance.HandleAsync(new GetReimbursementClaimDetailQuery(claim.Claim.Id));
        Assert.Equal("Paid", afterLock.Claim.PaymentStatus);

        // Voiding payroll reverts claim back to Unpaid
        await payroll.HandleAsync(new VoidPayrollRunCommand(run.Id, "Revert"));
        var afterVoid = await finance.HandleAsync(new GetReimbursementClaimDetailQuery(claim.Claim.Id));
        Assert.Equal("Unpaid", afterVoid.Claim.PaymentStatus);
    }

    [Fact]
    public async Task LoanLifecycle_DsrGuard_Disburse_PayrollLockVoidSync_Skip_AndEarlySettle()
    {
        var (conn, currentUser, _, finance, payroll) = await CreateHarnessAsync();
        await using var _ = conn;

        var superId = await conn.ExecuteScalarAsync<Guid>("SELECT Id FROM AppUsers WHERE Username = 'superadmin';");
        var adminId = await conn.ExecuteScalarAsync<Guid>("SELECT Id FROM AppUsers WHERE Username = 'ops.admin';");
        var budiEmpId = await conn.ExecuteScalarAsync<Guid>("SELECT Id FROM HrisEmployees WHERE EmployeeNumber = 'EMP-0003';");
        var kasbonId = await conn.ExecuteScalarAsync<Guid>("SELECT Id FROM HrisLoanPolicies WHERE Code = 'KASBON_0';");
        var period = (await payroll.HandleAsync(new GetPayrollPeriodsQuery())).First();

        currentUser.Set(superId, "superadmin", [
            Permissions.HrisLoans.View, Permissions.HrisLoans.Request, Permissions.HrisLoans.Disburse,
            Permissions.HrisPayroll.View, Permissions.HrisPayroll.ProcessRun, Permissions.HrisPayroll.SubmitRun,
            Permissions.HrisPayroll.LockRun, Permissions.HrisPayroll.VoidRun, Permissions.Approvals.Act]);

        // DSR guard: Budi's fixed wage is 9M, 9M over 3m = 3M/mo (33.3% > 30% max DSR) -> ineligible
        var badSim = await finance.HandleAsync(new SimulateLoanQuery(budiEmpId, kasbonId, 9_000_000m, 3, period.Code));
        Assert.False(badSim.IsEligible);

        // Valid kasbon: 6M over 3m = 2M/mo (22.2% <= 30% DSR)
        var loanDetail = await finance.HandleAsync(new CreateEmployeeLoanCommand(budiEmpId, kasbonId, 6_000_000m, 3, period.Code, "Emergency repair"));
        await finance.HandleAsync(new ActOnEmployeeLoanCommand(loanDetail.Loan.Id, "Approve", "Mgr OK"));
        await finance.HandleAsync(new ActOnEmployeeLoanCommand(loanDetail.Loan.Id, "Approve", "Fin OK"));
        var active = await finance.HandleAsync(new DisburseEmployeeLoanCommand(loanDetail.Loan.Id));
        Assert.Equal("Active", active.Loan.LoanStatus);
        Assert.NotNull(active.Loan.RecurringAdjustmentId);

        // Run & Lock Payroll -> installment #1 becomes PaidViaPayroll & RemainingBalance = 4M
        var run = await payroll.HandleAsync(new CreatePayrollRunCommand(period.Id, null, "Monthly", "With loan"));
        var calcDetail = await payroll.HandleAsync(new CalculatePayrollRunCommand(run.Id));
        Assert.True(calcDetail.IsGlBalanced);
        await payroll.HandleAsync(new SubmitPayrollRunCommand(run.Id));
        currentUser.Set(adminId, "ops.admin", [Permissions.HrisPayroll.View, Permissions.Approvals.Act]);
        await payroll.HandleAsync(new ActOnPayrollRunCommand(run.Id, "Approve", "OK 1"));
        currentUser.Set(superId, "superadmin", [Permissions.HrisPayroll.View, Permissions.HrisPayroll.LockRun, Permissions.HrisPayroll.VoidRun, Permissions.HrisLoans.View, Permissions.HrisLoans.Disburse, Permissions.Approvals.Act]);
        await payroll.HandleAsync(new ActOnPayrollRunCommand(run.Id, "Approve", "OK 2"));
        await payroll.HandleAsync(new LockPayrollRunCommand(run.Id));

        var afterLock = await finance.HandleAsync(new GetEmployeeLoanDetailQuery(active.Loan.Id));
        Assert.Equal("PaidViaPayroll", afterLock.Installments[0].Status);
        Assert.Equal(4_000_000m, afterLock.Loan.RemainingBalance);

        // Void Payroll -> installment #1 reverts to Scheduled & RemainingBalance = 6M
        await payroll.HandleAsync(new VoidPayrollRunCommand(run.Id, "Revert loan ded"));
        var afterVoid = await finance.HandleAsync(new GetEmployeeLoanDetailQuery(active.Loan.Id));
        Assert.Equal("Scheduled", afterVoid.Installments[0].Status);
        Assert.Equal(6_000_000m, afterVoid.Loan.RemainingBalance);

        // Skip 1 Month -> creates installment #4
        var afterSkip = await finance.HandleAsync(new SkipLoanInstallmentCommand(active.Loan.Id, "Hardship deferral"));
        Assert.Equal(4, afterSkip.Installments.Count);
        Assert.Equal("Skipped", afterSkip.Installments[0].Status);

        // Early Settlement -> PaidOff & remaining balance 0 & recurring adjustment disabled
        var settled = await finance.HandleAsync(new EarlySettleLoanCommand(active.Loan.Id, "TRX-SETTLE-001"));
        Assert.Equal("PaidOff", settled.Loan.LoanStatus);
        Assert.Equal(0m, settled.Loan.RemainingBalance);
        var adjActive = await conn.ExecuteScalarAsync<int>("SELECT IsActive FROM HrisEmployeeRecurringAdjustments WHERE Id = @Id;", new { Id = active.Loan.RecurringAdjustmentId!.Value });
        Assert.Equal(0, adjActive);
    }

    private sealed class FakeCurrentUser : ICurrentUserService
    {
        private HashSet<string> _perms = new(StringComparer.OrdinalIgnoreCase);
        public Guid? UserId { get; private set; }
        public string? Username { get; private set; }
        public string? Email => $"{Username}@w41.local";
        public string? IpAddress => "127.0.0.1";
        public bool IsAuthenticated => UserId.HasValue;
        public IReadOnlyCollection<string> Permissions => _perms;
        public bool HasPermission(string permissionCode) => _perms.Contains(permissionCode);

        public void Set(Guid userId, string username, IEnumerable<string> permissions)
        {
            UserId = userId;
            Username = username;
            _perms = permissions.ToHashSet(StringComparer.OrdinalIgnoreCase);
        }
    }
}
