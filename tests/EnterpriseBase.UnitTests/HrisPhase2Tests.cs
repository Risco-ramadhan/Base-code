using Dapper;
using EnterpriseBase.Application.Common.Interfaces;
using EnterpriseBase.Application.Common.Settings;
using EnterpriseBase.Application.Features.HrisTime;
using EnterpriseBase.Domain.Constants;
using EnterpriseBase.Domain.Entities;
using EnterpriseBase.Infrastructure.Handlers;
using EnterpriseBase.Infrastructure.Persistence;
using EnterpriseBase.Infrastructure.Persistence.Dapper;
using EnterpriseBase.Infrastructure.Services;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace EnterpriseBase.UnitTests;

public sealed class HrisPhase2Tests
{
    private static async Task<(
        SqliteConnection Connection,
        SqlConnectionFactory Factory,
        DapperUnitOfWork Uow,
        FakeCurrentUser CurrentUser,
        ShiftRosterEngine RosterEngine,
        LeaveLedgerService LeaveLedger,
        OvertimeCalculationService OtCalc,
        AttendanceRecalculationService Recalc,
        HrisTimeHandlers TimeHandlers,
        HrisLeaveOvertimeHandlers LeaveOtHandlers)> CreateHarnessAsync()
    {
        var conn = new SqliteConnection("Data Source=:memory:");
        await conn.OpenAsync();

        var factory = new SqlConnectionFactory(conn);
        var uow = new DapperUnitOfWork(factory);
        var migrationRunner = new DatabaseMigrationRunner(factory, NullLogger<DatabaseMigrationRunner>.Instance);

        var config = new ClientConfigurationOptions
        {
            ClientId = "CL-HRIS2",
            ClientCode = "HRIS2-TEST",
            ClientName = "PT HRIS Time Engine",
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
                Email = "admin@hris2.local",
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
                [ClientModules.HrisTime] = true
            }
        };

        var clientContext = new ClientContext(Options.Create(config));
        var currentUser = new FakeCurrentUser();
        var audit = new DapperAuditService(currentUser, clientContext);
        var hasher = new BcryptPasswordHasher();
        var rosterEngine = new ShiftRosterEngine();
        var recalcService = new AttendanceRecalculationService(rosterEngine);
        var leaveLedger = new LeaveLedgerService(rosterEngine);
        var otCalc = new OvertimeCalculationService();
        var scopeService = new HrisScopeService(currentUser);
        var workflowService = new ApprovalWorkflowService(currentUser);

        var initializer = new DatabaseInitializer(
            uow, migrationRunner, Options.Create(config), hasher, recalcService, NullLogger<DatabaseInitializer>.Instance);

        await initializer.InitializeAsync();
        await initializer.InitializeAsync(); // Idempotency guard

        var timeHandlers = new HrisTimeHandlers(factory, uow, audit, scopeService, rosterEngine, recalcService, workflowService);
        var leaveOtHandlers = new HrisLeaveOvertimeHandlers(
            factory, uow, audit, scopeService, rosterEngine, leaveLedger, otCalc, recalcService, workflowService);

        return (conn, factory, uow, currentUser, rosterEngine, leaveLedger, otCalc, recalcService, timeHandlers, leaveOtHandlers);
    }

    [Fact]
    public async Task CrossMidnightShift_ShouldAttributeNextMorningPunchToPreviousWorkDate()
    {
        var (conn, _, uow, currentUser, rosterEngine, _, _, recalc, _, _) = await CreateHarnessAsync();
        await using var _ = conn;

        var empId = await conn.ExecuteScalarAsync<Guid>("SELECT Id FROM HrisEmployees WHERE EmployeeNumber = 'EMP-0003';");
        var nightShiftId = await conn.ExecuteScalarAsync<Guid>("SELECT Id FROM HrisShiftDefinitions WHERE Code = 'SHIFT-MALAM';");
        var workDate = new DateOnly(2026, 10, 5); // Monday

        // Force Monday as cross-midnight night shift (22:00 - 06:00 WIB)
        await conn.ExecuteAsync("""
            INSERT INTO HrisShiftRosterOverrides (Id, EmployeeId, WorkDate, DayType, ShiftDefinitionId, SourceType, Reason, CreatedAt, CreatedBy, IsDeleted)
            VALUES (@Id, @EmpId, @Date, 'Workday', @ShiftId, 'Manual', 'Test night shift', @Now, 'TEST', 0);
            """, new { Id = Guid.NewGuid(), EmpId = empId, Date = workDate, ShiftId = nightShiftId, Now = DateTime.UtcNow });

        // Force Tuesday as RestDay so checkout belongs cleanly to Monday
        await conn.ExecuteAsync("""
            INSERT INTO HrisShiftRosterOverrides (Id, EmployeeId, WorkDate, DayType, ShiftDefinitionId, SourceType, Reason, CreatedAt, CreatedBy, IsDeleted)
            VALUES (@Id, @EmpId, @Date, 'RestDay', NULL, 'Manual', 'Rest after night shift', @Now, 'TEST', 0);
            """, new { Id = Guid.NewGuid(), EmpId = empId, Date = workDate.AddDays(1), Now = DateTime.UtcNow });

        var inUtc = ShiftRosterEngine.LocalToUtc(workDate, "21:55", "Asia/Jakarta");
        var outUtc = ShiftRosterEngine.LocalToUtc(workDate.AddDays(1), "06:15", "Asia/Jakarta");

        var attributedOutDate = await rosterEngine.ResolveAnchorWorkDateForPunchAsync(conn, null, empId, outUtc, "Asia/Jakarta");
        Assert.Equal(workDate, attributedOutDate);

        // Insert raw logs & recalculate Monday
        await conn.ExecuteAsync("""
            INSERT INTO HrisAttendanceRawLogs (Id, ClientEventId, EmployeeId, Source, PunchTimeUtc, TimeZone, PunchDirection, IsMockLocationSuspected, IsOfflineSynced, IngestedAtUtc)
            VALUES
                (@Id1, 'CM-IN', @EmpId, 'DeviceBridge', @InUtc, 'Asia/Jakarta', 'In', 0, 0, @Now),
                (@Id2, 'CM-OUT', @EmpId, 'DeviceBridge', @OutUtc, 'Asia/Jakarta', 'Out', 0, 0, @Now);
            """, new { Id1 = Guid.NewGuid(), Id2 = Guid.NewGuid(), EmpId = empId, InUtc = inUtc, OutUtc = outUtc, Now = DateTime.UtcNow });

        await using var tx = await uow.BeginTransactionAsync();
        var summary = await recalc.RecalculateDayAsync(tx.Connection, tx.Transaction, empId, workDate, "Cross-midnight test", "TEST");
        await tx.CommitAsync();

        Assert.Equal("Present", summary.AttendanceStatus);
        Assert.Equal(inUtc, summary.ActualCheckInUtc);
        Assert.Equal(outUtc, summary.ActualCheckOutUtc);
        Assert.True(summary.WorkedMinutes >= 460);
    }

    [Fact]
    public async Task CyclicRoster_AndHolidayOverride_ShouldResolveCorrectly()
    {
        var (conn, _, _, currentUser, _, _, _, _, timeHandlers, _) = await CreateHarnessAsync();
        await using var _ = conn;

        var superId = await conn.ExecuteScalarAsync<Guid>("SELECT Id FROM AppUsers WHERE Username = 'superadmin';");
        currentUser.Set(superId, "superadmin", [Permissions.HrisTime.TimeView, Permissions.HrisTime.ManageShifts]);

        var empId = await conn.ExecuteScalarAsync<Guid>("SELECT Id FROM HrisEmployees WHERE EmployeeNumber = 'EMP-0003';");
        var plantSchedId = await conn.ExecuteScalarAsync<Guid>("SELECT Id FROM HrisWorkSchedules WHERE Code = 'PLANT-3SHIFT-8D';");

        // Assign offset 2 starting 2026-01-05 -> Day 0 should be SHIFT-SIANG
        await timeHandlers.HandleAsync(new AssignEmployeeScheduleCommand(empId, plantSchedId, 2, new DateOnly(2026, 1, 5), "Group B"));

        // Add holiday on 2026-01-06
        await timeHandlers.HandleAsync(new CreateHolidayCommand(new DateOnly(2026, 1, 6), "Plant Maintenance Holiday", "Company", null, null, false));

        var matrix = await timeHandlers.HandleAsync(new GetRosterMatrixQuery(new DateOnly(2026, 1, 5), new DateOnly(2026, 1, 12)));
        var budiRow = matrix.First(r => r.EmployeeNumber == "EMP-0003");
        Assert.Equal(8, budiRow.Days.Count);
        Assert.Equal("SHIFT-SIANG", budiRow.Days[0].ShiftCode);
        Assert.Equal("PublicHoliday", budiRow.Days[1].DayType);
        Assert.Equal("SHIFT-MALAM", budiRow.Days[2].ShiftCode);
        Assert.Equal("SHIFT-MALAM", budiRow.Days[3].ShiftCode);
        Assert.Equal("RestDay", budiRow.Days[4].DayType);
    }

    [Fact]
    public async Task HybridIngestion_ShouldDeduplicateMobileBatch_DetectGeofence_AndDebounceHardware()
    {
        var (conn, _, _, currentUser, _, _, _, _, timeHandlers, _) = await CreateHarnessAsync();
        await using var _ = conn;

        var budiUserId = await conn.ExecuteScalarAsync<Guid>("SELECT Id FROM AppUsers WHERE Username = 'budi.staff';");
        var superId = await conn.ExecuteScalarAsync<Guid>("SELECT Id FROM AppUsers WHERE Username = 'superadmin';");
        var locId = await conn.ExecuteScalarAsync<Guid>("SELECT Id FROM HrisWorkLocations WHERE Code = 'PLT-CKR';");

        // Mobile offline batch sync as budi.staff (far outside Cikarang geofence)
        currentUser.Set(budiUserId, "budi.staff", [Permissions.HrisTime.TimeView]);
        var t0 = DateTime.UtcNow.AddHours(-2);
        var batch = await timeHandlers.HandleAsync(new MobileBatchSyncCommand([
            new MobilePunchCommand("OFF-EVT-001", t0, "In", -6.200000m, 106.800000m, 10m, true, 0.85m, null, true, "Offline test"),
            new MobilePunchCommand("OFF-EVT-001", t0, "In", -6.200000m, 106.800000m, 10m, true, 0.85m, null, true, "Duplicate retry")
        ]));

        Assert.Equal("Accepted", batch[0].Status);
        Assert.False(batch[0].IsWithinGeofence);
        Assert.Contains("OUTSIDE_GEOFENCE", batch[0].AnomalyFlags);
        Assert.Contains("MOCK_GPS", batch[0].AnomalyFlags);
        Assert.Equal("DuplicateIgnored", batch[1].Status);

        // Hardware device registration + debounce check
        currentUser.Set(superId, "superadmin", [Permissions.HrisTime.ManageDevices]);
        var dev = await timeHandlers.HandleAsync(new CreateAttendanceDeviceCommand("ZK-TEST-99", "Gate Test", locId, "ZKTeco", 120));

        var devIngest = await timeHandlers.HandleAsync(new DeviceIngestCommand(dev.PlainTextApiKey, "ZK-TEST-99", [
            new DevicePunchItemDto("DEV-1", "1003", t0.AddHours(1), "Auto"),
            new DevicePunchItemDto("DEV-2", "1003", t0.AddHours(1).AddSeconds(30), "Auto") // within 120s debounce
        ]));

        Assert.Equal("Accepted", devIngest[0].Status);
        Assert.Equal("Debounced", devIngest[1].Status);
    }

    [Fact]
    public async Task PayrollLock_ShouldKeepSummaryImmutable_AndRecordDeltaAdjustment()
    {
        var (conn, _, _, currentUser, _, _, _, _, timeHandlers, _) = await CreateHarnessAsync();
        await using var _ = conn;

        var superId = await conn.ExecuteScalarAsync<Guid>("SELECT Id FROM AppUsers WHERE Username = 'superadmin';");
        currentUser.Set(superId, "superadmin", [Permissions.HrisTime.TimeView, Permissions.HrisTime.ManageAttendance, Permissions.HrisTime.LockAttendance]);

        var empId = await conn.ExecuteScalarAsync<Guid>("SELECT Id FROM HrisEmployees WHERE EmployeeNumber = 'EMP-0001';");
        var testDate = new DateOnly(2026, 9, 7); // Monday

        // Initially absent -> recalc & lock
        await timeHandlers.HandleAsync(new RecalculateAttendanceCommand(testDate, testDate, empId, "Initial"));
        var lockedCount = await timeHandlers.HandleAsync(new LockAttendancePeriodCommand(testDate, testDate, empId));
        Assert.Equal(1, lockedCount);

        // Add punches retroactively and recalculate
        var inUtc = ShiftRosterEngine.LocalToUtc(testDate, "08:20", "Asia/Jakarta");
        var outUtc = ShiftRosterEngine.LocalToUtc(testDate, "17:40", "Asia/Jakarta");
        await conn.ExecuteAsync("""
            INSERT INTO HrisAttendanceRawLogs (Id, ClientEventId, EmployeeId, Source, PunchTimeUtc, TimeZone, PunchDirection, IsMockLocationSuspected, IsOfflineSynced, IngestedAtUtc)
            VALUES
                (@Id1, 'LOCK-IN', @EmpId, 'AdminManual', @InUtc, 'Asia/Jakarta', 'In', 0, 0, @Now),
                (@Id2, 'LOCK-OUT', @EmpId, 'AdminManual', @OutUtc, 'Asia/Jakarta', 'Out', 0, 0, @Now);
            """, new { Id1 = Guid.NewGuid(), Id2 = Guid.NewGuid(), EmpId = empId, InUtc = inUtc, OutUtc = outUtc, Now = DateTime.UtcNow });

        await timeHandlers.HandleAsync(new RecalculateAttendanceCommand(testDate, testDate, empId, "Approved late correction"));

        var inspector = await timeHandlers.HandleAsync(new GetDailyInspectorQuery(empId, testDate));
        Assert.True(inspector.Summary!.IsLockedForPayroll);
        Assert.Equal("Absent", inspector.Summary.AttendanceStatus); // Locked row remained immutable
        Assert.Single(inspector.Deltas);
        Assert.Equal("Absent", inspector.Deltas[0].PreviousStatus);
        Assert.Equal("Present", inspector.Deltas[0].NewStatus);
        Assert.True(inspector.Deltas[0].DeltaWorkedMinutes > 400);
    }

    [Fact]
    public async Task LeaveLedger_ShouldEnforceIdempotentAccrual_AutoDelegateOnApprove_AndReverseOnVoid()
    {
        var (conn, _, _, currentUser, _, _, _, _, _, leaveOtHandlers) = await CreateHarnessAsync();
        await using var _ = conn;

        var superId = await conn.ExecuteScalarAsync<Guid>("SELECT Id FROM AppUsers WHERE Username = 'superadmin';");
        var mgrUserId = await conn.ExecuteScalarAsync<Guid>("SELECT Id FROM AppUsers WHERE Username = 'ops.admin';");
        var mgrEmpId = await conn.ExecuteScalarAsync<Guid>("SELECT Id FROM HrisEmployees WHERE EmployeeNumber = 'EMP-0002';");
        var budiEmpId = await conn.ExecuteScalarAsync<Guid>("SELECT Id FROM HrisEmployees WHERE EmployeeNumber = 'EMP-0003';");
        var annualId = await conn.ExecuteScalarAsync<Guid>("SELECT Id FROM HrisLeaveTypes WHERE Code = 'ANNUAL';");

        // Run accrual twice -> second run posts 0
        currentUser.Set(superId, "superadmin", [Permissions.HrisTime.LeaveManagePolicies, Permissions.HrisTime.LeaveAdjustBalance, Permissions.HrisTime.LeaveView, Permissions.HrisTime.LeaveRequest, Permissions.Approvals.Act]);
        var firstAccrual = await leaveOtHandlers.HandleAsync(new RunLeaveAccrualCommand(2027, 2));
        var secondAccrual = await leaveOtHandlers.HandleAsync(new RunLeaveAccrualCommand(2027, 2));
        Assert.True(firstAccrual > 0);
        Assert.Equal(0, secondAccrual);

        var balBefore = (await leaveOtHandlers.HandleAsync(new GetLeaveBalancesQuery(mgrEmpId)))
            .First(b => b.LeaveTypeCode == "ANNUAL").AvailableBalance;

        // Manager submits 2-day leave with delegate = Budi
        currentUser.Set(mgrUserId, "ops.admin", [Permissions.HrisTime.LeaveView, Permissions.HrisTime.LeaveRequest]);
        var leaveReq = await leaveOtHandlers.HandleAsync(new CreateLeaveRequestCommand(
            mgrEmpId, annualId, new DateOnly(2027, 2, 8), new DateOnly(2027, 2, 9), false, null, "Family leave", null, budiEmpId, true));
        Assert.Equal(2m, leaveReq.TotalDays);
        Assert.Equal(ApprovalStatus.Pending, leaveReq.ApprovalStatus);

        // SuperAdmin approves -> ledger debited & delegation auto-created
        currentUser.Set(superId, "superadmin", [Permissions.HrisTime.LeaveView, Permissions.HrisTime.LeaveAdjustBalance, Permissions.Approvals.Act]);
        var approved = await leaveOtHandlers.HandleAsync(new ActOnLeaveRequestCommand(leaveReq.Id, "Approve", "Approved by director"));
        Assert.Equal(ApprovalStatus.Approved, approved.ApprovalStatus);

        var balAfterApprove = (await leaveOtHandlers.HandleAsync(new GetLeaveBalancesQuery(mgrEmpId)))
            .First(b => b.LeaveTypeCode == "ANNUAL").AvailableBalance;
        Assert.Equal(balBefore - 2m, balAfterApprove);

        var activeDelegation = await conn.ExecuteScalarAsync<int>(
            "SELECT COUNT(1) FROM HrisApprovalDelegations WHERE DelegatorUserId = @MgrId AND IsActive = 1 AND IsDeleted = 0;",
            new { MgrId = mgrUserId });
        Assert.Equal(1, activeDelegation);

        // Void -> ledger ReversalCredit restores balance & delegation revoked
        await leaveOtHandlers.HandleAsync(new VoidLeaveRequestCommand(leaveReq.Id, "Cancelled travel"));
        var balAfterVoid = (await leaveOtHandlers.HandleAsync(new GetLeaveBalancesQuery(mgrEmpId)))
            .First(b => b.LeaveTypeCode == "ANNUAL").AvailableBalance;
        Assert.Equal(balBefore, balAfterVoid);

        var activeDelegationAfterVoid = await conn.ExecuteScalarAsync<int>(
            "SELECT COUNT(1) FROM HrisApprovalDelegations WHERE DelegatorUserId = @MgrId AND IsActive = 1 AND IsDeleted = 0;",
            new { MgrId = mgrUserId });
        Assert.Equal(0, activeDelegationAfterVoid);
    }

    [Fact]
    public async Task OvertimeEngine_ShouldCalculatePP35Tiers_MealFlag_CapWarning_AndToilCredit()
    {
        var (conn, _, _, currentUser, _, _, otCalc, _, _, leaveOtHandlers) = await CreateHarnessAsync();
        await using var _ = conn;

        var policy5 = new HrisOvertimePolicy
        {
            CalculationMode = "PP35_2021_Tiered",
            TierRulesJson = OvertimeCalculationService.DefaultFiveDayRulesJson,
            DailyCapHours = 4m,
            WeeklyCapHours = 18m,
            MealAllowanceThresholdHours = 4m,
            MinOvertimeMinutes = 30,
            RoundingMinutes = 15,
            AllowToilConversion = true,
            ToilConversionRatio = 1.0m,
            ToilExpiryDays = 90
        };
        var policy6 = new HrisOvertimePolicy
        {
            CalculationMode = "PP35_2021_Tiered",
            TierRulesJson = OvertimeCalculationService.DefaultSixDayRulesJson,
            DailyCapHours = 4m,
            WeeklyCapHours = 18m,
            MealAllowanceThresholdHours = 4m,
            MinOvertimeMinutes = 30,
            RoundingMinutes = 15
        };

        // 5-day workday, 5h -> 1*1.5 + 4*2.0 = 9.5, Meal eligible, Cap warning (>4h/day)
        var wd5 = otCalc.Calculate(policy5, "Workday", 300, 0m, "CashPayroll");
        Assert.Equal(9.5m, wd5.IndexUnits);
        Assert.True(wd5.MealAllowanceEligible);
        Assert.True(wd5.ExceedsCap);

        // 5-day holiday, 10h -> 8*2.0 + 1*3.0 + 1*4.0 = 23.0
        var hol5 = otCalc.Calculate(policy5, "PublicHoliday", 600, 0m, "CashPayroll");
        Assert.Equal(23.0m, hol5.IndexUnits);
        Assert.False(hol5.ExceedsCap);

        // 6-day holiday, 9h -> 7*2.0 + 1*3.0 + 1*4.0 = 21.0
        var hol6 = otCalc.Calculate(policy6, "PublicHoliday", 540, 0m, "CashPayroll");
        Assert.Equal(21.0m, hol6.IndexUnits);

        // TOIL conversion via full approval flow credits TOIL ledger
        var superId = await conn.ExecuteScalarAsync<Guid>("SELECT Id FROM AppUsers WHERE Username = 'superadmin';");
        var mgrEmpId = await conn.ExecuteScalarAsync<Guid>("SELECT Id FROM HrisEmployees WHERE EmployeeNumber = 'EMP-0002';");
        var otPolId = await conn.ExecuteScalarAsync<Guid>("SELECT Id FROM HrisOvertimePolicies WHERE Code = 'PP35_5DAY';");

        currentUser.Set(superId, "superadmin", [Permissions.HrisTime.OvertimeRequest, Permissions.HrisTime.OvertimeView, Permissions.HrisTime.LeaveView, Permissions.Approvals.Act]);
        var d = new DateOnly(2026, 11, 2);
        var spl = await leaveOtHandlers.HandleAsync(new CreateOvertimeRequestCommand(
            mgrEmpId, otPolId, d,
            ShiftRosterEngine.LocalToUtc(d, "17:30", "Asia/Jakarta"),
            ShiftRosterEngine.LocalToUtc(d, "21:30", "Asia/Jakarta"),
            "ToilConversion", "Release deployment", true));
        Assert.Equal(4.0m, spl.ToilHoursCredited);
        Assert.True(spl.MealAllowanceEligible);

        await leaveOtHandlers.HandleAsync(new ActOnOvertimeRequestCommand(spl.Id, "Approve", "Approved"));
        var toilBal = (await leaveOtHandlers.HandleAsync(new GetLeaveBalancesQuery(mgrEmpId)))
            .FirstOrDefault(b => b.LeaveTypeCode == "TOIL");
        Assert.NotNull(toilBal);
        Assert.Equal(0.5m, toilBal!.AvailableBalance); // 4h / 8h = 0.5 day
    }

    private sealed class FakeCurrentUser : ICurrentUserService
    {
        private HashSet<string> _perms = new(StringComparer.OrdinalIgnoreCase);
        public Guid? UserId { get; private set; }
        public string? Username { get; private set; }
        public string? Email => $"{Username}@hris2.local";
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
