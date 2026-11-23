using System.Text;
using EnterpriseBase.Application.Common.CQRS;
using EnterpriseBase.Application.Common.Models;
using EnterpriseBase.Application.Features.Hris;
using EnterpriseBase.Domain.Constants;
using EnterpriseBase.Domain.Entities;
using EnterpriseBase.WebAPI.Security;
using Microsoft.AspNetCore.Mvc;

namespace EnterpriseBase.WebAPI.Controllers;

[ApiController]
[Route("api/v1/hris/analytics")]
[RequiresClientModule(ClientModules.HrisCore)]
public sealed class HrisAnalyticsController(IDispatcher dispatcher) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.Hris.AnalyticsView)]
    public async Task<ActionResult<ApiResponse<HrisAnalyticsDto>>> GetAnalytics(
        [FromQuery] Guid? companyId = null,
        CancellationToken ct = default)
        => Ok(ApiResponse<HrisAnalyticsDto>.Ok(
            await dispatcher.QueryAsync<GetHrisAnalyticsQuery, HrisAnalyticsDto>(new GetHrisAnalyticsQuery(companyId), ct)));
}

[ApiController]
[Route("api/v1/hris/benefits")]
[RequiresClientModule(ClientModules.HrisPayroll)]
public sealed class HrisBenefitsController(IDispatcher dispatcher) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.Hris.BenefitsView)]
    public async Task<ActionResult<ApiResponse<BenefitsOverviewDto>>> GetOverview(
        [FromQuery] Guid? companyId = null,
        [FromQuery] ApprovalStatus? status = null,
        CancellationToken ct = default)
        => Ok(ApiResponse<BenefitsOverviewDto>.Ok(
            await dispatcher.QueryAsync<GetBenefitsOverviewQuery, BenefitsOverviewDto>(new GetBenefitsOverviewQuery(companyId, status), ct)));

    [HttpPost("plans")]
    [HasPermission(Permissions.Hris.BenefitsManage)]
    public async Task<ActionResult<ApiResponse<BenefitPlanDto>>> CreatePlan([FromBody] CreateBenefitPlanCommand cmd, CancellationToken ct)
        => StatusCode(201, ApiResponse<BenefitPlanDto>.Ok(
            await dispatcher.SendAsync<CreateBenefitPlanCommand, BenefitPlanDto>(cmd, ct), "Benefit plan created."));

    [HttpPost("enrollments")]
    [HasPermission(Permissions.Hris.BenefitsManage)]
    public async Task<ActionResult<ApiResponse<BenefitEnrollmentItemDto>>> CreateEnrollment([FromBody] CreateBenefitEnrollmentCommand cmd, CancellationToken ct)
        => StatusCode(201, ApiResponse<BenefitEnrollmentItemDto>.Ok(
            await dispatcher.SendAsync<CreateBenefitEnrollmentCommand, BenefitEnrollmentItemDto>(cmd, ct),
            cmd.SubmitImmediately ? "Benefit enrollment submitted for approval." : "Benefit enrollment saved as Draft."));

    [HttpDelete("enrollments/{id:guid}")]
    [HasPermission(Permissions.Hris.BenefitsManage)]
    public async Task<ActionResult<ApiResponse<bool>>> DeleteEnrollment(Guid id, CancellationToken ct)
        => Ok(ApiResponse<bool>.Ok(await dispatcher.SendAsync<DeleteBenefitEnrollmentCommand, bool>(new DeleteBenefitEnrollmentCommand(id), ct), "Draft enrollment deleted."));

    [HttpPost("enrollments/{id:guid}/submit")]
    [HasPermission(Permissions.Hris.BenefitsSubmit)]
    public async Task<ActionResult<ApiResponse<BenefitEnrollmentItemDto>>> SubmitEnrollment(Guid id, [FromBody] RemarksDto? req, CancellationToken ct)
        => Ok(ApiResponse<BenefitEnrollmentItemDto>.Ok(await dispatcher.SendAsync<SubmitBenefitEnrollmentCommand, BenefitEnrollmentItemDto>(new SubmitBenefitEnrollmentCommand(id, req?.Remarks), ct), "Benefit enrollment submitted."));

    [HttpPost("enrollments/{id:guid}/approve")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<BenefitEnrollmentItemDto>>> ApproveEnrollment(Guid id, [FromBody] RemarksDto? req, CancellationToken ct)
        => Ok(ApiResponse<BenefitEnrollmentItemDto>.Ok(await dispatcher.SendAsync<ApproveBenefitEnrollmentCommand, BenefitEnrollmentItemDto>(new ApproveBenefitEnrollmentCommand(id, req?.Remarks), ct), "Benefit enrollment approved."));

    [HttpPost("enrollments/{id:guid}/reject")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<BenefitEnrollmentItemDto>>> RejectEnrollment(Guid id, [FromBody] RemarksDto req, CancellationToken ct)
        => Ok(ApiResponse<BenefitEnrollmentItemDto>.Ok(await dispatcher.SendAsync<RejectBenefitEnrollmentCommand, BenefitEnrollmentItemDto>(new RejectBenefitEnrollmentCommand(id, req.Remarks ?? string.Empty), ct), "Benefit enrollment rejected (Final)."));

    [HttpPost("enrollments/{id:guid}/void")]
    [HasPermission(Permissions.Hris.BenefitsVoid)]
    public async Task<ActionResult<ApiResponse<BenefitEnrollmentItemDto>>> VoidEnrollment(Guid id, [FromBody] RemarksDto req, CancellationToken ct)
        => Ok(ApiResponse<BenefitEnrollmentItemDto>.Ok(await dispatcher.SendAsync<VoidBenefitEnrollmentCommand, BenefitEnrollmentItemDto>(new VoidBenefitEnrollmentCommand(id, req.Remarks ?? string.Empty), ct), "Benefit enrollment voided (Final)."));

    public sealed record RemarksDto(string? Remarks);
}
