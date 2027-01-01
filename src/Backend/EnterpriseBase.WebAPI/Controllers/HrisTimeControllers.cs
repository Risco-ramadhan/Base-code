using EnterpriseBase.Application.Common.CQRS;
using EnterpriseBase.Application.Common.Models;
using EnterpriseBase.Application.Features.HrisTime;
using EnterpriseBase.Domain.Constants;
using EnterpriseBase.Domain.Entities;
using EnterpriseBase.WebAPI.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EnterpriseBase.WebAPI.Controllers;

[ApiController]
[Route("api/v1/hris")]
[RequiresClientModule(ClientModules.HrisTime)]
public sealed class HrisTimeController(IDispatcher dispatcher) : ControllerBase
{
    // =========================================================================
    // 1. Shifts, Work Schedules, Cyclic Roster & Holidays
    // =========================================================================
    [HttpGet("shifts")]
    [HasPermission(Permissions.HrisTime.TimeView)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<ShiftDefinitionDto>>>> GetShifts(CancellationToken ct)
    {
        var result = await dispatcher.QueryAsync<GetShiftDefinitionsQuery, IReadOnlyList<ShiftDefinitionDto>>(
            new GetShiftDefinitionsQuery(), ct);
        return Ok(ApiResponse<IReadOnlyList<ShiftDefinitionDto>>.Ok(result));
    }

    [HttpPost("shifts")]
    [HasPermission(Permissions.HrisTime.ManageShifts)]
    public async Task<ActionResult<ApiResponse<ShiftDefinitionDto>>> SaveShift(
        [FromBody] SaveShiftDefinitionCommand cmd, CancellationToken ct)
    {
        var result = await dispatcher.SendAsync<SaveShiftDefinitionCommand, ShiftDefinitionDto>(cmd, ct);
        return Ok(ApiResponse<ShiftDefinitionDto>.Ok(result, cmd.Id.HasValue ? "Shift updated." : "Shift created."));
    }

    [HttpDelete("shifts/{id:guid}")]
    [HasPermission(Permissions.HrisTime.ManageShifts)]
    public async Task<ActionResult<ApiResponse<bool>>> DeleteShift(Guid id, CancellationToken ct)
    {
        var result = await dispatcher.SendAsync<DeleteShiftDefinitionCommand, bool>(new DeleteShiftDefinitionCommand(id), ct);
        return Ok(ApiResponse<bool>.Ok(result, "Shift deleted."));
    }

    [HttpGet("work-schedules")]
    [HasPermission(Permissions.HrisTime.TimeView)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<WorkScheduleDto>>>> GetWorkSchedules(CancellationToken ct)
    {
        var result = await dispatcher.QueryAsync<GetWorkSchedulesQuery, IReadOnlyList<WorkScheduleDto>>(
            new GetWorkSchedulesQuery(), ct);
        return Ok(ApiResponse<IReadOnlyList<WorkScheduleDto>>.Ok(result));
    }

    [HttpPost("work-schedules")]
    [HasPermission(Permissions.HrisTime.ManageShifts)]
    public async Task<ActionResult<ApiResponse<WorkScheduleDto>>> SaveWorkSchedule(
        [FromBody] SaveWorkScheduleCommand cmd, CancellationToken ct)
    {
        var result = await dispatcher.SendAsync<SaveWorkScheduleCommand, WorkScheduleDto>(cmd, ct);
        return Ok(ApiResponse<WorkScheduleDto>.Ok(result, cmd.Id.HasValue ? "Work schedule updated." : "Work schedule created."));
    }

    [HttpPost("employee-schedules")]
    [HasPermission(Permissions.HrisTime.ManageShifts)]
    public async Task<ActionResult<ApiResponse<bool>>> AssignEmployeeSchedule(
        [FromBody] AssignEmployeeScheduleCommand cmd, CancellationToken ct)
    {
        var result = await dispatcher.SendAsync<AssignEmployeeScheduleCommand, bool>(cmd, ct);
        return Ok(ApiResponse<bool>.Ok(result, "Employee schedule assigned."));
    }

    [HttpGet("roster")]
    [HasPermission(Permissions.HrisTime.TimeView)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<RosterEmployeeRowDto>>>> GetRosterMatrix(
        [FromQuery] DateOnly fromDate,
        [FromQuery] DateOnly toDate,
        [FromQuery] Guid? orgUnitId = null,
        CancellationToken ct = default)
    {
        var result = await dispatcher.QueryAsync<GetRosterMatrixQuery, IReadOnlyList<RosterEmployeeRowDto>>(
            new GetRosterMatrixQuery(fromDate, toDate, orgUnitId), ct);
        return Ok(ApiResponse<IReadOnlyList<RosterEmployeeRowDto>>.Ok(result));
    }

    [HttpPost("roster/override")]
    [HasPermission(Permissions.HrisTime.ManageShifts)]
    public async Task<ActionResult<ApiResponse<bool>>> SaveRosterOverride(
        [FromBody] SaveRosterOverrideCommand cmd, CancellationToken ct)
    {
        var result = await dispatcher.SendAsync<SaveRosterOverrideCommand, bool>(cmd, ct);
        return Ok(ApiResponse<bool>.Ok(result, "Roster override saved."));
    }

    [HttpGet("holidays")]
    [HasPermission(Permissions.HrisTime.TimeView)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<HolidayDto>>>> GetHolidays(
        [FromQuery] int? year = null, CancellationToken ct = default)
    {
        var result = await dispatcher.QueryAsync<GetHolidaysQuery, IReadOnlyList<HolidayDto>>(
            new GetHolidaysQuery(year), ct);
        return Ok(ApiResponse<IReadOnlyList<HolidayDto>>.Ok(result));
    }

    [HttpPost("holidays")]
    [HasPermission(Permissions.HrisTime.ManageShifts)]
    public async Task<ActionResult<ApiResponse<HolidayDto>>> CreateHoliday(
        [FromBody] CreateHolidayCommand cmd, CancellationToken ct)
    {
        var result = await dispatcher.SendAsync<CreateHolidayCommand, HolidayDto>(cmd, ct);
        return StatusCode(StatusCodes.Status201Created, ApiResponse<HolidayDto>.Ok(result, "Holiday created."));
    }

    [HttpDelete("holidays/{id:guid}")]
    [HasPermission(Permissions.HrisTime.ManageShifts)]
    public async Task<ActionResult<ApiResponse<bool>>> DeleteHoliday(Guid id, CancellationToken ct)
    {
        var result = await dispatcher.SendAsync<DeleteHolidayCommand, bool>(new DeleteHolidayCommand(id), ct);
        return Ok(ApiResponse<bool>.Ok(result, "Holiday deleted."));
    }

    // =========================================================================
    // 2. Attendance Devices & Hardware Bridge (X-Device-Key)
    // =========================================================================
    [HttpGet("attendance/devices")]
    [HasPermission(Permissions.HrisTime.ManageDevices)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<AttendanceDeviceDto>>>> GetDevices(CancellationToken ct)
    {
        var result = await dispatcher.QueryAsync<GetAttendanceDevicesQuery, IReadOnlyList<AttendanceDeviceDto>>(
            new GetAttendanceDevicesQuery(), ct);
        return Ok(ApiResponse<IReadOnlyList<AttendanceDeviceDto>>.Ok(result));
    }

    [HttpPost("attendance/devices")]
    [HasPermission(Permissions.HrisTime.ManageDevices)]
    public async Task<ActionResult<ApiResponse<AttendanceDeviceCreatedDto>>> CreateDevice(
        [FromBody] CreateAttendanceDeviceCommand cmd, CancellationToken ct)
    {
        var result = await dispatcher.SendAsync<CreateAttendanceDeviceCommand, AttendanceDeviceCreatedDto>(cmd, ct);
        return StatusCode(StatusCodes.Status201Created, ApiResponse<AttendanceDeviceCreatedDto>.Ok(
            result, "Device registered. Save the API key now; it will not be shown again."));
    }

    [HttpPost("attendance/devices/{id:guid}/rotate-key")]
    [HasPermission(Permissions.HrisTime.ManageDevices)]
    public async Task<ActionResult<ApiResponse<AttendanceDeviceCreatedDto>>> RotateDeviceKey(Guid id, CancellationToken ct)
    {
        var result = await dispatcher.SendAsync<RotateDeviceKeyCommand, AttendanceDeviceCreatedDto>(
            new RotateDeviceKeyCommand(id), ct);
        return Ok(ApiResponse<AttendanceDeviceCreatedDto>.Ok(
            result, "Device API key rotated. Save the new key now; it will not be shown again."));
    }

    [HttpDelete("attendance/devices/{id:guid}")]
    [HasPermission(Permissions.HrisTime.ManageDevices)]
    public async Task<ActionResult<ApiResponse<bool>>> DeleteDevice(Guid id, CancellationToken ct)
    {
        var result = await dispatcher.SendAsync<DeleteAttendanceDeviceCommand, bool>(
            new DeleteAttendanceDeviceCommand(id), ct);
        return Ok(ApiResponse<bool>.Ok(result, "Device removed."));
    }

    /// <summary>
    /// Biometric hardware bridge endpoint (ZKTeco ADMS / Fingerspot / Hikvision agent).
    /// Authenticated via X-Device-Key header (no user JWT required).
    /// </summary>
    [HttpPost("attendance/devices/ingest")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<PunchIngestResultDto>>>> DeviceIngest(
        [FromHeader(Name = "X-Device-Key")] string? apiKey,
        [FromBody] DeviceIngestRequest req,
        CancellationToken ct)
    {
        var effectiveKey = string.IsNullOrWhiteSpace(apiKey) ? req.ApiKey : apiKey;
        if (string.IsNullOrWhiteSpace(effectiveKey))
            return Unauthorized(ApiResponse<IReadOnlyList<PunchIngestResultDto>>.Fail("Missing X-Device-Key header."));

        var result = await dispatcher.SendAsync<DeviceIngestCommand, IReadOnlyList<PunchIngestResultDto>>(
            new DeviceIngestCommand(effectiveKey, req.SerialNumber, req.Punches), ct);
        return Ok(ApiResponse<IReadOnlyList<PunchIngestResultDto>>.Ok(result, $"Processed {result.Count} punch(es)."));
    }

    [HttpPost("attendance/devices/heartbeat")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<bool>>> DeviceHeartbeat(
        [FromHeader(Name = "X-Device-Key")] string? apiKey,
        [FromBody] DeviceHeartbeatRequest? req,
        CancellationToken ct)
    {
        var effectiveKey = string.IsNullOrWhiteSpace(apiKey) ? req?.ApiKey : apiKey;
        if (string.IsNullOrWhiteSpace(effectiveKey))
            return Unauthorized(ApiResponse<bool>.Fail("Missing X-Device-Key header."));

        var result = await dispatcher.SendAsync<DeviceHeartbeatCommand, bool>(
            new DeviceHeartbeatCommand(effectiveKey, req?.SerialNumber), ct);
        return Ok(ApiResponse<bool>.Ok(result, "Heartbeat recorded."));
    }

    // =========================================================================
    // 3. Mobile Native / Web ESS Punch & Batch Sync
    // =========================================================================
    [HttpPost("attendance/mobile/punch")]
    [Authorize]
    public async Task<ActionResult<ApiResponse<PunchIngestResultDto>>> MobilePunch(
        [FromBody] MobilePunchCommand cmd, CancellationToken ct)
    {
        var result = await dispatcher.SendAsync<MobilePunchCommand, PunchIngestResultDto>(cmd, ct);
        return Ok(ApiResponse<PunchIngestResultDto>.Ok(result, result.Message ?? result.Status));
    }

    [HttpPost("attendance/mobile/sync-batch")]
    [Authorize]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<PunchIngestResultDto>>>> MobileBatchSync(
        [FromBody] MobileBatchSyncCommand cmd, CancellationToken ct)
    {
        var result = await dispatcher.SendAsync<MobileBatchSyncCommand, IReadOnlyList<PunchIngestResultDto>>(cmd, ct);
        return Ok(ApiResponse<IReadOnlyList<PunchIngestResultDto>>.Ok(result, $"Synced {result.Count} offline event(s)."));
    }

    // =========================================================================
    // 4. Raw Logs, Daily Summaries, Inspector, Recalculate & Payroll Lock
    // =========================================================================
    [HttpGet("attendance/raw-logs")]
    [HasPermission(Permissions.HrisTime.TimeView)]
    public async Task<ActionResult<ApiResponse<PagedResponse<RawLogItemDto>>>> GetRawLogs(
        [FromQuery] Guid? employeeId = null,
        [FromQuery] DateOnly? fromDate = null,
        [FromQuery] DateOnly? toDate = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 30,
        CancellationToken ct = default)
    {
        var result = await dispatcher.QueryAsync<GetRawLogsQuery, PagedResponse<RawLogItemDto>>(
            new GetRawLogsQuery(employeeId, fromDate, toDate, page, pageSize), ct);
        return Ok(ApiResponse<PagedResponse<RawLogItemDto>>.Ok(result));
    }

    [HttpGet("attendance/daily")]
    [HasPermission(Permissions.HrisTime.TimeView)]
    public async Task<ActionResult<ApiResponse<DailyAttendanceListResultDto>>> GetDailySummaries(
        [FromQuery] DateOnly fromDate,
        [FromQuery] DateOnly toDate,
        [FromQuery] Guid? employeeId = null,
        [FromQuery] Guid? orgUnitId = null,
        [FromQuery] Guid? workLocationId = null,
        [FromQuery] string? status = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 30,
        CancellationToken ct = default)
    {
        var result = await dispatcher.QueryAsync<GetDailySummariesQuery, DailyAttendanceListResultDto>(
            new GetDailySummariesQuery(fromDate, toDate, employeeId, orgUnitId, workLocationId, status, page, pageSize), ct);
        return Ok(ApiResponse<DailyAttendanceListResultDto>.Ok(result));
    }

    [HttpGet("attendance/inspector")]
    [HasPermission(Permissions.HrisTime.TimeView)]
    public async Task<ActionResult<ApiResponse<DailyInspectorDto>>> GetDailyInspector(
        [FromQuery] Guid employeeId,
        [FromQuery] DateOnly workDate,
        CancellationToken ct = default)
    {
        var result = await dispatcher.QueryAsync<GetDailyInspectorQuery, DailyInspectorDto>(
            new GetDailyInspectorQuery(employeeId, workDate), ct);
        return Ok(ApiResponse<DailyInspectorDto>.Ok(result));
    }

    [HttpPost("attendance/recalculate")]
    [HasPermission(Permissions.HrisTime.ManageAttendance)]
    public async Task<ActionResult<ApiResponse<int>>> RecalculateAttendance(
        [FromBody] RecalculateAttendanceCommand cmd, CancellationToken ct)
    {
        var count = await dispatcher.SendAsync<RecalculateAttendanceCommand, int>(cmd, ct);
        return Ok(ApiResponse<int>.Ok(count, $"Recalculated {count} daily attendance record(s)."));
    }

    [HttpPost("attendance/lock")]
    [HasPermission(Permissions.HrisTime.LockAttendance)]
    public async Task<ActionResult<ApiResponse<int>>> LockAttendancePeriod(
        [FromBody] LockAttendancePeriodCommand cmd, CancellationToken ct)
    {
        var count = await dispatcher.SendAsync<LockAttendancePeriodCommand, int>(cmd, ct);
        return Ok(ApiResponse<int>.Ok(count, $"Locked {count} record(s) for payroll."));
    }

    // =========================================================================
    // 5. Attendance Corrections (Approvable)
    // =========================================================================
    [HttpGet("attendance/corrections")]
    [HasPermission(Permissions.HrisTime.TimeView)]
    public async Task<ActionResult<ApiResponse<PagedResponse<AttendanceCorrectionDto>>>> GetCorrections(
        [FromQuery] ApprovalStatus? status = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 15,
        CancellationToken ct = default)
    {
        var result = await dispatcher.QueryAsync<GetAttendanceCorrectionsQuery, PagedResponse<AttendanceCorrectionDto>>(
            new GetAttendanceCorrectionsQuery(status, page, pageSize), ct);
        return Ok(ApiResponse<PagedResponse<AttendanceCorrectionDto>>.Ok(result));
    }

    [HttpPost("attendance/corrections")]
    [HasPermission(Permissions.HrisTime.TimeView)]
    public async Task<ActionResult<ApiResponse<AttendanceCorrectionDto>>> CreateCorrection(
        [FromBody] CreateAttendanceCorrectionCommand cmd, CancellationToken ct)
    {
        var result = await dispatcher.SendAsync<CreateAttendanceCorrectionCommand, AttendanceCorrectionDto>(cmd, ct);
        return StatusCode(StatusCodes.Status201Created, ApiResponse<AttendanceCorrectionDto>.Ok(result, "Correction request created."));
    }

    [HttpPost("attendance/corrections/{id:guid}/submit")]
    [HasPermission(Permissions.HrisTime.TimeView)]
    public async Task<ActionResult<ApiResponse<AttendanceCorrectionDto>>> SubmitCorrection(Guid id, CancellationToken ct)
    {
        var result = await dispatcher.SendAsync<SubmitAttendanceCorrectionCommand, AttendanceCorrectionDto>(
            new SubmitAttendanceCorrectionCommand(id), ct);
        return Ok(ApiResponse<AttendanceCorrectionDto>.Ok(result, "Correction submitted for approval."));
    }

    [HttpPost("attendance/corrections/{id:guid}/act")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<AttendanceCorrectionDto>>> ActOnCorrection(
        Guid id, [FromBody] ApprovalDecisionRequest req, CancellationToken ct)
    {
        var result = await dispatcher.SendAsync<ActOnAttendanceCorrectionCommand, AttendanceCorrectionDto>(
            new ActOnAttendanceCorrectionCommand(id, req.Decision, req.Comments), ct);
        return Ok(ApiResponse<AttendanceCorrectionDto>.Ok(result, $"Correction {req.Decision.ToLowerInvariant()}."));
    }

    public sealed record DeviceIngestRequest(string? ApiKey, string? SerialNumber, IReadOnlyList<DevicePunchItemDto> Punches);
    public sealed record DeviceHeartbeatRequest(string? ApiKey, string? SerialNumber);
    public sealed record ApprovalDecisionRequest(string Decision, string? Comments);
}

[ApiController]
[Route("api/v1/hris")]
[RequiresClientModule(ClientModules.HrisTime)]
public sealed class HrisLeaveOvertimeController(IDispatcher dispatcher) : ControllerBase
{
    // =========================================================================
    // 1. Leave Types, Policies, Double-Entry Ledger & Requests
    // =========================================================================
    [HttpGet("leave/types")]
    [HasPermission(Permissions.HrisTime.LeaveView)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<LeaveTypeDto>>>> GetLeaveTypes(CancellationToken ct)
    {
        var result = await dispatcher.QueryAsync<GetLeaveTypesQuery, IReadOnlyList<LeaveTypeDto>>(
            new GetLeaveTypesQuery(), ct);
        return Ok(ApiResponse<IReadOnlyList<LeaveTypeDto>>.Ok(result));
    }

    [HttpPost("leave/types")]
    [HasPermission(Permissions.HrisTime.LeaveManagePolicies)]
    public async Task<ActionResult<ApiResponse<LeaveTypeDto>>> SaveLeaveType(
        [FromBody] SaveLeaveTypeCommand cmd, CancellationToken ct)
    {
        var result = await dispatcher.SendAsync<SaveLeaveTypeCommand, LeaveTypeDto>(cmd, ct);
        return Ok(ApiResponse<LeaveTypeDto>.Ok(result, cmd.Id.HasValue ? "Leave type updated." : "Leave type created."));
    }

    [HttpGet("leave/policies")]
    [HasPermission(Permissions.HrisTime.LeaveView)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<LeavePolicyDto>>>> GetLeavePolicies(CancellationToken ct)
    {
        var result = await dispatcher.QueryAsync<GetLeavePoliciesQuery, IReadOnlyList<LeavePolicyDto>>(
            new GetLeavePoliciesQuery(), ct);
        return Ok(ApiResponse<IReadOnlyList<LeavePolicyDto>>.Ok(result));
    }

    [HttpPost("leave/policies")]
    [HasPermission(Permissions.HrisTime.LeaveManagePolicies)]
    public async Task<ActionResult<ApiResponse<LeavePolicyDto>>> SaveLeavePolicy(
        [FromBody] SaveLeavePolicyCommand cmd, CancellationToken ct)
    {
        var result = await dispatcher.SendAsync<SaveLeavePolicyCommand, LeavePolicyDto>(cmd, ct);
        return Ok(ApiResponse<LeavePolicyDto>.Ok(result, cmd.Id.HasValue ? "Leave policy updated." : "Leave policy created."));
    }

    [HttpGet("leave/balances")]
    [HasPermission(Permissions.HrisTime.LeaveView)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<LeaveBalanceDto>>>> GetLeaveBalances(
        [FromQuery] Guid? employeeId = null, CancellationToken ct = default)
    {
        var result = await dispatcher.QueryAsync<GetLeaveBalancesQuery, IReadOnlyList<LeaveBalanceDto>>(
            new GetLeaveBalancesQuery(employeeId), ct);
        return Ok(ApiResponse<IReadOnlyList<LeaveBalanceDto>>.Ok(result));
    }

    [HttpGet("leave/ledger")]
    [HasPermission(Permissions.HrisTime.LeaveView)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<LeaveLedgerEntryDto>>>> GetLeaveLedger(
        [FromQuery] Guid employeeId, [FromQuery] Guid? leaveTypeId = null, CancellationToken ct = default)
    {
        var result = await dispatcher.QueryAsync<GetLeaveLedgerQuery, IReadOnlyList<LeaveLedgerEntryDto>>(
            new GetLeaveLedgerQuery(employeeId, leaveTypeId), ct);
        return Ok(ApiResponse<IReadOnlyList<LeaveLedgerEntryDto>>.Ok(result));
    }

    [HttpPost("leave/adjustments")]
    [HasPermission(Permissions.HrisTime.LeaveAdjustBalance)]
    public async Task<ActionResult<ApiResponse<LeaveLedgerEntryDto>>> PostLeaveAdjustment(
        [FromBody] PostLeaveAdjustmentCommand cmd, CancellationToken ct)
    {
        var result = await dispatcher.SendAsync<PostLeaveAdjustmentCommand, LeaveLedgerEntryDto>(cmd, ct);
        return StatusCode(StatusCodes.Status201Created, ApiResponse<LeaveLedgerEntryDto>.Ok(result, "Ledger adjustment posted."));
    }

    [HttpPost("leave/run-accrual")]
    [HasPermission(Permissions.HrisTime.LeaveManagePolicies)]
    public async Task<ActionResult<ApiResponse<int>>> RunLeaveAccrual(
        [FromBody] RunLeaveAccrualCommand cmd, CancellationToken ct)
    {
        var count = await dispatcher.SendAsync<RunLeaveAccrualCommand, int>(cmd, ct);
        return Ok(ApiResponse<int>.Ok(count, $"Processed {count} accrual ledger entries."));
    }

    [HttpGet("leave/requests")]
    [HasPermission(Permissions.HrisTime.LeaveView)]
    public async Task<ActionResult<ApiResponse<PagedResponse<LeaveRequestDto>>>> GetLeaveRequests(
        [FromQuery] ApprovalStatus? status = null,
        [FromQuery] Guid? employeeId = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 15,
        CancellationToken ct = default)
    {
        var result = await dispatcher.QueryAsync<GetLeaveRequestsQuery, PagedResponse<LeaveRequestDto>>(
            new GetLeaveRequestsQuery(status, employeeId, page, pageSize), ct);
        return Ok(ApiResponse<PagedResponse<LeaveRequestDto>>.Ok(result));
    }

    [HttpPost("leave/requests")]
    [HasPermission(Permissions.HrisTime.LeaveRequest)]
    public async Task<ActionResult<ApiResponse<LeaveRequestDto>>> CreateLeaveRequest(
        [FromBody] CreateLeaveRequestCommand cmd, CancellationToken ct)
    {
        var result = await dispatcher.SendAsync<CreateLeaveRequestCommand, LeaveRequestDto>(cmd, ct);
        return StatusCode(StatusCodes.Status201Created, ApiResponse<LeaveRequestDto>.Ok(result, "Leave request created."));
    }

    [HttpPost("leave/requests/{id:guid}/submit")]
    [HasPermission(Permissions.HrisTime.LeaveRequest)]
    public async Task<ActionResult<ApiResponse<LeaveRequestDto>>> SubmitLeaveRequest(Guid id, CancellationToken ct)
    {
        var result = await dispatcher.SendAsync<SubmitLeaveRequestCommand, LeaveRequestDto>(
            new SubmitLeaveRequestCommand(id), ct);
        return Ok(ApiResponse<LeaveRequestDto>.Ok(result, "Leave request submitted."));
    }

    [HttpPost("leave/requests/{id:guid}/act")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<LeaveRequestDto>>> ActOnLeaveRequest(
        Guid id, [FromBody] HrisTimeController.ApprovalDecisionRequest req, CancellationToken ct)
    {
        var result = await dispatcher.SendAsync<ActOnLeaveRequestCommand, LeaveRequestDto>(
            new ActOnLeaveRequestCommand(id, req.Decision, req.Comments), ct);
        return Ok(ApiResponse<LeaveRequestDto>.Ok(result, $"Leave request {req.Decision.ToLowerInvariant()}."));
    }

    [HttpPost("leave/requests/{id:guid}/void")]
    [HasPermission(Permissions.HrisTime.LeaveAdjustBalance)]
    public async Task<ActionResult<ApiResponse<LeaveRequestDto>>> VoidLeaveRequest(
        Guid id, [FromBody] VoidRequestBody req, CancellationToken ct)
    {
        var result = await dispatcher.SendAsync<VoidLeaveRequestCommand, LeaveRequestDto>(
            new VoidLeaveRequestCommand(id, req.Reason), ct);
        return Ok(ApiResponse<LeaveRequestDto>.Ok(result, "Leave request voided and ledger reversed."));
    }

    // =========================================================================
    // 2. Overtime (PP 35/2021 & Custom SPL)
    // =========================================================================
    [HttpGet("overtime/policies")]
    [HasPermission(Permissions.HrisTime.OvertimeView)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<OvertimePolicyDto>>>> GetOvertimePolicies(CancellationToken ct)
    {
        var result = await dispatcher.QueryAsync<GetOvertimePoliciesQuery, IReadOnlyList<OvertimePolicyDto>>(
            new GetOvertimePoliciesQuery(), ct);
        return Ok(ApiResponse<IReadOnlyList<OvertimePolicyDto>>.Ok(result));
    }

    [HttpPost("overtime/policies")]
    [HasPermission(Permissions.HrisTime.OvertimeManagePolicies)]
    public async Task<ActionResult<ApiResponse<OvertimePolicyDto>>> SaveOvertimePolicy(
        [FromBody] SaveOvertimePolicyCommand cmd, CancellationToken ct)
    {
        var result = await dispatcher.SendAsync<SaveOvertimePolicyCommand, OvertimePolicyDto>(cmd, ct);
        return Ok(ApiResponse<OvertimePolicyDto>.Ok(result, cmd.Id.HasValue ? "Overtime policy updated." : "Overtime policy created."));
    }

    [HttpGet("overtime/requests")]
    [HasPermission(Permissions.HrisTime.OvertimeView)]
    public async Task<ActionResult<ApiResponse<PagedResponse<OvertimeRequestDto>>>> GetOvertimeRequests(
        [FromQuery] ApprovalStatus? status = null,
        [FromQuery] Guid? employeeId = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 15,
        CancellationToken ct = default)
    {
        var result = await dispatcher.QueryAsync<GetOvertimeRequestsQuery, PagedResponse<OvertimeRequestDto>>(
            new GetOvertimeRequestsQuery(status, employeeId, page, pageSize), ct);
        return Ok(ApiResponse<PagedResponse<OvertimeRequestDto>>.Ok(result));
    }

    [HttpPost("overtime/requests")]
    [HasPermission(Permissions.HrisTime.OvertimeRequest)]
    public async Task<ActionResult<ApiResponse<OvertimeRequestDto>>> CreateOvertimeRequest(
        [FromBody] CreateOvertimeRequestCommand cmd, CancellationToken ct)
    {
        var result = await dispatcher.SendAsync<CreateOvertimeRequestCommand, OvertimeRequestDto>(cmd, ct);
        return StatusCode(StatusCodes.Status201Created, ApiResponse<OvertimeRequestDto>.Ok(result, "Overtime request created."));
    }

    [HttpPost("overtime/requests/{id:guid}/submit")]
    [HasPermission(Permissions.HrisTime.OvertimeRequest)]
    public async Task<ActionResult<ApiResponse<OvertimeRequestDto>>> SubmitOvertimeRequest(Guid id, CancellationToken ct)
    {
        var result = await dispatcher.SendAsync<SubmitOvertimeRequestCommand, OvertimeRequestDto>(
            new SubmitOvertimeRequestCommand(id), ct);
        return Ok(ApiResponse<OvertimeRequestDto>.Ok(result, "Overtime request submitted."));
    }

    [HttpPost("overtime/requests/{id:guid}/act")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<OvertimeRequestDto>>> ActOnOvertimeRequest(
        Guid id, [FromBody] HrisTimeController.ApprovalDecisionRequest req, CancellationToken ct)
    {
        var result = await dispatcher.SendAsync<ActOnOvertimeRequestCommand, OvertimeRequestDto>(
            new ActOnOvertimeRequestCommand(id, req.Decision, req.Comments), ct);
        return Ok(ApiResponse<OvertimeRequestDto>.Ok(result, $"Overtime request {req.Decision.ToLowerInvariant()}."));
    }

    [HttpPost("overtime/requests/{id:guid}/void")]
    [HasPermission(Permissions.HrisTime.OvertimeManagePolicies)]
    public async Task<ActionResult<ApiResponse<OvertimeRequestDto>>> VoidOvertimeRequest(
        Guid id, [FromBody] VoidRequestBody req, CancellationToken ct)
    {
        var result = await dispatcher.SendAsync<VoidOvertimeRequestCommand, OvertimeRequestDto>(
            new VoidOvertimeRequestCommand(id, req.Reason), ct);
        return Ok(ApiResponse<OvertimeRequestDto>.Ok(result, "Overtime request voided."));
    }

    public sealed record VoidRequestBody(string Reason);
}
