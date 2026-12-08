using EnterpriseBase.Application.Common.Models;
using EnterpriseBase.Application.Features.ProductMiV2;
using EnterpriseBase.Domain.Constants;
using EnterpriseBase.Domain.Entities;
using EnterpriseBase.Infrastructure.Repositories.ProductMiV2;
using EnterpriseBase.WebAPI.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EnterpriseBase.WebAPI.Controllers;

// =============================================================================
// 0. Unified Lookups Controller (/api/v1/mi/fund/lookups)
// =============================================================================
[ApiController]
[Route("api/v1/mi/fund/lookups")]
[RequiresClientModule(ClientModules.MiFundAgent)]
public sealed class MiFundAgentLookupsController(MiFundAgentLookupRepository repo) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.MiFundAgent.View)]
    public async Task<ActionResult<ApiResponse<MiFundAgentLookupsDto>>> GetLookups(CancellationToken ct)
        => Ok(ApiResponse<MiFundAgentLookupsDto>.Ok(await repo.GetLookupsAsync(ct)));

    /// <summary>
    /// Lightweight Approved Funds lookup accessible to any authenticated user (used by Sub 1–3 Fund pickers).
    /// </summary>
    [HttpGet("approved-funds")]
    [Authorize]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<MiLookupOptionDto>>>> GetApprovedFunds(CancellationToken ct)
        => Ok(ApiResponse<IReadOnlyList<MiLookupOptionDto>>.Ok(await repo.GetApprovedFundsAsync(ct)));
}

// =============================================================================
// 1. Fund Master Controller (/api/v1/mi/fund/funds)
// =============================================================================
[ApiController]
[Route("api/v1/mi/fund/funds")]
[RequiresClientModule(ClientModules.MiFundAgent)]
public sealed class MiFundsController(MiFundRepository repo) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.MiFundAgent.View)]
    public async Task<ActionResult<ApiResponse<MiListResultDto<MiFundDto>>>> GetList(
        [FromQuery] ApprovalStatus? status = null, [FromQuery] string? categoryCode = null,
        [FromQuery] string? internalTypeCode = null, [FromQuery] string? search = null,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 15, CancellationToken ct = default)
        => Ok(ApiResponse<MiListResultDto<MiFundDto>>.Ok(await repo.GetListAsync(status, categoryCode, internalTypeCode, search, page, pageSize, ct)));

    [HttpGet("mature")]
    [HasPermission(Permissions.MiFundAgent.View)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<MatureFundItemDto>>>> GetMatureFunds(
        [FromQuery] DateOnly? asOfDate = null, CancellationToken ct = default)
        => Ok(ApiResponse<IReadOnlyList<MatureFundItemDto>>.Ok(await repo.GetMatureFundsAsync(asOfDate ?? DateOnly.FromDateTime(DateTime.UtcNow), ct)));

    [HttpPost]
    [HasPermission(Permissions.MiFundAgent.Create)]
    public async Task<ActionResult<ApiResponse<MiFundDto>>> Create([FromBody] UpsertMiFundRequest req, CancellationToken ct)
        => StatusCode(StatusCodes.Status201Created, ApiResponse<MiFundDto>.Ok(await repo.CreateAsync(req, ct),
            req.SubmitImmediately ? "Fund created and submitted." : "Fund saved as Draft."));

    [HttpPut("{id:guid}")]
    [HasPermission(Permissions.MiFundAgent.Edit)]
    public async Task<ActionResult<ApiResponse<MiFundDto>>> Update(Guid id, [FromBody] UpsertMiFundRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiFundDto>.Ok(await repo.UpdateAsync(id, req, ct), "Draft fund updated."));

    [HttpPost("{id:guid}/copy")]
    [HasPermission(Permissions.MiFundAgent.Create)]
    public async Task<ActionResult<ApiResponse<MiFundDto>>> Copy(Guid id, [FromBody] CopyMiFundRequest req, CancellationToken ct)
        => StatusCode(StatusCodes.Status201Created, ApiResponse<MiFundDto>.Ok(await repo.CopyAsync(id, req, ct), "Fund copied as new Draft."));

    [HttpDelete("{id:guid}")]
    [HasPermission(Permissions.MiFundAgent.Delete)]
    public async Task<ActionResult<ApiResponse<bool>>> Delete(Guid id, CancellationToken ct)
        => Ok(ApiResponse<bool>.Ok(await repo.DeleteAsync(id, ct), "Draft fund deleted."));

    [HttpPost("{id:guid}/submit")]
    [HasPermission(Permissions.MiFundAgent.Submit)]
    public async Task<ActionResult<ApiResponse<MiFundDto>>> Submit(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiFundDto>.Ok(await repo.WorkflowAsync(id, "submit", req?.Remarks, ct), "Fund submitted."));

    [HttpPost("{id:guid}/approve")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiFundDto>>> Approve(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiFundDto>.Ok(await repo.WorkflowAsync(id, "approve", req?.Remarks, ct), "Fund approved."));

    [HttpPost("{id:guid}/reject")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiFundDto>>> Reject(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiFundDto>.Ok(await repo.WorkflowAsync(id, "reject", req.Remarks, ct), "Fund rejected."));

    [HttpPost("{id:guid}/void")]
    [HasPermission(Permissions.MiFundAgent.Void)]
    public async Task<ActionResult<ApiResponse<MiFundDto>>> Void(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiFundDto>.Ok(await repo.WorkflowAsync(id, "void", req.Remarks, ct), "Fund voided."));

    [HttpPost("bulk")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiBulkActionResultDto>>> Bulk([FromBody] MiBulkActionRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiBulkActionResultDto>.Ok(await repo.BulkActionAsync(req, ct)));
}

// =============================================================================
// 2a. Fund Fee Controller (/api/v1/mi/fund/fees)
// =============================================================================
[ApiController]
[Route("api/v1/mi/fund/fees")]
[RequiresClientModule(ClientModules.MiFundAgent)]
public sealed class MiFundFeesController(MiFundFeeRepository repo) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.MiFundAgent.View)]
    public async Task<ActionResult<ApiResponse<MiListResultDto<MiFundFeeDto>>>> GetList(
        [FromQuery] ApprovalStatus? status = null, [FromQuery] Guid? fundId = null,
        [FromQuery] string? search = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 15, CancellationToken ct = default)
        => Ok(ApiResponse<MiListResultDto<MiFundFeeDto>>.Ok(await repo.GetListAsync(status, fundId, search, page, pageSize, ct)));

    [HttpPost]
    [HasPermission(Permissions.MiFundAgent.Create)]
    public async Task<ActionResult<ApiResponse<MiFundFeeDto>>> Create([FromBody] UpsertMiFundFeeRequest req, CancellationToken ct)
        => StatusCode(StatusCodes.Status201Created, ApiResponse<MiFundFeeDto>.Ok(await repo.CreateAsync(req, ct),
            req.SubmitImmediately ? "Fund Fee created and submitted." : "Fund Fee saved as Draft."));

    [HttpPut("{id:guid}")]
    [HasPermission(Permissions.MiFundAgent.Edit)]
    public async Task<ActionResult<ApiResponse<MiFundFeeDto>>> Update(Guid id, [FromBody] UpsertMiFundFeeRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiFundFeeDto>.Ok(await repo.UpdateAsync(id, req, ct), "Draft fund fee updated."));

    [HttpDelete("{id:guid}")]
    [HasPermission(Permissions.MiFundAgent.Delete)]
    public async Task<ActionResult<ApiResponse<bool>>> Delete(Guid id, CancellationToken ct)
        => Ok(ApiResponse<bool>.Ok(await repo.DeleteAsync(id, ct), "Draft fund fee deleted."));

    [HttpPost("{id:guid}/submit")]
    [HasPermission(Permissions.MiFundAgent.Submit)]
    public async Task<ActionResult<ApiResponse<MiFundFeeDto>>> Submit(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiFundFeeDto>.Ok(await repo.WorkflowAsync(id, "submit", req?.Remarks, ct), "Fund Fee submitted."));

    [HttpPost("{id:guid}/approve")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiFundFeeDto>>> Approve(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiFundFeeDto>.Ok(await repo.WorkflowAsync(id, "approve", req?.Remarks, ct), "Fund Fee approved."));

    [HttpPost("{id:guid}/reject")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiFundFeeDto>>> Reject(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiFundFeeDto>.Ok(await repo.WorkflowAsync(id, "reject", req.Remarks, ct), "Fund Fee rejected."));

    [HttpPost("{id:guid}/void")]
    [HasPermission(Permissions.MiFundAgent.Void)]
    public async Task<ActionResult<ApiResponse<MiFundFeeDto>>> Void(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiFundFeeDto>.Ok(await repo.WorkflowAsync(id, "void", req.Remarks, ct), "Fund Fee voided."));

    [HttpPost("bulk")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiBulkActionResultDto>>> Bulk([FromBody] MiBulkActionRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiBulkActionResultDto>.Ok(await repo.BulkActionAsync(req, ct)));

    // Child 1: MI Fee Tiering
    [HttpPost("{id:guid}/tiers")]
    [HasPermission(Permissions.MiFundAgent.Edit)]
    public async Task<ActionResult<ApiResponse<MiFundFeeTierDto>>> AddTier(Guid id, [FromBody] UpsertMiFundFeeTierRequest req, CancellationToken ct)
        => StatusCode(StatusCodes.Status201Created, ApiResponse<MiFundFeeTierDto>.Ok(await repo.AddTierAsync(id, req, ct), "MI Fee tier added."));

    [HttpDelete("{id:guid}/tiers/{tierId:guid}")]
    [HasPermission(Permissions.MiFundAgent.Edit)]
    public async Task<ActionResult<ApiResponse<bool>>> DeleteTier(Guid id, Guid tierId, CancellationToken ct)
        => Ok(ApiResponse<bool>.Ok(await repo.DeleteTierAsync(id, tierId, ct), "MI Fee tier removed."));

    // Child 2: Custody / Other Fee Setups
    [HttpPost("{id:guid}/other-fees")]
    [HasPermission(Permissions.MiFundAgent.Edit)]
    public async Task<ActionResult<ApiResponse<MiFundOtherFeeSetupDto>>> AddOtherFee(Guid id, [FromBody] UpsertMiFundOtherFeeSetupRequest req, CancellationToken ct)
        => StatusCode(StatusCodes.Status201Created, ApiResponse<MiFundOtherFeeSetupDto>.Ok(await repo.AddOtherFeeAsync(id, req, ct), "Custody/Other fee tier added."));

    [HttpDelete("{id:guid}/other-fees/{otherFeeId:guid}")]
    [HasPermission(Permissions.MiFundAgent.Edit)]
    public async Task<ActionResult<ApiResponse<bool>>> DeleteOtherFee(Guid id, Guid otherFeeId, CancellationToken ct)
        => Ok(ApiResponse<bool>.Ok(await repo.DeleteOtherFeeAsync(id, otherFeeId, ct), "Custody/Other fee tier removed."));
}

// =============================================================================
// 2b. BackLoad Setup Controller (/api/v1/mi/fund/backloads)
// =============================================================================
[ApiController]
[Route("api/v1/mi/fund/backloads")]
[RequiresClientModule(ClientModules.MiFundAgent)]
public sealed class MiBackLoadSetupsController(MiBackLoadSetupRepository repo) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.MiFundAgent.View)]
    public async Task<ActionResult<ApiResponse<MiListResultDto<MiBackLoadSetupDto>>>> GetList(
        [FromQuery] ApprovalStatus? status = null, [FromQuery] Guid? fundId = null,
        [FromQuery] string? search = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 15, CancellationToken ct = default)
        => Ok(ApiResponse<MiListResultDto<MiBackLoadSetupDto>>.Ok(await repo.GetListAsync(status, fundId, search, page, pageSize, ct)));

    [HttpPost]
    [HasPermission(Permissions.MiFundAgent.Create)]
    public async Task<ActionResult<ApiResponse<MiBackLoadSetupDto>>> Create([FromBody] UpsertMiBackLoadSetupRequest req, CancellationToken ct)
        => StatusCode(StatusCodes.Status201Created, ApiResponse<MiBackLoadSetupDto>.Ok(await repo.CreateAsync(req, ct),
            req.SubmitImmediately ? "BackLoad Setup created and submitted." : "BackLoad Setup saved as Draft."));

    [HttpPut("{id:guid}")]
    [HasPermission(Permissions.MiFundAgent.Edit)]
    public async Task<ActionResult<ApiResponse<MiBackLoadSetupDto>>> Update(Guid id, [FromBody] UpsertMiBackLoadSetupRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiBackLoadSetupDto>.Ok(await repo.UpdateAsync(id, req, ct), "Draft BackLoad Setup updated."));

    [HttpDelete("{id:guid}")]
    [HasPermission(Permissions.MiFundAgent.Delete)]
    public async Task<ActionResult<ApiResponse<bool>>> Delete(Guid id, CancellationToken ct)
        => Ok(ApiResponse<bool>.Ok(await repo.DeleteAsync(id, ct), "Draft BackLoad Setup deleted."));

    [HttpPost("{id:guid}/submit")]
    [HasPermission(Permissions.MiFundAgent.Submit)]
    public async Task<ActionResult<ApiResponse<MiBackLoadSetupDto>>> Submit(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiBackLoadSetupDto>.Ok(await repo.WorkflowAsync(id, "submit", req?.Remarks, ct), "BackLoad Setup submitted."));

    [HttpPost("{id:guid}/approve")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiBackLoadSetupDto>>> Approve(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiBackLoadSetupDto>.Ok(await repo.WorkflowAsync(id, "approve", req?.Remarks, ct), "BackLoad Setup approved."));

    [HttpPost("{id:guid}/reject")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiBackLoadSetupDto>>> Reject(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiBackLoadSetupDto>.Ok(await repo.WorkflowAsync(id, "reject", req.Remarks, ct), "BackLoad Setup rejected."));

    [HttpPost("{id:guid}/void")]
    [HasPermission(Permissions.MiFundAgent.Void)]
    public async Task<ActionResult<ApiResponse<MiBackLoadSetupDto>>> Void(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiBackLoadSetupDto>.Ok(await repo.WorkflowAsync(id, "void", req.Remarks, ct), "BackLoad Setup voided."));

    [HttpPost("bulk")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiBulkActionResultDto>>> Bulk([FromBody] MiBulkActionRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiBulkActionResultDto>.Ok(await repo.BulkActionAsync(req, ct)));
}

// =============================================================================
// 3. Fund Index & Composite Benchmark Controller (/api/v1/mi/fund/indices)
// =============================================================================
[ApiController]
[Route("api/v1/mi/fund/indices")]
[RequiresClientModule(ClientModules.MiFundAgent)]
public sealed class MiFundIndicesController(
    MiFundIndexRepository indexRepo,
    MiFundIndexSetupRepository setupRepo) : ControllerBase
{
    // ---- Tab 1: Fund Index Assignment ----
    [HttpGet]
    [HasPermission(Permissions.MiFundAgent.View)]
    public async Task<ActionResult<ApiResponse<MiListResultDto<MiFundIndexDto>>>> GetIndices(
        [FromQuery] ApprovalStatus? status = null, [FromQuery] Guid? fundId = null,
        [FromQuery] string? search = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 15, CancellationToken ct = default)
        => Ok(ApiResponse<MiListResultDto<MiFundIndexDto>>.Ok(await indexRepo.GetListAsync(status, fundId, search, page, pageSize, ct)));

    [HttpPost]
    [HasPermission(Permissions.MiFundAgent.Create)]
    public async Task<ActionResult<ApiResponse<MiFundIndexDto>>> CreateIndex([FromBody] UpsertMiFundIndexRequest req, CancellationToken ct)
        => StatusCode(StatusCodes.Status201Created, ApiResponse<MiFundIndexDto>.Ok(await indexRepo.CreateAsync(req, ct),
            req.SubmitImmediately ? "Fund Index created and submitted." : "Fund Index saved as Draft."));

    [HttpPut("{id:guid}")]
    [HasPermission(Permissions.MiFundAgent.Edit)]
    public async Task<ActionResult<ApiResponse<MiFundIndexDto>>> UpdateIndex(Guid id, [FromBody] UpsertMiFundIndexRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiFundIndexDto>.Ok(await indexRepo.UpdateAsync(id, req, ct), "Draft Fund Index updated."));

    [HttpDelete("{id:guid}")]
    [HasPermission(Permissions.MiFundAgent.Delete)]
    public async Task<ActionResult<ApiResponse<bool>>> DeleteIndex(Guid id, CancellationToken ct)
        => Ok(ApiResponse<bool>.Ok(await indexRepo.DeleteAsync(id, ct), "Draft Fund Index deleted."));

    [HttpPost("{id:guid}/submit")]
    [HasPermission(Permissions.MiFundAgent.Submit)]
    public async Task<ActionResult<ApiResponse<MiFundIndexDto>>> SubmitIndex(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiFundIndexDto>.Ok(await indexRepo.WorkflowAsync(id, "submit", req?.Remarks, ct), "Fund Index submitted."));

    [HttpPost("{id:guid}/approve")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiFundIndexDto>>> ApproveIndex(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiFundIndexDto>.Ok(await indexRepo.WorkflowAsync(id, "approve", req?.Remarks, ct), "Fund Index approved."));

    [HttpPost("{id:guid}/reject")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiFundIndexDto>>> RejectIndex(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiFundIndexDto>.Ok(await indexRepo.WorkflowAsync(id, "reject", req.Remarks, ct), "Fund Index rejected."));

    [HttpPost("{id:guid}/void")]
    [HasPermission(Permissions.MiFundAgent.Void)]
    public async Task<ActionResult<ApiResponse<MiFundIndexDto>>> VoidIndex(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiFundIndexDto>.Ok(await indexRepo.WorkflowAsync(id, "void", req.Remarks, ct), "Fund Index voided."));

    [HttpPost("bulk")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiBulkActionResultDto>>> BulkIndex([FromBody] MiBulkActionRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiBulkActionResultDto>.Ok(await indexRepo.BulkActionAsync(req, ct)));

    // ---- Tab 2: Composite Benchmark Weight Setup ----
    [HttpGet("setups")]
    [HasPermission(Permissions.MiFundAgent.View)]
    public async Task<ActionResult<ApiResponse<MiListResultDto<MiFundIndexSetupDto>>>> GetSetups(
        [FromQuery] ApprovalStatus? status = null, [FromQuery] DateOnly? effectiveDate = null,
        [FromQuery] Guid? fundId = null, [FromQuery] string? search = null,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 15, CancellationToken ct = default)
        => Ok(ApiResponse<MiListResultDto<MiFundIndexSetupDto>>.Ok(await setupRepo.GetListAsync(status, effectiveDate, fundId, search, page, pageSize, ct)));

    [HttpGet("setups/check-weights")]
    [HasPermission(Permissions.MiFundAgent.View)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<FundIndexWeightCheckDto>>>> CheckWeights(
        [FromQuery] DateOnly? effectiveDate = null, CancellationToken ct = default)
        => Ok(ApiResponse<IReadOnlyList<FundIndexWeightCheckDto>>.Ok(await setupRepo.CheckWeightsAsync(effectiveDate ?? DateOnly.FromDateTime(DateTime.UtcNow), ct)));

    [HttpPost("setups")]
    [HasPermission(Permissions.MiFundAgent.Create)]
    public async Task<ActionResult<ApiResponse<MiFundIndexSetupDto>>> CreateSetup([FromBody] UpsertMiFundIndexSetupRequest req, CancellationToken ct)
        => StatusCode(StatusCodes.Status201Created, ApiResponse<MiFundIndexSetupDto>.Ok(await setupRepo.CreateAsync(req, ct),
            req.SubmitImmediately ? "Benchmark Setup created and submitted." : "Benchmark Setup saved as Draft."));

    [HttpPut("setups/{id:guid}")]
    [HasPermission(Permissions.MiFundAgent.Edit)]
    public async Task<ActionResult<ApiResponse<MiFundIndexSetupDto>>> UpdateSetup(Guid id, [FromBody] UpsertMiFundIndexSetupRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiFundIndexSetupDto>.Ok(await setupRepo.UpdateAsync(id, req, ct), "Draft Benchmark Setup updated."));

    [HttpDelete("setups/{id:guid}")]
    [HasPermission(Permissions.MiFundAgent.Delete)]
    public async Task<ActionResult<ApiResponse<bool>>> DeleteSetup(Guid id, CancellationToken ct)
        => Ok(ApiResponse<bool>.Ok(await setupRepo.DeleteAsync(id, ct), "Draft Benchmark Setup deleted."));

    [HttpPost("setups/{id:guid}/submit")]
    [HasPermission(Permissions.MiFundAgent.Submit)]
    public async Task<ActionResult<ApiResponse<MiFundIndexSetupDto>>> SubmitSetup(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiFundIndexSetupDto>.Ok(await setupRepo.WorkflowAsync(id, "submit", req?.Remarks, ct), "Benchmark Setup submitted."));

    [HttpPost("setups/{id:guid}/approve")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiFundIndexSetupDto>>> ApproveSetup(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiFundIndexSetupDto>.Ok(await setupRepo.WorkflowAsync(id, "approve", req?.Remarks, ct), "Benchmark Setup approved."));

    [HttpPost("setups/{id:guid}/reject")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiFundIndexSetupDto>>> RejectSetup(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiFundIndexSetupDto>.Ok(await setupRepo.WorkflowAsync(id, "reject", req.Remarks, ct), "Benchmark Setup rejected."));

    [HttpPost("setups/{id:guid}/void")]
    [HasPermission(Permissions.MiFundAgent.Void)]
    public async Task<ActionResult<ApiResponse<MiFundIndexSetupDto>>> VoidSetup(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiFundIndexSetupDto>.Ok(await setupRepo.WorkflowAsync(id, "void", req.Remarks, ct), "Benchmark Setup voided."));

    [HttpPost("setups/bulk")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiBulkActionResultDto>>> BulkSetup([FromBody] MiBulkActionRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiBulkActionResultDto>.Ok(await setupRepo.BulkActionAsync(req, ct)));
}

// =============================================================================
// 4. Fund Cash Reference Controller (/api/v1/mi/fund/cash-refs)
// =============================================================================
[ApiController]
[Route("api/v1/mi/fund/cash-refs")]
[RequiresClientModule(ClientModules.MiFundAgent)]
public sealed class MiFundCashRefsController(MiFundCashRefRepository repo) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.MiFundAgent.View)]
    public async Task<ActionResult<ApiResponse<MiListResultDto<MiFundCashRefDto>>>> GetList(
        [FromQuery] ApprovalStatus? status = null, [FromQuery] Guid? fundId = null,
        [FromQuery] string? accountType = null, [FromQuery] string? search = null,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 15, CancellationToken ct = default)
        => Ok(ApiResponse<MiListResultDto<MiFundCashRefDto>>.Ok(await repo.GetListAsync(status, fundId, accountType, search, page, pageSize, ct)));

    [HttpPost]
    [HasPermission(Permissions.MiFundAgent.Create)]
    public async Task<ActionResult<ApiResponse<MiFundCashRefDto>>> Create([FromBody] UpsertMiFundCashRefRequest req, CancellationToken ct)
        => StatusCode(StatusCodes.Status201Created, ApiResponse<MiFundCashRefDto>.Ok(await repo.CreateAsync(req, ct),
            req.SubmitImmediately ? "Fund Cash Reference created and submitted." : "Fund Cash Reference saved as Draft."));

    [HttpPut("{id:guid}")]
    [HasPermission(Permissions.MiFundAgent.Edit)]
    public async Task<ActionResult<ApiResponse<MiFundCashRefDto>>> Update(Guid id, [FromBody] UpsertMiFundCashRefRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiFundCashRefDto>.Ok(await repo.UpdateAsync(id, req, ct), "Draft Fund Cash Reference updated."));

    [HttpDelete("{id:guid}")]
    [HasPermission(Permissions.MiFundAgent.Delete)]
    public async Task<ActionResult<ApiResponse<bool>>> Delete(Guid id, CancellationToken ct)
        => Ok(ApiResponse<bool>.Ok(await repo.DeleteAsync(id, ct), "Draft Fund Cash Reference deleted."));

    [HttpPost("{id:guid}/submit")]
    [HasPermission(Permissions.MiFundAgent.Submit)]
    public async Task<ActionResult<ApiResponse<MiFundCashRefDto>>> Submit(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiFundCashRefDto>.Ok(await repo.WorkflowAsync(id, "submit", req?.Remarks, ct), "Fund Cash Reference submitted."));

    [HttpPost("{id:guid}/approve")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiFundCashRefDto>>> Approve(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiFundCashRefDto>.Ok(await repo.WorkflowAsync(id, "approve", req?.Remarks, ct), "Fund Cash Reference approved."));

    [HttpPost("{id:guid}/reject")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiFundCashRefDto>>> Reject(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiFundCashRefDto>.Ok(await repo.WorkflowAsync(id, "reject", req.Remarks, ct), "Fund Cash Reference rejected."));

    [HttpPost("{id:guid}/void")]
    [HasPermission(Permissions.MiFundAgent.Void)]
    public async Task<ActionResult<ApiResponse<MiFundCashRefDto>>> Void(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiFundCashRefDto>.Ok(await repo.WorkflowAsync(id, "void", req.Remarks, ct), "Fund Cash Reference voided."));

    [HttpPost("bulk")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiBulkActionResultDto>>> Bulk([FromBody] MiBulkActionRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiBulkActionResultDto>.Ok(await repo.BulkActionAsync(req, ct)));
}

// =============================================================================
// 5. Switching Fund & APERD Cut-Off Controller (/api/v1/mi/fund/switching-cutoff)
// =============================================================================
[ApiController]
[Route("api/v1/mi/fund/switching-cutoff")]
[RequiresClientModule(ClientModules.MiFundAgent)]
public sealed class MiSwitchingCutoffController(
    MiSwitchingFundRepository switchRepo,
    MiCutOffDateAperdDscRepository cutoffRepo) : ControllerBase
{
    // ---- Tab 1: Switching Matrix ----
    [HttpGet("switching")]
    [HasPermission(Permissions.MiFundAgent.View)]
    public async Task<ActionResult<ApiResponse<MiListResultDto<MiSwitchingFundDto>>>> GetSwitching(
        [FromQuery] ApprovalStatus? status = null, [FromQuery] string? search = null,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 15, CancellationToken ct = default)
        => Ok(ApiResponse<MiListResultDto<MiSwitchingFundDto>>.Ok(await switchRepo.GetListAsync(status, search, page, pageSize, ct)));

    [HttpPost("switching")]
    [HasPermission(Permissions.MiFundAgent.Create)]
    public async Task<ActionResult<ApiResponse<MiSwitchingFundDto>>> CreateSwitching([FromBody] UpsertMiSwitchingFundRequest req, CancellationToken ct)
        => StatusCode(StatusCodes.Status201Created, ApiResponse<MiSwitchingFundDto>.Ok(await switchRepo.CreateAsync(req, ct),
            req.SubmitImmediately ? "Switching rule created and submitted." : "Switching rule saved as Draft."));

    [HttpPut("switching/{id:guid}")]
    [HasPermission(Permissions.MiFundAgent.Edit)]
    public async Task<ActionResult<ApiResponse<MiSwitchingFundDto>>> UpdateSwitching(Guid id, [FromBody] UpsertMiSwitchingFundRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiSwitchingFundDto>.Ok(await switchRepo.UpdateAsync(id, req, ct), "Draft switching rule updated."));

    [HttpDelete("switching/{id:guid}")]
    [HasPermission(Permissions.MiFundAgent.Delete)]
    public async Task<ActionResult<ApiResponse<bool>>> DeleteSwitching(Guid id, CancellationToken ct)
        => Ok(ApiResponse<bool>.Ok(await switchRepo.DeleteAsync(id, ct), "Draft switching rule deleted."));

    [HttpPost("switching/{id:guid}/submit")]
    [HasPermission(Permissions.MiFundAgent.Submit)]
    public async Task<ActionResult<ApiResponse<MiSwitchingFundDto>>> SubmitSwitching(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiSwitchingFundDto>.Ok(await switchRepo.WorkflowAsync(id, "submit", req?.Remarks, ct), "Switching rule submitted."));

    [HttpPost("switching/{id:guid}/approve")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiSwitchingFundDto>>> ApproveSwitching(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiSwitchingFundDto>.Ok(await switchRepo.WorkflowAsync(id, "approve", req?.Remarks, ct), "Switching rule approved."));

    [HttpPost("switching/{id:guid}/reject")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiSwitchingFundDto>>> RejectSwitching(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiSwitchingFundDto>.Ok(await switchRepo.WorkflowAsync(id, "reject", req.Remarks, ct), "Switching rule rejected."));

    [HttpPost("switching/{id:guid}/void")]
    [HasPermission(Permissions.MiFundAgent.Void)]
    public async Task<ActionResult<ApiResponse<MiSwitchingFundDto>>> VoidSwitching(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiSwitchingFundDto>.Ok(await switchRepo.WorkflowAsync(id, "void", req.Remarks, ct), "Switching rule voided."));

    [HttpPost("switching/bulk")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiBulkActionResultDto>>> BulkSwitching([FromBody] MiBulkActionRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiBulkActionResultDto>.Ok(await switchRepo.BulkActionAsync(req, ct)));

    // ---- Tab 2: APERD / DSC Cut-Off Dates ----
    [HttpGet("cutoffs")]
    [HasPermission(Permissions.MiFundAgent.View)]
    public async Task<ActionResult<ApiResponse<MiListResultDto<MiCutOffDateAperdDscDto>>>> GetCutoffs(
        [FromQuery] ApprovalStatus? status = null, [FromQuery] Guid? agentId = null, [FromQuery] Guid? fundId = null,
        [FromQuery] string? search = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 15, CancellationToken ct = default)
        => Ok(ApiResponse<MiListResultDto<MiCutOffDateAperdDscDto>>.Ok(await cutoffRepo.GetListAsync(status, agentId, fundId, search, page, pageSize, ct)));

    [HttpPost("cutoffs")]
    [HasPermission(Permissions.MiFundAgent.Create)]
    public async Task<ActionResult<ApiResponse<MiCutOffDateAperdDscDto>>> CreateCutoff([FromBody] UpsertMiCutOffDateAperdDscRequest req, CancellationToken ct)
        => StatusCode(StatusCodes.Status201Created, ApiResponse<MiCutOffDateAperdDscDto>.Ok(await cutoffRepo.CreateAsync(req, ct),
            req.SubmitImmediately ? "APERD Cut-Off created and submitted." : "APERD Cut-Off saved as Draft."));

    [HttpPut("cutoffs/{id:guid}")]
    [HasPermission(Permissions.MiFundAgent.Edit)]
    public async Task<ActionResult<ApiResponse<MiCutOffDateAperdDscDto>>> UpdateCutoff(Guid id, [FromBody] UpsertMiCutOffDateAperdDscRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiCutOffDateAperdDscDto>.Ok(await cutoffRepo.UpdateAsync(id, req, ct), "Draft APERD Cut-Off updated."));

    [HttpDelete("cutoffs/{id:guid}")]
    [HasPermission(Permissions.MiFundAgent.Delete)]
    public async Task<ActionResult<ApiResponse<bool>>> DeleteCutoff(Guid id, CancellationToken ct)
        => Ok(ApiResponse<bool>.Ok(await cutoffRepo.DeleteAsync(id, ct), "Draft APERD Cut-Off deleted."));

    [HttpPost("cutoffs/{id:guid}/submit")]
    [HasPermission(Permissions.MiFundAgent.Submit)]
    public async Task<ActionResult<ApiResponse<MiCutOffDateAperdDscDto>>> SubmitCutoff(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiCutOffDateAperdDscDto>.Ok(await cutoffRepo.WorkflowAsync(id, "submit", req?.Remarks, ct), "APERD Cut-Off submitted."));

    [HttpPost("cutoffs/{id:guid}/approve")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiCutOffDateAperdDscDto>>> ApproveCutoff(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiCutOffDateAperdDscDto>.Ok(await cutoffRepo.WorkflowAsync(id, "approve", req?.Remarks, ct), "APERD Cut-Off approved."));

    [HttpPost("cutoffs/{id:guid}/reject")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiCutOffDateAperdDscDto>>> RejectCutoff(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiCutOffDateAperdDscDto>.Ok(await cutoffRepo.WorkflowAsync(id, "reject", req.Remarks, ct), "APERD Cut-Off rejected."));

    [HttpPost("cutoffs/{id:guid}/void")]
    [HasPermission(Permissions.MiFundAgent.Void)]
    public async Task<ActionResult<ApiResponse<MiCutOffDateAperdDscDto>>> VoidCutoff(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiCutOffDateAperdDscDto>.Ok(await cutoffRepo.WorkflowAsync(id, "void", req.Remarks, ct), "APERD Cut-Off voided."));

    [HttpPost("cutoffs/bulk")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiBulkActionResultDto>>> BulkCutoff([FromBody] MiBulkActionRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiBulkActionResultDto>.Ok(await cutoffRepo.BulkActionAsync(req, ct)));
}

// =============================================================================
// 6. Selling Agent (APERD) Controller (/api/v1/mi/fund/agents)
// =============================================================================
[ApiController]
[Route("api/v1/mi/fund/agents")]
[RequiresClientModule(ClientModules.MiFundAgent)]
public sealed class MiAgentsController(MiAgentRepository repo) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.MiFundAgent.View)]
    public async Task<ActionResult<ApiResponse<MiListResultDto<MiAgentDto>>>> GetList(
        [FromQuery] ApprovalStatus? status = null, [FromQuery] bool? isGroup = null,
        [FromQuery] string? search = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 15, CancellationToken ct = default)
        => Ok(ApiResponse<MiListResultDto<MiAgentDto>>.Ok(await repo.GetListAsync(status, isGroup, search, page, pageSize, ct)));

    [HttpPost("restructure")]
    [HasPermission(Permissions.MiFundAgent.Edit)]
    public async Task<ActionResult<ApiResponse<AgentRestructureResultDto>>> RestructureHierarchy(CancellationToken ct)
        => Ok(ApiResponse<AgentRestructureResultDto>.Ok(await repo.RestructureHierarchyAsync(ct), "Agent hierarchy restructured."));

    [HttpPost]
    [HasPermission(Permissions.MiFundAgent.Create)]
    public async Task<ActionResult<ApiResponse<MiAgentDto>>> Create([FromBody] UpsertMiAgentRequest req, CancellationToken ct)
        => StatusCode(StatusCodes.Status201Created, ApiResponse<MiAgentDto>.Ok(await repo.CreateAsync(req, ct),
            req.SubmitImmediately ? "Selling Agent created and submitted." : "Selling Agent saved as Draft."));

    [HttpPut("{id:guid}")]
    [HasPermission(Permissions.MiFundAgent.Edit)]
    public async Task<ActionResult<ApiResponse<MiAgentDto>>> Update(Guid id, [FromBody] UpsertMiAgentRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiAgentDto>.Ok(await repo.UpdateAsync(id, req, ct), "Draft Selling Agent updated."));

    [HttpDelete("{id:guid}")]
    [HasPermission(Permissions.MiFundAgent.Delete)]
    public async Task<ActionResult<ApiResponse<bool>>> Delete(Guid id, CancellationToken ct)
        => Ok(ApiResponse<bool>.Ok(await repo.DeleteAsync(id, ct), "Draft Selling Agent deleted."));

    [HttpPost("{id:guid}/submit")]
    [HasPermission(Permissions.MiFundAgent.Submit)]
    public async Task<ActionResult<ApiResponse<MiAgentDto>>> Submit(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiAgentDto>.Ok(await repo.WorkflowAsync(id, "submit", req?.Remarks, ct), "Selling Agent submitted."));

    [HttpPost("{id:guid}/approve")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiAgentDto>>> Approve(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiAgentDto>.Ok(await repo.WorkflowAsync(id, "approve", req?.Remarks, ct), "Selling Agent approved."));

    [HttpPost("{id:guid}/reject")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiAgentDto>>> Reject(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiAgentDto>.Ok(await repo.WorkflowAsync(id, "reject", req.Remarks, ct), "Selling Agent rejected."));

    [HttpPost("{id:guid}/void")]
    [HasPermission(Permissions.MiFundAgent.Void)]
    public async Task<ActionResult<ApiResponse<MiAgentDto>>> Void(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiAgentDto>.Ok(await repo.WorkflowAsync(id, "void", req.Remarks, ct), "Selling Agent voided."));

    [HttpPost("bulk")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiBulkActionResultDto>>> Bulk([FromBody] MiBulkActionRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiBulkActionResultDto>.Ok(await repo.BulkActionAsync(req, ct)));
}

// =============================================================================
// 7. Agent Fee Setup Controller (/api/v1/mi/fund/agent-fees)
// =============================================================================
[ApiController]
[Route("api/v1/mi/fund/agent-fees")]
[RequiresClientModule(ClientModules.MiFundAgent)]
public sealed class MiAgentFeeSetupsController(MiAgentFeeSetupRepository repo) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.MiFundAgent.View)]
    public async Task<ActionResult<ApiResponse<MiListResultDto<MiAgentFeeSetupDto>>>> GetList(
        [FromQuery] ApprovalStatus? status = null, [FromQuery] Guid? agentId = null, [FromQuery] Guid? fundId = null,
        [FromQuery] string? search = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 15, CancellationToken ct = default)
        => Ok(ApiResponse<MiListResultDto<MiAgentFeeSetupDto>>.Ok(await repo.GetListAsync(status, agentId, fundId, search, page, pageSize, ct)));

    [HttpPost]
    [HasPermission(Permissions.MiFundAgent.Create)]
    public async Task<ActionResult<ApiResponse<MiAgentFeeSetupDto>>> Create([FromBody] UpsertMiAgentFeeSetupRequest req, CancellationToken ct)
        => StatusCode(StatusCodes.Status201Created, ApiResponse<MiAgentFeeSetupDto>.Ok(await repo.CreateAsync(req, ct),
            req.SubmitImmediately ? "Agent Fee Setup created and submitted." : "Agent Fee Setup saved as Draft."));

    [HttpPut("{id:guid}")]
    [HasPermission(Permissions.MiFundAgent.Edit)]
    public async Task<ActionResult<ApiResponse<MiAgentFeeSetupDto>>> Update(Guid id, [FromBody] UpsertMiAgentFeeSetupRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiAgentFeeSetupDto>.Ok(await repo.UpdateAsync(id, req, ct), "Draft Agent Fee Setup updated."));

    [HttpDelete("{id:guid}")]
    [HasPermission(Permissions.MiFundAgent.Delete)]
    public async Task<ActionResult<ApiResponse<bool>>> Delete(Guid id, CancellationToken ct)
        => Ok(ApiResponse<bool>.Ok(await repo.DeleteAsync(id, ct), "Draft Agent Fee Setup deleted."));

    [HttpPost("{id:guid}/submit")]
    [HasPermission(Permissions.MiFundAgent.Submit)]
    public async Task<ActionResult<ApiResponse<MiAgentFeeSetupDto>>> Submit(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiAgentFeeSetupDto>.Ok(await repo.WorkflowAsync(id, "submit", req?.Remarks, ct), "Agent Fee Setup submitted."));

    [HttpPost("{id:guid}/approve")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiAgentFeeSetupDto>>> Approve(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiAgentFeeSetupDto>.Ok(await repo.WorkflowAsync(id, "approve", req?.Remarks, ct), "Agent Fee Setup approved."));

    [HttpPost("{id:guid}/reject")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiAgentFeeSetupDto>>> Reject(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiAgentFeeSetupDto>.Ok(await repo.WorkflowAsync(id, "reject", req.Remarks, ct), "Agent Fee Setup rejected."));

    [HttpPost("{id:guid}/void")]
    [HasPermission(Permissions.MiFundAgent.Void)]
    public async Task<ActionResult<ApiResponse<MiAgentFeeSetupDto>>> Void(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiAgentFeeSetupDto>.Ok(await repo.WorkflowAsync(id, "void", req.Remarks, ct), "Agent Fee Setup voided."));

    [HttpPost("bulk")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiBulkActionResultDto>>> Bulk([FromBody] MiBulkActionRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiBulkActionResultDto>.Ok(await repo.BulkActionAsync(req, ct)));
}

// =============================================================================
// 8. Parent Agent Movement Controller (/api/v1/mi/fund/agent-movements)
// =============================================================================
[ApiController]
[Route("api/v1/mi/fund/agent-movements")]
[RequiresClientModule(ClientModules.MiFundAgent)]
public sealed class MiParentAgentMovementsController(MiParentAgentMovementRepository repo) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.MiFundAgent.View)]
    public async Task<ActionResult<ApiResponse<MiListResultDto<MiParentAgentMovementDto>>>> GetList(
        [FromQuery] ApprovalStatus? status = null, [FromQuery] Guid? agentId = null,
        [FromQuery] string? search = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 15, CancellationToken ct = default)
        => Ok(ApiResponse<MiListResultDto<MiParentAgentMovementDto>>.Ok(await repo.GetListAsync(status, agentId, search, page, pageSize, ct)));

    [HttpPost]
    [HasPermission(Permissions.MiFundAgent.Create)]
    public async Task<ActionResult<ApiResponse<MiParentAgentMovementDto>>> Create([FromBody] UpsertMiParentAgentMovementRequest req, CancellationToken ct)
        => StatusCode(StatusCodes.Status201Created, ApiResponse<MiParentAgentMovementDto>.Ok(await repo.CreateAsync(req, ct),
            req.SubmitImmediately ? "Parent Agent Movement created and submitted." : "Parent Agent Movement saved as Draft."));

    [HttpPut("{id:guid}")]
    [HasPermission(Permissions.MiFundAgent.Edit)]
    public async Task<ActionResult<ApiResponse<MiParentAgentMovementDto>>> Update(Guid id, [FromBody] UpsertMiParentAgentMovementRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiParentAgentMovementDto>.Ok(await repo.UpdateAsync(id, req, ct), "Draft Parent Agent Movement updated."));

    [HttpDelete("{id:guid}")]
    [HasPermission(Permissions.MiFundAgent.Delete)]
    public async Task<ActionResult<ApiResponse<bool>>> Delete(Guid id, CancellationToken ct)
        => Ok(ApiResponse<bool>.Ok(await repo.DeleteAsync(id, ct), "Draft Parent Agent Movement deleted."));

    [HttpPost("{id:guid}/submit")]
    [HasPermission(Permissions.MiFundAgent.Submit)]
    public async Task<ActionResult<ApiResponse<MiParentAgentMovementDto>>> Submit(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiParentAgentMovementDto>.Ok(await repo.WorkflowAsync(id, "submit", req?.Remarks, ct), "Parent Agent Movement submitted."));

    [HttpPost("{id:guid}/approve")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiParentAgentMovementDto>>> Approve(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiParentAgentMovementDto>.Ok(await repo.WorkflowAsync(id, "approve", req?.Remarks, ct), "Parent Agent Movement approved and applied."));

    [HttpPost("{id:guid}/reject")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiParentAgentMovementDto>>> Reject(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiParentAgentMovementDto>.Ok(await repo.WorkflowAsync(id, "reject", req.Remarks, ct), "Parent Agent Movement rejected."));

    [HttpPost("{id:guid}/void")]
    [HasPermission(Permissions.MiFundAgent.Void)]
    public async Task<ActionResult<ApiResponse<MiParentAgentMovementDto>>> Void(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiParentAgentMovementDto>.Ok(await repo.WorkflowAsync(id, "void", req.Remarks, ct), "Parent Agent Movement voided."));

    [HttpPost("bulk")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiBulkActionResultDto>>> Bulk([FromBody] MiBulkActionRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiBulkActionResultDto>.Ok(await repo.BulkActionAsync(req, ct)));
}
