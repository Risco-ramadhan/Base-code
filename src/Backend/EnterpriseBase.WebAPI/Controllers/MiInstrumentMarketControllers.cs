using EnterpriseBase.Application.Common.Models;
using EnterpriseBase.Application.Features.ProductMiV2;
using EnterpriseBase.Domain.Constants;
using EnterpriseBase.Domain.Entities;
using EnterpriseBase.Infrastructure.Repositories.ProductMiV2;
using EnterpriseBase.WebAPI.Security;
using Microsoft.AspNetCore.Mvc;

namespace EnterpriseBase.WebAPI.Controllers;

// =============================================================================
// 0. Unified Lookups Controller (/api/v1/mi/instruments/lookups)
// =============================================================================
[ApiController]
[Route("api/v1/mi/instruments/lookups")]
[RequiresClientModule(ClientModules.MiInstrumentMarket)]
public sealed class MiInstrumentMarketLookupsController(MiInstrumentMarketLookupRepository repo) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.MiInstrumentMarket.View)]
    public async Task<ActionResult<ApiResponse<MiInstrumentMarketLookupsDto>>> GetLookups(CancellationToken ct)
        => Ok(ApiResponse<MiInstrumentMarketLookupsDto>.Ok(await repo.GetLookupsAsync(ct)));
}

// =============================================================================
// 1. Classification Setup Controller (/api/v1/mi/instruments/classifications)
// =============================================================================
[ApiController]
[Route("api/v1/mi/instruments/classifications")]
[RequiresClientModule(ClientModules.MiInstrumentMarket)]
public sealed class MiClassificationsController(MiClassificationRepository repo) : ControllerBase
{
    // ---- Sectors ----
    [HttpGet("sectors")]
    [HasPermission(Permissions.MiInstrumentMarket.View)]
    public async Task<ActionResult<ApiResponse<MiListResultDto<MiSectorDto>>>> GetSectors(
        [FromQuery] ApprovalStatus? status = null, [FromQuery] string? search = null,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 15, CancellationToken ct = default)
        => Ok(ApiResponse<MiListResultDto<MiSectorDto>>.Ok(await repo.GetSectorsAsync(status, search, page, pageSize, ct)));

    [HttpPost("sectors")]
    [HasPermission(Permissions.MiInstrumentMarket.Create)]
    public async Task<ActionResult<ApiResponse<MiSectorDto>>> CreateSector([FromBody] UpsertMiSectorRequest req, CancellationToken ct)
        => StatusCode(StatusCodes.Status201Created, ApiResponse<MiSectorDto>.Ok(await repo.CreateSectorAsync(req, ct),
            req.SubmitImmediately ? "Sector created and submitted." : "Sector saved as Draft."));

    [HttpPut("sectors/{id:guid}")]
    [HasPermission(Permissions.MiInstrumentMarket.Edit)]
    public async Task<ActionResult<ApiResponse<MiSectorDto>>> UpdateSector(Guid id, [FromBody] UpsertMiSectorRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiSectorDto>.Ok(await repo.UpdateSectorAsync(id, req, ct), "Draft sector updated."));

    [HttpDelete("sectors/{id:guid}")]
    [HasPermission(Permissions.MiInstrumentMarket.Delete)]
    public async Task<ActionResult<ApiResponse<bool>>> DeleteSector(Guid id, CancellationToken ct)
        => Ok(ApiResponse<bool>.Ok(await repo.DeleteSectorAsync(id, ct), "Draft sector deleted."));

    [HttpPost("sectors/{id:guid}/submit")]
    [HasPermission(Permissions.MiInstrumentMarket.Submit)]
    public async Task<ActionResult<ApiResponse<MiSectorDto>>> SubmitSector(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiSectorDto>.Ok(await repo.WorkflowSectorAsync(id, "submit", req?.Remarks, ct), "Sector submitted."));

    [HttpPost("sectors/{id:guid}/approve")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiSectorDto>>> ApproveSector(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiSectorDto>.Ok(await repo.WorkflowSectorAsync(id, "approve", req?.Remarks, ct), "Sector approved."));

    [HttpPost("sectors/{id:guid}/reject")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiSectorDto>>> RejectSector(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiSectorDto>.Ok(await repo.WorkflowSectorAsync(id, "reject", req.Remarks, ct), "Sector rejected."));

    [HttpPost("sectors/{id:guid}/void")]
    [HasPermission(Permissions.MiInstrumentMarket.Void)]
    public async Task<ActionResult<ApiResponse<MiSectorDto>>> VoidSector(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiSectorDto>.Ok(await repo.WorkflowSectorAsync(id, "void", req.Remarks, ct), "Sector voided."));

    [HttpPost("sectors/bulk")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiBulkActionResultDto>>> BulkSector([FromBody] MiBulkActionRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiBulkActionResultDto>.Ok(await repo.BulkSectorAsync(req, ct)));

    // ---- Sub Sectors ----
    [HttpGet("sub-sectors")]
    [HasPermission(Permissions.MiInstrumentMarket.View)]
    public async Task<ActionResult<ApiResponse<MiListResultDto<MiSubSectorDto>>>> GetSubSectors(
        [FromQuery] ApprovalStatus? status = null, [FromQuery] Guid? sectorId = null, [FromQuery] string? search = null,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 15, CancellationToken ct = default)
        => Ok(ApiResponse<MiListResultDto<MiSubSectorDto>>.Ok(await repo.GetSubSectorsAsync(status, sectorId, search, page, pageSize, ct)));

    [HttpPost("sub-sectors")]
    [HasPermission(Permissions.MiInstrumentMarket.Create)]
    public async Task<ActionResult<ApiResponse<MiSubSectorDto>>> CreateSubSector([FromBody] UpsertMiSubSectorRequest req, CancellationToken ct)
        => StatusCode(StatusCodes.Status201Created, ApiResponse<MiSubSectorDto>.Ok(await repo.CreateSubSectorAsync(req, ct),
            req.SubmitImmediately ? "Sub Sector created and submitted." : "Sub Sector saved as Draft."));

    [HttpPut("sub-sectors/{id:guid}")]
    [HasPermission(Permissions.MiInstrumentMarket.Edit)]
    public async Task<ActionResult<ApiResponse<MiSubSectorDto>>> UpdateSubSector(Guid id, [FromBody] UpsertMiSubSectorRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiSubSectorDto>.Ok(await repo.UpdateSubSectorAsync(id, req, ct), "Draft sub sector updated."));

    [HttpDelete("sub-sectors/{id:guid}")]
    [HasPermission(Permissions.MiInstrumentMarket.Delete)]
    public async Task<ActionResult<ApiResponse<bool>>> DeleteSubSector(Guid id, CancellationToken ct)
        => Ok(ApiResponse<bool>.Ok(await repo.DeleteSubSectorAsync(id, ct), "Draft sub sector deleted."));

    [HttpPost("sub-sectors/{id:guid}/submit")]
    [HasPermission(Permissions.MiInstrumentMarket.Submit)]
    public async Task<ActionResult<ApiResponse<MiSubSectorDto>>> SubmitSubSector(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiSubSectorDto>.Ok(await repo.WorkflowSubSectorAsync(id, "submit", req?.Remarks, ct), "Sub Sector submitted."));

    [HttpPost("sub-sectors/{id:guid}/approve")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiSubSectorDto>>> ApproveSubSector(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiSubSectorDto>.Ok(await repo.WorkflowSubSectorAsync(id, "approve", req?.Remarks, ct), "Sub Sector approved."));

    [HttpPost("sub-sectors/{id:guid}/reject")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiSubSectorDto>>> RejectSubSector(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiSubSectorDto>.Ok(await repo.WorkflowSubSectorAsync(id, "reject", req.Remarks, ct), "Sub Sector rejected."));

    [HttpPost("sub-sectors/{id:guid}/void")]
    [HasPermission(Permissions.MiInstrumentMarket.Void)]
    public async Task<ActionResult<ApiResponse<MiSubSectorDto>>> VoidSubSector(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiSubSectorDto>.Ok(await repo.WorkflowSubSectorAsync(id, "void", req.Remarks, ct), "Sub Sector voided."));

    [HttpPost("sub-sectors/bulk")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiBulkActionResultDto>>> BulkSubSector([FromBody] MiBulkActionRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiBulkActionResultDto>.Ok(await repo.BulkSubSectorAsync(req, ct)));

    // ---- Industries ----
    [HttpGet("industries")]
    [HasPermission(Permissions.MiInstrumentMarket.View)]
    public async Task<ActionResult<ApiResponse<MiListResultDto<MiIndustryDto>>>> GetIndustries(
        [FromQuery] ApprovalStatus? status = null, [FromQuery] Guid? subSectorId = null, [FromQuery] string? search = null,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 15, CancellationToken ct = default)
        => Ok(ApiResponse<MiListResultDto<MiIndustryDto>>.Ok(await repo.GetIndustriesAsync(status, subSectorId, search, page, pageSize, ct)));

    [HttpPost("industries")]
    [HasPermission(Permissions.MiInstrumentMarket.Create)]
    public async Task<ActionResult<ApiResponse<MiIndustryDto>>> CreateIndustry([FromBody] UpsertMiIndustryRequest req, CancellationToken ct)
        => StatusCode(StatusCodes.Status201Created, ApiResponse<MiIndustryDto>.Ok(await repo.CreateIndustryAsync(req, ct),
            req.SubmitImmediately ? "Industry created and submitted." : "Industry saved as Draft."));

    [HttpPut("industries/{id:guid}")]
    [HasPermission(Permissions.MiInstrumentMarket.Edit)]
    public async Task<ActionResult<ApiResponse<MiIndustryDto>>> UpdateIndustry(Guid id, [FromBody] UpsertMiIndustryRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiIndustryDto>.Ok(await repo.UpdateIndustryAsync(id, req, ct), "Draft industry updated."));

    [HttpDelete("industries/{id:guid}")]
    [HasPermission(Permissions.MiInstrumentMarket.Delete)]
    public async Task<ActionResult<ApiResponse<bool>>> DeleteIndustry(Guid id, CancellationToken ct)
        => Ok(ApiResponse<bool>.Ok(await repo.DeleteIndustryAsync(id, ct), "Draft industry deleted."));

    [HttpPost("industries/{id:guid}/submit")]
    [HasPermission(Permissions.MiInstrumentMarket.Submit)]
    public async Task<ActionResult<ApiResponse<MiIndustryDto>>> SubmitIndustry(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiIndustryDto>.Ok(await repo.WorkflowIndustryAsync(id, "submit", req?.Remarks, ct), "Industry submitted."));

    [HttpPost("industries/{id:guid}/approve")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiIndustryDto>>> ApproveIndustry(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiIndustryDto>.Ok(await repo.WorkflowIndustryAsync(id, "approve", req?.Remarks, ct), "Industry approved."));

    [HttpPost("industries/{id:guid}/reject")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiIndustryDto>>> RejectIndustry(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiIndustryDto>.Ok(await repo.WorkflowIndustryAsync(id, "reject", req.Remarks, ct), "Industry rejected."));

    [HttpPost("industries/{id:guid}/void")]
    [HasPermission(Permissions.MiInstrumentMarket.Void)]
    public async Task<ActionResult<ApiResponse<MiIndustryDto>>> VoidIndustry(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiIndustryDto>.Ok(await repo.WorkflowIndustryAsync(id, "void", req.Remarks, ct), "Industry voided."));

    [HttpPost("industries/bulk")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiBulkActionResultDto>>> BulkIndustry([FromBody] MiBulkActionRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiBulkActionResultDto>.Ok(await repo.BulkIndustryAsync(req, ct)));

    // ---- Sub Industries ----
    [HttpGet("sub-industries")]
    [HasPermission(Permissions.MiInstrumentMarket.View)]
    public async Task<ActionResult<ApiResponse<MiListResultDto<MiSubIndustryDto>>>> GetSubIndustries(
        [FromQuery] ApprovalStatus? status = null, [FromQuery] Guid? industryId = null, [FromQuery] string? search = null,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 15, CancellationToken ct = default)
        => Ok(ApiResponse<MiListResultDto<MiSubIndustryDto>>.Ok(await repo.GetSubIndustriesAsync(status, industryId, search, page, pageSize, ct)));

    [HttpPost("sub-industries")]
    [HasPermission(Permissions.MiInstrumentMarket.Create)]
    public async Task<ActionResult<ApiResponse<MiSubIndustryDto>>> CreateSubIndustry([FromBody] UpsertMiSubIndustryRequest req, CancellationToken ct)
        => StatusCode(StatusCodes.Status201Created, ApiResponse<MiSubIndustryDto>.Ok(await repo.CreateSubIndustryAsync(req, ct),
            req.SubmitImmediately ? "Sub Industry created and submitted." : "Sub Industry saved as Draft."));

    [HttpPut("sub-industries/{id:guid}")]
    [HasPermission(Permissions.MiInstrumentMarket.Edit)]
    public async Task<ActionResult<ApiResponse<MiSubIndustryDto>>> UpdateSubIndustry(Guid id, [FromBody] UpsertMiSubIndustryRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiSubIndustryDto>.Ok(await repo.UpdateSubIndustryAsync(id, req, ct), "Draft sub industry updated."));

    [HttpDelete("sub-industries/{id:guid}")]
    [HasPermission(Permissions.MiInstrumentMarket.Delete)]
    public async Task<ActionResult<ApiResponse<bool>>> DeleteSubIndustry(Guid id, CancellationToken ct)
        => Ok(ApiResponse<bool>.Ok(await repo.DeleteSubIndustryAsync(id, ct), "Draft sub industry deleted."));

    [HttpPost("sub-industries/{id:guid}/submit")]
    [HasPermission(Permissions.MiInstrumentMarket.Submit)]
    public async Task<ActionResult<ApiResponse<MiSubIndustryDto>>> SubmitSubIndustry(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiSubIndustryDto>.Ok(await repo.WorkflowSubIndustryAsync(id, "submit", req?.Remarks, ct), "Sub Industry submitted."));

    [HttpPost("sub-industries/{id:guid}/approve")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiSubIndustryDto>>> ApproveSubIndustry(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiSubIndustryDto>.Ok(await repo.WorkflowSubIndustryAsync(id, "approve", req?.Remarks, ct), "Sub Industry approved."));

    [HttpPost("sub-industries/{id:guid}/reject")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiSubIndustryDto>>> RejectSubIndustry(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiSubIndustryDto>.Ok(await repo.WorkflowSubIndustryAsync(id, "reject", req.Remarks, ct), "Sub Industry rejected."));

    [HttpPost("sub-industries/{id:guid}/void")]
    [HasPermission(Permissions.MiInstrumentMarket.Void)]
    public async Task<ActionResult<ApiResponse<MiSubIndustryDto>>> VoidSubIndustry(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiSubIndustryDto>.Ok(await repo.WorkflowSubIndustryAsync(id, "void", req.Remarks, ct), "Sub Industry voided."));

    [HttpPost("sub-industries/bulk")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiBulkActionResultDto>>> BulkSubIndustry([FromBody] MiBulkActionRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiBulkActionResultDto>.Ok(await repo.BulkSubIndustryAsync(req, ct)));
}

// =============================================================================
// 2a. Instrument Types Controller (/api/v1/mi/instruments/types)
// =============================================================================
[ApiController]
[Route("api/v1/mi/instruments/types")]
[RequiresClientModule(ClientModules.MiInstrumentMarket)]
public sealed class MiInstrumentTypesController(MiInstrumentTypeRepository repo) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.MiInstrumentMarket.View)]
    public async Task<ActionResult<ApiResponse<MiListResultDto<MiInstrumentTypeDto>>>> GetList(
        [FromQuery] ApprovalStatus? status = null, [FromQuery] int? groupType = null, [FromQuery] string? search = null,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 15, CancellationToken ct = default)
        => Ok(ApiResponse<MiListResultDto<MiInstrumentTypeDto>>.Ok(await repo.GetListAsync(status, groupType, search, page, pageSize, ct)));

    [HttpPost]
    [HasPermission(Permissions.MiInstrumentMarket.Create)]
    public async Task<ActionResult<ApiResponse<MiInstrumentTypeDto>>> Create([FromBody] UpsertMiInstrumentTypeRequest req, CancellationToken ct)
        => StatusCode(StatusCodes.Status201Created, ApiResponse<MiInstrumentTypeDto>.Ok(await repo.CreateAsync(req, ct),
            req.SubmitImmediately ? "Instrument Type created and submitted." : "Instrument Type saved as Draft."));

    [HttpPut("{id:guid}")]
    [HasPermission(Permissions.MiInstrumentMarket.Edit)]
    public async Task<ActionResult<ApiResponse<MiInstrumentTypeDto>>> Update(Guid id, [FromBody] UpsertMiInstrumentTypeRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiInstrumentTypeDto>.Ok(await repo.UpdateAsync(id, req, ct), "Draft instrument type updated."));

    [HttpDelete("{id:guid}")]
    [HasPermission(Permissions.MiInstrumentMarket.Delete)]
    public async Task<ActionResult<ApiResponse<bool>>> Delete(Guid id, CancellationToken ct)
        => Ok(ApiResponse<bool>.Ok(await repo.DeleteAsync(id, ct), "Draft instrument type deleted."));

    [HttpPost("{id:guid}/submit")]
    [HasPermission(Permissions.MiInstrumentMarket.Submit)]
    public async Task<ActionResult<ApiResponse<MiInstrumentTypeDto>>> Submit(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiInstrumentTypeDto>.Ok(await repo.WorkflowAsync(id, "submit", req?.Remarks, ct), "Instrument Type submitted."));

    [HttpPost("{id:guid}/approve")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiInstrumentTypeDto>>> Approve(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiInstrumentTypeDto>.Ok(await repo.WorkflowAsync(id, "approve", req?.Remarks, ct), "Instrument Type approved."));

    [HttpPost("{id:guid}/reject")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiInstrumentTypeDto>>> Reject(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiInstrumentTypeDto>.Ok(await repo.WorkflowAsync(id, "reject", req.Remarks, ct), "Instrument Type rejected."));

    [HttpPost("{id:guid}/void")]
    [HasPermission(Permissions.MiInstrumentMarket.Void)]
    public async Task<ActionResult<ApiResponse<MiInstrumentTypeDto>>> Void(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiInstrumentTypeDto>.Ok(await repo.WorkflowAsync(id, "void", req.Remarks, ct), "Instrument Type voided."));

    [HttpPost("bulk")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiBulkActionResultDto>>> Bulk([FromBody] MiBulkActionRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiBulkActionResultDto>.Ok(await repo.BulkActionAsync(req, ct)));
}

// =============================================================================
// 2b. Boards Controller (/api/v1/mi/instruments/boards)
// =============================================================================
[ApiController]
[Route("api/v1/mi/instruments/boards")]
[RequiresClientModule(ClientModules.MiInstrumentMarket)]
public sealed class MiBoardsController(MiBoardRepository repo) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.MiInstrumentMarket.View)]
    public async Task<ActionResult<ApiResponse<MiListResultDto<MiBoardDto>>>> GetList(
        [FromQuery] ApprovalStatus? status = null, [FromQuery] string? search = null,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 15, CancellationToken ct = default)
        => Ok(ApiResponse<MiListResultDto<MiBoardDto>>.Ok(await repo.GetListAsync(status, search, page, pageSize, ct)));

    [HttpPost]
    [HasPermission(Permissions.MiInstrumentMarket.Create)]
    public async Task<ActionResult<ApiResponse<MiBoardDto>>> Create([FromBody] UpsertMiBoardRequest req, CancellationToken ct)
        => StatusCode(StatusCodes.Status201Created, ApiResponse<MiBoardDto>.Ok(await repo.CreateAsync(req, ct),
            req.SubmitImmediately ? "Board created and submitted." : "Board saved as Draft."));

    [HttpPut("{id:guid}")]
    [HasPermission(Permissions.MiInstrumentMarket.Edit)]
    public async Task<ActionResult<ApiResponse<MiBoardDto>>> Update(Guid id, [FromBody] UpsertMiBoardRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiBoardDto>.Ok(await repo.UpdateAsync(id, req, ct), "Draft board updated."));

    [HttpDelete("{id:guid}")]
    [HasPermission(Permissions.MiInstrumentMarket.Delete)]
    public async Task<ActionResult<ApiResponse<bool>>> Delete(Guid id, CancellationToken ct)
        => Ok(ApiResponse<bool>.Ok(await repo.DeleteAsync(id, ct), "Draft board deleted."));

    [HttpPost("{id:guid}/submit")]
    [HasPermission(Permissions.MiInstrumentMarket.Submit)]
    public async Task<ActionResult<ApiResponse<MiBoardDto>>> Submit(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiBoardDto>.Ok(await repo.WorkflowAsync(id, "submit", req?.Remarks, ct), "Board submitted."));

    [HttpPost("{id:guid}/approve")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiBoardDto>>> Approve(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiBoardDto>.Ok(await repo.WorkflowAsync(id, "approve", req?.Remarks, ct), "Board approved."));

    [HttpPost("{id:guid}/reject")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiBoardDto>>> Reject(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiBoardDto>.Ok(await repo.WorkflowAsync(id, "reject", req.Remarks, ct), "Board rejected."));

    [HttpPost("{id:guid}/void")]
    [HasPermission(Permissions.MiInstrumentMarket.Void)]
    public async Task<ActionResult<ApiResponse<MiBoardDto>>> Void(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiBoardDto>.Ok(await repo.WorkflowAsync(id, "void", req.Remarks, ct), "Board voided."));

    [HttpPost("bulk")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiBulkActionResultDto>>> Bulk([FromBody] MiBulkActionRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiBulkActionResultDto>.Ok(await repo.BulkActionAsync(req, ct)));
}

// =============================================================================
// 3. Instruments Controller (/api/v1/mi/instruments/list)
// =============================================================================
[ApiController]
[Route("api/v1/mi/instruments/list")]
[RequiresClientModule(ClientModules.MiInstrumentMarket)]
public sealed class MiInstrumentsController(MiInstrumentRepository repo) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.MiInstrumentMarket.View)]
    public async Task<ActionResult<ApiResponse<MiListResultDto<MiInstrumentDto>>>> GetList(
        [FromQuery] ApprovalStatus? status = null, [FromQuery] int? groupType = null,
        [FromQuery] Guid? instrumentTypeId = null, [FromQuery] Guid? currencyId = null,
        [FromQuery] string? search = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 15, CancellationToken ct = default)
        => Ok(ApiResponse<MiListResultDto<MiInstrumentDto>>.Ok(await repo.GetListAsync(status, groupType, instrumentTypeId, currencyId, search, page, pageSize, ct)));

    [HttpGet("{id:guid}")]
    [HasPermission(Permissions.MiInstrumentMarket.View)]
    public async Task<ActionResult<ApiResponse<MiInstrumentDto>>> GetById(Guid id, CancellationToken ct)
        => Ok(ApiResponse<MiInstrumentDto>.Ok(await repo.GetByIdAsync(id, ct)));

    [HttpGet("{id:guid}/coupon-schedule")]
    [HasPermission(Permissions.MiInstrumentMarket.View)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<CouponScheduleRowDto>>>> GetCouponSchedule(Guid id, CancellationToken ct)
        => Ok(ApiResponse<IReadOnlyList<CouponScheduleRowDto>>.Ok(await repo.GetCouponScheduleAsync(id, ct)));

    [HttpPost]
    [HasPermission(Permissions.MiInstrumentMarket.Create)]
    public async Task<ActionResult<ApiResponse<MiInstrumentDto>>> Create([FromBody] UpsertMiInstrumentRequest req, CancellationToken ct)
        => StatusCode(StatusCodes.Status201Created, ApiResponse<MiInstrumentDto>.Ok(await repo.CreateAsync(req, ct),
            req.SubmitImmediately ? "Instrument created and submitted." : "Instrument saved as Draft."));

    [HttpPut("{id:guid}")]
    [HasPermission(Permissions.MiInstrumentMarket.Edit)]
    public async Task<ActionResult<ApiResponse<MiInstrumentDto>>> Update(Guid id, [FromBody] UpsertMiInstrumentRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiInstrumentDto>.Ok(await repo.UpdateAsync(id, req, ct), "Draft instrument updated."));

    [HttpPost("{id:guid}/copy")]
    [HasPermission(Permissions.MiInstrumentMarket.Create)]
    public async Task<ActionResult<ApiResponse<MiInstrumentDto>>> Copy(Guid id, [FromBody] CopyMiInstrumentRequest req, CancellationToken ct)
        => StatusCode(StatusCodes.Status201Created, ApiResponse<MiInstrumentDto>.Ok(await repo.CopyAsync(id, req, ct), "Instrument copied as Draft."));

    [HttpPost("{id:guid}/fee-setups")]
    [HasPermission(Permissions.MiInstrumentMarket.Edit)]
    public async Task<ActionResult<ApiResponse<MiInstrumentFeeSetupDto>>> AddFeeSetup(Guid id, [FromBody] UpsertMiInstrumentFeeSetupRequest req, CancellationToken ct)
        => StatusCode(StatusCodes.Status201Created, ApiResponse<MiInstrumentFeeSetupDto>.Ok(await repo.AddFeeSetupAsync(id, req, ct), "Fee setup added."));

    [HttpDelete("{id:guid}/fee-setups/{feeId:guid}")]
    [HasPermission(Permissions.MiInstrumentMarket.Edit)]
    public async Task<ActionResult<ApiResponse<bool>>> DeleteFeeSetup(Guid id, Guid feeId, CancellationToken ct)
        => Ok(ApiResponse<bool>.Ok(await repo.DeleteFeeSetupAsync(id, feeId, ct), "Fee setup removed."));

    [HttpDelete("{id:guid}")]
    [HasPermission(Permissions.MiInstrumentMarket.Delete)]
    public async Task<ActionResult<ApiResponse<bool>>> Delete(Guid id, CancellationToken ct)
        => Ok(ApiResponse<bool>.Ok(await repo.DeleteAsync(id, ct), "Draft instrument deleted."));

    [HttpPost("{id:guid}/submit")]
    [HasPermission(Permissions.MiInstrumentMarket.Submit)]
    public async Task<ActionResult<ApiResponse<MiInstrumentDto>>> Submit(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiInstrumentDto>.Ok(await repo.WorkflowAsync(id, "submit", req?.Remarks, ct), "Instrument submitted."));

    [HttpPost("{id:guid}/approve")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiInstrumentDto>>> Approve(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiInstrumentDto>.Ok(await repo.WorkflowAsync(id, "approve", req?.Remarks, ct), "Instrument approved."));

    [HttpPost("{id:guid}/reject")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiInstrumentDto>>> Reject(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiInstrumentDto>.Ok(await repo.WorkflowAsync(id, "reject", req.Remarks, ct), "Instrument rejected."));

    [HttpPost("{id:guid}/void")]
    [HasPermission(Permissions.MiInstrumentMarket.Void)]
    public async Task<ActionResult<ApiResponse<MiInstrumentDto>>> Void(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiInstrumentDto>.Ok(await repo.WorkflowAsync(id, "void", req.Remarks, ct), "Instrument voided."));

    [HttpPost("bulk")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiBulkActionResultDto>>> Bulk([FromBody] MiBulkActionRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiBulkActionResultDto>.Ok(await repo.BulkActionAsync(req, ct)));
}

// =============================================================================
// 4. Instrument Universes Controller (/api/v1/mi/instruments/universes)
// =============================================================================
[ApiController]
[Route("api/v1/mi/instruments/universes")]
[RequiresClientModule(ClientModules.MiInstrumentMarket)]
public sealed class MiUniversesController(MiUniverseRepository repo) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.MiInstrumentMarket.View)]
    public async Task<ActionResult<ApiResponse<MiListResultDto<MiUniverseDto>>>> GetList(
        [FromQuery] ApprovalStatus? status = null, [FromQuery] string? search = null,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 15, CancellationToken ct = default)
        => Ok(ApiResponse<MiListResultDto<MiUniverseDto>>.Ok(await repo.GetListAsync(status, search, page, pageSize, ct)));

    [HttpPost]
    [HasPermission(Permissions.MiInstrumentMarket.Create)]
    public async Task<ActionResult<ApiResponse<MiUniverseDto>>> Create([FromBody] UpsertMiUniverseRequest req, CancellationToken ct)
        => StatusCode(StatusCodes.Status201Created, ApiResponse<MiUniverseDto>.Ok(await repo.CreateAsync(req, ct),
            req.SubmitImmediately ? "Universe created and submitted." : "Universe saved as Draft."));

    [HttpPut("{id:guid}")]
    [HasPermission(Permissions.MiInstrumentMarket.Edit)]
    public async Task<ActionResult<ApiResponse<MiUniverseDto>>> Update(Guid id, [FromBody] UpsertMiUniverseRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiUniverseDto>.Ok(await repo.UpdateAsync(id, req, ct), "Draft universe updated."));

    [HttpPost("{id:guid}/items")]
    [HasPermission(Permissions.MiInstrumentMarket.Edit)]
    public async Task<ActionResult<ApiResponse<MiUniverseItemDto>>> AddItem(Guid id, [FromBody] UpsertMiUniverseItemRequest req, CancellationToken ct)
        => StatusCode(StatusCodes.Status201Created, ApiResponse<MiUniverseItemDto>.Ok(await repo.AddItemAsync(id, req, ct), "Universe item added."));

    [HttpDelete("{id:guid}/items/{itemId:guid}")]
    [HasPermission(Permissions.MiInstrumentMarket.Edit)]
    public async Task<ActionResult<ApiResponse<bool>>> DeleteItem(Guid id, Guid itemId, CancellationToken ct)
        => Ok(ApiResponse<bool>.Ok(await repo.DeleteItemAsync(id, itemId, ct), "Universe item removed."));

    [HttpDelete("{id:guid}")]
    [HasPermission(Permissions.MiInstrumentMarket.Delete)]
    public async Task<ActionResult<ApiResponse<bool>>> Delete(Guid id, CancellationToken ct)
        => Ok(ApiResponse<bool>.Ok(await repo.DeleteAsync(id, ct), "Draft universe deleted."));

    [HttpPost("{id:guid}/submit")]
    [HasPermission(Permissions.MiInstrumentMarket.Submit)]
    public async Task<ActionResult<ApiResponse<MiUniverseDto>>> Submit(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiUniverseDto>.Ok(await repo.WorkflowAsync(id, "submit", req?.Remarks, ct), "Universe submitted."));

    [HttpPost("{id:guid}/approve")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiUniverseDto>>> Approve(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiUniverseDto>.Ok(await repo.WorkflowAsync(id, "approve", req?.Remarks, ct), "Universe approved."));

    [HttpPost("{id:guid}/reject")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiUniverseDto>>> Reject(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiUniverseDto>.Ok(await repo.WorkflowAsync(id, "reject", req.Remarks, ct), "Universe rejected."));

    [HttpPost("{id:guid}/void")]
    [HasPermission(Permissions.MiInstrumentMarket.Void)]
    public async Task<ActionResult<ApiResponse<MiUniverseDto>>> Void(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiUniverseDto>.Ok(await repo.WorkflowAsync(id, "void", req.Remarks, ct), "Universe voided."));

    [HttpPost("bulk")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiBulkActionResultDto>>> Bulk([FromBody] MiBulkActionRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiBulkActionResultDto>.Ok(await repo.BulkActionAsync(req, ct)));
}

// =============================================================================
// 5. Instrument Syariah (DES) Controller (/api/v1/mi/instruments/syariah)
// =============================================================================
[ApiController]
[Route("api/v1/mi/instruments/syariah")]
[RequiresClientModule(ClientModules.MiInstrumentMarket)]
public sealed class MiInstrumentSyariahController(MiInstrumentSyariahRepository repo) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.MiInstrumentMarket.View)]
    public async Task<ActionResult<ApiResponse<MiListResultDto<MiInstrumentSyariahDto>>>> GetList(
        [FromQuery] ApprovalStatus? status = null, [FromQuery] DateOnly? effectiveDate = null,
        [FromQuery] Guid? instrumentId = null, [FromQuery] string? search = null,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 15, CancellationToken ct = default)
        => Ok(ApiResponse<MiListResultDto<MiInstrumentSyariahDto>>.Ok(await repo.GetListAsync(status, effectiveDate, instrumentId, search, page, pageSize, ct)));

    [HttpGet("template")]
    [HasPermission(Permissions.MiInstrumentMarket.View)]
    public IActionResult DownloadTemplate()
        => File(repo.BuildImportTemplate(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "DES_Syariah_Template.xlsx");

    [HttpPost("import")]
    [HasPermission(Permissions.MiInstrumentMarket.Create)]
    public async Task<ActionResult<ApiResponse<MiSimpleImportResultDto>>> Import(IFormFile file, [FromQuery] bool submitImmediately = false, CancellationToken ct = default)
    {
        await using var stream = file.OpenReadStream();
        var result = await repo.ImportExcelAsync(stream, submitImmediately, ct);
        return Ok(ApiResponse<MiSimpleImportResultDto>.Ok(result, $"Imported {result.ImportedCount}/{result.TotalRows} DES rows."));
    }

    [HttpPost]
    [HasPermission(Permissions.MiInstrumentMarket.Create)]
    public async Task<ActionResult<ApiResponse<MiInstrumentSyariahDto>>> Create([FromBody] UpsertMiInstrumentSyariahRequest req, CancellationToken ct)
        => StatusCode(StatusCodes.Status201Created, ApiResponse<MiInstrumentSyariahDto>.Ok(await repo.CreateAsync(req, ct)));

    [HttpPut("{id:guid}")]
    [HasPermission(Permissions.MiInstrumentMarket.Edit)]
    public async Task<ActionResult<ApiResponse<MiInstrumentSyariahDto>>> Update(Guid id, [FromBody] UpsertMiInstrumentSyariahRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiInstrumentSyariahDto>.Ok(await repo.UpdateAsync(id, req, ct)));

    [HttpDelete("{id:guid}")]
    [HasPermission(Permissions.MiInstrumentMarket.Delete)]
    public async Task<ActionResult<ApiResponse<bool>>> Delete(Guid id, CancellationToken ct)
        => Ok(ApiResponse<bool>.Ok(await repo.DeleteAsync(id, ct)));

    [HttpPost("{id:guid}/submit")]
    [HasPermission(Permissions.MiInstrumentMarket.Submit)]
    public async Task<ActionResult<ApiResponse<MiInstrumentSyariahDto>>> Submit(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiInstrumentSyariahDto>.Ok(await repo.WorkflowAsync(id, "submit", req?.Remarks, ct)));

    [HttpPost("{id:guid}/approve")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiInstrumentSyariahDto>>> Approve(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiInstrumentSyariahDto>.Ok(await repo.WorkflowAsync(id, "approve", req?.Remarks, ct)));

    [HttpPost("{id:guid}/reject")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiInstrumentSyariahDto>>> Reject(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiInstrumentSyariahDto>.Ok(await repo.WorkflowAsync(id, "reject", req.Remarks, ct)));

    [HttpPost("{id:guid}/void")]
    [HasPermission(Permissions.MiInstrumentMarket.Void)]
    public async Task<ActionResult<ApiResponse<MiInstrumentSyariahDto>>> Void(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiInstrumentSyariahDto>.Ok(await repo.WorkflowAsync(id, "void", req.Remarks, ct)));

    [HttpPost("bulk")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiBulkActionResultDto>>> Bulk([FromBody] MiBulkActionRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiBulkActionResultDto>.Ok(await repo.BulkActionAsync(req, ct)));
}

// =============================================================================
// 6. Bond Ratings Controller (/api/v1/mi/instruments/bond-ratings)
// =============================================================================
[ApiController]
[Route("api/v1/mi/instruments/bond-ratings")]
[RequiresClientModule(ClientModules.MiInstrumentMarket)]
public sealed class MiBondRatingsController(MiBondRatingRepository repo) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.MiInstrumentMarket.View)]
    public async Task<ActionResult<ApiResponse<MiListResultDto<MiBondRatingDto>>>> GetList(
        [FromQuery] ApprovalStatus? status = null, [FromQuery] Guid? instrumentId = null,
        [FromQuery] string? sourceFrom = null, [FromQuery] string? search = null,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 15, CancellationToken ct = default)
        => Ok(ApiResponse<MiListResultDto<MiBondRatingDto>>.Ok(await repo.GetListAsync(status, instrumentId, sourceFrom, search, page, pageSize, ct)));

    [HttpGet("template")]
    [HasPermission(Permissions.MiInstrumentMarket.View)]
    public IActionResult DownloadTemplate()
        => File(repo.BuildImportTemplate(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "Bond_Ratings_Template.xlsx");

    [HttpPost("import")]
    [HasPermission(Permissions.MiInstrumentMarket.Create)]
    public async Task<ActionResult<ApiResponse<MiSimpleImportResultDto>>> Import(IFormFile file, [FromQuery] bool submitImmediately = false, CancellationToken ct = default)
    {
        await using var stream = file.OpenReadStream();
        var result = await repo.ImportExcelAsync(stream, submitImmediately, ct);
        return Ok(ApiResponse<MiSimpleImportResultDto>.Ok(result, $"Imported {result.ImportedCount}/{result.TotalRows} ratings."));
    }

    [HttpPost]
    [HasPermission(Permissions.MiInstrumentMarket.Create)]
    public async Task<ActionResult<ApiResponse<MiBondRatingDto>>> Create([FromBody] UpsertMiBondRatingRequest req, CancellationToken ct)
        => StatusCode(StatusCodes.Status201Created, ApiResponse<MiBondRatingDto>.Ok(await repo.CreateAsync(req, ct)));

    [HttpPut("{id:guid}")]
    [HasPermission(Permissions.MiInstrumentMarket.Edit)]
    public async Task<ActionResult<ApiResponse<MiBondRatingDto>>> Update(Guid id, [FromBody] UpsertMiBondRatingRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiBondRatingDto>.Ok(await repo.UpdateAsync(id, req, ct)));

    [HttpDelete("{id:guid}")]
    [HasPermission(Permissions.MiInstrumentMarket.Delete)]
    public async Task<ActionResult<ApiResponse<bool>>> Delete(Guid id, CancellationToken ct)
        => Ok(ApiResponse<bool>.Ok(await repo.DeleteAsync(id, ct)));

    [HttpPost("{id:guid}/submit")]
    [HasPermission(Permissions.MiInstrumentMarket.Submit)]
    public async Task<ActionResult<ApiResponse<MiBondRatingDto>>> Submit(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiBondRatingDto>.Ok(await repo.WorkflowAsync(id, "submit", req?.Remarks, ct)));

    [HttpPost("{id:guid}/approve")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiBondRatingDto>>> Approve(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiBondRatingDto>.Ok(await repo.WorkflowAsync(id, "approve", req?.Remarks, ct)));

    [HttpPost("{id:guid}/reject")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiBondRatingDto>>> Reject(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiBondRatingDto>.Ok(await repo.WorkflowAsync(id, "reject", req.Remarks, ct)));

    [HttpPost("{id:guid}/void")]
    [HasPermission(Permissions.MiInstrumentMarket.Void)]
    public async Task<ActionResult<ApiResponse<MiBondRatingDto>>> Void(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiBondRatingDto>.Ok(await repo.WorkflowAsync(id, "void", req.Remarks, ct)));

    [HttpPost("bulk")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiBulkActionResultDto>>> Bulk([FromBody] MiBulkActionRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiBulkActionResultDto>.Ok(await repo.BulkActionAsync(req, ct)));
}

// =============================================================================
// 7. Indices & Constituents Controller (/api/v1/mi/instruments/indices)
// =============================================================================
[ApiController]
[Route("api/v1/mi/instruments/indices")]
[RequiresClientModule(ClientModules.MiInstrumentMarket)]
public sealed class MiIndicesController(MiIndexRepository indexRepo, MiInstrumentIndexRepository instIndexRepo) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.MiInstrumentMarket.View)]
    public async Task<ActionResult<ApiResponse<MiListResultDto<MiIndexDto>>>> GetIndices(
        [FromQuery] ApprovalStatus? status = null, [FromQuery] string? search = null,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 15, CancellationToken ct = default)
        => Ok(ApiResponse<MiListResultDto<MiIndexDto>>.Ok(await indexRepo.GetListAsync(status, search, page, pageSize, ct)));

    [HttpPost]
    [HasPermission(Permissions.MiInstrumentMarket.Create)]
    public async Task<ActionResult<ApiResponse<MiIndexDto>>> CreateIndex([FromBody] UpsertMiIndexRequest req, CancellationToken ct)
        => StatusCode(StatusCodes.Status201Created, ApiResponse<MiIndexDto>.Ok(await indexRepo.CreateAsync(req, ct)));

    [HttpPut("{id:guid}")]
    [HasPermission(Permissions.MiInstrumentMarket.Edit)]
    public async Task<ActionResult<ApiResponse<MiIndexDto>>> UpdateIndex(Guid id, [FromBody] UpsertMiIndexRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiIndexDto>.Ok(await indexRepo.UpdateAsync(id, req, ct)));

    [HttpDelete("{id:guid}")]
    [HasPermission(Permissions.MiInstrumentMarket.Delete)]
    public async Task<ActionResult<ApiResponse<bool>>> DeleteIndex(Guid id, CancellationToken ct)
        => Ok(ApiResponse<bool>.Ok(await indexRepo.DeleteAsync(id, ct)));

    [HttpPost("{id:guid}/submit")]
    [HasPermission(Permissions.MiInstrumentMarket.Submit)]
    public async Task<ActionResult<ApiResponse<MiIndexDto>>> SubmitIndex(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiIndexDto>.Ok(await indexRepo.WorkflowAsync(id, "submit", req?.Remarks, ct)));

    [HttpPost("{id:guid}/approve")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiIndexDto>>> ApproveIndex(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiIndexDto>.Ok(await indexRepo.WorkflowAsync(id, "approve", req?.Remarks, ct)));

    [HttpPost("{id:guid}/reject")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiIndexDto>>> RejectIndex(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiIndexDto>.Ok(await indexRepo.WorkflowAsync(id, "reject", req.Remarks, ct)));

    [HttpPost("{id:guid}/void")]
    [HasPermission(Permissions.MiInstrumentMarket.Void)]
    public async Task<ActionResult<ApiResponse<MiIndexDto>>> VoidIndex(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiIndexDto>.Ok(await indexRepo.WorkflowAsync(id, "void", req.Remarks, ct)));

    [HttpPost("bulk")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiBulkActionResultDto>>> BulkIndex([FromBody] MiBulkActionRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiBulkActionResultDto>.Ok(await indexRepo.BulkActionAsync(req, ct)));

    // ---- Constituents (Instrument Index) ----
    [HttpGet("constituents")]
    [HasPermission(Permissions.MiInstrumentMarket.View)]
    public async Task<ActionResult<ApiResponse<MiListResultDto<MiInstrumentIndexDto>>>> GetConstituents(
        [FromQuery] ApprovalStatus? status = null, [FromQuery] DateOnly? effectiveDate = null,
        [FromQuery] Guid? indexId = null, [FromQuery] string? search = null,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 15, CancellationToken ct = default)
        => Ok(ApiResponse<MiListResultDto<MiInstrumentIndexDto>>.Ok(await instIndexRepo.GetListAsync(status, effectiveDate, indexId, search, page, pageSize, ct)));

    [HttpGet("constituents/check-weights")]
    [HasPermission(Permissions.MiInstrumentMarket.View)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<IndexWeightCheckDto>>>> CheckWeights([FromQuery] DateOnly effectiveDate, CancellationToken ct)
        => Ok(ApiResponse<IReadOnlyList<IndexWeightCheckDto>>.Ok(await instIndexRepo.CheckWeightsAsync(effectiveDate, ct)));

    [HttpPost("constituents")]
    [HasPermission(Permissions.MiInstrumentMarket.Create)]
    public async Task<ActionResult<ApiResponse<MiInstrumentIndexDto>>> CreateConstituent([FromBody] UpsertMiInstrumentIndexRequest req, CancellationToken ct)
        => StatusCode(StatusCodes.Status201Created, ApiResponse<MiInstrumentIndexDto>.Ok(await instIndexRepo.CreateAsync(req, ct)));

    [HttpPut("constituents/{id:guid}")]
    [HasPermission(Permissions.MiInstrumentMarket.Edit)]
    public async Task<ActionResult<ApiResponse<MiInstrumentIndexDto>>> UpdateConstituent(Guid id, [FromBody] UpsertMiInstrumentIndexRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiInstrumentIndexDto>.Ok(await instIndexRepo.UpdateAsync(id, req, ct)));

    [HttpDelete("constituents/{id:guid}")]
    [HasPermission(Permissions.MiInstrumentMarket.Delete)]
    public async Task<ActionResult<ApiResponse<bool>>> DeleteConstituent(Guid id, CancellationToken ct)
        => Ok(ApiResponse<bool>.Ok(await instIndexRepo.DeleteAsync(id, ct)));

    [HttpPost("constituents/{id:guid}/submit")]
    [HasPermission(Permissions.MiInstrumentMarket.Submit)]
    public async Task<ActionResult<ApiResponse<MiInstrumentIndexDto>>> SubmitConstituent(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiInstrumentIndexDto>.Ok(await instIndexRepo.WorkflowAsync(id, "submit", req?.Remarks, ct)));

    [HttpPost("constituents/{id:guid}/approve")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiInstrumentIndexDto>>> ApproveConstituent(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiInstrumentIndexDto>.Ok(await instIndexRepo.WorkflowAsync(id, "approve", req?.Remarks, ct)));

    [HttpPost("constituents/{id:guid}/reject")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiInstrumentIndexDto>>> RejectConstituent(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiInstrumentIndexDto>.Ok(await instIndexRepo.WorkflowAsync(id, "reject", req.Remarks, ct)));

    [HttpPost("constituents/{id:guid}/void")]
    [HasPermission(Permissions.MiInstrumentMarket.Void)]
    public async Task<ActionResult<ApiResponse<MiInstrumentIndexDto>>> VoidConstituent(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiInstrumentIndexDto>.Ok(await instIndexRepo.WorkflowAsync(id, "void", req.Remarks, ct)));

    [HttpPost("constituents/bulk")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiBulkActionResultDto>>> BulkConstituents([FromBody] MiBulkActionRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiBulkActionResultDto>.Ok(await instIndexRepo.BulkActionAsync(req, ct)));
}

// =============================================================================
// 8. Benchmark Indices Controller (/api/v1/mi/instruments/benchmark-indices)
// =============================================================================
[ApiController]
[Route("api/v1/mi/instruments/benchmark-indices")]
[RequiresClientModule(ClientModules.MiInstrumentMarket)]
public sealed class MiBenchmarkIndicesController(MiBenchmarkIndexRepository repo) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.MiInstrumentMarket.View)]
    public async Task<ActionResult<ApiResponse<MiListResultDto<MiBenchmarkIndexDto>>>> GetList(
        [FromQuery] ApprovalStatus? status = null, [FromQuery] DateOnly? fromDate = null, [FromQuery] DateOnly? toDate = null,
        [FromQuery] Guid? indexId = null, [FromQuery] string? search = null,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 15, CancellationToken ct = default)
        => Ok(ApiResponse<MiListResultDto<MiBenchmarkIndexDto>>.Ok(await repo.GetListAsync(status, fromDate, toDate, indexId, search, page, pageSize, ct)));

    [HttpGet("check-holiday")]
    [HasPermission(Permissions.MiInstrumentMarket.View)]
    public async Task<ActionResult<ApiResponse<HolidayCheckResultDto>>> CheckHoliday([FromQuery] DateOnly date, CancellationToken ct)
        => Ok(ApiResponse<HolidayCheckResultDto>.Ok(await repo.CheckHolidayAsync(date, ct)));

    [HttpGet("control")]
    [HasPermission(Permissions.MiInstrumentMarket.View)]
    public async Task<ActionResult<ApiResponse<BenchmarkControlResultDto>>> GetControl([FromQuery] DateOnly reportDate, CancellationToken ct)
        => Ok(ApiResponse<BenchmarkControlResultDto>.Ok(await repo.GetControlAsync(reportDate, ct)));

    [HttpGet("template")]
    [HasPermission(Permissions.MiInstrumentMarket.View)]
    public IActionResult DownloadTemplate()
        => File(repo.BuildImportTemplate(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "Benchmark_Indices_Template.xlsx");

    [HttpPost("import")]
    [HasPermission(Permissions.MiInstrumentMarket.Create)]
    public async Task<ActionResult<ApiResponse<MiSimpleImportResultDto>>> Import(IFormFile file, [FromQuery] bool submitImmediately = false, CancellationToken ct = default)
    {
        await using var stream = file.OpenReadStream();
        var result = await repo.ImportExcelAsync(stream, submitImmediately, ct);
        return Ok(ApiResponse<MiSimpleImportResultDto>.Ok(result, $"Imported {result.ImportedCount}/{result.TotalRows} benchmarks."));
    }

    [HttpPost]
    [HasPermission(Permissions.MiInstrumentMarket.Create)]
    public async Task<ActionResult<ApiResponse<MiBenchmarkIndexDto>>> Create([FromBody] UpsertMiBenchmarkIndexRequest req, CancellationToken ct)
        => StatusCode(StatusCodes.Status201Created, ApiResponse<MiBenchmarkIndexDto>.Ok(await repo.CreateAsync(req, ct)));

    [HttpPut("{id:guid}")]
    [HasPermission(Permissions.MiInstrumentMarket.Edit)]
    public async Task<ActionResult<ApiResponse<MiBenchmarkIndexDto>>> Update(Guid id, [FromBody] UpsertMiBenchmarkIndexRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiBenchmarkIndexDto>.Ok(await repo.UpdateAsync(id, req, ct)));

    [HttpDelete("{id:guid}")]
    [HasPermission(Permissions.MiInstrumentMarket.Delete)]
    public async Task<ActionResult<ApiResponse<bool>>> Delete(Guid id, CancellationToken ct)
        => Ok(ApiResponse<bool>.Ok(await repo.DeleteAsync(id, ct)));

    [HttpPost("{id:guid}/submit")]
    [HasPermission(Permissions.MiInstrumentMarket.Submit)]
    public async Task<ActionResult<ApiResponse<MiBenchmarkIndexDto>>> Submit(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiBenchmarkIndexDto>.Ok(await repo.WorkflowAsync(id, "submit", req?.Remarks, ct)));

    [HttpPost("{id:guid}/approve")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiBenchmarkIndexDto>>> Approve(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiBenchmarkIndexDto>.Ok(await repo.WorkflowAsync(id, "approve", req?.Remarks, ct)));

    [HttpPost("{id:guid}/reject")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiBenchmarkIndexDto>>> Reject(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiBenchmarkIndexDto>.Ok(await repo.WorkflowAsync(id, "reject", req.Remarks, ct)));

    [HttpPost("{id:guid}/void")]
    [HasPermission(Permissions.MiInstrumentMarket.Void)]
    public async Task<ActionResult<ApiResponse<MiBenchmarkIndexDto>>> Void(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiBenchmarkIndexDto>.Ok(await repo.WorkflowAsync(id, "void", req.Remarks, ct)));

    [HttpPost("bulk")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiBulkActionResultDto>>> Bulk([FromBody] MiBulkActionRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiBulkActionResultDto>.Ok(await repo.BulkActionAsync(req, ct)));
}

// =============================================================================
// 9. Close Price & Valuation Controller (/api/v1/mi/instruments/close-prices)
// =============================================================================
[ApiController]
[Route("api/v1/mi/instruments/close-prices")]
[RequiresClientModule(ClientModules.MiInstrumentMarket)]
public sealed class MiClosePricesController(
    MiClosePriceRepository cpRepo,
    MiInternalClosePriceRepository icpRepo,
    MiRangePriceRepository rangeRepo,
    MiBondPriceRepository bpRepo) : ControllerBase
{
    // ---- Tab 1: Close Prices ----
    [HttpGet]
    [HasPermission(Permissions.MiInstrumentMarket.View)]
    public async Task<ActionResult<ApiResponse<MiListResultDto<MiClosePriceDto>>>> GetClosePrices(
        [FromQuery] ApprovalStatus? status = null, [FromQuery] DateOnly? fromDate = null, [FromQuery] DateOnly? toDate = null,
        [FromQuery] Guid? instrumentId = null, [FromQuery] string? priceSource = null, [FromQuery] string? search = null,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 15, CancellationToken ct = default)
        => Ok(ApiResponse<MiListResultDto<MiClosePriceDto>>.Ok(await cpRepo.GetListAsync(status, fromDate, toDate, instrumentId, priceSource, search, page, pageSize, ct)));

    [HttpGet("check-holiday")]
    [HasPermission(Permissions.MiInstrumentMarket.View)]
    public async Task<ActionResult<ApiResponse<HolidayCheckResultDto>>> CheckHoliday([FromQuery] DateOnly date, CancellationToken ct)
        => Ok(ApiResponse<HolidayCheckResultDto>.Ok(await cpRepo.CheckHolidayAsync(date, ct)));

    [HttpGet("template")]
    [HasPermission(Permissions.MiInstrumentMarket.View)]
    public IActionResult DownloadTemplate()
        => File(cpRepo.BuildImportTemplate(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "Close_Prices_Template.xlsx");

    [HttpPost("import")]
    [HasPermission(Permissions.MiInstrumentMarket.Create)]
    public async Task<ActionResult<ApiResponse<MiSimpleImportResultDto>>> Import(IFormFile file, [FromQuery] bool submitImmediately = false, CancellationToken ct = default)
    {
        await using var stream = file.OpenReadStream();
        var result = await cpRepo.ImportExcelAsync(stream, submitImmediately, ct);
        return Ok(ApiResponse<MiSimpleImportResultDto>.Ok(result, $"Imported {result.ImportedCount}/{result.TotalRows} close prices."));
    }

    [HttpPost]
    [HasPermission(Permissions.MiInstrumentMarket.Create)]
    public async Task<ActionResult<ApiResponse<MiClosePriceDto>>> CreateClosePrice([FromBody] UpsertMiClosePriceRequest req, CancellationToken ct)
        => StatusCode(StatusCodes.Status201Created, ApiResponse<MiClosePriceDto>.Ok(await cpRepo.CreateAsync(req, ct)));

    [HttpPut("{id:guid}")]
    [HasPermission(Permissions.MiInstrumentMarket.Edit)]
    public async Task<ActionResult<ApiResponse<MiClosePriceDto>>> UpdateClosePrice(Guid id, [FromBody] UpsertMiClosePriceRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiClosePriceDto>.Ok(await cpRepo.UpdateAsync(id, req, ct)));

    [HttpDelete("{id:guid}")]
    [HasPermission(Permissions.MiInstrumentMarket.Delete)]
    public async Task<ActionResult<ApiResponse<bool>>> DeleteClosePrice(Guid id, CancellationToken ct)
        => Ok(ApiResponse<bool>.Ok(await cpRepo.DeleteAsync(id, ct)));

    [HttpPost("{id:guid}/submit")]
    [HasPermission(Permissions.MiInstrumentMarket.Submit)]
    public async Task<ActionResult<ApiResponse<MiClosePriceDto>>> SubmitClosePrice(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiClosePriceDto>.Ok(await cpRepo.WorkflowAsync(id, "submit", req?.Remarks, ct)));

    [HttpPost("{id:guid}/approve")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiClosePriceDto>>> ApproveClosePrice(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiClosePriceDto>.Ok(await cpRepo.WorkflowAsync(id, "approve", req?.Remarks, ct)));

    [HttpPost("{id:guid}/reject")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiClosePriceDto>>> RejectClosePrice(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiClosePriceDto>.Ok(await cpRepo.WorkflowAsync(id, "reject", req.Remarks, ct)));

    [HttpPost("{id:guid}/void")]
    [HasPermission(Permissions.MiInstrumentMarket.Void)]
    public async Task<ActionResult<ApiResponse<MiClosePriceDto>>> VoidClosePrice(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiClosePriceDto>.Ok(await cpRepo.WorkflowAsync(id, "void", req.Remarks, ct)));

    [HttpPost("bulk")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiBulkActionResultDto>>> BulkClosePrices([FromBody] MiBulkActionRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiBulkActionResultDto>.Ok(await cpRepo.BulkActionAsync(req, ct)));

    // ---- Tab 2: Internal Close Prices ----
    [HttpGet("internal")]
    [HasPermission(Permissions.MiInstrumentMarket.View)]
    public async Task<ActionResult<ApiResponse<MiListResultDto<MiInternalClosePriceDto>>>> GetInternal(
        [FromQuery] ApprovalStatus? status = null, [FromQuery] DateOnly? fromDate = null, [FromQuery] DateOnly? toDate = null,
        [FromQuery] Guid? instrumentId = null, [FromQuery] string? search = null,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 15, CancellationToken ct = default)
        => Ok(ApiResponse<MiListResultDto<MiInternalClosePriceDto>>.Ok(await icpRepo.GetListAsync(status, fromDate, toDate, instrumentId, search, page, pageSize, ct)));

    [HttpPost("internal")]
    [HasPermission(Permissions.MiInstrumentMarket.Create)]
    public async Task<ActionResult<ApiResponse<MiInternalClosePriceDto>>> CreateInternal([FromBody] UpsertMiInternalClosePriceRequest req, CancellationToken ct)
        => StatusCode(StatusCodes.Status201Created, ApiResponse<MiInternalClosePriceDto>.Ok(await icpRepo.CreateAsync(req, ct)));

    [HttpPut("internal/{id:guid}")]
    [HasPermission(Permissions.MiInstrumentMarket.Edit)]
    public async Task<ActionResult<ApiResponse<MiInternalClosePriceDto>>> UpdateInternal(Guid id, [FromBody] UpsertMiInternalClosePriceRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiInternalClosePriceDto>.Ok(await icpRepo.UpdateAsync(id, req, ct)));

    [HttpDelete("internal/{id:guid}")]
    [HasPermission(Permissions.MiInstrumentMarket.Delete)]
    public async Task<ActionResult<ApiResponse<bool>>> DeleteInternal(Guid id, CancellationToken ct)
        => Ok(ApiResponse<bool>.Ok(await icpRepo.DeleteAsync(id, ct)));

    [HttpPost("internal/{id:guid}/submit")]
    [HasPermission(Permissions.MiInstrumentMarket.Submit)]
    public async Task<ActionResult<ApiResponse<MiInternalClosePriceDto>>> SubmitInternal(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiInternalClosePriceDto>.Ok(await icpRepo.WorkflowAsync(id, "submit", req?.Remarks, ct)));

    [HttpPost("internal/{id:guid}/approve")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiInternalClosePriceDto>>> ApproveInternal(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiInternalClosePriceDto>.Ok(await icpRepo.WorkflowAsync(id, "approve", req?.Remarks, ct)));

    [HttpPost("internal/{id:guid}/reject")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiInternalClosePriceDto>>> RejectInternal(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiInternalClosePriceDto>.Ok(await icpRepo.WorkflowAsync(id, "reject", req.Remarks, ct)));

    [HttpPost("internal/{id:guid}/void")]
    [HasPermission(Permissions.MiInstrumentMarket.Void)]
    public async Task<ActionResult<ApiResponse<MiInternalClosePriceDto>>> VoidInternal(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiInternalClosePriceDto>.Ok(await icpRepo.WorkflowAsync(id, "void", req.Remarks, ct)));

    [HttpPost("internal/bulk")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiBulkActionResultDto>>> BulkInternal([FromBody] MiBulkActionRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiBulkActionResultDto>.Ok(await icpRepo.BulkActionAsync(req, ct)));

    // ---- Tab 3a: Range Price Rules ----
    [HttpGet("ranges")]
    [HasPermission(Permissions.MiInstrumentMarket.View)]
    public async Task<ActionResult<ApiResponse<MiListResultDto<MiRangePriceDto>>>> GetRanges(
        [FromQuery] ApprovalStatus? status = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 15, CancellationToken ct = default)
        => Ok(ApiResponse<MiListResultDto<MiRangePriceDto>>.Ok(await rangeRepo.GetListAsync(status, page, pageSize, ct)));

    [HttpPost("ranges")]
    [HasPermission(Permissions.MiInstrumentMarket.Create)]
    public async Task<ActionResult<ApiResponse<MiRangePriceDto>>> CreateRange([FromBody] UpsertMiRangePriceRequest req, CancellationToken ct)
        => StatusCode(StatusCodes.Status201Created, ApiResponse<MiRangePriceDto>.Ok(await rangeRepo.CreateAsync(req, ct)));

    [HttpPut("ranges/{id:guid}")]
    [HasPermission(Permissions.MiInstrumentMarket.Edit)]
    public async Task<ActionResult<ApiResponse<MiRangePriceDto>>> UpdateRange(Guid id, [FromBody] UpsertMiRangePriceRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiRangePriceDto>.Ok(await rangeRepo.UpdateAsync(id, req, ct)));

    [HttpDelete("ranges/{id:guid}")]
    [HasPermission(Permissions.MiInstrumentMarket.Delete)]
    public async Task<ActionResult<ApiResponse<bool>>> DeleteRange(Guid id, CancellationToken ct)
        => Ok(ApiResponse<bool>.Ok(await rangeRepo.DeleteAsync(id, ct)));

    [HttpPost("ranges/{id:guid}/submit")]
    [HasPermission(Permissions.MiInstrumentMarket.Submit)]
    public async Task<ActionResult<ApiResponse<MiRangePriceDto>>> SubmitRange(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiRangePriceDto>.Ok(await rangeRepo.WorkflowAsync(id, "submit", req?.Remarks, ct)));

    [HttpPost("ranges/{id:guid}/approve")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiRangePriceDto>>> ApproveRange(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiRangePriceDto>.Ok(await rangeRepo.WorkflowAsync(id, "approve", req?.Remarks, ct)));

    [HttpPost("ranges/{id:guid}/reject")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiRangePriceDto>>> RejectRange(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiRangePriceDto>.Ok(await rangeRepo.WorkflowAsync(id, "reject", req.Remarks, ct)));

    [HttpPost("ranges/{id:guid}/void")]
    [HasPermission(Permissions.MiInstrumentMarket.Void)]
    public async Task<ActionResult<ApiResponse<MiRangePriceDto>>> VoidRange(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiRangePriceDto>.Ok(await rangeRepo.WorkflowAsync(id, "void", req.Remarks, ct)));

    // ---- Tab 3b: MI Bond Prices ----
    [HttpGet("bond-prices")]
    [HasPermission(Permissions.MiInstrumentMarket.View)]
    public async Task<ActionResult<ApiResponse<MiListResultDto<MiBondPriceDto>>>> GetBondPrices(
        [FromQuery] ApprovalStatus? status = null, [FromQuery] DateOnly? fromDate = null, [FromQuery] DateOnly? toDate = null,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 15, CancellationToken ct = default)
        => Ok(ApiResponse<MiListResultDto<MiBondPriceDto>>.Ok(await bpRepo.GetListAsync(status, fromDate, toDate, page, pageSize, ct)));

    [HttpPost("bond-prices")]
    [HasPermission(Permissions.MiInstrumentMarket.Create)]
    public async Task<ActionResult<ApiResponse<MiBondPriceDto>>> CreateBondPrice([FromBody] UpsertMiBondPriceRequest req, CancellationToken ct)
        => StatusCode(StatusCodes.Status201Created, ApiResponse<MiBondPriceDto>.Ok(await bpRepo.CreateAsync(req, ct)));

    [HttpPut("bond-prices/{id:guid}")]
    [HasPermission(Permissions.MiInstrumentMarket.Edit)]
    public async Task<ActionResult<ApiResponse<MiBondPriceDto>>> UpdateBondPrice(Guid id, [FromBody] UpsertMiBondPriceRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiBondPriceDto>.Ok(await bpRepo.UpdateAsync(id, req, ct)));

    [HttpDelete("bond-prices/{id:guid}")]
    [HasPermission(Permissions.MiInstrumentMarket.Delete)]
    public async Task<ActionResult<ApiResponse<bool>>> DeleteBondPrice(Guid id, CancellationToken ct)
        => Ok(ApiResponse<bool>.Ok(await bpRepo.DeleteAsync(id, ct)));

    [HttpPost("bond-prices/{id:guid}/submit")]
    [HasPermission(Permissions.MiInstrumentMarket.Submit)]
    public async Task<ActionResult<ApiResponse<MiBondPriceDto>>> SubmitBondPrice(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiBondPriceDto>.Ok(await bpRepo.WorkflowAsync(id, "submit", req?.Remarks, ct)));

    [HttpPost("bond-prices/{id:guid}/approve")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiBondPriceDto>>> ApproveBondPrice(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiBondPriceDto>.Ok(await bpRepo.WorkflowAsync(id, "approve", req?.Remarks, ct)));

    [HttpPost("bond-prices/{id:guid}/reject")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiBondPriceDto>>> RejectBondPrice(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiBondPriceDto>.Ok(await bpRepo.WorkflowAsync(id, "reject", req.Remarks, ct)));

    [HttpPost("bond-prices/{id:guid}/void")]
    [HasPermission(Permissions.MiInstrumentMarket.Void)]
    public async Task<ActionResult<ApiResponse<MiBondPriceDto>>> VoidBondPrice(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiBondPriceDto>.Ok(await bpRepo.WorkflowAsync(id, "void", req.Remarks, ct)));
}

// =============================================================================
// 10. Market AUM Controller (/api/v1/mi/instruments/aum)
// =============================================================================
[ApiController]
[Route("api/v1/mi/instruments/aum")]
[RequiresClientModule(ClientModules.MiInstrumentMarket)]
public sealed class MiMarketAumController(MiMarketAumRepository repo) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.MiInstrumentMarket.View)]
    public async Task<ActionResult<ApiResponse<MiListResultDto<MiMarketAumDto>>>> GetList(
        [FromQuery] ApprovalStatus? status = null, [FromQuery] DateOnly? fromDate = null, [FromQuery] DateOnly? toDate = null,
        [FromQuery] string? search = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 15, CancellationToken ct = default)
        => Ok(ApiResponse<MiListResultDto<MiMarketAumDto>>.Ok(await repo.GetListAsync(status, fromDate, toDate, search, page, pageSize, ct)));

    [HttpGet("check-holiday")]
    [HasPermission(Permissions.MiInstrumentMarket.View)]
    public async Task<ActionResult<ApiResponse<HolidayCheckResultDto>>> CheckHoliday([FromQuery] DateOnly date, CancellationToken ct)
        => Ok(ApiResponse<HolidayCheckResultDto>.Ok(await repo.CheckHolidayAsync(date, ct)));

    [HttpGet("template")]
    [HasPermission(Permissions.MiInstrumentMarket.View)]
    public IActionResult DownloadTemplate()
        => File(repo.BuildImportTemplate(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "Market_AUM_Template.xlsx");

    [HttpPost("import")]
    [HasPermission(Permissions.MiInstrumentMarket.Create)]
    public async Task<ActionResult<ApiResponse<MiSimpleImportResultDto>>> Import(IFormFile file, [FromQuery] bool submitImmediately = false, CancellationToken ct = default)
    {
        await using var stream = file.OpenReadStream();
        var result = await repo.ImportExcelAsync(stream, submitImmediately, ct);
        return Ok(ApiResponse<MiSimpleImportResultDto>.Ok(result, $"Imported {result.ImportedCount}/{result.TotalRows} AUM entries."));
    }

    [HttpPost]
    [HasPermission(Permissions.MiInstrumentMarket.Create)]
    public async Task<ActionResult<ApiResponse<MiMarketAumDto>>> Create([FromBody] UpsertMiMarketAumRequest req, CancellationToken ct)
        => StatusCode(StatusCodes.Status201Created, ApiResponse<MiMarketAumDto>.Ok(await repo.CreateAsync(req, ct)));

    [HttpPut("{id:guid}")]
    [HasPermission(Permissions.MiInstrumentMarket.Edit)]
    public async Task<ActionResult<ApiResponse<MiMarketAumDto>>> Update(Guid id, [FromBody] UpsertMiMarketAumRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiMarketAumDto>.Ok(await repo.UpdateAsync(id, req, ct)));

    [HttpDelete("{id:guid}")]
    [HasPermission(Permissions.MiInstrumentMarket.Delete)]
    public async Task<ActionResult<ApiResponse<bool>>> Delete(Guid id, CancellationToken ct)
        => Ok(ApiResponse<bool>.Ok(await repo.DeleteAsync(id, ct)));

    [HttpPost("{id:guid}/submit")]
    [HasPermission(Permissions.MiInstrumentMarket.Submit)]
    public async Task<ActionResult<ApiResponse<MiMarketAumDto>>> Submit(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiMarketAumDto>.Ok(await repo.WorkflowAsync(id, "submit", req?.Remarks, ct)));

    [HttpPost("{id:guid}/approve")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiMarketAumDto>>> Approve(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiMarketAumDto>.Ok(await repo.WorkflowAsync(id, "approve", req?.Remarks, ct)));

    [HttpPost("{id:guid}/reject")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiMarketAumDto>>> Reject(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiMarketAumDto>.Ok(await repo.WorkflowAsync(id, "reject", req.Remarks, ct)));

    [HttpPost("{id:guid}/void")]
    [HasPermission(Permissions.MiInstrumentMarket.Void)]
    public async Task<ActionResult<ApiResponse<MiMarketAumDto>>> Void(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiMarketAumDto>.Ok(await repo.WorkflowAsync(id, "void", req.Remarks, ct)));

    [HttpPost("bulk")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiBulkActionResultDto>>> Bulk([FromBody] MiBulkActionRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiBulkActionResultDto>.Ok(await repo.BulkActionAsync(req, ct)));
}
