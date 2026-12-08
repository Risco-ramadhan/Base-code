using EnterpriseBase.Application.Common.Models;
using EnterpriseBase.Application.Features.ProductMiV2;
using EnterpriseBase.Domain.Constants;
using EnterpriseBase.Domain.Entities;
using EnterpriseBase.Infrastructure.Repositories.ProductMiV2;
using EnterpriseBase.WebAPI.Security;
using Microsoft.AspNetCore.Mvc;

namespace EnterpriseBase.WebAPI.Controllers;

// =============================================================================
// 0. Unified Lookups Controller (/api/v1/mi/bank/lookups)
// =============================================================================
[ApiController]
[Route("api/v1/mi/bank/lookups")]
[RequiresClientModule(ClientModules.MiBankCounterparty)]
public sealed class MiBankCounterpartyLookupsController(MiBankCounterpartyLookupRepository repo) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.MiBankCounterparty.View)]
    public async Task<ActionResult<ApiResponse<MiBankCounterpartyLookupsDto>>> GetLookups(CancellationToken ct)
    {
        var result = await repo.GetLookupsAsync(ct);
        return Ok(ApiResponse<MiBankCounterpartyLookupsDto>.Ok(result));
    }
}

// =============================================================================
// 1. Holdings Controller (/api/v1/mi/bank/holdings)
// =============================================================================
[ApiController]
[Route("api/v1/mi/bank/holdings")]
[RequiresClientModule(ClientModules.MiBankCounterparty)]
public sealed class MiHoldingsController(MiHoldingRepository repo) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.MiBankCounterparty.View)]
    public async Task<ActionResult<ApiResponse<MiListResultDto<MiHoldingDto>>>> GetList(
        [FromQuery] ApprovalStatus? status = null,
        [FromQuery] string? search = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 15,
        CancellationToken ct = default)
        => Ok(ApiResponse<MiListResultDto<MiHoldingDto>>.Ok(await repo.GetListAsync(status, search, page, pageSize, ct)));

    [HttpPost]
    [HasPermission(Permissions.MiBankCounterparty.Create)]
    public async Task<ActionResult<ApiResponse<MiHoldingDto>>> Create([FromBody] UpsertMiHoldingRequest req, CancellationToken ct)
    {
        var result = await repo.CreateAsync(req, ct);
        return StatusCode(StatusCodes.Status201Created, ApiResponse<MiHoldingDto>.Ok(result,
            req.SubmitImmediately ? "Holding created and submitted for approval." : "Holding saved as Draft."));
    }

    [HttpPut("{id:guid}")]
    [HasPermission(Permissions.MiBankCounterparty.Edit)]
    public async Task<ActionResult<ApiResponse<MiHoldingDto>>> Update(Guid id, [FromBody] UpsertMiHoldingRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiHoldingDto>.Ok(await repo.UpdateAsync(id, req, ct), "Draft holding updated."));

    [HttpDelete("{id:guid}")]
    [HasPermission(Permissions.MiBankCounterparty.Delete)]
    public async Task<ActionResult<ApiResponse<bool>>> Delete(Guid id, CancellationToken ct)
        => Ok(ApiResponse<bool>.Ok(await repo.DeleteAsync(id, ct), "Draft holding deleted."));

    [HttpPost("{id:guid}/submit")]
    [HasPermission(Permissions.MiBankCounterparty.Submit)]
    public async Task<ActionResult<ApiResponse<MiHoldingDto>>> Submit(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
    {
        var result = await repo.SubmitAsync(id, req?.Remarks, ct);
        return Ok(ApiResponse<MiHoldingDto>.Ok(result, $"Holding transitioned to {result.ApprovalStatus}."));
    }

    [HttpPost("{id:guid}/approve")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiHoldingDto>>> Approve(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
    {
        var result = await repo.ApproveAsync(id, req?.Remarks, ct);
        return Ok(ApiResponse<MiHoldingDto>.Ok(result, $"Holding approved ({result.ApprovalStatus})."));
    }

    [HttpPost("{id:guid}/reject")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiHoldingDto>>> Reject(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiHoldingDto>.Ok(await repo.RejectAsync(id, req.Remarks ?? string.Empty, ct), "Holding rejected (Final)."));

    [HttpPost("{id:guid}/void")]
    [HasPermission(Permissions.MiBankCounterparty.Void)]
    public async Task<ActionResult<ApiResponse<MiHoldingDto>>> Void(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiHoldingDto>.Ok(await repo.VoidAsync(id, req.Remarks ?? string.Empty, ct), "Holding voided (Final)."));

    [HttpPost("bulk")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiBulkActionResultDto>>> Bulk([FromBody] MiBulkActionRequest req, CancellationToken ct)
    {
        var result = await repo.BulkActionAsync(req, ct);
        return Ok(ApiResponse<MiBulkActionResultDto>.Ok(result, $"Bulk {req.Action}: {result.SucceededCount}/{result.TotalRequested} succeeded."));
    }
}

// =============================================================================
// 2. Issuers Controller (/api/v1/mi/bank/issuers)
// =============================================================================
[ApiController]
[Route("api/v1/mi/bank/issuers")]
[RequiresClientModule(ClientModules.MiBankCounterparty)]
public sealed class MiIssuersController(MiIssuerRepository repo) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.MiBankCounterparty.View)]
    public async Task<ActionResult<ApiResponse<MiListResultDto<MiIssuerDto>>>> GetList(
        [FromQuery] ApprovalStatus? status = null,
        [FromQuery] Guid? holdingId = null,
        [FromQuery] string? search = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 15,
        CancellationToken ct = default)
        => Ok(ApiResponse<MiListResultDto<MiIssuerDto>>.Ok(await repo.GetListAsync(status, holdingId, search, page, pageSize, ct)));

    [HttpPost]
    [HasPermission(Permissions.MiBankCounterparty.Create)]
    public async Task<ActionResult<ApiResponse<MiIssuerDto>>> Create([FromBody] UpsertMiIssuerRequest req, CancellationToken ct)
    {
        var result = await repo.CreateAsync(req, ct);
        return StatusCode(StatusCodes.Status201Created, ApiResponse<MiIssuerDto>.Ok(result,
            req.SubmitImmediately ? "Issuer created and submitted for approval." : "Issuer saved as Draft."));
    }

    [HttpPut("{id:guid}")]
    [HasPermission(Permissions.MiBankCounterparty.Edit)]
    public async Task<ActionResult<ApiResponse<MiIssuerDto>>> Update(Guid id, [FromBody] UpsertMiIssuerRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiIssuerDto>.Ok(await repo.UpdateAsync(id, req, ct), "Draft issuer updated."));

    [HttpDelete("{id:guid}")]
    [HasPermission(Permissions.MiBankCounterparty.Delete)]
    public async Task<ActionResult<ApiResponse<bool>>> Delete(Guid id, CancellationToken ct)
        => Ok(ApiResponse<bool>.Ok(await repo.DeleteAsync(id, ct), "Draft issuer deleted."));

    [HttpPost("{id:guid}/submit")]
    [HasPermission(Permissions.MiBankCounterparty.Submit)]
    public async Task<ActionResult<ApiResponse<MiIssuerDto>>> Submit(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
    {
        var result = await repo.SubmitAsync(id, req?.Remarks, ct);
        return Ok(ApiResponse<MiIssuerDto>.Ok(result, $"Issuer transitioned to {result.ApprovalStatus}."));
    }

    [HttpPost("{id:guid}/approve")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiIssuerDto>>> Approve(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
    {
        var result = await repo.ApproveAsync(id, req?.Remarks, ct);
        return Ok(ApiResponse<MiIssuerDto>.Ok(result, $"Issuer approved ({result.ApprovalStatus})."));
    }

    [HttpPost("{id:guid}/reject")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiIssuerDto>>> Reject(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiIssuerDto>.Ok(await repo.RejectAsync(id, req.Remarks ?? string.Empty, ct), "Issuer rejected (Final)."));

    [HttpPost("{id:guid}/void")]
    [HasPermission(Permissions.MiBankCounterparty.Void)]
    public async Task<ActionResult<ApiResponse<MiIssuerDto>>> Void(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiIssuerDto>.Ok(await repo.VoidAsync(id, req.Remarks ?? string.Empty, ct), "Issuer voided (Final)."));

    [HttpPost("bulk")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiBulkActionResultDto>>> Bulk([FromBody] MiBulkActionRequest req, CancellationToken ct)
    {
        var result = await repo.BulkActionAsync(req, ct);
        return Ok(ApiResponse<MiBulkActionResultDto>.Ok(result, $"Bulk {req.Action}: {result.SucceededCount}/{result.TotalRequested} succeeded."));
    }
}

// =============================================================================
// 3. Banks Controller (/api/v1/mi/bank/banks)
// =============================================================================
[ApiController]
[Route("api/v1/mi/bank/banks")]
[RequiresClientModule(ClientModules.MiBankCounterparty)]
public sealed class MiBanksController(MiBankRepository repo) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.MiBankCounterparty.View)]
    public async Task<ActionResult<ApiResponse<MiListResultDto<MiBankDto>>>> GetList(
        [FromQuery] ApprovalStatus? status = null,
        [FromQuery] bool? isSyariah = null,
        [FromQuery] string? search = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 15,
        CancellationToken ct = default)
        => Ok(ApiResponse<MiListResultDto<MiBankDto>>.Ok(await repo.GetListAsync(status, isSyariah, search, page, pageSize, ct)));

    [HttpPost]
    [HasPermission(Permissions.MiBankCounterparty.Create)]
    public async Task<ActionResult<ApiResponse<MiBankDto>>> Create([FromBody] UpsertMiBankRequest req, CancellationToken ct)
    {
        var result = await repo.CreateAsync(req, ct);
        return StatusCode(StatusCodes.Status201Created, ApiResponse<MiBankDto>.Ok(result,
            req.SubmitImmediately ? "Bank created and submitted for approval." : "Bank saved as Draft."));
    }

    [HttpPut("{id:guid}")]
    [HasPermission(Permissions.MiBankCounterparty.Edit)]
    public async Task<ActionResult<ApiResponse<MiBankDto>>> Update(Guid id, [FromBody] UpsertMiBankRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiBankDto>.Ok(await repo.UpdateAsync(id, req, ct), "Draft bank updated."));

    [HttpDelete("{id:guid}")]
    [HasPermission(Permissions.MiBankCounterparty.Delete)]
    public async Task<ActionResult<ApiResponse<bool>>> Delete(Guid id, CancellationToken ct)
        => Ok(ApiResponse<bool>.Ok(await repo.DeleteAsync(id, ct), "Draft bank deleted."));

    [HttpPost("{id:guid}/submit")]
    [HasPermission(Permissions.MiBankCounterparty.Submit)]
    public async Task<ActionResult<ApiResponse<MiBankDto>>> Submit(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
    {
        var result = await repo.SubmitAsync(id, req?.Remarks, ct);
        return Ok(ApiResponse<MiBankDto>.Ok(result, $"Bank transitioned to {result.ApprovalStatus}."));
    }

    [HttpPost("{id:guid}/approve")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiBankDto>>> Approve(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
    {
        var result = await repo.ApproveAsync(id, req?.Remarks, ct);
        return Ok(ApiResponse<MiBankDto>.Ok(result, $"Bank approved ({result.ApprovalStatus})."));
    }

    [HttpPost("{id:guid}/reject")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiBankDto>>> Reject(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiBankDto>.Ok(await repo.RejectAsync(id, req.Remarks ?? string.Empty, ct), "Bank rejected (Final)."));

    [HttpPost("{id:guid}/void")]
    [HasPermission(Permissions.MiBankCounterparty.Void)]
    public async Task<ActionResult<ApiResponse<MiBankDto>>> Void(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiBankDto>.Ok(await repo.VoidAsync(id, req.Remarks ?? string.Empty, ct), "Bank voided (Final)."));

    [HttpPost("bulk")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiBulkActionResultDto>>> Bulk([FromBody] MiBulkActionRequest req, CancellationToken ct)
    {
        var result = await repo.BulkActionAsync(req, ct);
        return Ok(ApiResponse<MiBulkActionResultDto>.Ok(result, $"Bulk {req.Action}: {result.SucceededCount}/{result.TotalRequested} succeeded."));
    }
}

// =============================================================================
// 4. Bank Branches Controller (/api/v1/mi/bank/bank-branches)
// =============================================================================
[ApiController]
[Route("api/v1/mi/bank/bank-branches")]
[RequiresClientModule(ClientModules.MiBankCounterparty)]
public sealed class MiBankBranchesController(MiBankBranchRepository repo) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.MiBankCounterparty.View)]
    public async Task<ActionResult<ApiResponse<MiListResultDto<MiBankBranchDto>>>> GetList(
        [FromQuery] ApprovalStatus? status = null,
        [FromQuery] Guid? bankId = null,
        [FromQuery] string? branchType = null,
        [FromQuery] string? search = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 15,
        CancellationToken ct = default)
        => Ok(ApiResponse<MiListResultDto<MiBankBranchDto>>.Ok(await repo.GetListAsync(status, bankId, branchType, search, page, pageSize, ct)));

    [HttpPost]
    [HasPermission(Permissions.MiBankCounterparty.Create)]
    public async Task<ActionResult<ApiResponse<MiBankBranchDto>>> Create([FromBody] UpsertMiBankBranchRequest req, CancellationToken ct)
    {
        var result = await repo.CreateAsync(req, ct);
        return StatusCode(StatusCodes.Status201Created, ApiResponse<MiBankBranchDto>.Ok(result,
            req.SubmitImmediately ? "Bank Branch created and submitted for approval." : "Bank Branch saved as Draft."));
    }

    [HttpPut("{id:guid}")]
    [HasPermission(Permissions.MiBankCounterparty.Edit)]
    public async Task<ActionResult<ApiResponse<MiBankBranchDto>>> Update(Guid id, [FromBody] UpsertMiBankBranchRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiBankBranchDto>.Ok(await repo.UpdateAsync(id, req, ct), "Draft bank branch updated."));

    [HttpDelete("{id:guid}")]
    [HasPermission(Permissions.MiBankCounterparty.Delete)]
    public async Task<ActionResult<ApiResponse<bool>>> Delete(Guid id, CancellationToken ct)
        => Ok(ApiResponse<bool>.Ok(await repo.DeleteAsync(id, ct), "Draft bank branch deleted."));

    [HttpPost("{id:guid}/submit")]
    [HasPermission(Permissions.MiBankCounterparty.Submit)]
    public async Task<ActionResult<ApiResponse<MiBankBranchDto>>> Submit(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
    {
        var result = await repo.SubmitAsync(id, req?.Remarks, ct);
        return Ok(ApiResponse<MiBankBranchDto>.Ok(result, $"Bank Branch transitioned to {result.ApprovalStatus}."));
    }

    [HttpPost("{id:guid}/approve")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiBankBranchDto>>> Approve(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
    {
        var result = await repo.ApproveAsync(id, req?.Remarks, ct);
        return Ok(ApiResponse<MiBankBranchDto>.Ok(result, $"Bank Branch approved ({result.ApprovalStatus})."));
    }

    [HttpPost("{id:guid}/reject")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiBankBranchDto>>> Reject(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiBankBranchDto>.Ok(await repo.RejectAsync(id, req.Remarks ?? string.Empty, ct), "Bank Branch rejected (Final)."));

    [HttpPost("{id:guid}/void")]
    [HasPermission(Permissions.MiBankCounterparty.Void)]
    public async Task<ActionResult<ApiResponse<MiBankBranchDto>>> Void(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiBankBranchDto>.Ok(await repo.VoidAsync(id, req.Remarks ?? string.Empty, ct), "Bank Branch voided (Final)."));

    [HttpPost("bulk")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiBulkActionResultDto>>> Bulk([FromBody] MiBulkActionRequest req, CancellationToken ct)
    {
        var result = await repo.BulkActionAsync(req, ct);
        return Ok(ApiResponse<MiBulkActionResultDto>.Ok(result, $"Bulk {req.Action}: {result.SucceededCount}/{result.TotalRequested} succeeded."));
    }
}

// =============================================================================
// 5. Bank Interest Setups Controller (/api/v1/mi/bank/bank-interest-setups)
// =============================================================================
[ApiController]
[Route("api/v1/mi/bank/bank-interest-setups")]
[RequiresClientModule(ClientModules.MiBankCounterparty)]
public sealed class MiBankInterestSetupsController(MiBankInterestSetupRepository repo) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.MiBankCounterparty.View)]
    public async Task<ActionResult<ApiResponse<MiListResultDto<MiBankInterestSetupDto>>>> GetList(
        [FromQuery] ApprovalStatus? status = null,
        [FromQuery] Guid? bankBranchId = null,
        [FromQuery] string? feeType = null,
        [FromQuery] string? search = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 15,
        CancellationToken ct = default)
        => Ok(ApiResponse<MiListResultDto<MiBankInterestSetupDto>>.Ok(await repo.GetListAsync(status, bankBranchId, feeType, search, page, pageSize, ct)));

    [HttpPost]
    [HasPermission(Permissions.MiBankCounterparty.Create)]
    public async Task<ActionResult<ApiResponse<MiBankInterestSetupDto>>> Create([FromBody] UpsertMiBankInterestSetupRequest req, CancellationToken ct)
    {
        var result = await repo.CreateAsync(req, ct);
        return StatusCode(StatusCodes.Status201Created, ApiResponse<MiBankInterestSetupDto>.Ok(result,
            req.SubmitImmediately ? "Bank Interest Setup created and submitted for approval." : "Bank Interest Setup saved as Draft."));
    }

    [HttpPut("{id:guid}")]
    [HasPermission(Permissions.MiBankCounterparty.Edit)]
    public async Task<ActionResult<ApiResponse<MiBankInterestSetupDto>>> Update(Guid id, [FromBody] UpsertMiBankInterestSetupRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiBankInterestSetupDto>.Ok(await repo.UpdateAsync(id, req, ct), "Draft bank interest setup updated."));

    [HttpDelete("{id:guid}")]
    [HasPermission(Permissions.MiBankCounterparty.Delete)]
    public async Task<ActionResult<ApiResponse<bool>>> Delete(Guid id, CancellationToken ct)
        => Ok(ApiResponse<bool>.Ok(await repo.DeleteAsync(id, ct), "Draft bank interest setup deleted."));

    [HttpPost("{id:guid}/submit")]
    [HasPermission(Permissions.MiBankCounterparty.Submit)]
    public async Task<ActionResult<ApiResponse<MiBankInterestSetupDto>>> Submit(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
    {
        var result = await repo.SubmitAsync(id, req?.Remarks, ct);
        return Ok(ApiResponse<MiBankInterestSetupDto>.Ok(result, $"Bank Interest Setup transitioned to {result.ApprovalStatus}."));
    }

    [HttpPost("{id:guid}/approve")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiBankInterestSetupDto>>> Approve(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
    {
        var result = await repo.ApproveAsync(id, req?.Remarks, ct);
        return Ok(ApiResponse<MiBankInterestSetupDto>.Ok(result, $"Bank Interest Setup approved ({result.ApprovalStatus})."));
    }

    [HttpPost("{id:guid}/reject")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiBankInterestSetupDto>>> Reject(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiBankInterestSetupDto>.Ok(await repo.RejectAsync(id, req.Remarks ?? string.Empty, ct), "Bank Interest Setup rejected (Final)."));

    [HttpPost("{id:guid}/void")]
    [HasPermission(Permissions.MiBankCounterparty.Void)]
    public async Task<ActionResult<ApiResponse<MiBankInterestSetupDto>>> Void(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiBankInterestSetupDto>.Ok(await repo.VoidAsync(id, req.Remarks ?? string.Empty, ct), "Bank Interest Setup voided (Final)."));

    [HttpPost("bulk")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiBulkActionResultDto>>> Bulk([FromBody] MiBulkActionRequest req, CancellationToken ct)
    {
        var result = await repo.BulkActionAsync(req, ct);
        return Ok(ApiResponse<MiBulkActionResultDto>.Ok(result, $"Bulk {req.Action}: {result.SucceededCount}/{result.TotalRequested} succeeded."));
    }
}

// =============================================================================
// 6. Counterparts Controller (/api/v1/mi/bank/counterparts)
// =============================================================================
[ApiController]
[Route("api/v1/mi/bank/counterparts")]
[RequiresClientModule(ClientModules.MiBankCounterparty)]
public sealed class MiCounterpartsController(MiCounterpartRepository repo) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.MiBankCounterparty.View)]
    public async Task<ActionResult<ApiResponse<MiListResultDto<MiCounterpartDto>>>> GetList(
        [FromQuery] ApprovalStatus? status = null,
        [FromQuery] string? counterpartType = null,
        [FromQuery] string? search = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 15,
        CancellationToken ct = default)
        => Ok(ApiResponse<MiListResultDto<MiCounterpartDto>>.Ok(await repo.GetListAsync(status, counterpartType, search, page, pageSize, ct)));

    [HttpPost]
    [HasPermission(Permissions.MiBankCounterparty.Create)]
    public async Task<ActionResult<ApiResponse<MiCounterpartDto>>> Create([FromBody] UpsertMiCounterpartRequest req, CancellationToken ct)
    {
        var result = await repo.CreateAsync(req, ct);
        return StatusCode(StatusCodes.Status201Created, ApiResponse<MiCounterpartDto>.Ok(result,
            req.SubmitImmediately ? "Counterpart created and submitted for approval." : "Counterpart saved as Draft."));
    }

    [HttpPut("{id:guid}")]
    [HasPermission(Permissions.MiBankCounterparty.Edit)]
    public async Task<ActionResult<ApiResponse<MiCounterpartDto>>> Update(Guid id, [FromBody] UpsertMiCounterpartRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiCounterpartDto>.Ok(await repo.UpdateAsync(id, req, ct), "Draft counterpart updated."));

    [HttpDelete("{id:guid}")]
    [HasPermission(Permissions.MiBankCounterparty.Delete)]
    public async Task<ActionResult<ApiResponse<bool>>> Delete(Guid id, CancellationToken ct)
        => Ok(ApiResponse<bool>.Ok(await repo.DeleteAsync(id, ct), "Draft counterpart deleted."));

    [HttpGet("{id:guid}/fees")]
    [HasPermission(Permissions.MiBankCounterparty.View)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<MiCounterpartFeeSetupDto>>>> GetFees(Guid id, CancellationToken ct)
        => Ok(ApiResponse<IReadOnlyList<MiCounterpartFeeSetupDto>>.Ok(await repo.GetFeesAsync(id, ct)));

    [HttpPost("{id:guid}/fees")]
    [HasPermission(Permissions.MiBankCounterparty.Edit)]
    public async Task<ActionResult<ApiResponse<MiCounterpartFeeSetupDto>>> CreateFee(Guid id, [FromBody] UpsertMiCounterpartFeeSetupRequest req, CancellationToken ct)
        => StatusCode(StatusCodes.Status201Created, ApiResponse<MiCounterpartFeeSetupDto>.Ok(await repo.CreateFeeAsync(id, req, ct), "Counterpart fee tier added."));

    [HttpDelete("{id:guid}/fees/{feeId:guid}")]
    [HasPermission(Permissions.MiBankCounterparty.Edit)]
    public async Task<ActionResult<ApiResponse<bool>>> DeleteFee(Guid id, Guid feeId, CancellationToken ct)
        => Ok(ApiResponse<bool>.Ok(await repo.DeleteFeeAsync(id, feeId, ct), "Counterpart fee tier removed."));

    [HttpPost("{id:guid}/submit")]
    [HasPermission(Permissions.MiBankCounterparty.Submit)]
    public async Task<ActionResult<ApiResponse<MiCounterpartDto>>> Submit(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
    {
        var result = await repo.SubmitAsync(id, req?.Remarks, ct);
        return Ok(ApiResponse<MiCounterpartDto>.Ok(result, $"Counterpart transitioned to {result.ApprovalStatus}."));
    }

    [HttpPost("{id:guid}/approve")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiCounterpartDto>>> Approve(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
    {
        var result = await repo.ApproveAsync(id, req?.Remarks, ct);
        return Ok(ApiResponse<MiCounterpartDto>.Ok(result, $"Counterpart approved ({result.ApprovalStatus})."));
    }

    [HttpPost("{id:guid}/reject")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiCounterpartDto>>> Reject(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiCounterpartDto>.Ok(await repo.RejectAsync(id, req.Remarks ?? string.Empty, ct), "Counterpart rejected (Final)."));

    [HttpPost("{id:guid}/void")]
    [HasPermission(Permissions.MiBankCounterparty.Void)]
    public async Task<ActionResult<ApiResponse<MiCounterpartDto>>> Void(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiCounterpartDto>.Ok(await repo.VoidAsync(id, req.Remarks ?? string.Empty, ct), "Counterpart voided (Final)."));

    [HttpPost("bulk")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiBulkActionResultDto>>> Bulk([FromBody] MiBulkActionRequest req, CancellationToken ct)
    {
        var result = await repo.BulkActionAsync(req, ct);
        return Ok(ApiResponse<MiBulkActionResultDto>.Ok(result, $"Bulk {req.Action}: {result.SucceededCount}/{result.TotalRequested} succeeded."));
    }
}

// =============================================================================
// 7. Counterpart Commissions Controller (/api/v1/mi/bank/counterpart-commissions)
// =============================================================================
[ApiController]
[Route("api/v1/mi/bank/counterpart-commissions")]
[RequiresClientModule(ClientModules.MiBankCounterparty)]
public sealed class MiCounterpartCommissionsController(MiCounterpartCommissionRepository repo) : ControllerBase
{
    [HttpPost("calculate-breakdown")]
    [HasPermission(Permissions.MiBankCounterparty.View)]
    public ActionResult<ApiResponse<CalculateCommissionBreakdownResultDto>> CalculateBreakdown([FromBody] CalculateCommissionBreakdownRequest req)
    {
        var result = MiCounterpartCommissionRepository.CalculateBreakdown(req);
        return Ok(ApiResponse<CalculateCommissionBreakdownResultDto>.Ok(result));
    }

    [HttpGet]
    [HasPermission(Permissions.MiBankCounterparty.View)]
    public async Task<ActionResult<ApiResponse<MiListResultDto<MiCounterpartCommissionDto>>>> GetList(
        [FromQuery] ApprovalStatus? status = null,
        [FromQuery] Guid? counterpartId = null,
        [FromQuery] string? boardType = null,
        [FromQuery] string? search = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 15,
        CancellationToken ct = default)
        => Ok(ApiResponse<MiListResultDto<MiCounterpartCommissionDto>>.Ok(await repo.GetListAsync(status, counterpartId, boardType, search, page, pageSize, ct)));

    [HttpPost]
    [HasPermission(Permissions.MiBankCounterparty.Create)]
    public async Task<ActionResult<ApiResponse<MiCounterpartCommissionDto>>> Create([FromBody] UpsertMiCounterpartCommissionRequest req, CancellationToken ct)
    {
        var result = await repo.CreateAsync(req, ct);
        return StatusCode(StatusCodes.Status201Created, ApiResponse<MiCounterpartCommissionDto>.Ok(result,
            req.SubmitImmediately ? "Counterpart Commission created and submitted for approval." : "Counterpart Commission saved as Draft."));
    }

    [HttpPut("{id:guid}")]
    [HasPermission(Permissions.MiBankCounterparty.Edit)]
    public async Task<ActionResult<ApiResponse<MiCounterpartCommissionDto>>> Update(Guid id, [FromBody] UpsertMiCounterpartCommissionRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiCounterpartCommissionDto>.Ok(await repo.UpdateAsync(id, req, ct), "Draft counterpart commission updated."));

    [HttpDelete("{id:guid}")]
    [HasPermission(Permissions.MiBankCounterparty.Delete)]
    public async Task<ActionResult<ApiResponse<bool>>> Delete(Guid id, CancellationToken ct)
        => Ok(ApiResponse<bool>.Ok(await repo.DeleteAsync(id, ct), "Draft counterpart commission deleted."));

    [HttpPost("{id:guid}/submit")]
    [HasPermission(Permissions.MiBankCounterparty.Submit)]
    public async Task<ActionResult<ApiResponse<MiCounterpartCommissionDto>>> Submit(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
    {
        var result = await repo.SubmitAsync(id, req?.Remarks, ct);
        return Ok(ApiResponse<MiCounterpartCommissionDto>.Ok(result, $"Counterpart Commission transitioned to {result.ApprovalStatus}."));
    }

    [HttpPost("{id:guid}/approve")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiCounterpartCommissionDto>>> Approve(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
    {
        var result = await repo.ApproveAsync(id, req?.Remarks, ct);
        return Ok(ApiResponse<MiCounterpartCommissionDto>.Ok(result, $"Counterpart Commission approved ({result.ApprovalStatus})."));
    }

    [HttpPost("{id:guid}/reject")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiCounterpartCommissionDto>>> Reject(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiCounterpartCommissionDto>.Ok(await repo.RejectAsync(id, req.Remarks ?? string.Empty, ct), "Counterpart Commission rejected (Final)."));

    [HttpPost("{id:guid}/void")]
    [HasPermission(Permissions.MiBankCounterparty.Void)]
    public async Task<ActionResult<ApiResponse<MiCounterpartCommissionDto>>> Void(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiCounterpartCommissionDto>.Ok(await repo.VoidAsync(id, req.Remarks ?? string.Empty, ct), "Counterpart Commission voided (Final)."));

    [HttpPost("bulk")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiBulkActionResultDto>>> Bulk([FromBody] MiBulkActionRequest req, CancellationToken ct)
    {
        var result = await repo.BulkActionAsync(req, ct);
        return Ok(ApiResponse<MiBulkActionResultDto>.Ok(result, $"Bulk {req.Action}: {result.SucceededCount}/{result.TotalRequested} succeeded."));
    }
}

// =============================================================================
// 8. Consignees Controller (/api/v1/mi/bank/consignees)
// =============================================================================
[ApiController]
[Route("api/v1/mi/bank/consignees")]
[RequiresClientModule(ClientModules.MiBankCounterparty)]
public sealed class MiConsigneesController(MiConsigneeRepository repo) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.MiBankCounterparty.View)]
    public async Task<ActionResult<ApiResponse<MiListResultDto<MiConsigneeDto>>>> GetList(
        [FromQuery] ApprovalStatus? status = null,
        [FromQuery] bool? isPpn = null,
        [FromQuery] string? search = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 15,
        CancellationToken ct = default)
        => Ok(ApiResponse<MiListResultDto<MiConsigneeDto>>.Ok(await repo.GetListAsync(status, isPpn, search, page, pageSize, ct)));

    [HttpPost]
    [HasPermission(Permissions.MiBankCounterparty.Create)]
    public async Task<ActionResult<ApiResponse<MiConsigneeDto>>> Create([FromBody] UpsertMiConsigneeRequest req, CancellationToken ct)
    {
        var result = await repo.CreateAsync(req, ct);
        return StatusCode(StatusCodes.Status201Created, ApiResponse<MiConsigneeDto>.Ok(result,
            req.SubmitImmediately ? "Consignee created and submitted for approval." : "Consignee saved as Draft."));
    }

    [HttpPut("{id:guid}")]
    [HasPermission(Permissions.MiBankCounterparty.Edit)]
    public async Task<ActionResult<ApiResponse<MiConsigneeDto>>> Update(Guid id, [FromBody] UpsertMiConsigneeRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiConsigneeDto>.Ok(await repo.UpdateAsync(id, req, ct), "Draft consignee updated."));

    [HttpDelete("{id:guid}")]
    [HasPermission(Permissions.MiBankCounterparty.Delete)]
    public async Task<ActionResult<ApiResponse<bool>>> Delete(Guid id, CancellationToken ct)
        => Ok(ApiResponse<bool>.Ok(await repo.DeleteAsync(id, ct), "Draft consignee deleted."));

    [HttpPost("{id:guid}/submit")]
    [HasPermission(Permissions.MiBankCounterparty.Submit)]
    public async Task<ActionResult<ApiResponse<MiConsigneeDto>>> Submit(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
    {
        var result = await repo.SubmitAsync(id, req?.Remarks, ct);
        return Ok(ApiResponse<MiConsigneeDto>.Ok(result, $"Consignee transitioned to {result.ApprovalStatus}."));
    }

    [HttpPost("{id:guid}/approve")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiConsigneeDto>>> Approve(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
    {
        var result = await repo.ApproveAsync(id, req?.Remarks, ct);
        return Ok(ApiResponse<MiConsigneeDto>.Ok(result, $"Consignee approved ({result.ApprovalStatus})."));
    }

    [HttpPost("{id:guid}/reject")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiConsigneeDto>>> Reject(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiConsigneeDto>.Ok(await repo.RejectAsync(id, req.Remarks ?? string.Empty, ct), "Consignee rejected (Final)."));

    [HttpPost("{id:guid}/void")]
    [HasPermission(Permissions.MiBankCounterparty.Void)]
    public async Task<ActionResult<ApiResponse<MiConsigneeDto>>> Void(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiConsigneeDto>.Ok(await repo.VoidAsync(id, req.Remarks ?? string.Empty, ct), "Consignee voided (Final)."));

    [HttpPost("bulk")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiBulkActionResultDto>>> Bulk([FromBody] MiBulkActionRequest req, CancellationToken ct)
    {
        var result = await repo.BulkActionAsync(req, ct);
        return Ok(ApiResponse<MiBulkActionResultDto>.Ok(result, $"Bulk {req.Action}: {result.SucceededCount}/{result.TotalRequested} succeeded."));
    }
}
