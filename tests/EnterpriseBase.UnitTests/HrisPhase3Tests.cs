using System.Text.Json;
using Dapper;
using EnterpriseBase.Application.Common.Interfaces;
using EnterpriseBase.Application.Common.Settings;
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

public sealed class HrisPhase3Tests
{
    private static async Task<(
        SqliteConnection Connection,
        FakeCurrentUser CurrentUser,
        BpjsCalculationService Bpjs,
        Pph21CalculationService Pph21,
        HrisPayrollHandlers PayrollHandlers)> CreateHarnessAsync()
    {
        var conn = new SqliteConnection("Data Source=:memory:");
        await conn.OpenAsync();

        var factory = new SqlConnectionFactory(conn);
        var uow = new DapperUnitOfWork(factory);
        var migrationRunner = new DatabaseMigrationRunner(factory, NullLogger<DatabaseMigrationRunner>.Instance);

        var config = new ClientConfigurationOptions
        {
            ClientId = "CL-HRIS3",
            ClientCode = "HRIS3-TEST",
            ClientName = "PT HRIS Payroll Test",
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
                Email = "admin@hris3.local",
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
                [ClientModules.HrisPayroll] = true
            }
        };

        var clientContext = new ClientContext(Options.Create(config));
        var currentUser = new FakeCurrentUser();
        var audit = new DapperAuditService(currentUser, clientContext);
        var hasher = new BcryptPasswordHasher();
        var recalcService = new AttendanceRecalculationService(new ShiftRosterEngine());
        var bpjs = new BpjsCalculationService();
        var pph21 = new Pph21CalculationService();
        var scopeService = new HrisScopeService(currentUser);
        var workflowService = new ApprovalWorkflowService(currentUser);

        var initializer = new DatabaseInitializer(
            uow, migrationRunner, Options.Create(config), hasher, recalcService, NullLogger<DatabaseInitializer>.Instance);

        await initializer.InitializeAsync();
        await initializer.InitializeAsync(); // Idempotency

        var handlers = new HrisPayrollHandlers(factory, uow, audit, scopeService, bpjs, pph21, workflowService);
        return (conn, currentUser, bpjs, pph21, handlers);
    }

    [Fact]
    public void SafeFormulaEvaluator_ShouldComputeFunctions_AndRejectUnsafeTokens()
    {
        var vars = new Dictionary<string, decimal>
        {
            ["FIXED_WAGE"] = 17_300_000m,
            ["OT_INDEX_UNITS"] = 3.5m,
            ["ATTENDANCE_DAYS"] = 20m
        };

        Assert.Equal(350_000m, SafeFormulaEvaluator.Evaluate("ROUND(FIXED_WAGE / 173 * OT_INDEX_UNITS, 0)", vars));
        Assert.Equal(500_000m, SafeFormulaEvaluator.Evaluate("IF(ATTENDANCE_DAYS >= 20, 500000, 0)", vars));
        Assert.Equal(10m, SafeFormulaEvaluator.Evaluate("MAX(MIN(15, 10), 2)", vars));

        Assert.Throws<ValidationException>(() => SafeFormulaEvaluator.Evaluate("UNKNOWN_VAR * 2", vars));
        Assert.Throws<ValidationException>(() => SafeFormulaEvaluator.Evaluate("1 + System.IO.File.Delete()", vars));
    }

    [Fact]
    public void BpjsCalculator_ShouldRespectCaps_AndRiskLevels()
    {
        var bpjs = new BpjsCalculationService();
        var cfg = new BpjsRatesConfig();

        // Salary 20M exceeds Kes cap (12M) and JP cap (10,547,400)
        var res = bpjs.Calculate(cfg, 20_000_000m, jkkRiskGroup: 4);
        Assert.Equal(120_000m, res.KesEmployee);   // 1% of 12M
        Assert.Equal(480_000m, res.KesEmployer);   // 4% of 12M
        Assert.Equal(254_000m, res.JkkEmployer);   // 1.27% of 20M
        Assert.Equal(60_000m, res.JkmEmployer);    // 0.3% of 20M
        Assert.Equal(400_000m, res.JhtEmployee);   // 2% of 20M
        Assert.Equal(740_000m, res.JhtEmployer);   // 3.7% of 20M
        Assert.Equal(105_474m, res.JpEmployee);    // 1% of 10,547,400
        Assert.Equal(210_948m, res.JpEmployer);    // 2% of 10,547,400
    }

    [Fact]
    public void Pph21Engine_ShouldCalculateTer_GrossUpConvergence_AndDecemberPasal17()
    {
        var ter = JsonSerializer.Deserialize<TerRuleConfig>(IndonesiaStatutoryDefaults.TerJson)!;
        var p17 = JsonSerializer.Deserialize<Pasal17Config>(IndonesiaStatutoryDefaults.Pasal17Json)!;
        var ptkp = JsonSerializer.Deserialize<Dictionary<string, decimal>>(IndonesiaStatutoryDefaults.PtkpJson)!;
        var engine = new Pph21CalculationService();

        // TK/0 (TER A), 10M -> 2.00% = 200,000
        var jan = engine.Calculate(ter, p17, ptkp, "TK/0", "Gross", 10_000_000m, false);
        Assert.Equal("A", jan.TerCategory);
        Assert.Equal(2.0m, jan.TerRatePercent);
        Assert.Equal(200_000m, jan.Pph21Amount);

        // K/1 (TER B), 15M Gross-Up -> allowance must match PPh21 withheld
        var grossUp = engine.Calculate(ter, p17, ptkp, "K/1", "GrossUp", 15_000_000m, false);
        Assert.Equal("B", grossUp.TerCategory);
        Assert.Equal(grossUp.TaxAllowanceGrossUp, grossUp.Pph21Amount);
        Assert.True(grossUp.Pph21Amount > 0);

        // December Pasal 17 reconciliation (12m, 10M/mo = 120M YTD, JHT+JP emp 3.6M, PTKP 54M)
        var dec = engine.Calculate(
            ter, p17, ptkp, "TK/0", "Gross", 10_000_000m,
            isFinalTaxPeriod: true, monthsWorkedInYear: 12,
            ytdGrossBefore: 110_000_000m, ytdJhtJpEmployeeBefore: 3_300_000m,
            currentJhtJpEmployee: 300_000m, ytdPph21PaidBefore: 2_200_000m);
        // Biaya jabatan = min(120M * 5%, 6M) = 6M; Netto = 120M - 6M - 3.6M = 110.4M; PKP = 110.4M - 54M = 56.4M -> 5% = 2,820,000 -> minus 2,200,000 = 620,000
        Assert.Equal("Pasal17", dec.TerCategory);
        Assert.Equal(620_000m, dec.Pph21Amount);
    }

    [Fact]
    public async Task FullPayrollLifecycle_ShouldConsumeRetroDelta_BalanceGl_EnforceEssScope_AndReleaseOnVoid()
    {
        var (conn, currentUser, _, _, handlers) = await CreateHarnessAsync();
        await using var _ = conn;

        var superId = await conn.ExecuteScalarAsync<Guid>("SELECT Id FROM AppUsers WHERE Username = 'superadmin';");
        var adminId = await conn.ExecuteScalarAsync<Guid>("SELECT Id FROM AppUsers WHERE Username = 'ops.admin';");
        var budiUserId = await conn.ExecuteScalarAsync<Guid>("SELECT Id FROM AppUsers WHERE Username = 'budi.staff';");
        var budiEmpId = await conn.ExecuteScalarAsync<Guid>("SELECT Id FROM HrisEmployees WHERE EmployeeNumber = 'EMP-0003';");

        // Insert unapplied retroactive attendance delta prior to current month
        var period = (await handlers.HandleAsync(new GetPayrollPeriodsQuery())).First();
        var deltaId = Guid.NewGuid();
        await conn.ExecuteAsync("""
            INSERT INTO HrisAttendanceDeltaAdjustments
                (Id, EmployeeId, WorkDate, DeltaWorkedMinutes, DeltaLateMinutes, DeltaOvertimeIndexUnits, DeltaToilEarnedHours, PreviousStatus, NewStatus, Reason, CreatedAtUtc, CreatedBy)
            VALUES
                (@Id, @EmpId, @Date, 120, 0, 3.5, 0, 'Absent', 'Present', 'Retro correction', @Now, 'TEST');
            """, new { Id = deltaId, EmpId = budiEmpId, Date = period.AttendanceStartDate.AddDays(-5), Now = DateTime.UtcNow });

        // Create & Calculate Monthly Payroll Run
        currentUser.Set(superId, "superadmin", [Permissions.HrisPayroll.View, Permissions.HrisPayroll.ProcessRun, Permissions.HrisPayroll.SubmitRun, Permissions.HrisPayroll.LockRun, Permissions.HrisPayroll.VoidRun, Permissions.HrisPayroll.ExportDisbursement, Permissions.Approvals.Act]);
        var run = await handlers.HandleAsync(new CreatePayrollRunCommand(period.Id, null, "Monthly", "Test run"));
        var detail = await handlers.HandleAsync(new CalculatePayrollRunCommand(run.Id));

        Assert.Equal(3, detail.Run.EmployeeCount);
        Assert.True(detail.IsGlBalanced);
        Assert.Equal(detail.GlTotalDebit, detail.GlTotalCredit);

        var budiSlip = detail.Items.First(i => i.EmployeeNumber == "EMP-0003");
        Assert.True(budiSlip.RetroPay > 0);
        Assert.Equal(1, budiSlip.RetroDeltaCount);

        // Submit -> Step 1 (ADMIN) -> Step 2 (SUPER_ADMIN) -> Lock
        await handlers.HandleAsync(new SubmitPayrollRunCommand(run.Id));
        currentUser.Set(adminId, "ops.admin", [Permissions.HrisPayroll.View, Permissions.Approvals.Act]);
        await handlers.HandleAsync(new ActOnPayrollRunCommand(run.Id, "Approve", "Verified"));
        currentUser.Set(superId, "superadmin", [Permissions.HrisPayroll.View, Permissions.HrisPayroll.LockRun, Permissions.HrisPayroll.VoidRun, Permissions.HrisPayroll.ExportDisbursement, Permissions.Approvals.Act]);
        await handlers.HandleAsync(new ActOnPayrollRunCommand(run.Id, "Approve", "Final OK"));

        var locked = await handlers.HandleAsync(new LockPayrollRunCommand(run.Id));
        Assert.Equal("Locked", locked.RunStatus);

        var appliedRunId = await conn.ExecuteScalarAsync<Guid?>(
            "SELECT AppliedToPayrollRunId FROM HrisAttendanceDeltaAdjustments WHERE Id = @Id;", new { Id = deltaId });
        Assert.Equal(run.Id, appliedRunId);

        // Exports generate cleanly
        var bankCsv = await handlers.HandleAsync(new ExportBankCsvQuery(run.Id, "BCA_KLIKBISNIS"));
        Assert.Contains("REKENING_TUJUAN", bankCsv.Content);
        var coretaxCsv = await handlers.HandleAsync(new ExportCoretaxCsvQuery(run.Id));
        Assert.Contains("EMP-0003", coretaxCsv.Content);

        // ESS Isolation: Budi can view his own payslip & printable HTML, but NOT another employee's
        currentUser.Set(budiUserId, "budi.staff", [Permissions.HrisPayroll.ViewOwnPayslip]);
        var mySlips = await handlers.HandleAsync(new GetMyPayslipsQuery());
        Assert.Single(mySlips);
        var html = await handlers.HandleAsync(new GetPayslipHtmlQuery(run.Id, budiSlip.Id));
        Assert.Contains("TAKE HOME PAY", html);

        var bossSlip = detail.Items.First(i => i.EmployeeNumber == "EMP-0001");
        await Assert.ThrowsAsync<ForbiddenException>(() => handlers.HandleAsync(new GetPayslipDetailQuery(run.Id, bossSlip.Id)));

        // Void releases retroactive delta back to NULL
        currentUser.Set(superId, "superadmin", [Permissions.HrisPayroll.View, Permissions.HrisPayroll.VoidRun]);
        await handlers.HandleAsync(new VoidPayrollRunCommand(run.Id, "Re-run needed"));
        var releasedRunId = await conn.ExecuteScalarAsync<Guid?>(
            "SELECT AppliedToPayrollRunId FROM HrisAttendanceDeltaAdjustments WHERE Id = @Id;", new { Id = deltaId });
        Assert.Null(releasedRunId);
    }

    [Fact]
    public async Task ThrRun_ShouldPayFullOrProrata_BasedOnTenure()
    {
        var (conn, currentUser, _, _, handlers) = await CreateHarnessAsync();
        await using var _ = conn;

        var superId = await conn.ExecuteScalarAsync<Guid>("SELECT Id FROM AppUsers WHERE Username = 'superadmin';");
        currentUser.Set(superId, "superadmin", [Permissions.HrisPayroll.View, Permissions.HrisPayroll.ProcessRun]);

        var period = (await handlers.HandleAsync(new GetPayrollPeriodsQuery())).First();
        var thrRun = await handlers.HandleAsync(new CreatePayrollRunCommand(period.Id, null, "THR", "THR Run"));
        var detail = await handlers.HandleAsync(new CalculatePayrollRunCommand(thrRun.Id));

        Assert.Equal(3, detail.Items.Count);
        Assert.All(detail.Items, i => Assert.True(i.VariableEarnings > 0));
        Assert.True(detail.IsGlBalanced);
    }

    [Fact]
    public async Task Hardening_NetModeGl_DecemberRefundGl_CustomFormula_ResignProration_AndSecurityGuards()
    {
        var (conn, currentUser, _, pph21, handlers) = await CreateHarnessAsync();
        await using var _ = conn;

        var superId = await conn.ExecuteScalarAsync<Guid>("SELECT Id FROM AppUsers WHERE Username = 'superadmin';");
        var adminId = await conn.ExecuteScalarAsync<Guid>("SELECT Id FROM AppUsers WHERE Username = 'ops.admin';");
        var budiUserId = await conn.ExecuteScalarAsync<Guid>("SELECT Id FROM AppUsers WHERE Username = 'budi.staff';");
        var budiEmpId = await conn.ExecuteScalarAsync<Guid>("SELECT Id FROM HrisEmployees WHERE EmployeeNumber = 'EMP-0003';");
        var loanCompId = await conn.ExecuteScalarAsync<Guid>("SELECT Id FROM HrisSalaryComponents WHERE Code = 'LOAN_DED';");
        var bonusCompId = await conn.ExecuteScalarAsync<Guid>("SELECT Id FROM HrisSalaryComponents WHERE Code = 'BONUS';");

        // 1. SEC-4: CSV Formula Injection neutralized
        Assert.StartsWith("'", PayrollExportHelper.EscapeCsv("=CMD|'/C calc'!A0"));
        Assert.Equal("15000000", PayrollExportHelper.EscapeCsv("15000000"));

        // 2. P0: Closed-form Gross-Up TER right on step boundary (11.4M TER A: 3.5% -> jumps over 11.6M -> 4%)
        var ter = JsonSerializer.Deserialize<TerRuleConfig>(IndonesiaStatutoryDefaults.TerJson)!;
        var p17 = JsonSerializer.Deserialize<Pasal17Config>(IndonesiaStatutoryDefaults.Pasal17Json)!;
        var ptkp = JsonSerializer.Deserialize<Dictionary<string, decimal>>(IndonesiaStatutoryDefaults.PtkpJson)!;
        var boundary = pph21.Calculate(ter, p17, ptkp, "TK/0", "GrossUp", 11_400_000m, false);
        Assert.True(boundary.TaxAllowanceGrossUp >= boundary.Pph21Amount);
        Assert.Equal(4.0m, boundary.TerRatePercent);

        // 3. P0: PMK 168/2023 same-month aggregation (THR 10M + Monthly 10M = 20M TER A 9%, less prior 200k = 1,600,000)
        var aggTax = pph21.Calculate(ter, p17, ptkp, "TK/0", "Gross", 10_000_000m, false,
            sameMonthPriorGross: 10_000_000m, sameMonthPriorTax: 200_000m);
        Assert.Equal(9.0m, aggTax.TerRatePercent);
        Assert.Equal(1_600_000m, aggTax.Pph21Amount);

        // 4. Switch EMP-0003 to Net tax mode, create custom Formula bonus (IF(ABSENT_DAYS == 0, 500000, 0)),
        //    add 2-installment loan, and set ResignDate mid-month to verify Resign proration + Net GL 6165/2120!
        currentUser.Set(superId, "superadmin", [
            Permissions.HrisPayroll.View, Permissions.HrisPayroll.ManageComponents, Permissions.HrisPayroll.ManageCompensation,
            Permissions.HrisPayroll.ProcessRun, Permissions.HrisPayroll.SubmitRun, Permissions.HrisPayroll.LockRun,
            Permissions.HrisPayroll.VoidRun, Permissions.Approvals.Act]);

        await handlers.HandleAsync(new SaveSalaryComponentCommand(
            null, "ALW_PERFECT", "Perfect Attendance Bonus", "Earning", "Formula",
            "IF(ABSENT_DAYS == 0, 500000, 0)", false, true, "Regular", false, false, "6130", "2110", 75, true));

        await conn.ExecuteAsync("UPDATE HrisEmployeeCompensations SET TaxCalculationMethod = 'Net' WHERE EmployeeId = @EmpId;", new { EmpId = budiEmpId });
        var period = (await handlers.HandleAsync(new GetPayrollPeriodsQuery())).First();
        var midMonth = new DateOnly(period.Year, period.Month, 15);
        await conn.ExecuteAsync("UPDATE HrisEmployees SET ResignDate = @Resign WHERE Id = @EmpId;", new { Resign = midMonth, EmpId = budiEmpId });

        var rec = await handlers.HandleAsync(new CreateRecurringAdjustmentCommand(
            budiEmpId, loanCompId, 250_000m, period.Code, null, 2, "Kasbon 2x"));

        var run = await handlers.HandleAsync(new CreatePayrollRunCommand(period.Id, null, "Monthly", "Hardening run"));

        // CON-1: Duplicate active Monthly run for same period must fail
        await Assert.ThrowsAsync<ConflictException>(() => handlers.HandleAsync(new CreatePayrollRunCommand(period.Id, null, "Monthly", "Duplicate")));

        var adHoc = await handlers.HandleAsync(new AddAdHocInputCommand(run.Id, budiEmpId, bonusCompId, 1_000_000m, "Spot bonus"));
        var detail = await handlers.HandleAsync(new CalculatePayrollRunCommand(run.Id));

        Assert.True(detail.IsGlBalanced);
        Assert.Equal(detail.GlTotalDebit, detail.GlTotalCredit);
        // Verify COA separation (6130 Bonus / 1150 Loan Receivable / 2120 Tax Payable)
        Assert.Contains(detail.GlLines, g => g.AccountCode == "6130" && g.EntryType == "Debit");
        Assert.Contains(detail.GlLines, g => g.AccountCode == "1150" && g.EntryType == "Credit");

        var budiItem = detail.Items.First(i => i.EmployeeId == budiEmpId);
        Assert.True(budiItem.ProrateFactor < 1m); // Resign mid-month prorated!
        Assert.Contains(budiItem.Lines, l => l.ComponentCode == "ALW_PERFECT" && l.Amount == 500_000m);

        // SEC-1: ESS employee CANNOT inspect his own Calculated (un-locked) payslip!
        currentUser.Set(budiUserId, "budi.staff", [Permissions.HrisPayroll.ViewOwnPayslip]);
        await Assert.ThrowsAsync<ForbiddenException>(() => handlers.HandleAsync(new GetPayslipDetailQuery(run.Id, budiItem.Id)));

        // Submit -> Approve -> Lock -> verify installment decremented from 2 to 1 & SEC-2 blocks ad-hoc delete!
        currentUser.Set(superId, "superadmin", [Permissions.HrisPayroll.View, Permissions.HrisPayroll.SubmitRun, Permissions.HrisPayroll.LockRun, Permissions.HrisPayroll.ProcessRun, Permissions.HrisPayroll.VoidRun, Permissions.Approvals.Act]);
        await handlers.HandleAsync(new SubmitPayrollRunCommand(run.Id));
        currentUser.Set(adminId, "ops.admin", [Permissions.HrisPayroll.View, Permissions.Approvals.Act]);
        await handlers.HandleAsync(new ActOnPayrollRunCommand(run.Id, "Approve", "OK 1"));
        currentUser.Set(superId, "superadmin", [Permissions.HrisPayroll.View, Permissions.HrisPayroll.LockRun, Permissions.HrisPayroll.ProcessRun, Permissions.HrisPayroll.VoidRun, Permissions.Approvals.Act]);
        await handlers.HandleAsync(new ActOnPayrollRunCommand(run.Id, "Approve", "OK 2"));
        await handlers.HandleAsync(new LockPayrollRunCommand(run.Id));

        var remAfterLock = await conn.ExecuteScalarAsync<int>("SELECT RemainingInstallments FROM HrisEmployeeRecurringAdjustments WHERE Id = @Id;", new { rec.Id });
        Assert.Equal(1, remAfterLock);

        // SEC-2: Deleting ad-hoc input on Locked run must throw ConflictException
        await Assert.ThrowsAsync<ConflictException>(() => handlers.HandleAsync(new DeleteAdHocInputCommand(adHoc.Id)));

        // Void restores installment back to 2
        await handlers.HandleAsync(new VoidPayrollRunCommand(run.Id, "Test restore"));
        var remAfterVoid = await conn.ExecuteScalarAsync<int>("SELECT RemainingInstallments FROM HrisEmployeeRecurringAdjustments WHERE Id = @Id;", new { rec.Id });
        Assert.Equal(2, remAfterVoid);
    }

    [Fact]
    public async Task DecemberOverWithholding_NegativePph21Refund_ShouldKeepGlStrictlyBalanced()
    {
        var (conn, currentUser, _, _, handlers) = await CreateHarnessAsync();
        await using var _ = conn;

        var superId = await conn.ExecuteScalarAsync<Guid>("SELECT Id FROM AppUsers WHERE Username = 'superadmin';");
        var empId = await conn.ExecuteScalarAsync<Guid>("SELECT Id FROM HrisEmployees WHERE EmployeeNumber = 'EMP-0002';");
        currentUser.Set(superId, "superadmin", [Permissions.HrisPayroll.View, Permissions.HrisPayroll.ProcessRun]);

        // Seed Nov locked period with massive over-withheld tax so Dec Pasal 17 produces negative PPh 21 (refund)
        var nov = await handlers.HandleAsync(new SavePayrollPeriodCommand(null, "2027-11", "November 2027", 2027, 11, new DateOnly(2027, 11, 1), new DateOnly(2027, 11, 30), new DateOnly(2027, 11, 25)));
        var dec = await handlers.HandleAsync(new SavePayrollPeriodCommand(null, "2027-12", "December 2027", 2027, 12, new DateOnly(2027, 12, 1), new DateOnly(2027, 12, 31), new DateOnly(2027, 12, 25)));

        var novRunId = Guid.NewGuid();
        await conn.ExecuteAsync("""
            INSERT INTO HrisPayrollRuns (Id, DocumentNumber, PayrollPeriodId, RunType, RunStatus, ApprovalStatus, CurrentStepOrder, TotalSteps, CreatedAt, CreatedBy, IsDeleted)
            VALUES (@Id, 'PAY-202711-LOCK', @PerId, 'Monthly', 'Locked', 2, 2, 2, @Now, 'TEST', 0);
            """, new { Id = novRunId, PerId = nov.Id, Now = DateTime.UtcNow });

        await conn.ExecuteAsync("""
            INSERT INTO HrisPayrollRunItems
                (Id, PayrollRunId, EmployeeId, EmployeeNumber, EmployeeName, PtkpStatus, TaxCalculationMethod, TerCategory,
                 TaxableGross, GrossEarnings, Pph21Amount, NetPay)
            VALUES
                (@Id, @RunId, @EmpId, 'EMP-0002', 'Nadia Kusuma', 'K/1', 'Gross', 'B', 190000000, 190000000, 35000000, 155000000);
            """, new { Id = Guid.NewGuid(), RunId = novRunId, EmpId = empId });

        var decRun = await handlers.HandleAsync(new CreatePayrollRunCommand(dec.Id, null, "Monthly", "Dec final"));
        var decDetail = await handlers.HandleAsync(new CalculatePayrollRunCommand(decRun.Id));

        var nadiaDec = decDetail.Items.First(i => i.EmployeeId == empId);
        Assert.Equal("Pasal17", nadiaDec.TerCategory);
        Assert.True(nadiaDec.Pph21Amount < 0m); // Over-withheld refund!
        Assert.True(decDetail.IsGlBalanced);    // GL MUST remain 100% balanced!
        Assert.Equal(decDetail.GlTotalDebit, decDetail.GlTotalCredit);
        Assert.Contains(decDetail.GlLines, g => g.AccountCode == "2120" && g.EntryType == "Debit");
    }

    private sealed class FakeCurrentUser : ICurrentUserService
    {
        private HashSet<string> _perms = new(StringComparer.OrdinalIgnoreCase);
        public Guid? UserId { get; private set; }
        public string? Username { get; private set; }
        public string? Email => $"{Username}@hris3.local";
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
