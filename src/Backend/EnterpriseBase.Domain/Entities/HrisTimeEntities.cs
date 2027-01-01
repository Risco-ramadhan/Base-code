using EnterpriseBase.Domain.Common;

namespace EnterpriseBase.Domain.Entities;

// =============================================================================
// 1. Shift, Work Schedules, Cyclic Roster & Holidays
// =============================================================================
public class HrisShiftDefinition : AuditableEntity<Guid>
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string ShiftMode { get; set; } = "Fixed"; // Fixed | CrossMidnight | Flexible
    public string StartTime { get; set; } = "08:30"; // HH:mm
    public string EndTime { get; set; } = "17:30";   // HH:mm
    public bool IsCrossMidnight { get; set; }
    public string? CoreStartTime { get; set; }
    public string? CoreEndTime { get; set; }
    public int RequiredWorkMinutes { get; set; } = 480;
    public int BreakMinutes { get; set; } = 60;
    public int AutoDeductBreakAfterMinutes { get; set; } = 300;
    public int CheckInWindowBeforeMinutes { get; set; } = 180;
    public int CheckOutWindowAfterMinutes { get; set; } = 360;
    public int LateGraceMinutes { get; set; } = 10;
    public int EarlyLeaveGraceMinutes { get; set; }
    public int HalfDayThresholdMinutes { get; set; } = 240;
    public bool IsNightShift { get; set; }
    public string ColorHex { get; set; } = "#1E3A5F";
    public bool IsActive { get; set; } = true;
}

public class HrisWorkSchedule : AuditableEntity<Guid>
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string WorkWeekType { get; set; } = "FiveDay40h"; // FiveDay40h | SixDay40h | RotatingCycle
    public int CycleLengthDays { get; set; } = 7;
    public DateOnly ReferenceAnchorDate { get; set; } = new(2024, 1, 1); // Monday
    public Guid? OvertimePolicyId { get; set; }
    public bool IsActive { get; set; } = true;
}

public class HrisWorkScheduleDay : BaseEntity<Guid>
{
    public Guid WorkScheduleId { get; set; }
    public int DayIndex { get; set; }
    public string DayType { get; set; } = "Workday"; // Workday | ShortWorkday | RestDay
    public Guid? ShiftDefinitionId { get; set; }
}

public class HrisEmployeeSchedule : AuditableEntity<Guid>
{
    public Guid EmployeeId { get; set; }
    public Guid WorkScheduleId { get; set; }
    public int CycleOffsetDays { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public string? Notes { get; set; }
}

public class HrisShiftRosterOverride : AuditableEntity<Guid>
{
    public Guid EmployeeId { get; set; }
    public DateOnly WorkDate { get; set; }
    public string DayType { get; set; } = "Workday"; // Workday | ShortWorkday | RestDay
    public Guid? ShiftDefinitionId { get; set; }
    public string SourceType { get; set; } = "Manual"; // Manual | ShiftSwap
    public string? Reason { get; set; }
}

public class HrisHoliday : AuditableEntity<Guid>
{
    public DateOnly HolidayDate { get; set; }
    public string Name { get; set; } = string.Empty;
    public string HolidayType { get; set; } = "National"; // National | CutiBersama | Company | Regional
    public Guid? LegalEntityId { get; set; }
    public Guid? WorkLocationId { get; set; }
    public bool ReducesAnnualLeave { get; set; }
}

// =============================================================================
// 2. Hybrid Attendance, Device Registry, Daily Summary & Delta Adjustments
// =============================================================================
public class HrisAttendanceDevice : AuditableEntity<Guid>
{
    public string SerialNumber { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public Guid WorkLocationId { get; set; }
    public string VendorType { get; set; } = "ZKTeco_ADMS"; // ZKTeco_ADMS | Fingerspot | Hikvision | GenericWebhook
    public string ApiKeyHash { get; set; } = string.Empty;
    public string ApiKeyPrefix { get; set; } = string.Empty;
    public int DebounceSeconds { get; set; } = 120;
    public DateTime? LastHeartbeatAtUtc { get; set; }
    public DateTime? LastSyncAtUtc { get; set; }
    public bool IsActive { get; set; } = true;
}

public class HrisAttendanceRawLog : BaseEntity<Guid>
{
    public string ClientEventId { get; set; } = string.Empty;
    public Guid EmployeeId { get; set; }
    public Guid? DeviceId { get; set; }
    public string? DevicePin { get; set; }
    public string Source { get; set; } = "WebClock"; // MobileApp | BiometricDevice | WebClock | ManualCorrection | CsvImport
    public DateTime PunchTimeUtc { get; set; }
    public string TimeZone { get; set; } = "Asia/Jakarta";
    public string PunchDirection { get; set; } = "Auto"; // Auto | In | Out
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
    public decimal? GpsAccuracyMeters { get; set; }
    public decimal? DistanceMeters { get; set; }
    public bool? IsWithinGeofence { get; set; }
    public bool IsMockLocationSuspected { get; set; }
    public decimal? LivenessScore { get; set; }
    public string? PhotoReferenceUrl { get; set; }
    public bool IsOfflineSynced { get; set; }
    public DateTime IngestedAtUtc { get; set; } = DateTime.UtcNow;
    public string? Notes { get; set; }
}

public class HrisAttendanceDailySummary : BaseEntity<Guid>
{
    public Guid EmployeeId { get; set; }
    public DateOnly WorkDate { get; set; }
    public Guid? WorkScheduleId { get; set; }
    public Guid? ShiftDefinitionId { get; set; }
    public string DayType { get; set; } = "Workday"; // Workday | ShortWorkday | RestDay | PublicHoliday
    public DateTime? PlannedStartUtc { get; set; }
    public DateTime? PlannedEndUtc { get; set; }
    public DateTime? ActualCheckInUtc { get; set; }
    public DateTime? ActualCheckOutUtc { get; set; }
    public Guid? CheckInRawLogId { get; set; }
    public Guid? CheckOutRawLogId { get; set; }
    public int LateMinutes { get; set; }
    public int EarlyLeaveMinutes { get; set; }
    public int WorkedMinutes { get; set; }
    public int BreakMinutes { get; set; }
    public int ApprovedOvertimeMinutes { get; set; }
    public decimal OvertimeIndexUnits { get; set; }
    public bool OvertimeMealAllowanceEligible { get; set; }
    public decimal ToilEarnedHours { get; set; }
    public string AttendanceStatus { get; set; } = "Absent"; // Present | Late | HalfDay | Absent | OnLeave | Holiday | RestDay | IncompletePunch
    public string? AnomalyFlagsJson { get; set; }
    public bool IsLockedForPayroll { get; set; }
    public DateTime? LockedAtUtc { get; set; }
    public DateTime RecalculatedAtUtc { get; set; } = DateTime.UtcNow;
}

public class HrisAttendanceDeltaAdjustment : BaseEntity<Guid>
{
    public Guid EmployeeId { get; set; }
    public DateOnly WorkDate { get; set; }
    public int DeltaWorkedMinutes { get; set; }
    public int DeltaLateMinutes { get; set; }
    public decimal DeltaOvertimeIndexUnits { get; set; }
    public decimal DeltaToilEarnedHours { get; set; }
    public string PreviousStatus { get; set; } = string.Empty;
    public string NewStatus { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
    public Guid? AppliedToPayrollRunId { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public string? CreatedBy { get; set; }
}

public class HrisAttendanceCorrection : ApprovableEntity<Guid>
{
    public Guid EmployeeId { get; set; }
    public DateOnly WorkDate { get; set; }
    public DateTime? RequestedCheckInUtc { get; set; }
    public DateTime? RequestedCheckOutUtc { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string? EvidenceUrl { get; set; }
}

// =============================================================================
// 3. Double-Entry Leave & TOIL Ledger
// =============================================================================
public class HrisLeaveType : AuditableEntity<Guid>
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public bool IsPaid { get; set; } = true;
    public bool DeductsBalance { get; set; } = true;
    public bool AllowHalfDay { get; set; } = true;
    public bool RequiresAttachment { get; set; }
    public int? AttachmentRequiredAfterDays { get; set; }
    public bool IncludeRestDaysInCount { get; set; }
    public int? MaxConsecutiveDays { get; set; }
    public string ColorHex { get; set; } = "#0369A1";
    public bool IsActive { get; set; } = true;
}

public class HrisLeavePolicy : AuditableEntity<Guid>
{
    public Guid LeaveTypeId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string AccrualMethod { get; set; } = "AnnualLumpSum"; // AnnualLumpSum | MonthlyProrata | Anniversary | None
    public decimal EntitlementDaysPerYear { get; set; } = 12;
    public int MinTenureMonths { get; set; }
    public decimal MaxCarryOverDays { get; set; } = 5;
    public int CarryOverExpiryMonths { get; set; } = 3;
    public bool AllowNegativeBalance { get; set; }
    public decimal MaxNegativeDays { get; set; }
    public string? BlackoutDatesJson { get; set; }
    public bool IsDefault { get; set; }
    public bool IsActive { get; set; } = true;
}

public class HrisLeaveLedgerEntry : BaseEntity<Guid>
{
    public Guid EmployeeId { get; set; }
    public Guid LeaveTypeId { get; set; }
    public string TransactionType { get; set; } = string.Empty; // OpeningBalance | MonthlyAccrual | AnnualGrant | CarryOverIn | CarryOverExpired | ToilCredit | UsageDebit | ReversalCredit | EncashmentDebit | ManualAdjustment
    public decimal DaysDelta { get; set; }
    public DateOnly EffectiveDate { get; set; }
    public DateOnly? ExpiryDate { get; set; }
    public string ReferenceKey { get; set; } = string.Empty;
    public string? ReferenceEntity { get; set; }
    public Guid? ReferenceId { get; set; }
    public string? Notes { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public string? CreatedBy { get; set; }
}

public class HrisLeaveRequest : ApprovableEntity<Guid>
{
    public Guid EmployeeId { get; set; }
    public Guid LeaveTypeId { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public bool IsHalfDay { get; set; }
    public string? HalfDaySession { get; set; } // AM | PM
    public decimal TotalDays { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string? AttachmentUrl { get; set; }
    public Guid? DelegateEmployeeId { get; set; }
    public Guid? CreatedDelegationId { get; set; }
}

// =============================================================================
// 4. PP 35/2021 & Custom Overtime Engine
// =============================================================================
public class HrisOvertimePolicy : AuditableEntity<Guid>
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string CalculationMode { get; set; } = "PP35_2021_FiveDay"; // PP35_2021_FiveDay | PP35_2021_SixDay | CustomFlat
    public string TierRulesJson { get; set; } = "{}";
    public decimal DailyCapHours { get; set; } = 4m;
    public decimal WeeklyCapHours { get; set; } = 18m;
    public decimal MealAllowanceThresholdHours { get; set; } = 4m;
    public int MinOvertimeMinutes { get; set; } = 30;
    public int RoundingMinutes { get; set; } = 15;
    public bool AllowToilConversion { get; set; } = true;
    public decimal ToilConversionRatio { get; set; } = 1.0m;
    public int ToilExpiryDays { get; set; } = 90;
    public bool RequireActualPunchMatch { get; set; }
    public bool IsDefault { get; set; }
    public bool IsActive { get; set; } = true;
}

public class HrisOvertimeRequest : ApprovableEntity<Guid>
{
    public Guid EmployeeId { get; set; }
    public Guid OvertimePolicyId { get; set; }
    public DateOnly WorkDate { get; set; }
    public DateTime StartTimeUtc { get; set; }
    public DateTime EndTimeUtc { get; set; }
    public int PlannedMinutes { get; set; }
    public int ActualMatchedMinutes { get; set; }
    public int ApprovedMinutes { get; set; }
    public string DayType { get; set; } = "Workday"; // Workday | ShortWorkday | RestDay | PublicHoliday
    public decimal CalculatedIndexUnits { get; set; }
    public string CompensationMode { get; set; } = "CashPayroll"; // CashPayroll | ToilConversion
    public decimal ToilHoursCredited { get; set; }
    public bool MealAllowanceEligible { get; set; }
    public bool ExceedsRegulatoryCap { get; set; }
    public string? CapWarningMessage { get; set; }
    public string Reason { get; set; } = string.Empty;
}
