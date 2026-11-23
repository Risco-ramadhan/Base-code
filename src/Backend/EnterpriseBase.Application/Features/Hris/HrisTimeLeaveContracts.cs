using EnterpriseBase.Application.Common.CQRS;
using EnterpriseBase.Application.Common.Models;
using EnterpriseBase.Domain.Entities;

namespace EnterpriseBase.Application.Features.Hris;

// =========================================================================
// 1. TIME & LEAVE MASTER SETUP
// =========================================================================
public sealed record GetTimeLeaveSetupQuery(Guid? CompanyId = null, int? Year = null) : IQuery<TimeLeaveSetupDto>;

public sealed record CreateShiftCommand(
    Guid CompanyId,
    string Code,
    string Name,
    string StartTime, // "08:30"
    string EndTime,   // "17:30"
    int BreakMinutes,
    int GraceLateMinutes,
    bool IsOvernight) : ICommand<ShiftDto>;

public sealed record CreateHolidayCommand(
    Guid HolidayCalendarId,
    DateTime HolidayDate,
    string Name,
    string HolidayType,
    bool IsPaid) : ICommand<HolidayDto>;

public sealed record CreateLeaveTypeCommand(
    string Code,
    string Name,
    string Category,
    bool IsPaid,
    bool DeductsBalance,
    bool RequiresAttachment,
    decimal DefaultQuotaDays) : ICommand<LeaveTypeDto>;

public sealed record ShiftDto(
    Guid Id,
    Guid CompanyId,
    string CompanyName,
    string Code,
    string Name,
    string StartTime,
    string EndTime,
    int BreakMinutes,
    int GraceLateMinutes,
    bool IsOvernight,
    bool IsActive);

public sealed record HolidayDto(
    Guid Id,
    Guid HolidayCalendarId,
    DateTime HolidayDate,
    string Name,
    string HolidayType,
    bool IsPaid);

public sealed record HolidayCalendarDto(
    Guid Id,
    int Year,
    string Name,
    bool IsDefault,
    IReadOnlyList<HolidayDto> Holidays);

public sealed record LeaveTypeDto(
    Guid Id,
    string Code,
    string Name,
    string Category,
    bool IsPaid,
    bool DeductsBalance,
    bool RequiresAttachment,
    decimal DefaultQuotaDays,
    bool IsActive);

public sealed record LeavePolicyDto(
    Guid Id,
    Guid CompanyId,
    string CompanyName,
    Guid LeaveTypeId,
    string LeaveTypeName,
    decimal QuotaDays,
    bool CarryForwardAllowed,
    decimal MaxCarryForwardDays,
    int ExpiryMonth);

public sealed record TimeLeaveSetupDto(
    IReadOnlyList<ShiftDto> Shifts,
    IReadOnlyList<HolidayCalendarDto> HolidayCalendars,
    IReadOnlyList<LeaveTypeDto> LeaveTypes,
    IReadOnlyList<LeavePolicyDto> LeavePolicies);

// =========================================================================
// 2. ATTENDANCE CLOCK-IN/OUT, DAILY MONITOR & CORRECTIONS
// =========================================================================
public sealed record RecordAttendanceClockCommand(
    Guid? EmployeeId, // optional: defaults to ESS employee linked to current user
    string LogType,   // ClockIn | ClockOut
    decimal? Latitude,
    decimal? Longitude,
    string? Source,
    string? Notes) : ICommand<DailyAttendanceDto>;

public sealed record GetDailyAttendanceQuery(
    Guid? CompanyId = null,
    Guid? EmployeeId = null,
    DateTime? DateFrom = null,
    DateTime? DateTo = null,
    string? Status = null,
    string? Search = null,
    int Page = 1,
    int PageSize = 20) : IQuery<PagedResponse<DailyAttendanceDto>>;

public sealed record GetMyTodayAttendanceQuery(Guid? EmployeeId = null) : IQuery<MyTodayAttendanceDto>;

public sealed record DailyAttendanceDto(
    Guid Id,
    Guid EmployeeId,
    string EmployeeNo,
    string EmployeeName,
    Guid CompanyId,
    string CompanyName,
    DateTime WorkDate,
    string? ShiftCode,
    string? ShiftName,
    DateTime? ScheduledIn,
    DateTime? ScheduledOut,
    DateTime? ActualIn,
    DateTime? ActualOut,
    int LateMinutes,
    int EarlyOutMinutes,
    int WorkMinutes,
    int OvertimeMinutes,
    string AttendanceStatus,
    bool IsWithinGeofence,
    bool IsLockedForPayroll,
    string? Notes);

public sealed record MyTodayAttendanceDto(
    Guid? EmployeeId,
    string? EmployeeNo,
    string? EmployeeName,
    string? CompanyName,
    string? WorkLocationName,
    decimal? LocationLatitude,
    decimal? LocationLongitude,
    int GeofenceRadiusMeters,
    string? ShiftName,
    string? ShiftHours,
    DailyAttendanceDto? TodayRecord);

// Attendance Corrections (MenuCode: HR_ATTENDANCE_CORRECTION)
public sealed record GetAttendanceCorrectionsQuery(
    Guid? CompanyId = null,
    ApprovalStatus? Status = null,
    string? Search = null,
    int Page = 1,
    int PageSize = 15) : IQuery<AttendanceCorrectionListResultDto>;

public sealed record CreateAttendanceCorrectionCommand(
    Guid EmployeeId,
    DateTime WorkDate,
    DateTime? RequestedIn,
    DateTime? RequestedOut,
    string Reason,
    bool SubmitImmediately = false) : ICommand<AttendanceCorrectionItemDto>;

public sealed record DeleteAttendanceCorrectionCommand(Guid Id) : ICommand<bool>;
public sealed record SubmitAttendanceCorrectionCommand(Guid Id, string? Notes) : ICommand<AttendanceCorrectionItemDto>;
public sealed record ApproveAttendanceCorrectionCommand(Guid Id, string? Comments) : ICommand<AttendanceCorrectionItemDto>;
public sealed record RejectAttendanceCorrectionCommand(Guid Id, string Comments) : ICommand<AttendanceCorrectionItemDto>;
public sealed record VoidAttendanceCorrectionCommand(Guid Id, string Reason) : ICommand<AttendanceCorrectionItemDto>;

public sealed record WorkflowStatusCountsDto(int Draft, int Pending, int Approved, int Rejected, int Void);

public sealed record AttendanceCorrectionItemDto(
    Guid Id,
    string DocumentNumber,
    Guid EmployeeId,
    string EmployeeNo,
    string EmployeeName,
    string CompanyName,
    DateTime WorkDate,
    DateTime? RequestedIn,
    DateTime? RequestedOut,
    string Reason,
    bool IsAppliedToAttendance,
    ApprovalStatus ApprovalStatus,
    int CurrentStepOrder,
    int TotalSteps,
    Guid? ApprovalInstanceId,
    string? StatusRemarks,
    bool CanCurrentUserApprove);

public sealed record AttendanceCorrectionListResultDto(
    PagedResponse<AttendanceCorrectionItemDto> PageData,
    WorkflowStatusCountsDto Counts,
    bool MenuRequiresApproval,
    int MenuApprovalStepsCount);

// =========================================================================
// 3. APPROVABLE OVERTIME REQUESTS (MenuCode: HR_OVERTIME)
// =========================================================================
public sealed record GetOvertimeRequestsQuery(
    Guid? CompanyId = null,
    ApprovalStatus? Status = null,
    string? Search = null,
    int Page = 1,
    int PageSize = 15) : IQuery<OvertimeListResultDto>;

public sealed record CreateOvertimeRequestCommand(
    Guid EmployeeId,
    DateTime WorkDate,
    string StartTime, // "18:00"
    string EndTime,   // "21:00"
    string OvertimeType,
    string Reason,
    bool SubmitImmediately = false) : ICommand<OvertimeRequestItemDto>;

public sealed record DeleteOvertimeRequestCommand(Guid Id) : ICommand<bool>;
public sealed record SubmitOvertimeRequestCommand(Guid Id, string? Notes) : ICommand<OvertimeRequestItemDto>;
public sealed record ApproveOvertimeRequestCommand(Guid Id, string? Comments) : ICommand<OvertimeRequestItemDto>;
public sealed record RejectOvertimeRequestCommand(Guid Id, string Comments) : ICommand<OvertimeRequestItemDto>;
public sealed record VoidOvertimeRequestCommand(Guid Id, string Reason) : ICommand<OvertimeRequestItemDto>;

public sealed record OvertimeRequestItemDto(
    Guid Id,
    string DocumentNumber,
    Guid EmployeeId,
    string EmployeeNo,
    string EmployeeName,
    string CompanyName,
    DateTime WorkDate,
    string StartTime,
    string EndTime,
    decimal DurationHours,
    string OvertimeType,
    string Reason,
    bool IsAppliedToAttendance,
    ApprovalStatus ApprovalStatus,
    int CurrentStepOrder,
    int TotalSteps,
    Guid? ApprovalInstanceId,
    string? StatusRemarks,
    bool CanCurrentUserApprove);

public sealed record OvertimeListResultDto(
    PagedResponse<OvertimeRequestItemDto> PageData,
    WorkflowStatusCountsDto Counts,
    bool MenuRequiresApproval,
    int MenuApprovalStepsCount);

// =========================================================================
// 4. LEAVE MANAGEMENT — BALANCES, LEDGER & APPROVABLE REQUESTS (HR_LEAVE_REQUESTS)
// =========================================================================
public sealed record GetLeaveBalancesQuery(Guid? EmployeeId = null, Guid? CompanyId = null, int? Year = null) : IQuery<IReadOnlyList<LeaveBalanceDto>>;
public sealed record GetLeaveLedgerQuery(Guid LeaveBalanceId) : IQuery<IReadOnlyList<LeaveLedgerItemDto>>;

public sealed record GetLeaveRequestsQuery(
    Guid? CompanyId = null,
    Guid? EmployeeId = null,
    ApprovalStatus? Status = null,
    string? Search = null,
    int Page = 1,
    int PageSize = 15) : IQuery<LeaveRequestListResultDto>;

public sealed record CreateLeaveRequestCommand(
    Guid EmployeeId,
    Guid LeaveTypeId,
    DateTime StartDate,
    DateTime EndDate,
    string DayPortion, // FullDay | FirstHalf | SecondHalf
    string Reason,
    string? AttachmentUrl,
    bool SubmitImmediately = false) : ICommand<LeaveRequestItemDto>;

public sealed record DeleteLeaveRequestCommand(Guid Id) : ICommand<bool>;
public sealed record SubmitLeaveRequestCommand(Guid Id, string? Notes) : ICommand<LeaveRequestItemDto>;
public sealed record ApproveLeaveRequestCommand(Guid Id, string? Comments) : ICommand<LeaveRequestItemDto>;
public sealed record RejectLeaveRequestCommand(Guid Id, string Comments) : ICommand<LeaveRequestItemDto>;
public sealed record VoidLeaveRequestCommand(Guid Id, string Reason) : ICommand<LeaveRequestItemDto>;

public sealed record LeaveBalanceDto(
    Guid Id,
    Guid EmployeeId,
    string EmployeeNo,
    string EmployeeName,
    Guid LeaveTypeId,
    string LeaveTypeCode,
    string LeaveTypeName,
    int PeriodYear,
    decimal Entitlement,
    decimal CarryForward,
    decimal Taken,
    decimal PendingReserved,
    decimal AvailableBalance);

public sealed record LeaveLedgerItemDto(
    Guid Id,
    string EntryType,
    decimal DaysDelta,
    decimal BalanceAfter,
    string? Notes,
    string ActorName,
    DateTime CreatedAt);

public sealed record LeaveRequestItemDto(
    Guid Id,
    string DocumentNumber,
    Guid EmployeeId,
    string EmployeeNo,
    string EmployeeName,
    string CompanyName,
    Guid LeaveTypeId,
    string LeaveTypeCode,
    string LeaveTypeName,
    DateTime StartDate,
    DateTime EndDate,
    string DayPortion,
    decimal TotalDays,
    string Reason,
    string? AttachmentUrl,
    bool IsBalanceReserved,
    bool IsBalanceCommitted,
    ApprovalStatus ApprovalStatus,
    int CurrentStepOrder,
    int TotalSteps,
    Guid? ApprovalInstanceId,
    string? StatusRemarks,
    bool CanCurrentUserApprove);

public sealed record LeaveRequestListResultDto(
    PagedResponse<LeaveRequestItemDto> PageData,
    WorkflowStatusCountsDto Counts,
    bool MenuRequiresApproval,
    int MenuApprovalStepsCount);
