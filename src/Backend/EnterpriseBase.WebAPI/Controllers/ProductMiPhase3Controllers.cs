using EnterpriseBase.Application.Common.Models;
using EnterpriseBase.Application.Features.ProductMi;
using EnterpriseBase.Domain.Constants;
using EnterpriseBase.Domain.Entities;
using EnterpriseBase.Domain.Entities.ProductMi;
using EnterpriseBase.Infrastructure.Services;
using EnterpriseBase.WebAPI.Security;
using Microsoft.AspNetCore.Mvc;

namespace EnterpriseBase.WebAPI.Controllers;

// =========================================================================
// 1. Front Office OMS Orders (Equity, Bond/SRBI, Time Deposit, Mutual Fund)
// =========================================================================
[ApiController]
[Route("api/v1/mi/oms")]
[RequiresClientModule(ClientModules.MiPortfolioOms)]
public sealed class MiOmsController(ProductMiPortfolioOmsService svc) : ControllerBase
{
    [HttpGet("orders")]
    [HasPermission(Permissions.MiOms.View)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<MiInvestmentOrderDto>>>> GetOrders(
        [FromQuery] MiInstrumentGroup? group,
        [FromQuery] ApprovalStatus? status,
        [FromQuery] Guid? fundId,
        [FromQuery] string? search,
        CancellationToken ct)
        => Ok(ApiResponse<IReadOnlyList<MiInvestmentOrderDto>>.Ok(
            await svc.GetOrdersAsync(group, status, fundId, search, ct)));

    [HttpPost("orders")]
    [HasPermission(Permissions.MiOms.Manage)]
    public async Task<ActionResult<ApiResponse<MiInvestmentOrderDto>>> CreateOrder(
        [FromBody] CreateMiInvestmentOrderRequest req, CancellationToken ct)
        => StatusCode(201, ApiResponse<MiInvestmentOrderDto>.Ok(
            await svc.CreateOrderAsync(req, ct), "OMS investment order created."));

    [HttpPost("orders/{id:guid}/workflow/{actionName}")]
    [HasPermission(Permissions.MiOms.Submit)]
    public async Task<ActionResult<ApiResponse<MiInvestmentOrderDto>>> WorkflowOrder(
        Guid id, string actionName, [FromBody] MiWorkflowActionRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiInvestmentOrderDto>.Ok(
            await svc.WorkflowOrderAsync(id, actionName, req?.Remarks, ct),
            $"OMS order workflow '{actionName}' completed."));
}

// =========================================================================
// 2. Dealing Execution & Settlement Instructions
// =========================================================================
[ApiController]
[Route("api/v1/mi/dealing")]
[RequiresClientModule(ClientModules.MiPortfolioOms)]
public sealed class MiDealingController(ProductMiPortfolioOmsService svc) : ControllerBase
{
    [HttpGet("executions")]
    [HasPermission(Permissions.MiDealing.View)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<MiInvestmentExecutionDto>>>> GetExecutions(CancellationToken ct)
        => Ok(ApiResponse<IReadOnlyList<MiInvestmentExecutionDto>>.Ok(await svc.GetExecutionsAsync(ct)));

    [HttpPost("executions")]
    [HasPermission(Permissions.MiDealing.Execute)]
    public async Task<ActionResult<ApiResponse<MiInvestmentExecutionDto>>> CreateExecution(
        [FromBody] CreateMiInvestmentExecutionRequest req, CancellationToken ct)
        => StatusCode(201, ApiResponse<MiInvestmentExecutionDto>.Ok(
            await svc.CreateExecutionAsync(req, ct), "Dealing execution recorded."));

    [HttpPost("executions/{id:guid}/workflow/{actionName}")]
    [HasPermission(Permissions.MiDealing.Approve)]
    public async Task<ActionResult<ApiResponse<MiInvestmentExecutionDto>>> WorkflowExecution(
        Guid id, string actionName, [FromBody] MiWorkflowActionRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiInvestmentExecutionDto>.Ok(
            await svc.WorkflowExecutionAsync(id, actionName, req?.Remarks, ct),
            $"Execution workflow '{actionName}' completed."));

    [HttpGet("settlements")]
    [HasPermission(Permissions.MiDealing.View)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<MiInvestmentSettlementDto>>>> GetSettlements(CancellationToken ct)
        => Ok(ApiResponse<IReadOnlyList<MiInvestmentSettlementDto>>.Ok(await svc.GetSettlementsAsync(ct)));

    [HttpPost("settlements")]
    [HasPermission(Permissions.MiDealing.Settle)]
    public async Task<ActionResult<ApiResponse<MiInvestmentSettlementDto>>> CreateSettlement(
        [FromBody] CreateMiInvestmentSettlementRequest req, CancellationToken ct)
        => StatusCode(201, ApiResponse<MiInvestmentSettlementDto>.Ok(
            await svc.CreateSettlementAsync(req, ct), "Settlement instruction created."));

    [HttpPost("settlements/{id:guid}/confirm")]
    [HasPermission(Permissions.MiDealing.Settle)]
    public async Task<ActionResult<ApiResponse<MiInvestmentSettlementDto>>> ConfirmSettlement(
        Guid id, [FromBody] ConfirmSettlementRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiInvestmentSettlementDto>.Ok(
            await svc.ConfirmSettlementAsync(id, req, ct), "Settlement confirmed."));
}

// =========================================================================
// 3. Corporate Actions, Exercise & Asset Movement
// =========================================================================
[ApiController]
[Route("api/v1/mi/corporate-actions")]
[RequiresClientModule(ClientModules.MiPortfolioOms)]
public sealed class MiCorporateActionsController(ProductMiPortfolioOmsService svc) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.MiCorporateActions.View)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<MiCorporateActionDto>>>> GetCorporateActions(CancellationToken ct)
        => Ok(ApiResponse<IReadOnlyList<MiCorporateActionDto>>.Ok(await svc.GetCorporateActionsAsync(ct)));

    [HttpPost]
    [HasPermission(Permissions.MiCorporateActions.Manage)]
    public async Task<ActionResult<ApiResponse<MiCorporateActionDto>>> CreateCorporateAction(
        [FromBody] CreateMiCorporateActionRequest req, CancellationToken ct)
        => StatusCode(201, ApiResponse<MiCorporateActionDto>.Ok(
            await svc.CreateCorporateActionAsync(req, ct), "Corporate action saved."));

    [HttpGet("exercises")]
    [HasPermission(Permissions.MiCorporateActions.View)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<MiExerciseDto>>>> GetExercises(CancellationToken ct)
        => Ok(ApiResponse<IReadOnlyList<MiExerciseDto>>.Ok(await svc.GetExercisesAsync(ct)));

    [HttpPost("exercises")]
    [HasPermission(Permissions.MiCorporateActions.Manage)]
    public async Task<ActionResult<ApiResponse<MiExerciseDto>>> CreateExercise(
        [FromBody] CreateMiExerciseRequest req, CancellationToken ct)
        => StatusCode(201, ApiResponse<MiExerciseDto>.Ok(
            await svc.CreateExerciseAsync(req, ct), "Exercise saved."));

    [HttpGet("asset-movements")]
    [HasPermission(Permissions.MiCorporateActions.View)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<MiAssetMovementDto>>>> GetAssetMovements(CancellationToken ct)
        => Ok(ApiResponse<IReadOnlyList<MiAssetMovementDto>>.Ok(await svc.GetAssetMovementsAsync(ct)));

    [HttpPost("asset-movements")]
    [HasPermission(Permissions.MiCorporateActions.Manage)]
    public async Task<ActionResult<ApiResponse<MiAssetMovementDto>>> CreateAssetMovement(
        [FromBody] CreateMiAssetMovementRequest req, CancellationToken ct)
        => StatusCode(201, ApiResponse<MiAssetMovementDto>.Ok(
            await svc.CreateAssetMovementAsync(req, ct), "Asset movement saved."));
}

// =========================================================================
// 4. Pre-Trade Exposure Limits, High-Risk & AML Alerts
// =========================================================================
[ApiController]
[Route("api/v1/mi/risk-alerts")]
[RequiresClientModule(ClientModules.MiCompliance)]
public sealed class MiRiskAlertsController(ProductMiPortfolioOmsService svc) : ControllerBase
{
    [HttpGet("exposure-limits")]
    [HasPermission(Permissions.MiRiskMonitoring.View)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<MiFundExposureLimitDto>>>> GetLimits(CancellationToken ct)
        => Ok(ApiResponse<IReadOnlyList<MiFundExposureLimitDto>>.Ok(await svc.GetExposureLimitsAsync(ct)));

    [HttpPost("exposure-limits")]
    [HasPermission(Permissions.MiRiskMonitoring.Manage)]
    public async Task<ActionResult<ApiResponse<MiFundExposureLimitDto>>> SaveLimit(
        [FromBody] SaveMiFundExposureLimitRequest req, CancellationToken ct)
        => StatusCode(201, ApiResponse<MiFundExposureLimitDto>.Ok(
            await svc.SaveExposureLimitAsync(req, ct), "Fund exposure limit saved."));

    [HttpGet("high-risk")]
    [HasPermission(Permissions.MiRiskMonitoring.View)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<MiHighRiskAlertDto>>>> GetHighRiskAlerts(
        [FromQuery] MiAlertResolutionStatus? status, CancellationToken ct)
        => Ok(ApiResponse<IReadOnlyList<MiHighRiskAlertDto>>.Ok(await svc.GetHighRiskAlertsAsync(status, ct)));

    [HttpPost("high-risk/{id:guid}/resolve")]
    [HasPermission(Permissions.MiRiskMonitoring.Resolve)]
    public async Task<ActionResult<ApiResponse<MiHighRiskAlertDto>>> ResolveHighRisk(
        Guid id, [FromBody] ResolveAlertRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiHighRiskAlertDto>.Ok(
            await svc.ResolveHighRiskAlertAsync(id, req, ct), "High-risk alert resolved."));

    [HttpGet("aml")]
    [HasPermission(Permissions.MiRiskMonitoring.View)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<MiAmlTransactionAlertDto>>>> GetAmlAlerts(
        [FromQuery] MiAlertResolutionStatus? status, CancellationToken ct)
        => Ok(ApiResponse<IReadOnlyList<MiAmlTransactionAlertDto>>.Ok(await svc.GetAmlAlertsAsync(status, ct)));

    [HttpPost("aml/{id:guid}/resolve")]
    [HasPermission(Permissions.MiRiskMonitoring.Resolve)]
    public async Task<ActionResult<ApiResponse<MiAmlTransactionAlertDto>>> ResolveAml(
        Guid id, [FromBody] ResolveAlertRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiAmlTransactionAlertDto>.Ok(
            await svc.ResolveAmlAlertAsync(id, req, ct), "AML alert resolved."));
}
