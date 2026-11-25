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
// 1. Unified Unit Transactions (Subscription, Redemption, Switching, Transfer)
// =========================================================================
[ApiController]
[Route("api/v1/mi/unit-transactions")]
[RequiresClientModule(ClientModules.MiUnitRegistry)]
public sealed class MiUnitTransactionsController(ProductMiUnitRegistryService svc) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.MiUnitTransactions.View)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<MiUnitTransactionDto>>>> GetList(
        [FromQuery] ApprovalStatus? status,
        [FromQuery] MiUnitTransactionType? type,
        [FromQuery] MiUnitTransactionChannel? channel,
        [FromQuery] Guid? fundId,
        [FromQuery] DateOnly? dateFrom,
        [FromQuery] DateOnly? dateTo,
        [FromQuery] string? search,
        CancellationToken ct)
        => Ok(ApiResponse<IReadOnlyList<MiUnitTransactionDto>>.Ok(
            await svc.GetUnitTransactionsAsync(status, type, channel, fundId, dateFrom, dateTo, search, ct)));

    [HttpGet("preview-context")]
    [HasPermission(Permissions.MiUnitTransactions.View)]
    public async Task<ActionResult<ApiResponse<MiUnitTransactionPreviewContextDto>>> GetPreviewContext(
        [FromQuery] Guid fundId,
        [FromQuery] Guid clientId,
        [FromQuery] DateOnly navDate,
        [FromQuery] Guid? counterpartFundId,
        CancellationToken ct)
        => Ok(ApiResponse<MiUnitTransactionPreviewContextDto>.Ok(
            await svc.GetTransactionPreviewContextAsync(fundId, clientId, navDate, counterpartFundId, ct)));

    [HttpPost]
    [HasPermission(Permissions.MiUnitTransactions.Manage)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<MiUnitTransactionDto>>>> Create(
        [FromBody] CreateMiUnitTransactionRequest req,
        CancellationToken ct)
        => StatusCode(201, ApiResponse<IReadOnlyList<MiUnitTransactionDto>>.Ok(
            await svc.CreateUnitTransactionAsync(req, ct), "Unit transaction created."));

    [HttpPost("{id:guid}/workflow/{actionName}")]
    [HasPermission(Permissions.MiUnitTransactions.Submit)]
    public async Task<ActionResult<ApiResponse<MiUnitTransactionDto>>> Workflow(
        Guid id, string actionName, [FromBody] MiWorkflowActionRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiUnitTransactionDto>.Ok(
            await svc.WorkflowUnitTransactionAsync(id, actionName, req?.Remarks, ct),
            $"Unit transaction workflow '{actionName}' completed."));
}

// =========================================================================
// 2. APERD Staging (Transaction From APERD -> Promote to Unit Transaction)
// =========================================================================
[ApiController]
[Route("api/v1/mi/aperd")]
[RequiresClientModule(ClientModules.MiUnitRegistry)]
public sealed class MiAperdController(ProductMiUnitRegistryService svc) : ControllerBase
{
    [HttpGet("batches")]
    [HasPermission(Permissions.MiAperd.View)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<MiAperdImportBatchDto>>>> GetBatches(CancellationToken ct)
        => Ok(ApiResponse<IReadOnlyList<MiAperdImportBatchDto>>.Ok(await svc.GetAperdBatchesAsync(ct)));

    [HttpPost("batches")]
    [HasPermission(Permissions.MiAperd.Import)]
    public async Task<ActionResult<ApiResponse<MiAperdImportBatchDto>>> ImportBatch(
        [FromBody] CreateAperdImportBatchRequest req, CancellationToken ct)
        => StatusCode(201, ApiResponse<MiAperdImportBatchDto>.Ok(
            await svc.ImportAperdBatchAsync(req, ct), "APERD staging batch imported & validated."));

    [HttpPost("batches/{batchId:guid}/promote")]
    [HasPermission(Permissions.MiAperd.Promote)]
    public async Task<ActionResult<ApiResponse<PromoteAperdResultDto>>> PromoteBatch(
        Guid batchId, [FromQuery] bool submitImmediately = true, CancellationToken ct = default)
        => Ok(ApiResponse<PromoteAperdResultDto>.Ok(
            await svc.PromoteAperdBatchAsync(batchId, submitImmediately, ct),
            "Validated APERD rows promoted into Unit Transactions."));
}

// =========================================================================
// 3. FCP (Fund Client Position & Avg NAV), Unit Fee Summary & Unit Reconcile
// =========================================================================
[ApiController]
[Route("api/v1/mi/positions")]
[RequiresClientModule(ClientModules.MiUnitRegistry)]
public sealed class MiPositionsController(ProductMiUnitRegistryService svc) : ControllerBase
{
    [HttpGet("fcp")]
    [HasPermission(Permissions.MiPositions.View)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<MiUnitClientPositionDto>>>> GetFcp(
        [FromQuery] DateOnly? dateFrom,
        [FromQuery] DateOnly? dateTo,
        [FromQuery] Guid? fundId,
        [FromQuery] MiSalesChannel? scope,
        CancellationToken ct)
        => Ok(ApiResponse<IReadOnlyList<MiUnitClientPositionDto>>.Ok(
            await svc.GetPositionsAsync(dateFrom, dateTo, fundId, scope, ct)));

    [HttpPost("fcp/generate")]
    [HasPermission(Permissions.MiPositions.Generate)]
    public async Task<ActionResult<ApiResponse<GenerateFcpResultDto>>> GenerateFcp(
        [FromBody] GenerateFcpRequest req, CancellationToken ct)
        => Ok(ApiResponse<GenerateFcpResultDto>.Ok(
            await svc.GenerateFcpAsync(req, ct), "Fund Client Positions & Avg NAV generated."));

    [HttpGet("unit-fees")]
    [HasPermission(Permissions.MiPositions.View)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<MiUnitFeeSummaryDto>>>> GetUnitFees(
        [FromQuery] DateOnly? dateFrom, [FromQuery] DateOnly? dateTo, [FromQuery] Guid? fundId, CancellationToken ct)
        => Ok(ApiResponse<IReadOnlyList<MiUnitFeeSummaryDto>>.Ok(
            await svc.GetUnitFeeSummariesAsync(dateFrom, dateTo, fundId, ct)));

    [HttpPost("unit-fees/generate")]
    [HasPermission(Permissions.MiPositions.Generate)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<MiUnitFeeSummaryDto>>>> GenerateUnitFees(
        [FromBody] GenerateUnitFeeSummaryRequest req, CancellationToken ct)
        => Ok(ApiResponse<IReadOnlyList<MiUnitFeeSummaryDto>>.Ok(
            await svc.GenerateUnitFeeSummaryAsync(req, ct), "Unit Fee Summary generated."));

    [HttpGet("reconcile")]
    [HasPermission(Permissions.MiPositions.View)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<MiUnitReconcileBatchDto>>>> GetReconciles(CancellationToken ct)
        => Ok(ApiResponse<IReadOnlyList<MiUnitReconcileBatchDto>>.Ok(await svc.GetUnitReconcileBatchesAsync(ct)));

    [HttpPost("reconcile")]
    [HasPermission(Permissions.MiPositions.Reconcile)]
    public async Task<ActionResult<ApiResponse<MiUnitReconcileBatchDto>>> CreateReconcile(
        [FromBody] CreateUnitReconcileRequest req, CancellationToken ct)
        => StatusCode(201, ApiResponse<MiUnitReconcileBatchDto>.Ok(
            await svc.CreateUnitReconcileBatchAsync(req, ct), "Unit Reconcile batch processed."));

    [HttpPost("reconcile/items/{itemId:guid}/adjust")]
    [HasPermission(Permissions.MiPositions.Reconcile)]
    public async Task<ActionResult<ApiResponse<MiUnitReconcileBatchDto>>> AdjustReconcileItem(
        Guid itemId, [FromBody] AdjustUnitReconcileItemRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiUnitReconcileBatchDto>.Ok(
            await svc.AdjustUnitReconcileItemAsync(itemId, req, ct), "Unit Reconcile adjustment sent."));
}

// =========================================================================
// 4. Distributed Income & Regular Instructions
// =========================================================================
[ApiController]
[Route("api/v1/mi/distributed-income")]
[RequiresClientModule(ClientModules.MiUnitRegistry)]
public sealed class MiDistributedIncomeController(ProductMiUnitRegistryService svc) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.MiDistributedIncome.View)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<MiDistributedIncomeDto>>>> GetList(CancellationToken ct)
        => Ok(ApiResponse<IReadOnlyList<MiDistributedIncomeDto>>.Ok(await svc.GetDistributedIncomesAsync(ct)));

    [HttpPost]
    [HasPermission(Permissions.MiDistributedIncome.Manage)]
    public async Task<ActionResult<ApiResponse<MiDistributedIncomeDto>>> Create(
        [FromBody] CreateMiDistributedIncomeRequest req, CancellationToken ct)
        => StatusCode(201, ApiResponse<MiDistributedIncomeDto>.Ok(
            await svc.CreateDistributedIncomeAsync(req, ct), "Distributed income schedule created."));

    [HttpPost("{id:guid}/workflow/{actionName}")]
    [HasPermission(Permissions.MiDistributedIncome.Approve)]
    public async Task<ActionResult<ApiResponse<MiDistributedIncomeDto>>> Workflow(
        Guid id, string actionName, [FromBody] MiWorkflowActionRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiDistributedIncomeDto>.Ok(
            await svc.WorkflowDistributedIncomeAsync(id, actionName, req?.Remarks, ct),
            $"Distributed income workflow '{actionName}' completed."));

    [HttpPost("{id:guid}/post")]
    [HasPermission(Permissions.MiDistributedIncome.Post)]
    public async Task<ActionResult<ApiResponse<MiDistributedIncomeDto>>> Post(Guid id, CancellationToken ct)
        => Ok(ApiResponse<MiDistributedIncomeDto>.Ok(
            await svc.PostOrReviseDistributedIncomeAsync(id, isRevise: false, ct), "Distributed income posted to allocations."));

    [HttpPost("{id:guid}/revise")]
    [HasPermission(Permissions.MiDistributedIncome.Post)]
    public async Task<ActionResult<ApiResponse<MiDistributedIncomeDto>>> Revise(Guid id, CancellationToken ct)
        => Ok(ApiResponse<MiDistributedIncomeDto>.Ok(
            await svc.PostOrReviseDistributedIncomeAsync(id, isRevise: true, ct), "Distributed income allocations revised."));

    [HttpGet("regular-projects")]
    [HasPermission(Permissions.MiRegularInstructions.View)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<MiRegularInstructionProjectDto>>>> GetRegularProjects(CancellationToken ct)
        => Ok(ApiResponse<IReadOnlyList<MiRegularInstructionProjectDto>>.Ok(await svc.GetRegularProjectsAsync(ct)));

    [HttpPost("regular-projects")]
    [HasPermission(Permissions.MiRegularInstructions.Manage)]
    public async Task<ActionResult<ApiResponse<MiRegularInstructionProjectDto>>> SaveRegularProject(
        [FromBody] SaveMiRegularInstructionProjectRequest req, CancellationToken ct)
        => StatusCode(201, ApiResponse<MiRegularInstructionProjectDto>.Ok(
            await svc.SaveRegularProjectAsync(req, ct), "Regular instruction project saved."));

    [HttpGet("regular-instructions")]
    [HasPermission(Permissions.MiRegularInstructions.View)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<MiRegularInstructionDto>>>> GetRegularInstructions(CancellationToken ct)
        => Ok(ApiResponse<IReadOnlyList<MiRegularInstructionDto>>.Ok(await svc.GetRegularInstructionsAsync(ct)));

    [HttpPost("regular-instructions")]
    [HasPermission(Permissions.MiRegularInstructions.Manage)]
    public async Task<ActionResult<ApiResponse<MiRegularInstructionDto>>> SaveRegularInstruction(
        [FromBody] SaveMiRegularInstructionRequest req, CancellationToken ct)
        => StatusCode(201, ApiResponse<MiRegularInstructionDto>.Ok(
            await svc.SaveRegularInstructionAsync(req, ct), "Regular instruction saved."));
}
