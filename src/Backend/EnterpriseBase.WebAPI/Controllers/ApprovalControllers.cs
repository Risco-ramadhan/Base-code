using EnterpriseBase.Application.Common.CQRS;
using EnterpriseBase.Application.Common.Models;
using EnterpriseBase.Application.Features.Approvals;
using EnterpriseBase.Domain.Constants;
using EnterpriseBase.Domain.Entities;
using EnterpriseBase.WebAPI.Security;
using Microsoft.AspNetCore.Mvc;

namespace EnterpriseBase.WebAPI.Controllers;

[ApiController]
[Route("api/v1/menus/{menuId:guid}/approval-rules")]
[RequiresClientModule(ClientModules.MenuManagement)]
public sealed class MenuApprovalRulesController(IDispatcher dispatcher) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.Menus.View)]
    public async Task<ActionResult<ApiResponse<MenuApprovalRuleDto>>> GetRule(Guid menuId, CancellationToken ct)
    {
        var result = await dispatcher.QueryAsync<GetMenuApprovalRuleQuery, MenuApprovalRuleDto>(
            new GetMenuApprovalRuleQuery(menuId), ct);
        return Ok(ApiResponse<MenuApprovalRuleDto>.Ok(result));
    }

    [HttpPut]
    [HasPermission(Permissions.Menus.ManageApprovalRules)]
    public async Task<ActionResult<ApiResponse<MenuApprovalRuleDto>>> SaveRule(
        Guid menuId,
        [FromBody] SaveRuleRequest request,
        CancellationToken ct)
    {
        var result = await dispatcher.SendAsync<SaveMenuApprovalRuleCommand, MenuApprovalRuleDto>(
            new SaveMenuApprovalRuleCommand(menuId, request.RequiresApproval, request.Steps), ct);
        return Ok(ApiResponse<MenuApprovalRuleDto>.Ok(result, "Menu approval rules saved successfully."));
    }

    public sealed record SaveRuleRequest(
        bool RequiresApproval,
        IReadOnlyList<MenuApprovalStepInputDto> Steps);
}

[ApiController]
[Route("api/v1/approvals")]
[RequiresClientModule(ClientModules.ApprovalWorkflow)]
public sealed class ApprovalsController(IDispatcher dispatcher) : ControllerBase
{
    [HttpGet("inbox")]
    [HasPermission(Permissions.Approvals.ViewInbox)]
    public async Task<ActionResult<ApiResponse<PagedResponse<ApprovalInboxItemDto>>>> GetInbox(
        [FromQuery] string mode = "MyPending",
        [FromQuery] string? menuCode = null,
        [FromQuery] ApprovalStatus? status = null,
        [FromQuery] string? search = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 15,
        CancellationToken ct = default)
    {
        var result = await dispatcher.QueryAsync<GetApprovalInboxQuery, PagedResponse<ApprovalInboxItemDto>>(
            new GetApprovalInboxQuery(mode, menuCode, status, search, page, pageSize), ct);
        return Ok(ApiResponse<PagedResponse<ApprovalInboxItemDto>>.Ok(result));
    }

    [HttpGet("instances/{id:guid}")]
    [HasPermission(Permissions.Approvals.ViewInbox)]
    public async Task<ActionResult<ApiResponse<ApprovalInstanceDetailDto>>> GetInstanceDetail(Guid id, CancellationToken ct)
    {
        var result = await dispatcher.QueryAsync<GetApprovalInstanceDetailQuery, ApprovalInstanceDetailDto>(
            new GetApprovalInstanceDetailQuery(id), ct);
        return Ok(ApiResponse<ApprovalInstanceDetailDto>.Ok(result));
    }

    [HttpPost("instances/{id:guid}/act")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<ApprovalInstanceDetailDto>>> Act(
        Guid id,
        [FromBody] ActRequest request,
        CancellationToken ct)
    {
        var result = await dispatcher.SendAsync<ActOnApprovalInstanceCommand, ApprovalInstanceDetailDto>(
            new ActOnApprovalInstanceCommand(id, request.Decision, request.Comments), ct);
        return Ok(ApiResponse<ApprovalInstanceDetailDto>.Ok(result, $"Decision '{request.Decision}' recorded."));
    }

    public sealed record ActRequest(string Decision, string? Comments);
}

[ApiController]
[Route("api/v1/purchase-requests")]
[RequiresClientModule(ClientModules.PurchaseRequests)]
public sealed class PurchaseRequestsController(IDispatcher dispatcher) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.PurchaseRequests.View)]
    public async Task<ActionResult<ApiResponse<PurchaseRequestListResultDto>>> GetList(
        [FromQuery] ApprovalStatus? status = null,
        [FromQuery] string? search = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 15,
        CancellationToken ct = default)
    {
        var result = await dispatcher.QueryAsync<GetPurchaseRequestsQuery, PurchaseRequestListResultDto>(
            new GetPurchaseRequestsQuery(status, search, page, pageSize), ct);
        return Ok(ApiResponse<PurchaseRequestListResultDto>.Ok(result));
    }

    [HttpPost]
    [HasPermission(Permissions.PurchaseRequests.Create)]
    public async Task<ActionResult<ApiResponse<PurchaseRequestItemDto>>> Create(
        [FromBody] CreatePurchaseRequestCommand command,
        CancellationToken ct)
    {
        var result = await dispatcher.SendAsync<CreatePurchaseRequestCommand, PurchaseRequestItemDto>(command, ct);
        var message = command.SubmitImmediately
            ? "Purchase request created and submitted to workflow."
            : "Purchase request saved as Draft.";
        return StatusCode(StatusCodes.Status201Created, ApiResponse<PurchaseRequestItemDto>.Ok(result, message));
    }

    [HttpPut("{id:guid}")]
    [HasPermission(Permissions.PurchaseRequests.Edit)]
    public async Task<ActionResult<ApiResponse<PurchaseRequestItemDto>>> Update(
        Guid id,
        [FromBody] UpdatePrRequest request,
        CancellationToken ct)
    {
        var result = await dispatcher.SendAsync<UpdatePurchaseRequestCommand, PurchaseRequestItemDto>(
            new UpdatePurchaseRequestCommand(id, request.Title, request.Department, request.VendorName, request.TotalAmount, request.Currency, request.Notes), ct);
        return Ok(ApiResponse<PurchaseRequestItemDto>.Ok(result, "Draft purchase request updated."));
    }

    [HttpDelete("{id:guid}")]
    [HasPermission(Permissions.PurchaseRequests.Delete)]
    public async Task<ActionResult<ApiResponse<bool>>> Delete(Guid id, CancellationToken ct)
    {
        var result = await dispatcher.SendAsync<DeletePurchaseRequestCommand, bool>(new DeletePurchaseRequestCommand(id), ct);
        return Ok(ApiResponse<bool>.Ok(result, "Draft purchase request deleted."));
    }

    [HttpPost("{id:guid}/submit")]
    [HasPermission(Permissions.PurchaseRequests.Submit)]
    public async Task<ActionResult<ApiResponse<PurchaseRequestItemDto>>> Submit(
        Guid id,
        [FromBody] RemarksRequest? request,
        CancellationToken ct)
    {
        var result = await dispatcher.SendAsync<SubmitPurchaseRequestCommand, PurchaseRequestItemDto>(
            new SubmitPurchaseRequestCommand(id, request?.Remarks), ct);
        return Ok(ApiResponse<PurchaseRequestItemDto>.Ok(result, $"Document transitioned to {result.ApprovalStatus}."));
    }

    [HttpPost("{id:guid}/approve")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<PurchaseRequestItemDto>>> Approve(
        Guid id,
        [FromBody] RemarksRequest? request,
        CancellationToken ct)
    {
        var result = await dispatcher.SendAsync<ApprovePurchaseRequestCommand, PurchaseRequestItemDto>(
            new ApprovePurchaseRequestCommand(id, request?.Remarks), ct);
        return Ok(ApiResponse<PurchaseRequestItemDto>.Ok(result, $"Approved! Current status: {result.ApprovalStatus}."));
    }

    [HttpPost("{id:guid}/reject")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<PurchaseRequestItemDto>>> Reject(
        Guid id,
        [FromBody] RemarksRequest request,
        CancellationToken ct)
    {
        var result = await dispatcher.SendAsync<RejectPurchaseRequestCommand, PurchaseRequestItemDto>(
            new RejectPurchaseRequestCommand(id, request.Remarks ?? string.Empty), ct);
        return Ok(ApiResponse<PurchaseRequestItemDto>.Ok(result, "Document rejected (Final)."));
    }

    [HttpPost("{id:guid}/void")]
    [HasPermission(Permissions.PurchaseRequests.Void)]
    public async Task<ActionResult<ApiResponse<PurchaseRequestItemDto>>> Void(
        Guid id,
        [FromBody] RemarksRequest request,
        CancellationToken ct)
    {
        var result = await dispatcher.SendAsync<VoidPurchaseRequestCommand, PurchaseRequestItemDto>(
            new VoidPurchaseRequestCommand(id, request.Remarks ?? string.Empty), ct);
        return Ok(ApiResponse<PurchaseRequestItemDto>.Ok(result, "Document voided (Final)."));
    }

    public sealed record UpdatePrRequest(string Title, string Department, string VendorName, decimal TotalAmount, string Currency, string? Notes);
    public sealed record RemarksRequest(string? Remarks);
}
