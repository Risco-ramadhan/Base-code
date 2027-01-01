using EnterpriseBase.Application.Common.CQRS;
using EnterpriseBase.Application.Common.Models;
using EnterpriseBase.Domain.Entities;

namespace EnterpriseBase.Application.Features.HrisTime;

// =============================================================================
// 1. Shifts, Work Schedules, Cyclic Roster & Holidays
// =============================================================================
public sealed record GetShiftDefinitionsQuery : IQuery<IReadOnlyList<ShiftDefinitionDto>>;
public sealed record SaveShiftDefinitionCommand(
    Guid? Id,
    string Code,
    string Name,
    string ShiftMode,
    string StartTime,
    string EndTime,
    bool IsCrossMidnight,
    string? CoreStartTime,
    string? CoreEndTime,
    int RequiredWorkMinutes,
    int BreakMinutes,
    int AutoDeductBreakAfterMinutes,
    int CheckInWindowBeforeMinutes,
    int CheckOutWindowAfterMinutes,
    int LateGraceMinutes,
    int EarlyLeaveGraceMinutes,
    int HalfDayThresholdMinutes,
    bool IsNightShift,
    string ColorHex,
    bool IsActive = true) : ICommand<ShiftDefinitionDto>;

public sealed record DeleteShiftDefinitionCommand(Guid Id) : ICommand<bool>;

public sealed record ShiftDefinitionDto(
    Guid Id,
    string Code,
    string Name,
    string ShiftMode,
    string StartTime,
    string EndTime,
    bool IsCrossMidnight,
    string? CoreStartTime,
    string? CoreEndTime,
    int RequiredWorkMinutes,
    int BreakMinutes,
    int AutoDeductBreakAfterMinutes,
    int CheckInWindowBeforeMinutes,
    int CheckOutWindowAfterMinutes,
    int LateGraceMinutes,
    int EarlyLeaveGraceMinutes,
    int HalfDayThresholdMinutes,
    bool IsNightShift,
    string ColorHex,
    bool IsActive);

public sealed record WorkScheduleDayInputDto(int DayIndex, string DayType, Guid? ShiftDefinitionId);

public sealed record WorkScheduleDayDto(
    int DayIndex,
    string DayType,
    Guid? ShiftDefinitionId,
    string? ShiftCode,
    string? ShiftName,
    string? ColorHex);

public sealed record GetWorkSchedulesQuery : IQuery<IReadOnlyList<WorkScheduleDto>>;
public sealed record SaveWorkScheduleCommand(
    Guid? Id,
    string Code,
    string Name,
    string WorkWeekType,
    int CycleLengthDays,
    DateOnly ReferenceAnchorDate,
    Guid? OvertimePolicyId,
    bool IsActive,
    IReadOnlyList<WorkScheduleDayInputDto> Days) : ICommand<WorkScheduleDto>;

public sealed record WorkScheduleDto(
    Guid Id,
    string Code,
    string Name,
    string WorkWeekType,
    int CycleLengthDays,
    DateOnly ReferenceAnchorDate,
    Guid? OvertimePolicyId,
    string? OvertimePolicyName,
    bool IsActive,
    IReadOnlyList<WorkScheduleDayDto> Days);

public sealed record AssignEmployeeScheduleCommand(
    Guid EmployeeId,
    Guid WorkScheduleId,
    int CycleOffsetDays,
    DateOnly EffectiveFrom,
    string? Notes) : ICommand<bool>;

public sealed record SaveRosterOverrideCommand(
    Guid EmployeeId,
    DateOnly WorkDate,
    string DayType,
    Guid? ShiftDefinitionId,
    string SourceType,
    string? Reason) : ICommand<bool>;

public sealed record GetRosterMatrixQuery(DateOnly FromDate, DateOnly ToDate, Guid? OrgUnitId = null) : IQuery<IReadOnlyList<RosterEmployeeRowDto>>;

public sealed record RosterDayCellDto(
    DateOnly WorkDate,
    string DayType,
    Guid? ShiftDefinitionId,
    string? ShiftCode,
    string? ShiftName,
    string? ColorHex,
    bool IsOverride,
    string? HolidayName);

public sealed record RosterEmployeeRowDto(
    Guid EmployeeId,
    string EmployeeNumber,
    string EmployeeName,
    string? OrgUnitName,
    string? ScheduleCode,
    int CycleOffsetDays,
    IReadOnlyList<RosterDayCellDto> Days);

public sealed record GetHolidaysQuery(int? Year = null) : IQuery<IReadOnlyList<HolidayDto>>;
public sealed record CreateHolidayCommand(DateOnly HolidayDate, string Name, string HolidayType, Guid? LegalEntityId, Guid? WorkLocationId, bool ReducesAnnualLeave) : ICommand<HolidayDto>;
public sealed record DeleteHolidayCommand(Guid Id) : ICommand<bool>;

public sealed record HolidayDto(
    Guid Id,
    DateOnly HolidayDate,
    string Name,
    string HolidayType,
    Guid? LegalEntityId,
    string? LegalEntityName,
    Guid? WorkLocationId,
    string? WorkLocationName,
    bool ReducesAnnualLeave);

// =============================================================================
// 2. Attendance Devices, Hybrid Ingestion & Daily Summaries
// =============================================================================
public sealed record GetAttendanceDevicesQuery : IQuery<IReadOnlyList<AttendanceDeviceDto>>;
public sealed record CreateAttendanceDeviceCommand(string SerialNumber, string Name, Guid WorkLocationId, string VendorType, int DebounceSeconds = 120) : ICommand<AttendanceDeviceCreatedDto>;
public sealed record RotateDeviceKeyCommand(Guid DeviceId) : ICommand<AttendanceDeviceCreatedDto>;
public sealed record DeleteAttendanceDeviceCommand(Guid DeviceId) : ICommand<bool>;

public sealed record AttendanceDeviceDto(
    Guid Id,
    string SerialNumber,
    string Name,
    Guid WorkLocationId,
    string WorkLocationName,
    string VendorType,
    string ApiKeyPrefix,
    int DebounceSeconds,
    DateTime? LastHeartbeatAtUtc,
    DateTime? LastSyncAtUtc,
    bool IsOnline,
    bool IsActive);

public sealed record AttendanceDeviceCreatedDto(AttendanceDeviceDto Device, string PlainTextApiKey);

public sealed record MobilePunchCommand(
    string ClientEventId,
    DateTime? PunchTimeUtc,
    string PunchDirection,
    decimal? Latitude,
    decimal? Longitude,
    decimal? GpsAccuracyMeters,
    bool IsMockLocationSuspected,
    decimal? LivenessScore,
    string? PhotoReferenceUrl,
    bool IsOfflineSynced,
    string? Notes) : ICommand<PunchIngestResultDto>;

public sealed record MobileBatchSyncCommand(IReadOnlyList<MobilePunchCommand> Punches) : ICommand<IReadOnlyList<PunchIngestResultDto>>;

public sealed record DevicePunchItemDto(
    string? ClientEventId,
    string DevicePin,
    DateTime PunchTimeUtc,
    string PunchDirection = "Auto");

public sealed record DeviceIngestCommand(string ApiKey, string? SerialNumber, IReadOnlyList<DevicePunchItemDto> Punches) : ICommand<IReadOnlyList<PunchIngestResultDto>>;
public sealed record DeviceHeartbeatCommand(string ApiKey, string? SerialNumber) : ICommand<bool>;

public sealed record PunchIngestResultDto(
    string ClientEventId,
    string Status, // Accepted | DuplicateIgnored | Debounced | Rejected
    string? Message,
    Guid? RawLogId,
    DateOnly? AttributedWorkDate,
    bool? IsWithinGeofence,
    decimal? DistanceMeters,
    IReadOnlyList<string> AnomalyFlags);

public sealed record GetRawLogsQuery(Guid? EmployeeId = null, DateOnly? FromDate = null, DateOnly? ToDate = null, int Page = 1, int PageSize = 30) : IQuery<PagedResponse<RawLogItemDto>>;

public sealed record RawLogItemDto(
    Guid Id,
    string ClientEventId,
    Guid EmployeeId,
    string EmployeeNumber,
    string EmployeeName,
    string? DeviceName,
    string Source,
    DateTime PunchTimeUtc,
    string TimeZone,
    string PunchDirection,
    decimal? Latitude,
    decimal? Longitude,
    decimal? DistanceMeters,
    bool? IsWithinGeofence,
    bool IsMockLocationSuspected,
    decimal? LivenessScore,
    bool IsOfflineSynced,
    DateTime IngestedAtUtc,
    string? Notes);

public sealed record GetDailySummariesQuery(
    DateOnly FromDate,
    DateOnly ToDate,
    Guid? EmployeeId = null,
    Guid? OrgUnitId = null,
    Guid? WorkLocationId = null,
    string? Status = null,
    int Page = 1,
    int PageSize = 30) : IQuery<DailyAttendanceListResultDto>;

public sealed record RecalculateAttendanceCommand(DateOnly FromDate, DateOnly ToDate, Guid? EmployeeId = null, string? Reason = null) : ICommand<int>;
public sealed record LockAttendancePeriodCommand(DateOnly FromDate, DateOnly ToDate, Guid? EmployeeId = null) : ICommand<int>;

public sealed record GetDailyInspectorQuery(Guid EmployeeId, DateOnly WorkDate) : IQuery<DailyInspectorDto>;

public sealed record AttendanceStatusCountsDto(int Total, int Present, int Late, int Absent, int OnLeave, int Incomplete, int Anomalies);

public sealed record DailySummaryDto(
    Guid Id,
    Guid EmployeeId,
    string EmployeeNumber,
    string EmployeeName,
    string? OrgUnitName,
    DateOnly WorkDate,
    string? ShiftCode,
    string? ShiftName,
    string DayType,
    DateTime? PlannedStartUtc,
    DateTime? PlannedEndUtc,
    DateTime? ActualCheckInUtc,
    DateTime? ActualCheckOutUtc,
    int LateMinutes,
    int EarlyLeaveMinutes,
    int WorkedMinutes,
    int BreakMinutes,
    int ApprovedOvertimeMinutes,
    decimal OvertimeIndexUnits,
    bool OvertimeMealAllowanceEligible,
    decimal ToilEarnedHours,
    string AttendanceStatus,
    IReadOnlyList<string> AnomalyFlags,
    bool IsLockedForPayroll);

public sealed record DailyAttendanceListResultDto(
    PagedResponse<DailySummaryDto> PageData,
    AttendanceStatusCountsDto Counts);

public sealed record AttendanceDeltaAdjustmentDto(
    Guid Id,
    DateOnly WorkDate,
    int DeltaWorkedMinutes,
    int DeltaLateMinutes,
    decimal DeltaOvertimeIndexUnits,
    decimal DeltaToilEarnedHours,
    string PreviousStatus,
    string NewStatus,
    string Reason,
    DateTime CreatedAtUtc,
    string? CreatedBy);

public sealed record DailyInspectorDto(
    DailySummaryDto? Summary,
    IReadOnlyList<RawLogItemDto> RawLogs,
    IReadOnlyList<AttendanceDeltaAdjustmentDto> Deltas);

// Attendance Corrections (Approvable)
public sealed record GetAttendanceCorrectionsQuery(ApprovalStatus? Status = null, int Page = 1, int PageSize = 15) : IQuery<PagedResponse<AttendanceCorrectionDto>>;
public sealed record CreateAttendanceCorrectionCommand(Guid? EmployeeId, DateOnly WorkDate, DateTime? RequestedCheckInUtc, DateTime? RequestedCheckOutUtc, string Reason, string? EvidenceUrl, bool SubmitImmediately = true) : ICommand<AttendanceCorrectionDto>;
public sealed record SubmitAttendanceCorrectionCommand(Guid Id) : ICommand<AttendanceCorrectionDto>;
public sealed record ActOnAttendanceCorrectionCommand(Guid Id, string Decision, string? Comments) : ICommand<AttendanceCorrectionDto>;

public sealed record AttendanceCorrectionDto(
    Guid Id,
    string DocumentNumber,
    Guid EmployeeId,
    string EmployeeNumber,
    string EmployeeName,
    DateOnly WorkDate,
    DateTime? RequestedCheckInUtc,
    DateTime? RequestedCheckOutUtc,
    string Reason,
    ApprovalStatus ApprovalStatus,
    int CurrentStepOrder,
    int TotalSteps,
    Guid? ApprovalInstanceId,
    string? StatusRemarks,
    bool CanCurrentUserApprove);

// =============================================================================
// 3. Double-Entry Leave & TOIL Ledger
// =============================================================================
public sealed record GetLeaveTypesQuery : IQuery<IReadOnlyList<LeaveTypeDto>>;
public sealed record SaveLeaveTypeCommand(
    Guid? Id,
    string Code,
    string Name,
    bool IsPaid,
    bool DeductsBalance,
    bool AllowHalfDay,
    bool RequiresAttachment,
    int? AttachmentRequiredAfterDays,
    bool IncludeRestDaysInCount,
    int? MaxConsecutiveDays,
    string ColorHex,
    bool IsActive = true) : ICommand<LeaveTypeDto>;

public sealed record LeaveTypeDto(
    Guid Id,
    string Code,
    string Name,
    bool IsPaid,
    bool DeductsBalance,
    bool AllowHalfDay,
    bool RequiresAttachment,
    int? AttachmentRequiredAfterDays,
    bool IncludeRestDaysInCount,
    int? MaxConsecutiveDays,
    string ColorHex,
    bool IsActive);

public sealed record GetLeavePoliciesQuery : IQuery<IReadOnlyList<LeavePolicyDto>>;
public sealed record SaveLeavePolicyCommand(
    Guid? Id,
    Guid LeaveTypeId,
    string Code,
    string Name,
    string AccrualMethod,
    decimal EntitlementDaysPerYear,
    int MinTenureMonths,
    decimal MaxCarryOverDays,
    int CarryOverExpiryMonths,
    bool AllowNegativeBalance,
    decimal MaxNegativeDays,
    bool IsDefault,
    bool IsActive = true) : ICommand<LeavePolicyDto>;

public sealed record LeavePolicyDto(
    Guid Id,
    Guid LeaveTypeId,
    string LeaveTypeName,
    string Code,
    string Name,
    string AccrualMethod,
    decimal EntitlementDaysPerYear,
    int MinTenureMonths,
    decimal MaxCarryOverDays,
    int CarryOverExpiryMonths,
    bool AllowNegativeBalance,
    decimal MaxNegativeDays,
    bool IsDefault,
    bool IsActive);

public sealed record GetLeaveBalancesQuery(Guid? EmployeeId = null) : IQuery<IReadOnlyList<LeaveBalanceDto>>;
public sealed record GetLeaveLedgerQuery(Guid EmployeeId, Guid? LeaveTypeId = null) : IQuery<IReadOnlyList<LeaveLedgerEntryDto>>;
public sealed record PostLeaveAdjustmentCommand(Guid EmployeeId, Guid LeaveTypeId, decimal DaysDelta, DateOnly? ExpiryDate, string Notes) : ICommand<LeaveLedgerEntryDto>;
public sealed record RunLeaveAccrualCommand(int Year, int Month) : ICommand<int>;

public sealed record LeaveBalanceDto(
    Guid EmployeeId,
    Guid LeaveTypeId,
    string LeaveTypeCode,
    string LeaveTypeName,
    string ColorHex,
    bool DeductsBalance,
    decimal TotalCredited,
    decimal TotalUsed,
    decimal PendingReserved,
    decimal AvailableBalance);

public sealed record LeaveLedgerEntryDto(
    Guid Id,
    Guid EmployeeId,
    Guid LeaveTypeId,
    string LeaveTypeName,
    string TransactionType,
    decimal DaysDelta,
    DateOnly EffectiveDate,
    DateOnly? ExpiryDate,
    string ReferenceKey,
    string? Notes,
    DateTime CreatedAtUtc,
    string? CreatedBy);

public sealed record GetLeaveRequestsQuery(ApprovalStatus? Status = null, Guid? EmployeeId = null, int Page = 1, int PageSize = 15) : IQuery<PagedResponse<LeaveRequestDto>>;
public sealed record CreateLeaveRequestCommand(
    Guid? EmployeeId,
    Guid LeaveTypeId,
    DateOnly StartDate,
    DateOnly EndDate,
    bool IsHalfDay,
    string? HalfDaySession,
    string Reason,
    string? AttachmentUrl,
    Guid? DelegateEmployeeId,
    bool SubmitImmediately = true) : ICommand<LeaveRequestDto>;
public sealed record SubmitLeaveRequestCommand(Guid Id) : ICommand<LeaveRequestDto>;
public sealed record ActOnLeaveRequestCommand(Guid Id, string Decision, string? Comments) : ICommand<LeaveRequestDto>;
public sealed record VoidLeaveRequestCommand(Guid Id, string Reason) : ICommand<LeaveRequestDto>;

public sealed record LeaveRequestDto(
    Guid Id,
    string DocumentNumber,
    Guid EmployeeId,
    string EmployeeNumber,
    string EmployeeName,
    Guid LeaveTypeId,
    string LeaveTypeCode,
    string LeaveTypeName,
    string ColorHex,
    DateOnly StartDate,
    DateOnly EndDate,
    bool IsHalfDay,
    string? HalfDaySession,
    decimal TotalDays,
    string Reason,
    Guid? DelegateEmployeeId,
    string? DelegateEmployeeName,
    ApprovalStatus ApprovalStatus,
    int CurrentStepOrder,
    int TotalSteps,
    Guid? ApprovalInstanceId,
    string? StatusRemarks,
    bool CanCurrentUserApprove);

// =============================================================================
// 4. PP 35/2021 & Custom Overtime (SPL)
// =============================================================================
public sealed record GetOvertimePoliciesQuery : IQuery<IReadOnlyList<OvertimePolicyDto>>;
public sealed record SaveOvertimePolicyCommand(
    Guid? Id,
    string Code,
    string Name,
    string CalculationMode,
    string TierRulesJson,
    decimal DailyCapHours,
    decimal WeeklyCapHours,
    decimal MealAllowanceThresholdHours,
    int MinOvertimeMinutes,
    int RoundingMinutes,
    bool AllowToilConversion,
    decimal ToilConversionRatio,
    int ToilExpiryDays,
    bool RequireActualPunchMatch,
    bool IsDefault,
    bool IsActive = true) : ICommand<OvertimePolicyDto>;

public sealed record OvertimePolicyDto(
    Guid Id,
    string Code,
    string Name,
    string CalculationMode,
    string TierRulesJson,
    decimal DailyCapHours,
    decimal WeeklyCapHours,
    decimal MealAllowanceThresholdHours,
    int MinOvertimeMinutes,
    int RoundingMinutes,
    bool AllowToilConversion,
    decimal ToilConversionRatio,
    int ToilExpiryDays,
    bool RequireActualPunchMatch,
    bool IsDefault,
    bool IsActive);

public sealed record GetOvertimeRequestsQuery(ApprovalStatus? Status = null, Guid? EmployeeId = null, int Page = 1, int PageSize = 15) : IQuery<PagedResponse<OvertimeRequestDto>>;
public sealed record CreateOvertimeRequestCommand(
    Guid? EmployeeId,
    Guid? OvertimePolicyId,
    DateOnly WorkDate,
    DateTime StartTimeUtc,
    DateTime EndTimeUtc,
    string CompensationMode, // CashPayroll | ToilConversion
    string Reason,
    bool SubmitImmediately = true) : ICommand<OvertimeRequestDto>;
public sealed record SubmitOvertimeRequestCommand(Guid Id) : ICommand<OvertimeRequestDto>;
public sealed record ActOnOvertimeRequestCommand(Guid Id, string Decision, string? Comments) : ICommand<OvertimeRequestDto>;
public sealed record VoidOvertimeRequestCommand(Guid Id, string Reason) : ICommand<OvertimeRequestDto>;

public sealed record OvertimeRequestDto(
    Guid Id,
    string DocumentNumber,
    Guid EmployeeId,
    string EmployeeNumber,
    string EmployeeName,
    Guid OvertimePolicyId,
    string OvertimePolicyName,
    DateOnly WorkDate,
    DateTime StartTimeUtc,
    DateTime EndTimeUtc,
    int PlannedMinutes,
    int ActualMatchedMinutes,
    int ApprovedMinutes,
    string DayType,
    decimal CalculatedIndexUnits,
    string CompensationMode,
    decimal ToilHoursCredited,
    bool MealAllowanceEligible,
    bool ExceedsRegulatoryCap,
    string? CapWarningMessage,
    string Reason,
    ApprovalStatus ApprovalStatus,
    int CurrentStepOrder,
    int TotalSteps,
    Guid? ApprovalInstanceId,
    string? StatusRemarks,
    bool CanCurrentUserApprove);
