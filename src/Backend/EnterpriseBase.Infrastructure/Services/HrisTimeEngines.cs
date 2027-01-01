using System.Data;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Dapper;
using EnterpriseBase.Domain.Entities;
using EnterpriseBase.Domain.Exceptions;

namespace EnterpriseBase.Infrastructure.Services;

public sealed record ResolvedShiftContext(
    DateOnly WorkDate,
    string DayType, // Workday | ShortWorkday | RestDay | PublicHoliday
    string? HolidayName,
    bool IsOverride,
    Guid? WorkScheduleId,
    string? ScheduleCode,
    int CycleOffsetDays,
    Guid? OvertimePolicyId,
    HrisShiftDefinition? Shift,
    string TimeZone,
    DateTime? PlannedStartUtc,
    DateTime? PlannedEndUtc,
    DateTime? CheckInWindowStartUtc,
    DateTime? CheckOutWindowEndUtc);

public sealed record OvertimeCalculationResult(
    int RoundedMinutes,
    decimal IndexUnits,
    bool MealAllowanceEligible,
    decimal ToilHours,
    bool ExceedsCap,
    string? CapWarning);

/// <summary>
/// Resolves cyclic schedules (5-day, 6-day, 3-shift 4-group), holidays, daily overrides,
/// and cross-midnight UTC anchor windows.
/// </summary>
public sealed class ShiftRosterEngine
{
    public static TimeZoneInfo ResolveTimeZone(string? tzId)
    {
        if (string.IsNullOrWhiteSpace(tzId))
            tzId = "Asia/Jakarta";

        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(tzId);
        }
        catch
        {
            return tzId switch
            {
                "Asia/Jakarta" => TimeZoneInfo.CreateCustomTimeZone("WIB", TimeSpan.FromHours(7), "WIB", "WIB"),
                "Asia/Makassar" => TimeZoneInfo.CreateCustomTimeZone("WITA", TimeSpan.FromHours(8), "WITA", "WITA"),
                "Asia/Jayapura" => TimeZoneInfo.CreateCustomTimeZone("WIT", TimeSpan.FromHours(9), "WIT", "WIT"),
                _ => TimeZoneInfo.Utc
            };
        }
    }

    public static DateTime LocalToUtc(DateOnly date, string hhmm, string timeZoneId)
    {
        var parts = hhmm.Split(':');
        var hour = int.Parse(parts[0], CultureInfo.InvariantCulture);
        var minute = parts.Length > 1 ? int.Parse(parts[1], CultureInfo.InvariantCulture) : 0;
        var local = new DateTime(date.Year, date.Month, date.Day, hour, minute, 0, DateTimeKind.Unspecified);
        return TimeZoneInfo.ConvertTimeToUtc(local, ResolveTimeZone(timeZoneId));
    }

    public static (DateTime StartUtc, DateTime EndUtc, DateTime InWinStartUtc, DateTime OutWinEndUtc)
        ComputeShiftWindowUtc(DateOnly anchorDate, HrisShiftDefinition shift, string timeZoneId)
    {
        var startUtc = LocalToUtc(anchorDate, shift.StartTime, timeZoneId);
        var endDate = shift.IsCrossMidnight || string.CompareOrdinal(shift.EndTime, shift.StartTime) <= 0
            ? anchorDate.AddDays(1)
            : anchorDate;
        var endUtc = LocalToUtc(endDate, shift.EndTime, timeZoneId);

        var inWinStart = startUtc.AddMinutes(-Math.Max(30, shift.CheckInWindowBeforeMinutes));
        var outWinEnd = endUtc.AddMinutes(Math.Max(60, shift.CheckOutWindowAfterMinutes));
        return (startUtc, endUtc, inWinStart, outWinEnd);
    }

    public async Task<ResolvedShiftContext> ResolveForEmployeeDateAsync(
        IDbConnection conn,
        IDbTransaction? tx,
        Guid employeeId,
        DateOnly workDate,
        CancellationToken ct = default)
    {
        var empMeta = await conn.QueryFirstOrDefaultAsync<(Guid? LegalEntityId, Guid? WorkLocationId, string? TimeZone)>(
            new CommandDefinition("""
                SELECT a.LegalEntityId, a.WorkLocationId, wl.TimeZone
                FROM HrisEmployeeAssignments a
                INNER JOIN HrisWorkLocations wl ON wl.Id = a.WorkLocationId
                WHERE a.EmployeeId = @EmpId AND a.EffectiveTo IS NULL AND a.IsDeleted = 0;
                """, new { EmpId = employeeId }, tx, cancellationToken: ct));

        var tz = string.IsNullOrWhiteSpace(empMeta.TimeZone) ? "Asia/Jakarta" : empMeta.TimeZone;

        // Priority 1: Daily Override / Shift Swap
        var ov = await conn.QueryFirstOrDefaultAsync<HrisShiftRosterOverride>(new CommandDefinition(
            "SELECT * FROM HrisShiftRosterOverrides WHERE EmployeeId = @EmpId AND WorkDate = @Date AND IsDeleted = 0;",
            new { EmpId = employeeId, Date = workDate }, tx, cancellationToken: ct));

        // Priority 2: Holiday matching legal entity / location (or global)
        var holiday = await conn.QueryFirstOrDefaultAsync<HrisHoliday>(new CommandDefinition("""
            SELECT * FROM HrisHolidays
            WHERE HolidayDate = @Date AND IsDeleted = 0
              AND (LegalEntityId IS NULL OR LegalEntityId = @LeId)
              AND (WorkLocationId IS NULL OR WorkLocationId = @LocId)
            ORDER BY CASE WHEN WorkLocationId IS NOT NULL THEN 0 WHEN LegalEntityId IS NOT NULL THEN 1 ELSE 2 END;
            """,
            new { Date = workDate, LeId = empMeta.LegalEntityId, LocId = empMeta.WorkLocationId }, tx, cancellationToken: ct));

        // Effective schedule assignment
        var empSched = await conn.QueryFirstOrDefaultAsync<HrisEmployeeSchedule>(new CommandDefinition("""
            SELECT * FROM HrisEmployeeSchedules
            WHERE EmployeeId = @EmpId AND IsDeleted = 0
              AND EffectiveFrom <= @Date
              AND (EffectiveTo IS NULL OR EffectiveTo >= @Date)
            ORDER BY EffectiveFrom DESC;
            """, new { EmpId = employeeId, Date = workDate }, tx, cancellationToken: ct));

        HrisWorkSchedule? schedule = null;
        if (empSched is not null)
        {
            schedule = await conn.QueryFirstOrDefaultAsync<HrisWorkSchedule>(new CommandDefinition(
                "SELECT * FROM HrisWorkSchedules WHERE Id = @Id AND IsDeleted = 0;",
                new { Id = empSched.WorkScheduleId }, tx, cancellationToken: ct));
        }

        string dayType = "Workday";
        Guid? shiftId = null;
        bool isOverride = false;

        if (ov is not null)
        {
            dayType = ov.DayType;
            shiftId = ov.ShiftDefinitionId;
            isOverride = true;
        }
        else if (holiday is not null)
        {
            dayType = "PublicHoliday";
            shiftId = null;
        }
        else if (schedule is not null && schedule.CycleLengthDays > 0)
        {
            var rawOffset = (workDate.DayNumber - schedule.ReferenceAnchorDate.DayNumber) + (empSched?.CycleOffsetDays ?? 0);
            var cycleIdx = ((rawOffset % schedule.CycleLengthDays) + schedule.CycleLengthDays) % schedule.CycleLengthDays;

            var dayRule = await conn.QueryFirstOrDefaultAsync<HrisWorkScheduleDay>(new CommandDefinition(
                "SELECT * FROM HrisWorkScheduleDays WHERE WorkScheduleId = @SchedId AND DayIndex = @Idx;",
                new { SchedId = schedule.Id, Idx = cycleIdx }, tx, cancellationToken: ct));

            if (dayRule is not null)
            {
                dayType = dayRule.DayType;
                shiftId = dayRule.ShiftDefinitionId;
            }
        }
        else
        {
            // Fallback if employee has no schedule assigned yet: Mon-Fri Workday
            dayType = workDate.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday ? "RestDay" : "Workday";
        }

        HrisShiftDefinition? shift = null;
        if (shiftId.HasValue)
        {
            shift = await conn.QueryFirstOrDefaultAsync<HrisShiftDefinition>(new CommandDefinition(
                "SELECT * FROM HrisShiftDefinitions WHERE Id = @Id AND IsDeleted = 0;",
                new { Id = shiftId.Value }, tx, cancellationToken: ct));
        }

        DateTime? plannedStart = null, plannedEnd = null, inWin = null, outWin = null;
        if (shift is not null && dayType is "Workday" or "ShortWorkday")
        {
            (plannedStart, plannedEnd, inWin, outWin) = ComputeShiftWindowUtc(workDate, shift, tz);
        }

        return new ResolvedShiftContext(
            workDate, dayType, holiday?.Name, isOverride,
            schedule?.Id, schedule?.Code, empSched?.CycleOffsetDays ?? 0, schedule?.OvertimePolicyId,
            shift, tz, plannedStart, plannedEnd, inWin, outWin);
    }

    public async Task<DateOnly> ResolveAnchorWorkDateForPunchAsync(
        IDbConnection conn,
        IDbTransaction? tx,
        Guid employeeId,
        DateTime punchTimeUtc,
        string timeZoneId,
        CancellationToken ct = default)
    {
        var localPunch = TimeZoneInfo.ConvertTimeFromUtc(
            DateTime.SpecifyKind(punchTimeUtc, DateTimeKind.Utc), ResolveTimeZone(timeZoneId));
        var calendarDate = DateOnly.FromDateTime(localPunch);

        // Check previous day first for cross-midnight shift checkout attribution!
        var prevCtx = await ResolveForEmployeeDateAsync(conn, tx, employeeId, calendarDate.AddDays(-1), ct);
        if (prevCtx.Shift is not null &&
            (prevCtx.Shift.IsCrossMidnight || string.CompareOrdinal(prevCtx.Shift.EndTime, prevCtx.Shift.StartTime) <= 0) &&
            prevCtx.CheckInWindowStartUtc.HasValue && prevCtx.CheckOutWindowEndUtc.HasValue &&
            punchTimeUtc >= prevCtx.CheckInWindowStartUtc.Value && punchTimeUtc <= prevCtx.CheckOutWindowEndUtc.Value)
        {
            // Only attribute to previous cross-midnight shift if current day's shift hasn't started within its own closer window
            var currCtx = await ResolveForEmployeeDateAsync(conn, tx, employeeId, calendarDate, ct);
            if (currCtx.PlannedStartUtc is null)
                return calendarDate.AddDays(-1);

            var distPrevEnd = Math.Abs((punchTimeUtc - prevCtx.PlannedEndUtc!.Value).TotalMinutes);
            var distCurrStart = Math.Abs((punchTimeUtc - currCtx.PlannedStartUtc.Value).TotalMinutes);
            if (distPrevEnd <= distCurrStart)
                return calendarDate.AddDays(-1);
        }

        return calendarDate;
    }
}

/// <summary>
/// Geofence Haversine math, device API key hashing, and idempotent punch ingestion.
/// </summary>
public sealed class AttendanceIngestionHelper
{
    public static string GenerateDeviceApiKey()
    {
        var raw = Convert.ToBase64String(RandomNumberGenerator.GetBytes(24))
            .Replace('+', '-').Replace('/', '_').TrimEnd('=');
        return $"ebdev_{raw}";
    }

    public static string HashApiKey(string plainKey)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(plainKey.Trim()));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    public static decimal ComputeHaversineMeters(decimal lat1, decimal lon1, decimal lat2, decimal lon2)
    {
        const double EarthRadiusMeters = 6_371_000.0;
        var dLat = ToRad((double)(lat2 - lat1));
        var dLon = ToRad((double)(lon2 - lon1));
        var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                Math.Cos(ToRad((double)lat1)) * Math.Cos(ToRad((double)lat2)) *
                Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        var c = 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
        return (decimal)Math.Round(EarthRadiusMeters * c, 2);
    }

    private static double ToRad(double deg) => deg * (Math.PI / 180.0);
}

/// <summary>
/// Data-driven PP 35/2021 & Custom Flat Overtime Calculation Engine.
/// Supports 5-day (8h/day), 6-day (7h/day), short-workday holidays, 4h/18h caps, meal allowance, and TOIL.
/// </summary>
public sealed class OvertimeCalculationService
{
    public static readonly string DefaultFiveDayRulesJson = JsonSerializer.Serialize(new OvertimeTierConfig
    {
        Workday = [new(1, 1.5m), new(99, 2.0m)],
        RestOrHoliday = [new(8, 2.0m), new(9, 3.0m), new(12, 4.0m)],
        ShortWorkdayHoliday = [new(5, 2.0m), new(6, 3.0m), new(9, 4.0m)],
        FlatMultiplier = 1.5m
    });

    public static readonly string DefaultSixDayRulesJson = JsonSerializer.Serialize(new OvertimeTierConfig
    {
        Workday = [new(1, 1.5m), new(99, 2.0m)],
        RestOrHoliday = [new(7, 2.0m), new(8, 3.0m), new(11, 4.0m)],
        ShortWorkdayHoliday = [new(5, 2.0m), new(6, 3.0m), new(9, 4.0m)],
        FlatMultiplier = 1.5m
    });

    public OvertimeCalculationResult Calculate(
        HrisOvertimePolicy policy,
        string dayType,
        int rawMinutes,
        decimal existingWeeklyWorkdayHours,
        string compensationMode)
    {
        if (rawMinutes < policy.MinOvertimeMinutes)
            return new OvertimeCalculationResult(0, 0m, false, 0m, false, null);

        var rounding = Math.Max(1, policy.RoundingMinutes);
        var roundedMinutes = (rawMinutes / rounding) * rounding;
        var hours = roundedMinutes / 60.0m;

        var config = ParseConfig(policy.TierRulesJson);
        decimal indexUnits;

        if (policy.CalculationMode.Equals("CustomFlat", StringComparison.OrdinalIgnoreCase))
        {
            indexUnits = Math.Round(hours * config.FlatMultiplier, 2);
        }
        else
        {
            var tiers = dayType switch
            {
                "Workday" => config.Workday,
                "ShortWorkday" => config.ShortWorkdayHoliday,
                _ => config.RestOrHoliday // RestDay | PublicHoliday
            };
            indexUnits = ComputeTieredIndex(hours, tiers);
        }

        var mealEligible = hours >= policy.MealAllowanceThresholdHours;
        var toilHours = compensationMode.Equals("ToilConversion", StringComparison.OrdinalIgnoreCase) && policy.AllowToilConversion
            ? Math.Round(hours * policy.ToilConversionRatio, 2)
            : 0m;

        var warnings = new List<string>();
        if (dayType == "Workday")
        {
            if (hours > policy.DailyCapHours)
                warnings.Add($"Exceeds PP 35/2021 daily limit ({policy.DailyCapHours}h/day).");
            if (existingWeeklyWorkdayHours + hours > policy.WeeklyCapHours)
                warnings.Add($"Exceeds PP 35/2021 weekly limit ({policy.WeeklyCapHours}h/week).");
        }

        return new OvertimeCalculationResult(
            roundedMinutes,
            indexUnits,
            mealEligible,
            toilHours,
            warnings.Count > 0,
            warnings.Count > 0 ? string.Join(" ", warnings) : null);
    }

    private static decimal ComputeTieredIndex(decimal totalHours, List<OvertimeTierBracket> tiers)
    {
        if (tiers.Count == 0 || totalHours <= 0)
            return 0m;

        decimal remaining = totalHours;
        decimal prevUpper = 0m;
        decimal total = 0m;

        foreach (var bracket in tiers.OrderBy(t => t.UpToHour))
        {
            if (remaining <= 0) break;
            var span = Math.Max(0m, bracket.UpToHour - prevUpper);
            var take = Math.Min(remaining, span);
            total += take * bracket.Multiplier;
            remaining -= take;
            prevUpper = bracket.UpToHour;
        }

        if (remaining > 0)
        {
            var lastMult = tiers.OrderBy(t => t.UpToHour).Last().Multiplier;
            total += remaining * lastMult;
        }

        return Math.Round(total, 2);
    }

    private static OvertimeTierConfig ParseConfig(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<OvertimeTierConfig>(json) ?? new OvertimeTierConfig();
        }
        catch
        {
            return new OvertimeTierConfig();
        }
    }

    public sealed class OvertimeTierConfig
    {
        public List<OvertimeTierBracket> Workday { get; set; } = [new(1, 1.5m), new(99, 2.0m)];
        public List<OvertimeTierBracket> RestOrHoliday { get; set; } = [new(8, 2.0m), new(9, 3.0m), new(12, 4.0m)];
        public List<OvertimeTierBracket> ShortWorkdayHoliday { get; set; } = [new(5, 2.0m), new(6, 3.0m), new(9, 4.0m)];
        public decimal FlatMultiplier { get; set; } = 1.5m;
    }

    public sealed record OvertimeTierBracket(decimal UpToHour, decimal Multiplier);
}

/// <summary>
/// Double-Entry Immutable Leave & TOIL Ledger Engine.
/// </summary>
public sealed class LeaveLedgerService(ShiftRosterEngine rosterEngine)
{
    public async Task<decimal> GetAvailableBalanceAsync(
        IDbConnection conn,
        IDbTransaction? tx,
        Guid employeeId,
        Guid leaveTypeId,
        CancellationToken ct = default)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var ledgerSum = await conn.ExecuteScalarAsync<decimal?>(new CommandDefinition("""
            SELECT SUM(DaysDelta)
            FROM HrisLeaveLedgerEntries
            WHERE EmployeeId = @EmpId
              AND LeaveTypeId = @TypeId
              AND (ExpiryDate IS NULL OR ExpiryDate >= @Today OR DaysDelta < 0);
            """, new { EmpId = employeeId, TypeId = leaveTypeId, Today = today }, tx, cancellationToken: ct)) ?? 0m;

        var pending = await conn.ExecuteScalarAsync<decimal?>(new CommandDefinition("""
            SELECT SUM(TotalDays)
            FROM HrisLeaveRequests
            WHERE EmployeeId = @EmpId
              AND LeaveTypeId = @TypeId
              AND ApprovalStatus = @PendingStatus
              AND IsDeleted = 0;
            """, new { EmpId = employeeId, TypeId = leaveTypeId, PendingStatus = (int)ApprovalStatus.Pending }, tx, cancellationToken: ct)) ?? 0m;

        return Math.Round(ledgerSum - pending, 2);
    }

    public async Task<decimal> CalculateLeaveDaysAsync(
        IDbConnection conn,
        IDbTransaction? tx,
        Guid employeeId,
        HrisLeaveType leaveType,
        DateOnly startDate,
        DateOnly endDate,
        bool isHalfDay,
        CancellationToken ct = default)
    {
        if (endDate < startDate)
            throw new ValidationException("EndDate cannot be earlier than StartDate.");

        if (isHalfDay)
        {
            if (!leaveType.AllowHalfDay)
                throw new ValidationException($"Half-day leave is not enabled for '{leaveType.Name}'.");
            if (startDate != endDate)
                throw new ValidationException("Half-day leave must be on a single date.");
            return 0.5m;
        }

        decimal total = 0m;
        for (var d = startDate; d <= endDate; d = d.AddDays(1))
        {
            if (leaveType.IncludeRestDaysInCount)
            {
                total += 1m;
                continue;
            }

            var ctx = await rosterEngine.ResolveForEmployeeDateAsync(conn, tx, employeeId, d, ct);
            if (ctx.DayType is "Workday" or "ShortWorkday")
                total += 1m;
        }

        return total;
    }

    public async Task PostEntryAsync(
        IDbConnection conn,
        IDbTransaction tx,
        Guid employeeId,
        Guid leaveTypeId,
        string transactionType,
        decimal daysDelta,
        DateOnly effectiveDate,
        DateOnly? expiryDate,
        string referenceKey,
        string? referenceEntity,
        Guid? referenceId,
        string? notes,
        string actor,
        CancellationToken ct = default)
    {
        var exists = await conn.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM HrisLeaveLedgerEntries WHERE ReferenceKey = @Key;",
            new { Key = referenceKey }, tx, cancellationToken: ct));
        if (exists > 0)
            return; // Idempotent guard

        await conn.ExecuteAsync(new CommandDefinition("""
            INSERT INTO HrisLeaveLedgerEntries
                (Id, EmployeeId, LeaveTypeId, TransactionType, DaysDelta, EffectiveDate, ExpiryDate,
                 ReferenceKey, ReferenceEntity, ReferenceId, Notes, CreatedAtUtc, CreatedBy)
            VALUES
                (@Id, @EmployeeId, @LeaveTypeId, @TransactionType, @DaysDelta, @EffectiveDate, @ExpiryDate,
                 @ReferenceKey, @ReferenceEntity, @ReferenceId, @Notes, @Now, @CreatedBy);
            """,
            new
            {
                Id = Guid.NewGuid(),
                EmployeeId = employeeId,
                LeaveTypeId = leaveTypeId,
                TransactionType = transactionType,
                DaysDelta = daysDelta,
                EffectiveDate = effectiveDate,
                ExpiryDate = expiryDate,
                ReferenceKey = referenceKey,
                ReferenceEntity = referenceEntity,
                ReferenceId = referenceId,
                Notes = notes,
                Now = DateTime.UtcNow,
                CreatedBy = actor
            }, tx, cancellationToken: ct));
    }

    public async Task<int> RunMonthlyAccrualAsync(
        IDbConnection conn,
        IDbTransaction tx,
        int year,
        int month,
        string actor,
        CancellationToken ct = default)
    {
        var effDate = new DateOnly(year, month, 1);
        var policies = (await conn.QueryAsync<HrisLeavePolicy>(new CommandDefinition(
            "SELECT * FROM HrisLeavePolicies WHERE IsDefault = 1 AND IsActive = 1 AND IsDeleted = 0;",
            transaction: tx, cancellationToken: ct))).ToList();

        var employees = (await conn.QueryAsync<HrisEmployee>(new CommandDefinition(
            "SELECT * FROM HrisEmployees WHERE IsDeleted = 0 AND EmploymentStatus IN ('Active', 'Probation');",
            transaction: tx, cancellationToken: ct))).ToList();

        int posted = 0;
        foreach (var policy in policies)
        {
            if (policy.AccrualMethod.Equals("None", StringComparison.OrdinalIgnoreCase))
                continue;

            decimal amount = 0m;
            string txType;
            string refKeyPrefix;

            if (policy.AccrualMethod.Equals("MonthlyProrata", StringComparison.OrdinalIgnoreCase))
            {
                amount = Math.Round(policy.EntitlementDaysPerYear / 12m, 2);
                txType = "MonthlyAccrual";
                refKeyPrefix = $"ACCRUAL:{year:D4}-{month:D2}";
            }
            else if (policy.AccrualMethod.Equals("AnnualLumpSum", StringComparison.OrdinalIgnoreCase) && month == 1)
            {
                amount = policy.EntitlementDaysPerYear;
                txType = "AnnualGrant";
                refKeyPrefix = $"ANNUAL:{year:D4}";
            }
            else
            {
                continue;
            }

            if (amount <= 0) continue;

            foreach (var emp in employees)
            {
                var tenureMonths = ((year - emp.JoinDate.Year) * 12) + (month - emp.JoinDate.Month);
                if (tenureMonths < policy.MinTenureMonths)
                    continue;

                var refKey = $"{refKeyPrefix}:{emp.Id:N}:{policy.LeaveTypeId:N}";
                var exists = await conn.ExecuteScalarAsync<int>(new CommandDefinition(
                    "SELECT COUNT(1) FROM HrisLeaveLedgerEntries WHERE ReferenceKey = @Key;",
                    new { Key = refKey }, tx, cancellationToken: ct));
                if (exists > 0) continue;

                var expiry = policy.CarryOverExpiryMonths > 0
                    ? new DateOnly(year + 1, policy.CarryOverExpiryMonths, 1).AddDays(-1)
                    : (DateOnly?)null;

                await PostEntryAsync(conn, tx, emp.Id, policy.LeaveTypeId, txType, amount, effDate, expiry,
                    refKey, nameof(HrisLeavePolicy), policy.Id, $"Scheduled {txType} ({year}-{month:D2})", actor, ct);
                posted++;
            }
        }

        return posted;
    }
}

/// <summary>
/// Deterministic attendance recalculation engine with cross-midnight windowing,
/// anomaly detection, leave/OT overlay, and payroll-lock delta adjustments.
/// </summary>
public sealed class AttendanceRecalculationService(ShiftRosterEngine rosterEngine)
{
    public async Task<HrisAttendanceDailySummary> RecalculateDayAsync(
        IDbConnection conn,
        IDbTransaction tx,
        Guid employeeId,
        DateOnly workDate,
        string reason,
        string actor,
        CancellationToken ct = default)
    {
        var shiftCtx = await rosterEngine.ResolveForEmployeeDateAsync(conn, tx, employeeId, workDate, ct);

        // Fetch candidate raw logs covering a generous buffer around the anchor date
        DateTime searchStartUtc;
        DateTime searchEndUtc;
        if (shiftCtx.CheckInWindowStartUtc.HasValue && shiftCtx.CheckOutWindowEndUtc.HasValue)
        {
            searchStartUtc = shiftCtx.CheckInWindowStartUtc.Value;
            searchEndUtc = shiftCtx.CheckOutWindowEndUtc.Value;
        }
        else
        {
            searchStartUtc = ShiftRosterEngine.LocalToUtc(workDate, "00:00", shiftCtx.TimeZone);
            searchEndUtc = ShiftRosterEngine.LocalToUtc(workDate.AddDays(1), "00:00", shiftCtx.TimeZone);
        }

        var logs = (await conn.QueryAsync<HrisAttendanceRawLog>(new CommandDefinition("""
            SELECT * FROM HrisAttendanceRawLogs
            WHERE EmployeeId = @EmpId AND PunchTimeUtc >= @Start AND PunchTimeUtc <= @End
            ORDER BY PunchTimeUtc ASC;
            """, new { EmpId = employeeId, Start = searchStartUtc, End = searchEndUtc }, tx, cancellationToken: ct))).ToList();

        // Check approved leave covering this date
        var approvedLeave = await conn.QueryFirstOrDefaultAsync<HrisLeaveRequest>(new CommandDefinition("""
            SELECT * FROM HrisLeaveRequests
            WHERE EmployeeId = @EmpId
              AND ApprovalStatus = @Approved
              AND IsDeleted = 0
              AND StartDate <= @Date
              AND EndDate >= @Date;
            """, new { EmpId = employeeId, Approved = (int)ApprovalStatus.Approved, Date = workDate }, tx, cancellationToken: ct));

        // Aggregate approved overtime for this date
        var otAgg = await conn.QueryFirstOrDefaultAsync<(int TotalMin, decimal TotalIdx, int MealCount, decimal TotalToil)>(
            new CommandDefinition("""
                SELECT COALESCE(SUM(ApprovedMinutes), 0) AS TotalMin,
                       COALESCE(SUM(CalculatedIndexUnits), 0) AS TotalIdx,
                       COALESCE(SUM(CASE WHEN MealAllowanceEligible = 1 THEN 1 ELSE 0 END), 0) AS MealCount,
                       COALESCE(SUM(ToilHoursCredited), 0) AS TotalToil
                FROM HrisOvertimeRequests
                WHERE EmployeeId = @EmpId
                  AND WorkDate = @Date
                  AND ApprovalStatus = @Approved
                  AND IsDeleted = 0;
                """, new { EmpId = employeeId, Date = workDate, Approved = (int)ApprovalStatus.Approved }, tx, cancellationToken: ct));

        var anomalies = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (logs.Any(l => l.IsWithinGeofence == false)) anomalies.Add("OUTSIDE_GEOFENCE");
        if (logs.Any(l => l.IsMockLocationSuspected)) anomalies.Add("MOCK_GPS");

        HrisAttendanceRawLog? checkInLog = null;
        HrisAttendanceRawLog? checkOutLog = null;

        if (logs.Count == 1)
        {
            if (logs[0].PunchDirection.Equals("Out", StringComparison.OrdinalIgnoreCase))
                checkOutLog = logs[0];
            else
                checkInLog = logs[0];
        }
        else if (logs.Count >= 2)
        {
            checkInLog = logs.FirstOrDefault(l => l.PunchDirection.Equals("In", StringComparison.OrdinalIgnoreCase)) ?? logs.First();
            checkOutLog = logs.LastOrDefault(l => l.PunchDirection.Equals("Out", StringComparison.OrdinalIgnoreCase) && l.Id != checkInLog.Id)
                          ?? logs.LastOrDefault(l => l.Id != checkInLog.Id);
        }

        int lateMinutes = 0;
        int earlyLeaveMinutes = 0;
        int workedMinutes = 0;
        int breakMinutes = 0;
        string status;

        if (checkInLog is not null && checkOutLog is not null && checkOutLog.PunchTimeUtc > checkInLog.PunchTimeUtc)
        {
            var rawDuration = (int)Math.Round((checkOutLog.PunchTimeUtc - checkInLog.PunchTimeUtc).TotalMinutes);
            if (shiftCtx.Shift is not null && rawDuration >= shiftCtx.Shift.AutoDeductBreakAfterMinutes)
                breakMinutes = shiftCtx.Shift.BreakMinutes;
            workedMinutes = Math.Max(0, rawDuration - breakMinutes);
        }
        else if (checkInLog is not null ^ checkOutLog is not null)
        {
            anomalies.Add("MISSING_PUNCH");
        }

        if (shiftCtx.DayType == "PublicHoliday")
        {
            status = checkInLog is not null ? "Present" : "Holiday";
        }
        else if (shiftCtx.DayType == "RestDay")
        {
            status = checkInLog is not null ? "Present" : "RestDay";
        }
        else if (approvedLeave is not null && !approvedLeave.IsHalfDay)
        {
            status = "OnLeave";
        }
        else
        {
            if (shiftCtx.Shift is not null && shiftCtx.PlannedStartUtc.HasValue && checkInLog is not null)
            {
                var diffLate = (int)Math.Floor((checkInLog.PunchTimeUtc - shiftCtx.PlannedStartUtc.Value).TotalMinutes);
                if (diffLate > shiftCtx.Shift.LateGraceMinutes)
                    lateMinutes = diffLate;
            }

            if (shiftCtx.Shift is not null && shiftCtx.PlannedEndUtc.HasValue && checkOutLog is not null)
            {
                var diffEarly = (int)Math.Floor((shiftCtx.PlannedEndUtc.Value - checkOutLog.PunchTimeUtc).TotalMinutes);
                if (diffEarly > shiftCtx.Shift.EarlyLeaveGraceMinutes)
                    earlyLeaveMinutes = diffEarly;
            }

            if (checkInLog is null && checkOutLog is null)
            {
                status = approvedLeave?.IsHalfDay == true ? "HalfDay" : "Absent";
            }
            else if (checkInLog is null || checkOutLog is null)
            {
                status = "IncompletePunch";
            }
            else if (approvedLeave?.IsHalfDay == true || (shiftCtx.Shift is not null && workedMinutes < shiftCtx.Shift.HalfDayThresholdMinutes))
            {
                status = "HalfDay";
            }
            else if (lateMinutes > 0)
            {
                status = "Late";
            }
            else
            {
                status = "Present";
            }
        }

        var anomalyJson = anomalies.Count > 0 ? JsonSerializer.Serialize(anomalies.OrderBy(a => a).ToList()) : null;
        var now = DateTime.UtcNow;

        var existing = await conn.QueryFirstOrDefaultAsync<HrisAttendanceDailySummary>(new CommandDefinition(
            "SELECT * FROM HrisAttendanceDailySummaries WHERE EmployeeId = @EmpId AND WorkDate = @Date;",
            new { EmpId = employeeId, Date = workDate }, tx, cancellationToken: ct));

        if (existing is not null && existing.IsLockedForPayroll)
        {
            // Never overwrite a payroll-locked summary — record an immutable Delta Adjustment!
            var dWorked = workedMinutes - existing.WorkedMinutes;
            var dLate = lateMinutes - existing.LateMinutes;
            var dOtIdx = otAgg.TotalIdx - existing.OvertimeIndexUnits;
            var dToil = otAgg.TotalToil - existing.ToilEarnedHours;

            if (dWorked != 0 || dLate != 0 || dOtIdx != 0 || dToil != 0 || existing.AttendanceStatus != status)
            {
                await conn.ExecuteAsync(new CommandDefinition("""
                    INSERT INTO HrisAttendanceDeltaAdjustments
                        (Id, EmployeeId, WorkDate, DeltaWorkedMinutes, DeltaLateMinutes, DeltaOvertimeIndexUnits,
                         DeltaToilEarnedHours, PreviousStatus, NewStatus, Reason, CreatedAtUtc, CreatedBy)
                    VALUES
                        (@Id, @EmployeeId, @WorkDate, @DeltaWorkedMinutes, @DeltaLateMinutes, @DeltaOvertimeIndexUnits,
                         @DeltaToilEarnedHours, @PreviousStatus, @NewStatus, @Reason, @Now, @CreatedBy);
                    """,
                    new
                    {
                        Id = Guid.NewGuid(),
                        EmployeeId = employeeId,
                        WorkDate = workDate,
                        DeltaWorkedMinutes = dWorked,
                        DeltaLateMinutes = dLate,
                        DeltaOvertimeIndexUnits = dOtIdx,
                        DeltaToilEarnedHours = dToil,
                        PreviousStatus = existing.AttendanceStatus,
                        NewStatus = status,
                        Reason = reason,
                        Now = now,
                        CreatedBy = actor
                    }, tx, cancellationToken: ct));
            }
            return existing;
        }

        var summary = new HrisAttendanceDailySummary
        {
            Id = existing?.Id ?? Guid.NewGuid(),
            EmployeeId = employeeId,
            WorkDate = workDate,
            WorkScheduleId = shiftCtx.WorkScheduleId,
            ShiftDefinitionId = shiftCtx.Shift?.Id,
            DayType = shiftCtx.DayType,
            PlannedStartUtc = shiftCtx.PlannedStartUtc,
            PlannedEndUtc = shiftCtx.PlannedEndUtc,
            ActualCheckInUtc = checkInLog?.PunchTimeUtc,
            ActualCheckOutUtc = checkOutLog?.PunchTimeUtc,
            CheckInRawLogId = checkInLog?.Id,
            CheckOutRawLogId = checkOutLog?.Id,
            LateMinutes = lateMinutes,
            EarlyLeaveMinutes = earlyLeaveMinutes,
            WorkedMinutes = workedMinutes,
            BreakMinutes = breakMinutes,
            ApprovedOvertimeMinutes = otAgg.TotalMin,
            OvertimeIndexUnits = otAgg.TotalIdx,
            OvertimeMealAllowanceEligible = otAgg.MealCount > 0,
            ToilEarnedHours = otAgg.TotalToil,
            AttendanceStatus = status,
            AnomalyFlagsJson = anomalyJson,
            IsLockedForPayroll = false,
            RecalculatedAtUtc = now
        };

        if (existing is null)
        {
            await conn.ExecuteAsync(new CommandDefinition("""
                INSERT INTO HrisAttendanceDailySummaries
                    (Id, EmployeeId, WorkDate, WorkScheduleId, ShiftDefinitionId, DayType,
                     PlannedStartUtc, PlannedEndUtc, ActualCheckInUtc, ActualCheckOutUtc,
                     CheckInRawLogId, CheckOutRawLogId, LateMinutes, EarlyLeaveMinutes,
                     WorkedMinutes, BreakMinutes, ApprovedOvertimeMinutes, OvertimeIndexUnits,
                     OvertimeMealAllowanceEligible, ToilEarnedHours, AttendanceStatus, AnomalyFlagsJson,
                     IsLockedForPayroll, LockedAtUtc, RecalculatedAtUtc)
                VALUES
                    (@Id, @EmployeeId, @WorkDate, @WorkScheduleId, @ShiftDefinitionId, @DayType,
                     @PlannedStartUtc, @PlannedEndUtc, @ActualCheckInUtc, @ActualCheckOutUtc,
                     @CheckInRawLogId, @CheckOutRawLogId, @LateMinutes, @EarlyLeaveMinutes,
                     @WorkedMinutes, @BreakMinutes, @ApprovedOvertimeMinutes, @OvertimeIndexUnits,
                     @OvertimeMealAllowanceEligible, @ToilEarnedHours, @AttendanceStatus, @AnomalyFlagsJson,
                     0, NULL, @RecalculatedAtUtc);
                """, summary, tx, cancellationToken: ct));
        }
        else
        {
            await conn.ExecuteAsync(new CommandDefinition("""
                UPDATE HrisAttendanceDailySummaries
                SET WorkScheduleId = @WorkScheduleId, ShiftDefinitionId = @ShiftDefinitionId, DayType = @DayType,
                    PlannedStartUtc = @PlannedStartUtc, PlannedEndUtc = @PlannedEndUtc,
                    ActualCheckInUtc = @ActualCheckInUtc, ActualCheckOutUtc = @ActualCheckOutUtc,
                    CheckInRawLogId = @CheckInRawLogId, CheckOutRawLogId = @CheckOutRawLogId,
                    LateMinutes = @LateMinutes, EarlyLeaveMinutes = @EarlyLeaveMinutes,
                    WorkedMinutes = @WorkedMinutes, BreakMinutes = @BreakMinutes,
                    ApprovedOvertimeMinutes = @ApprovedOvertimeMinutes, OvertimeIndexUnits = @OvertimeIndexUnits,
                    OvertimeMealAllowanceEligible = @OvertimeMealAllowanceEligible, ToilEarnedHours = @ToilEarnedHours,
                    AttendanceStatus = @AttendanceStatus, AnomalyFlagsJson = @AnomalyFlagsJson,
                    RecalculatedAtUtc = @RecalculatedAtUtc
                WHERE Id = @Id;
                """, summary, tx, cancellationToken: ct));
        }

        return summary;
    }
}
