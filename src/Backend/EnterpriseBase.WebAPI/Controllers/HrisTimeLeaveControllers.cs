using EnterpriseBase.Application.Common.CQRS;
using EnterpriseBase.Application.Common.Models;
using EnterpriseBase.Application.Features.Hris;
using EnterpriseBase.Domain.Constants;
using EnterpriseBase.Domain.Entities;
using EnterpriseBase.WebAPI.Security;
using Microsoft.AspNetCore.Mvc;

namespace EnterpriseBase.WebAPI.Controllers;

[ApiController]
[Route("api/v1/hris/time-setup")]
[RequiresClientModule(ClientModules.HrisTimeLeave)]
public sealed class HrisTimeSetupController(IDispatcher dispatcher) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.Hris.TimeSetupView)]
    public async Task<ActionResult<ApiResponse<TimeLeaveSetupDto>>> GetSetup(
        [FromQuery] Guid? companyId = null,
        [FromQuery] int? year = null,
        CancellationToken ct = default)
        => Ok(ApiResponse<TimeLeaveSetupDto>.Ok(await dispatcher.QueryAsync<GetTimeLeaveSetupQuery, TimeLeaveSetupDto>(new GetTimeLeaveSetupQuery(companyId, year), ct)));

    [HttpPost("shifts")]
    [HasPermission(Permissions.Hris.TimeSetupManage)]
    public async Task<ActionResult<ApiResponse<ShiftDto>>> CreateShift([FromBody] CreateShiftCommand cmd, CancellationToken ct)
        => StatusCode(201, ApiResponse<ShiftDto>.Ok(await dispatcher.SendAsync<CreateShiftCommand, ShiftDto>(cmd, ct), "Shift created."));

    [HttpPost("holidays")]
    [HasPermission(Permissions.Hris.TimeSetupManage)]
    public async Task<ActionResult<ApiResponse<HolidayDto>>> CreateHoliday([FromBody] CreateHolidayCommand cmd, CancellationToken ct)
        => StatusCode(201, ApiResponse<HolidayDto>.Ok(await dispatcher.SendAsync<CreateHolidayCommand, HolidayDto>(cmd, ct), "Holiday added."));

    [HttpPost("leave-types")]
    [HasPermission(Permissions.Hris.TimeSetupManage)]
    public async Task<ActionResult<ApiResponse<LeaveTypeDto>>> CreateLeaveType([FromBody] CreateLeaveTypeCommand cmd, CancellationToken ct)
        => StatusCode(201, ApiResponse<LeaveTypeDto>.Ok(await dispatcher.SendAsync<CreateLeaveTypeCommand, LeaveTypeDto>(cmd, ct), "Leave type created."));
}

[ApiController]
[Route("api/v1/hris/attendance")]
[RequiresClientModule(ClientModules.HrisTimeLeave)]
public sealed class HrisAttendanceController(IDispatcher dispatcher) : ControllerBase
{
    [HttpGet("today")]
    [HasPermission(Permissions.Hris.AttendanceView)]
    public async Task<ActionResult<ApiResponse<MyTodayAttendanceDto>>> GetToday([FromQuery] Guid? employeeId = null, CancellationToken ct = default)
        => Ok(ApiResponse<MyTodayAttendanceDto>.Ok(await dispatcher.QueryAsync<GetMyTodayAttendanceQuery, MyTodayAttendanceDto>(new GetMyTodayAttendanceQuery(employeeId), ct)));

    [HttpPost("clock")]
    [HasPermission(Permissions.Hris.AttendanceClock)]
    public async Task<ActionResult<ApiResponse<DailyAttendanceDto>>> Clock([FromBody] RecordAttendanceClockCommand cmd, CancellationToken ct)
        => Ok(ApiResponse<DailyAttendanceDto>.Ok(await dispatcher.SendAsync<RecordAttendanceClockCommand, DailyAttendanceDto>(cmd, ct), $"{cmd.LogType} recorded."));

    [HttpGet("daily")]
    [HasPermission(Permissions.Hris.AttendanceView)]
    public async Task<ActionResult<ApiResponse<PagedResponse<DailyAttendanceDto>>>> GetDaily(
        [FromQuery] Guid? companyId = null,
        [FromQuery] Guid? employeeId = null,
        [FromQuery] DateTime? dateFrom = null,
        [FromQuery] DateTime? dateTo = null,
        [FromQuery] string? status = null,
        [FromQuery] string? search = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
        => Ok(ApiResponse<PagedResponse<DailyAttendanceDto>>.Ok(await dispatcher.QueryAsync<GetDailyAttendanceQuery, PagedResponse<DailyAttendanceDto>>(
            new GetDailyAttendanceQuery(companyId, employeeId, dateFrom, dateTo, status, search, page, pageSize), ct)));

    [HttpGet("corrections")]
    [HasPermission(Permissions.Hris.AttendanceView)]
    public async Task<ActionResult<ApiResponse<AttendanceCorrectionListResultDto>>> GetCorrections(
        [FromQuery] Guid? companyId = null,
        [FromQuery] ApprovalStatus? status = null,
        [FromQuery] string? search = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 15,
        CancellationToken ct = default)
        => Ok(ApiResponse<AttendanceCorrectionListResultDto>.Ok(await dispatcher.QueryAsync<GetAttendanceCorrectionsQuery, AttendanceCorrectionListResultDto>(
            new GetAttendanceCorrectionsQuery(companyId, status, search, page, pageSize), ct)));

    [HttpPost("corrections")]
    [HasPermission(Permissions.Hris.AttendanceCorrect)]
    public async Task<ActionResult<ApiResponse<AttendanceCorrectionItemDto>>> CreateCorrection([FromBody] CreateAttendanceCorrectionCommand cmd, CancellationToken ct)
        => StatusCode(201, ApiResponse<AttendanceCorrectionItemDto>.Ok(await dispatcher.SendAsync<CreateAttendanceCorrectionCommand, AttendanceCorrectionItemDto>(cmd, ct),
            cmd.SubmitImmediately ? "Correction submitted for approval." : "Correction saved as Draft."));

    [HttpDelete("corrections/{id:guid}")]
    [HasPermission(Permissions.Hris.AttendanceCorrect)]
    public async Task<ActionResult<ApiResponse<bool>>> DeleteCorrection(Guid id, CancellationToken ct)
        => Ok(ApiResponse<bool>.Ok(await dispatcher.SendAsync<DeleteAttendanceCorrectionCommand, bool>(new DeleteAttendanceCorrectionCommand(id), ct), "Draft correction deleted."));

    [HttpPost("corrections/{id:guid}/submit")]
    [HasPermission(Permissions.Hris.AttendanceCorrect)]
    public async Task<ActionResult<ApiResponse<AttendanceCorrectionItemDto>>> SubmitCorrection(Guid id, [FromBody] RemarksDto? req, CancellationToken ct)
        => Ok(ApiResponse<AttendanceCorrectionItemDto>.Ok(await dispatcher.SendAsync<SubmitAttendanceCorrectionCommand, AttendanceCorrectionItemDto>(new SubmitAttendanceCorrectionCommand(id, req?.Remarks), ct), "Correction submitted."));

    [HttpPost("corrections/{id:guid}/approve")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<AttendanceCorrectionItemDto>>> ApproveCorrection(Guid id, [FromBody] RemarksDto? req, CancellationToken ct)
        => Ok(ApiResponse<AttendanceCorrectionItemDto>.Ok(await dispatcher.SendAsync<ApproveAttendanceCorrectionCommand, AttendanceCorrectionItemDto>(new ApproveAttendanceCorrectionCommand(id, req?.Remarks), ct), "Correction approved."));

    [HttpPost("corrections/{id:guid}/reject")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<AttendanceCorrectionItemDto>>> RejectCorrection(Guid id, [FromBody] RemarksDto req, CancellationToken ct)
        => Ok(ApiResponse<AttendanceCorrectionItemDto>.Ok(await dispatcher.SendAsync<RejectAttendanceCorrectionCommand, AttendanceCorrectionItemDto>(new RejectAttendanceCorrectionCommand(id, req.Remarks ?? string.Empty), ct), "Correction rejected (Final)."));

    [HttpPost("corrections/{id:guid}/void")]
    [HasPermission(Permissions.Hris.AttendanceCorrect)]
    public async Task<ActionResult<ApiResponse<AttendanceCorrectionItemDto>>> VoidCorrection(Guid id, [FromBody] RemarksDto req, CancellationToken ct)
        => Ok(ApiResponse<AttendanceCorrectionItemDto>.Ok(await dispatcher.SendAsync<VoidAttendanceCorrectionCommand, AttendanceCorrectionItemDto>(new VoidAttendanceCorrectionCommand(id, req.Remarks ?? string.Empty), ct), "Correction voided (Final)."));

    public sealed record RemarksDto(string? Remarks);
}

[ApiController]
[Route("api/v1/hris/overtime")]
[RequiresClientModule(ClientModules.HrisTimeLeave)]
public sealed class HrisOvertimeController(IDispatcher dispatcher) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.Hris.OvertimeView)]
    public async Task<ActionResult<ApiResponse<OvertimeListResultDto>>> GetList(
        [FromQuery] Guid? companyId = null,
        [FromQuery] ApprovalStatus? status = null,
        [FromQuery] string? search = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 15,
        CancellationToken ct = default)
        => Ok(ApiResponse<OvertimeListResultDto>.Ok(await dispatcher.QueryAsync<GetOvertimeRequestsQuery, OvertimeListResultDto>(
            new GetOvertimeRequestsQuery(companyId, status, search, page, pageSize), ct)));

    [HttpPost]
    [HasPermission(Permissions.Hris.OvertimeCreate)]
    public async Task<ActionResult<ApiResponse<OvertimeRequestItemDto>>> Create([FromBody] CreateOvertimeRequestCommand cmd, CancellationToken ct)
        => StatusCode(201, ApiResponse<OvertimeRequestItemDto>.Ok(await dispatcher.SendAsync<CreateOvertimeRequestCommand, OvertimeRequestItemDto>(cmd, ct),
            cmd.SubmitImmediately ? "Overtime submitted for approval." : "Overtime saved as Draft."));

    [HttpDelete("{id:guid}")]
    [HasPermission(Permissions.Hris.OvertimeCreate)]
    public async Task<ActionResult<ApiResponse<bool>>> Delete(Guid id, CancellationToken ct)
        => Ok(ApiResponse<bool>.Ok(await dispatcher.SendAsync<DeleteOvertimeRequestCommand, bool>(new DeleteOvertimeRequestCommand(id), ct), "Draft overtime deleted."));

    [HttpPost("{id:guid}/submit")]
    [HasPermission(Permissions.Hris.OvertimeSubmit)]
    public async Task<ActionResult<ApiResponse<OvertimeRequestItemDto>>> Submit(Guid id, [FromBody] RemarksDto? req, CancellationToken ct)
        => Ok(ApiResponse<OvertimeRequestItemDto>.Ok(await dispatcher.SendAsync<SubmitOvertimeRequestCommand, OvertimeRequestItemDto>(new SubmitOvertimeRequestCommand(id, req?.Remarks), ct), "Overtime submitted."));

    [HttpPost("{id:guid}/approve")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<OvertimeRequestItemDto>>> Approve(Guid id, [FromBody] RemarksDto? req, CancellationToken ct)
        => Ok(ApiResponse<OvertimeRequestItemDto>.Ok(await dispatcher.SendAsync<ApproveOvertimeRequestCommand, OvertimeRequestItemDto>(new ApproveOvertimeRequestCommand(id, req?.Remarks), ct), "Overtime approved."));

    [HttpPost("{id:guid}/reject")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<OvertimeRequestItemDto>>> Reject(Guid id, [FromBody] RemarksDto req, CancellationToken ct)
        => Ok(ApiResponse<OvertimeRequestItemDto>.Ok(await dispatcher.SendAsync<RejectOvertimeRequestCommand, OvertimeRequestItemDto>(new RejectOvertimeRequestCommand(id, req.Remarks ?? string.Empty), ct), "Overtime rejected (Final)."));

    [HttpPost("{id:guid}/void")]
    [HasPermission(Permissions.Hris.OvertimeVoid)]
    public async Task<ActionResult<ApiResponse<OvertimeRequestItemDto>>> Void(Guid id, [FromBody] RemarksDto req, CancellationToken ct)
        => Ok(ApiResponse<OvertimeRequestItemDto>.Ok(await dispatcher.SendAsync<VoidOvertimeRequestCommand, OvertimeRequestItemDto>(new VoidOvertimeRequestCommand(id, req.Remarks ?? string.Empty), ct), "Overtime voided (Final) & attendance reverted."));

    public sealed record RemarksDto(string? Remarks);
}

[ApiController]
[Route("api/v1/hris/leave")]
[RequiresClientModule(ClientModules.HrisTimeLeave)]
public sealed class HrisLeaveController(IDispatcher dispatcher) : ControllerBase
{
    [HttpGet("balances")]
    [HasPermission(Permissions.Hris.LeaveView)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<LeaveBalanceDto>>>> GetBalances(
        [FromQuery] Guid? employeeId = null,
        [FromQuery] Guid? companyId = null,
        [FromQuery] int? year = null,
        CancellationToken ct = default)
        => Ok(ApiResponse<IReadOnlyList<LeaveBalanceDto>>.Ok(await dispatcher.QueryAsync<GetLeaveBalancesQuery, IReadOnlyList<LeaveBalanceDto>>(
            new GetLeaveBalancesQuery(employeeId, companyId, year), ct)));

    [HttpGet("balances/{balanceId:guid}/ledger")]
    [HasPermission(Permissions.Hris.LeaveView)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<LeaveLedgerItemDto>>>> GetLedger(Guid balanceId, CancellationToken ct)
        => Ok(ApiResponse<IReadOnlyList<LeaveLedgerItemDto>>.Ok(await dispatcher.QueryAsync<GetLeaveLedgerQuery, IReadOnlyList<LeaveLedgerItemDto>>(new GetLeaveLedgerQuery(balanceId), ct)));

    [HttpGet("requests")]
    [HasPermission(Permissions.Hris.LeaveView)]
    public async Task<ActionResult<ApiResponse<LeaveRequestListResultDto>>> GetRequests(
        [FromQuery] Guid? companyId = null,
        [FromQuery] Guid? employeeId = null,
        [FromQuery] ApprovalStatus? status = null,
        [FromQuery] string? search = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 15,
        CancellationToken ct = default)
        => Ok(ApiResponse<LeaveRequestListResultDto>.Ok(await dispatcher.QueryAsync<GetLeaveRequestsQuery, LeaveRequestListResultDto>(
            new GetLeaveRequestsQuery(companyId, employeeId, status, search, page, pageSize), ct)));

    [HttpPost("requests")]
    [HasPermission(Permissions.Hris.LeaveCreate)]
    public async Task<ActionResult<ApiResponse<LeaveRequestItemDto>>> Create([FromBody] CreateLeaveRequestCommand cmd, CancellationToken ct)
        => StatusCode(201, ApiResponse<LeaveRequestItemDto>.Ok(await dispatcher.SendAsync<CreateLeaveRequestCommand, LeaveRequestItemDto>(cmd, ct),
            cmd.SubmitImmediately ? "Leave request submitted & balance reserved." : "Leave request saved as Draft."));

    [HttpDelete("requests/{id:guid}")]
    [HasPermission(Permissions.Hris.LeaveCreate)]
    public async Task<ActionResult<ApiResponse<bool>>> Delete(Guid id, CancellationToken ct)
        => Ok(ApiResponse<bool>.Ok(await dispatcher.SendAsync<DeleteLeaveRequestCommand, bool>(new DeleteLeaveRequestCommand(id), ct), "Draft leave deleted."));

    [HttpPost("requests/{id:guid}/submit")]
    [HasPermission(Permissions.Hris.LeaveSubmit)]
    public async Task<ActionResult<ApiResponse<LeaveRequestItemDto>>> Submit(Guid id, [FromBody] RemarksDto? req, CancellationToken ct)
        => Ok(ApiResponse<LeaveRequestItemDto>.Ok(await dispatcher.SendAsync<SubmitLeaveRequestCommand, LeaveRequestItemDto>(new SubmitLeaveRequestCommand(id, req?.Remarks), ct), "Leave submitted & balance reserved."));

    [HttpPost("requests/{id:guid}/approve")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<LeaveRequestItemDto>>> Approve(Guid id, [FromBody] RemarksDto? req, CancellationToken ct)
        => Ok(ApiResponse<LeaveRequestItemDto>.Ok(await dispatcher.SendAsync<ApproveLeaveRequestCommand, LeaveRequestItemDto>(new ApproveLeaveRequestCommand(id, req?.Remarks), ct), "Leave step approved."));

    [HttpPost("requests/{id:guid}/reject")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<LeaveRequestItemDto>>> Reject(Guid id, [FromBody] RemarksDto req, CancellationToken ct)
        => Ok(ApiResponse<LeaveRequestItemDto>.Ok(await dispatcher.SendAsync<RejectLeaveRequestCommand, LeaveRequestItemDto>(new RejectLeaveRequestCommand(id, req.Remarks ?? string.Empty), ct), "Leave rejected (Final) & reserved balance released."));

    [HttpPost("requests/{id:guid}/void")]
    [HasPermission(Permissions.Hris.LeaveVoid)]
    public async Task<ActionResult<ApiResponse<LeaveRequestItemDto>>> Void(Guid id, [FromBody] RemarksDto req, CancellationToken ct)
        => Ok(ApiResponse<LeaveRequestItemDto>.Ok(await dispatcher.SendAsync<VoidLeaveRequestCommand, LeaveRequestItemDto>(new VoidLeaveRequestCommand(id, req.Remarks ?? string.Empty), ct), "Leave voided (Final) & balance auto-refunded."));

    public sealed record RemarksDto(string? Remarks);
}
