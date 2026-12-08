using EnterpriseBase.Application.Common.Models;
using EnterpriseBase.Application.Features.ProductMiV2;
using EnterpriseBase.Domain.Constants;
using EnterpriseBase.Domain.Entities;
using EnterpriseBase.Domain.Exceptions;
using EnterpriseBase.Infrastructure.Repositories.ProductMiV2;
using EnterpriseBase.WebAPI.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EnterpriseBase.WebAPI.Controllers;

// =============================================================================
// 1. Company Controller (/api/v1/mi/core/companies)
// =============================================================================
[ApiController]
[Route("api/v1/mi/core/companies")]
[RequiresClientModule(ClientModules.MiCoreMaster)]
public sealed class MiCompaniesController(MiCompanyRepository repo) : ControllerBase
{
    [HttpGet("active")]
    [Authorize]
    public async Task<ActionResult<ApiResponse<ActiveCompanySummaryDto>>> GetActivePrimary(CancellationToken ct)
    {
        var result = await repo.GetActivePrimaryAsync(ct);
        return Ok(ApiResponse<ActiveCompanySummaryDto>.Ok(result));
    }

    [HttpGet]
    [HasPermission(Permissions.MiCoreMaster.View)]
    public async Task<ActionResult<ApiResponse<MiListResultDto<MiCompanyDto>>>> GetList(
        [FromQuery] ApprovalStatus? status = null,
        [FromQuery] string? search = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 15,
        CancellationToken ct = default)
    {
        var result = await repo.GetListAsync(status, search, page, pageSize, ct);
        return Ok(ApiResponse<MiListResultDto<MiCompanyDto>>.Ok(result));
    }

    [HttpGet("{id:guid}")]
    [HasPermission(Permissions.MiCoreMaster.View)]
    public async Task<ActionResult<ApiResponse<MiCompanyDto>>> GetById(Guid id, CancellationToken ct)
    {
        var result = await repo.GetByIdAsync(id, ct);
        return Ok(ApiResponse<MiCompanyDto>.Ok(result));
    }

    [HttpPost]
    [HasPermission(Permissions.MiCoreMaster.Create)]
    public async Task<ActionResult<ApiResponse<MiCompanyDto>>> Create([FromBody] UpsertMiCompanyRequest req, CancellationToken ct)
    {
        var result = await repo.CreateAsync(req, ct);
        return StatusCode(StatusCodes.Status201Created, ApiResponse<MiCompanyDto>.Ok(result,
            req.SubmitImmediately ? "Company created and submitted for approval." : "Company saved as Draft."));
    }

    [HttpPut("{id:guid}")]
    [HasPermission(Permissions.MiCoreMaster.Edit)]
    public async Task<ActionResult<ApiResponse<MiCompanyDto>>> Update(Guid id, [FromBody] UpsertMiCompanyRequest req, CancellationToken ct)
    {
        var result = await repo.UpdateAsync(id, req, ct);
        return Ok(ApiResponse<MiCompanyDto>.Ok(result, "Draft company updated."));
    }

    [HttpDelete("{id:guid}")]
    [HasPermission(Permissions.MiCoreMaster.Delete)]
    public async Task<ActionResult<ApiResponse<bool>>> Delete(Guid id, CancellationToken ct)
    {
        var result = await repo.DeleteAsync(id, ct);
        return Ok(ApiResponse<bool>.Ok(result, "Draft company deleted."));
    }

    [HttpPost("{id:guid}/submit")]
    [HasPermission(Permissions.MiCoreMaster.Submit)]
    public async Task<ActionResult<ApiResponse<MiCompanyDto>>> Submit(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
    {
        var result = await repo.SubmitAsync(id, req?.Remarks, ct);
        return Ok(ApiResponse<MiCompanyDto>.Ok(result, $"Company transitioned to {result.ApprovalStatus}."));
    }

    [HttpPost("{id:guid}/approve")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiCompanyDto>>> Approve(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
    {
        var result = await repo.ApproveAsync(id, req?.Remarks, ct);
        return Ok(ApiResponse<MiCompanyDto>.Ok(result, $"Company approved ({result.ApprovalStatus})."));
    }

    [HttpPost("{id:guid}/reject")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiCompanyDto>>> Reject(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
    {
        var result = await repo.RejectAsync(id, req.Remarks ?? string.Empty, ct);
        return Ok(ApiResponse<MiCompanyDto>.Ok(result, "Company rejected (Final)."));
    }

    [HttpPost("{id:guid}/void")]
    [HasPermission(Permissions.MiCoreMaster.Void)]
    public async Task<ActionResult<ApiResponse<MiCompanyDto>>> Void(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
    {
        var result = await repo.VoidAsync(id, req.Remarks ?? string.Empty, ct);
        return Ok(ApiResponse<MiCompanyDto>.Ok(result, "Company voided (Final)."));
    }

    [HttpPost("bulk")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiBulkActionResultDto>>> Bulk([FromBody] MiBulkActionRequest req, CancellationToken ct)
    {
        var result = await repo.BulkActionAsync(req, ct);
        return Ok(ApiResponse<MiBulkActionResultDto>.Ok(result, $"Bulk {req.Action}: {result.SucceededCount}/{result.TotalRequested} succeeded."));
    }
}

// =============================================================================
// 2. Department Controller (/api/v1/mi/core/departments)
// =============================================================================
[ApiController]
[Route("api/v1/mi/core/departments")]
[RequiresClientModule(ClientModules.MiCoreMaster)]
public sealed class MiDepartmentsController(MiDepartmentRepository repo) : ControllerBase
{
    [HttpGet("parent-options")]
    [HasPermission(Permissions.MiCoreMaster.View)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<MiLookupOptionDto>>>> GetParentOptions(CancellationToken ct)
    {
        var result = await repo.GetParentGroupOptionsAsync(ct);
        return Ok(ApiResponse<IReadOnlyList<MiLookupOptionDto>>.Ok(result));
    }

    [HttpGet]
    [HasPermission(Permissions.MiCoreMaster.View)]
    public async Task<ActionResult<ApiResponse<MiListResultDto<MiDepartmentDto>>>> GetList(
        [FromQuery] ApprovalStatus? status = null,
        [FromQuery] string? search = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25,
        CancellationToken ct = default)
    {
        var result = await repo.GetListAsync(status, search, page, pageSize, ct);
        return Ok(ApiResponse<MiListResultDto<MiDepartmentDto>>.Ok(result));
    }

    [HttpPost]
    [HasPermission(Permissions.MiCoreMaster.Create)]
    public async Task<ActionResult<ApiResponse<MiDepartmentDto>>> Create([FromBody] UpsertMiDepartmentRequest req, CancellationToken ct)
    {
        var result = await repo.CreateAsync(req, ct);
        return StatusCode(StatusCodes.Status201Created, ApiResponse<MiDepartmentDto>.Ok(result,
            req.SubmitImmediately ? "Department created and submitted for approval." : "Department saved as Draft."));
    }

    [HttpPut("{id:guid}")]
    [HasPermission(Permissions.MiCoreMaster.Edit)]
    public async Task<ActionResult<ApiResponse<MiDepartmentDto>>> Update(Guid id, [FromBody] UpsertMiDepartmentRequest req, CancellationToken ct)
    {
        var result = await repo.UpdateAsync(id, req, ct);
        return Ok(ApiResponse<MiDepartmentDto>.Ok(result, "Draft department updated."));
    }

    [HttpDelete("{id:guid}")]
    [HasPermission(Permissions.MiCoreMaster.Delete)]
    public async Task<ActionResult<ApiResponse<bool>>> Delete(Guid id, CancellationToken ct)
    {
        var result = await repo.DeleteAsync(id, ct);
        return Ok(ApiResponse<bool>.Ok(result, "Draft department deleted."));
    }

    [HttpPost("restructure")]
    [HasPermission(Permissions.MiCoreMaster.Manage)]
    public async Task<ActionResult<ApiResponse<RestructureDepartmentResultDto>>> Restructure(CancellationToken ct)
    {
        var result = await repo.RestructureAsync(ct);
        return Ok(ApiResponse<RestructureDepartmentResultDto>.Ok(result, $"Department hierarchy restructured ({result.UpdatedCount} node(s) updated, max depth {result.MaxDepth})."));
    }

    [HttpPost("{id:guid}/submit")]
    [HasPermission(Permissions.MiCoreMaster.Submit)]
    public async Task<ActionResult<ApiResponse<MiDepartmentDto>>> Submit(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
    {
        var result = await repo.SubmitAsync(id, req?.Remarks, ct);
        return Ok(ApiResponse<MiDepartmentDto>.Ok(result, $"Department transitioned to {result.ApprovalStatus}."));
    }

    [HttpPost("{id:guid}/approve")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiDepartmentDto>>> Approve(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
    {
        var result = await repo.ApproveAsync(id, req?.Remarks, ct);
        return Ok(ApiResponse<MiDepartmentDto>.Ok(result, $"Department approved ({result.ApprovalStatus})."));
    }

    [HttpPost("{id:guid}/reject")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiDepartmentDto>>> Reject(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
    {
        var result = await repo.RejectAsync(id, req.Remarks ?? string.Empty, ct);
        return Ok(ApiResponse<MiDepartmentDto>.Ok(result, "Department rejected (Final)."));
    }

    [HttpPost("{id:guid}/void")]
    [HasPermission(Permissions.MiCoreMaster.Void)]
    public async Task<ActionResult<ApiResponse<MiDepartmentDto>>> Void(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
    {
        var result = await repo.VoidAsync(id, req.Remarks ?? string.Empty, ct);
        return Ok(ApiResponse<MiDepartmentDto>.Ok(result, "Department voided (Final)."));
    }

    [HttpPost("bulk")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiBulkActionResultDto>>> Bulk([FromBody] MiBulkActionRequest req, CancellationToken ct)
    {
        var result = await repo.BulkActionAsync(req, ct);
        return Ok(ApiResponse<MiBulkActionResultDto>.Ok(result, $"Bulk {req.Action}: {result.SucceededCount}/{result.TotalRequested} succeeded."));
    }
}

// =============================================================================
// 3. Master Value Controller (/api/v1/mi/core/master-values)
// =============================================================================
[ApiController]
[Route("api/v1/mi/core/master-values")]
[RequiresClientModule(ClientModules.MiCoreMaster)]
public sealed class MiMasterValuesController(MiMasterValueRepository repo) : ControllerBase
{
    [HttpGet("categories")]
    [HasPermission(Permissions.MiCoreMaster.View)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<string>>>> GetCategories(CancellationToken ct)
    {
        var result = await repo.GetCategoriesAsync(ct);
        return Ok(ApiResponse<IReadOnlyList<string>>.Ok(result));
    }

    [HttpGet]
    [HasPermission(Permissions.MiCoreMaster.View)]
    public async Task<ActionResult<ApiResponse<MiListResultDto<MiMasterValueDto>>>> GetList(
        [FromQuery] ApprovalStatus? status = null,
        [FromQuery] string? categoryCode = null,
        [FromQuery] string? search = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        var result = await repo.GetListAsync(status, categoryCode, search, page, pageSize, ct);
        return Ok(ApiResponse<MiListResultDto<MiMasterValueDto>>.Ok(result));
    }

    [HttpPost]
    [HasPermission(Permissions.MiCoreMaster.Create)]
    public async Task<ActionResult<ApiResponse<MiMasterValueDto>>> Create([FromBody] UpsertMiMasterValueRequest req, CancellationToken ct)
    {
        var result = await repo.CreateAsync(req, ct);
        return StatusCode(StatusCodes.Status201Created, ApiResponse<MiMasterValueDto>.Ok(result,
            req.SubmitImmediately ? "Master Value created and submitted for approval." : "Master Value saved as Draft."));
    }

    [HttpPut("{id:guid}")]
    [HasPermission(Permissions.MiCoreMaster.Edit)]
    public async Task<ActionResult<ApiResponse<MiMasterValueDto>>> Update(Guid id, [FromBody] UpsertMiMasterValueRequest req, CancellationToken ct)
    {
        var result = await repo.UpdateAsync(id, req, ct);
        return Ok(ApiResponse<MiMasterValueDto>.Ok(result, "Draft Master Value updated."));
    }

    [HttpDelete("{id:guid}")]
    [HasPermission(Permissions.MiCoreMaster.Delete)]
    public async Task<ActionResult<ApiResponse<bool>>> Delete(Guid id, CancellationToken ct)
    {
        var result = await repo.DeleteAsync(id, ct);
        return Ok(ApiResponse<bool>.Ok(result, "Draft Master Value deleted."));
    }

    [HttpPost("{id:guid}/submit")]
    [HasPermission(Permissions.MiCoreMaster.Submit)]
    public async Task<ActionResult<ApiResponse<MiMasterValueDto>>> Submit(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
    {
        var result = await repo.SubmitAsync(id, req?.Remarks, ct);
        return Ok(ApiResponse<MiMasterValueDto>.Ok(result, $"Master Value transitioned to {result.ApprovalStatus}."));
    }

    [HttpPost("{id:guid}/approve")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiMasterValueDto>>> Approve(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
    {
        var result = await repo.ApproveAsync(id, req?.Remarks, ct);
        return Ok(ApiResponse<MiMasterValueDto>.Ok(result, $"Master Value approved ({result.ApprovalStatus})."));
    }

    [HttpPost("{id:guid}/reject")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiMasterValueDto>>> Reject(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
    {
        var result = await repo.RejectAsync(id, req.Remarks ?? string.Empty, ct);
        return Ok(ApiResponse<MiMasterValueDto>.Ok(result, "Master Value rejected (Final)."));
    }

    [HttpPost("{id:guid}/void")]
    [HasPermission(Permissions.MiCoreMaster.Void)]
    public async Task<ActionResult<ApiResponse<MiMasterValueDto>>> Void(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
    {
        var result = await repo.VoidAsync(id, req.Remarks ?? string.Empty, ct);
        return Ok(ApiResponse<MiMasterValueDto>.Ok(result, "Master Value voided (Final)."));
    }

    [HttpPost("bulk")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiBulkActionResultDto>>> Bulk([FromBody] MiBulkActionRequest req, CancellationToken ct)
    {
        var result = await repo.BulkActionAsync(req, ct);
        return Ok(ApiResponse<MiBulkActionResultDto>.Ok(result, $"Bulk {req.Action}: {result.SucceededCount}/{result.TotalRequested} succeeded."));
    }
}

// =============================================================================
// 4. Currency Controller (/api/v1/mi/core/currencies)
// =============================================================================
[ApiController]
[Route("api/v1/mi/core/currencies")]
[RequiresClientModule(ClientModules.MiCoreMaster)]
public sealed class MiCurrenciesController(MiCurrencyRepository repo) : ControllerBase
{
    [HttpGet("lookup")]
    [HasPermission(Permissions.MiCoreMaster.View)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<MiLookupOptionDto>>>> GetLookup(CancellationToken ct)
    {
        var result = await repo.GetApprovedLookupAsync(ct);
        return Ok(ApiResponse<IReadOnlyList<MiLookupOptionDto>>.Ok(result));
    }

    [HttpGet]
    [HasPermission(Permissions.MiCoreMaster.View)]
    public async Task<ActionResult<ApiResponse<MiListResultDto<MiCurrencyDto>>>> GetList(
        [FromQuery] ApprovalStatus? status = null,
        [FromQuery] string? search = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        var result = await repo.GetListAsync(status, search, page, pageSize, ct);
        return Ok(ApiResponse<MiListResultDto<MiCurrencyDto>>.Ok(result));
    }

    [HttpPost]
    [HasPermission(Permissions.MiCoreMaster.Create)]
    public async Task<ActionResult<ApiResponse<MiCurrencyDto>>> Create([FromBody] UpsertMiCurrencyRequest req, CancellationToken ct)
    {
        var result = await repo.CreateAsync(req, ct);
        return StatusCode(StatusCodes.Status201Created, ApiResponse<MiCurrencyDto>.Ok(result,
            req.SubmitImmediately ? "Currency created and submitted for approval." : "Currency saved as Draft."));
    }

    [HttpPut("{id:guid}")]
    [HasPermission(Permissions.MiCoreMaster.Edit)]
    public async Task<ActionResult<ApiResponse<MiCurrencyDto>>> Update(Guid id, [FromBody] UpsertMiCurrencyRequest req, CancellationToken ct)
    {
        var result = await repo.UpdateAsync(id, req, ct);
        return Ok(ApiResponse<MiCurrencyDto>.Ok(result, "Draft Currency updated."));
    }

    [HttpDelete("{id:guid}")]
    [HasPermission(Permissions.MiCoreMaster.Delete)]
    public async Task<ActionResult<ApiResponse<bool>>> Delete(Guid id, CancellationToken ct)
    {
        var result = await repo.DeleteAsync(id, ct);
        return Ok(ApiResponse<bool>.Ok(result, "Draft Currency deleted."));
    }

    [HttpPost("{id:guid}/submit")]
    [HasPermission(Permissions.MiCoreMaster.Submit)]
    public async Task<ActionResult<ApiResponse<MiCurrencyDto>>> Submit(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
    {
        var result = await repo.SubmitAsync(id, req?.Remarks, ct);
        return Ok(ApiResponse<MiCurrencyDto>.Ok(result, $"Currency transitioned to {result.ApprovalStatus}."));
    }

    [HttpPost("{id:guid}/approve")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiCurrencyDto>>> Approve(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
    {
        var result = await repo.ApproveAsync(id, req?.Remarks, ct);
        return Ok(ApiResponse<MiCurrencyDto>.Ok(result, $"Currency approved ({result.ApprovalStatus})."));
    }

    [HttpPost("{id:guid}/reject")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiCurrencyDto>>> Reject(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
    {
        var result = await repo.RejectAsync(id, req.Remarks ?? string.Empty, ct);
        return Ok(ApiResponse<MiCurrencyDto>.Ok(result, "Currency rejected (Final)."));
    }

    [HttpPost("{id:guid}/void")]
    [HasPermission(Permissions.MiCoreMaster.Void)]
    public async Task<ActionResult<ApiResponse<MiCurrencyDto>>> Void(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
    {
        var result = await repo.VoidAsync(id, req.Remarks ?? string.Empty, ct);
        return Ok(ApiResponse<MiCurrencyDto>.Ok(result, "Currency voided (Final)."));
    }

    [HttpPost("bulk")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiBulkActionResultDto>>> Bulk([FromBody] MiBulkActionRequest req, CancellationToken ct)
    {
        var result = await repo.BulkActionAsync(req, ct);
        return Ok(ApiResponse<MiBulkActionResultDto>.Ok(result, $"Bulk {req.Action}: {result.SucceededCount}/{result.TotalRequested} succeeded."));
    }
}

// =============================================================================
// 5. Currency Rate Controller (/api/v1/mi/core/currency-rates)
// =============================================================================
[ApiController]
[Route("api/v1/mi/core/currency-rates")]
[RequiresClientModule(ClientModules.MiCoreMaster)]
public sealed class MiCurrencyRatesController(MiCurrencyRateRepository repo) : ControllerBase
{
    [HttpGet("check-holiday")]
    [HasPermission(Permissions.MiCoreMaster.View)]
    public async Task<ActionResult<ApiResponse<HolidayCheckResultDto>>> CheckHoliday([FromQuery] DateOnly date, CancellationToken ct)
    {
        var result = await repo.CheckHolidayAsync(date, ct);
        return Ok(ApiResponse<HolidayCheckResultDto>.Ok(result));
    }

    [HttpGet("template")]
    [HasPermission(Permissions.MiCoreMaster.View)]
    public IActionResult DownloadTemplate([FromQuery] string type = "Standard")
    {
        var bytes = repo.GenerateTemplateExcel(type);
        var fileName = type.Equals("BIMiddleRate", StringComparison.OrdinalIgnoreCase)
            ? "CurrencyRate_BI_MiddleRate_Template.xlsx"
            : "CurrencyRate_Standard_Template.xlsx";
        return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
    }

    [HttpPost("import")]
    [HasPermission(Permissions.MiCoreMaster.Manage)]
    [RequestSizeLimit(10 * 1024 * 1024)]
    public async Task<ActionResult<ApiResponse<ImportCurrencyRateResultDto>>> Import(
        IFormFile file,
        [FromForm] string importMode = "Standard",
        [FromForm] bool submitImmediately = false,
        CancellationToken ct = default)
    {
        if (file is null || file.Length == 0)
            throw new ValidationException("Please select an Excel (.xlsx) or CSV (.csv) file to upload.");

        await using var stream = file.OpenReadStream();
        var result = await repo.ImportAsync(stream, file.FileName, importMode, submitImmediately, ct);
        return Ok(ApiResponse<ImportCurrencyRateResultDto>.Ok(result,
            $"Imported {result.ImportedCount}/{result.TotalRows} currency rate(s)."));
    }

    [HttpGet]
    [HasPermission(Permissions.MiCoreMaster.View)]
    public async Task<ActionResult<ApiResponse<MiListResultDto<MiCurrencyRateDto>>>> GetList(
        [FromQuery] ApprovalStatus? status = null,
        [FromQuery] DateOnly? fromDate = null,
        [FromQuery] DateOnly? toDate = null,
        [FromQuery] Guid? fromCurrencyId = null,
        [FromQuery] Guid? toCurrencyId = null,
        [FromQuery] string? search = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        var result = await repo.GetListAsync(status, fromDate, toDate, fromCurrencyId, toCurrencyId, search, page, pageSize, ct);
        return Ok(ApiResponse<MiListResultDto<MiCurrencyRateDto>>.Ok(result));
    }

    [HttpPost]
    [HasPermission(Permissions.MiCoreMaster.Create)]
    public async Task<ActionResult<ApiResponse<MiCurrencyRateDto>>> Create([FromBody] UpsertMiCurrencyRateRequest req, CancellationToken ct)
    {
        var result = await repo.CreateAsync(req, ct);
        return StatusCode(StatusCodes.Status201Created, ApiResponse<MiCurrencyRateDto>.Ok(result,
            req.SubmitImmediately ? "Currency Rate created and submitted for approval." : "Currency Rate saved as Draft."));
    }

    [HttpPut("{id:guid}")]
    [HasPermission(Permissions.MiCoreMaster.Edit)]
    public async Task<ActionResult<ApiResponse<MiCurrencyRateDto>>> Update(Guid id, [FromBody] UpsertMiCurrencyRateRequest req, CancellationToken ct)
    {
        var result = await repo.UpdateAsync(id, req, ct);
        return Ok(ApiResponse<MiCurrencyRateDto>.Ok(result, "Draft Currency Rate updated."));
    }

    [HttpDelete("{id:guid}")]
    [HasPermission(Permissions.MiCoreMaster.Delete)]
    public async Task<ActionResult<ApiResponse<bool>>> Delete(Guid id, CancellationToken ct)
    {
        var result = await repo.DeleteAsync(id, ct);
        return Ok(ApiResponse<bool>.Ok(result, "Draft Currency Rate deleted."));
    }

    [HttpPost("{id:guid}/submit")]
    [HasPermission(Permissions.MiCoreMaster.Submit)]
    public async Task<ActionResult<ApiResponse<MiCurrencyRateDto>>> Submit(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
    {
        var result = await repo.SubmitAsync(id, req?.Remarks, ct);
        return Ok(ApiResponse<MiCurrencyRateDto>.Ok(result, $"Currency Rate transitioned to {result.ApprovalStatus}."));
    }

    [HttpPost("{id:guid}/approve")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiCurrencyRateDto>>> Approve(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
    {
        var result = await repo.ApproveAsync(id, req?.Remarks, ct);
        return Ok(ApiResponse<MiCurrencyRateDto>.Ok(result, $"Currency Rate approved ({result.ApprovalStatus})."));
    }

    [HttpPost("{id:guid}/reject")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiCurrencyRateDto>>> Reject(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
    {
        var result = await repo.RejectAsync(id, req.Remarks ?? string.Empty, ct);
        return Ok(ApiResponse<MiCurrencyRateDto>.Ok(result, "Currency Rate rejected (Final)."));
    }

    [HttpPost("{id:guid}/void")]
    [HasPermission(Permissions.MiCoreMaster.Void)]
    public async Task<ActionResult<ApiResponse<MiCurrencyRateDto>>> Void(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
    {
        var result = await repo.VoidAsync(id, req.Remarks ?? string.Empty, ct);
        return Ok(ApiResponse<MiCurrencyRateDto>.Ok(result, "Currency Rate voided (Final)."));
    }

    [HttpPost("bulk")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiBulkActionResultDto>>> Bulk([FromBody] MiBulkActionRequest req, CancellationToken ct)
    {
        var result = await repo.BulkActionAsync(req, ct);
        return Ok(ApiResponse<MiBulkActionResultDto>.Ok(result, $"Bulk {req.Action}: {result.SucceededCount}/{result.TotalRequested} succeeded."));
    }
}

// =============================================================================
// 6. Market Controller (/api/v1/mi/core/markets)
// =============================================================================
[ApiController]
[Route("api/v1/mi/core/markets")]
[RequiresClientModule(ClientModules.MiCoreMaster)]
public sealed class MiMarketsController(MiMarketRepository repo) : ControllerBase
{
    [HttpGet("lookup")]
    [HasPermission(Permissions.MiCoreMaster.View)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<MiLookupOptionDto>>>> GetLookup(CancellationToken ct)
    {
        var result = await repo.GetApprovedLookupAsync(ct);
        return Ok(ApiResponse<IReadOnlyList<MiLookupOptionDto>>.Ok(result));
    }

    [HttpGet]
    [HasPermission(Permissions.MiCoreMaster.View)]
    public async Task<ActionResult<ApiResponse<MiListResultDto<MiMarketDto>>>> GetList(
        [FromQuery] ApprovalStatus? status = null,
        [FromQuery] string? search = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        var result = await repo.GetListAsync(status, search, page, pageSize, ct);
        return Ok(ApiResponse<MiListResultDto<MiMarketDto>>.Ok(result));
    }

    [HttpPost]
    [HasPermission(Permissions.MiCoreMaster.Create)]
    public async Task<ActionResult<ApiResponse<MiMarketDto>>> Create([FromBody] UpsertMiMarketRequest req, CancellationToken ct)
    {
        var result = await repo.CreateAsync(req, ct);
        return StatusCode(StatusCodes.Status201Created, ApiResponse<MiMarketDto>.Ok(result,
            req.SubmitImmediately ? "Market created and submitted for approval." : "Market saved as Draft."));
    }

    [HttpPut("{id:guid}")]
    [HasPermission(Permissions.MiCoreMaster.Edit)]
    public async Task<ActionResult<ApiResponse<MiMarketDto>>> Update(Guid id, [FromBody] UpsertMiMarketRequest req, CancellationToken ct)
    {
        var result = await repo.UpdateAsync(id, req, ct);
        return Ok(ApiResponse<MiMarketDto>.Ok(result, "Draft Market updated."));
    }

    [HttpDelete("{id:guid}")]
    [HasPermission(Permissions.MiCoreMaster.Delete)]
    public async Task<ActionResult<ApiResponse<bool>>> Delete(Guid id, CancellationToken ct)
    {
        var result = await repo.DeleteAsync(id, ct);
        return Ok(ApiResponse<bool>.Ok(result, "Draft Market deleted."));
    }

    [HttpPost("{id:guid}/submit")]
    [HasPermission(Permissions.MiCoreMaster.Submit)]
    public async Task<ActionResult<ApiResponse<MiMarketDto>>> Submit(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
    {
        var result = await repo.SubmitAsync(id, req?.Remarks, ct);
        return Ok(ApiResponse<MiMarketDto>.Ok(result, $"Market transitioned to {result.ApprovalStatus}."));
    }

    [HttpPost("{id:guid}/approve")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiMarketDto>>> Approve(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
    {
        var result = await repo.ApproveAsync(id, req?.Remarks, ct);
        return Ok(ApiResponse<MiMarketDto>.Ok(result, $"Market approved ({result.ApprovalStatus})."));
    }

    [HttpPost("{id:guid}/reject")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiMarketDto>>> Reject(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
    {
        var result = await repo.RejectAsync(id, req.Remarks ?? string.Empty, ct);
        return Ok(ApiResponse<MiMarketDto>.Ok(result, "Market rejected (Final)."));
    }

    [HttpPost("{id:guid}/void")]
    [HasPermission(Permissions.MiCoreMaster.Void)]
    public async Task<ActionResult<ApiResponse<MiMarketDto>>> Void(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
    {
        var result = await repo.VoidAsync(id, req.Remarks ?? string.Empty, ct);
        return Ok(ApiResponse<MiMarketDto>.Ok(result, "Market voided (Final)."));
    }

    [HttpPost("bulk")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiBulkActionResultDto>>> Bulk([FromBody] MiBulkActionRequest req, CancellationToken ct)
    {
        var result = await repo.BulkActionAsync(req, ct);
        return Ok(ApiResponse<MiBulkActionResultDto>.Ok(result, $"Bulk {req.Action}: {result.SucceededCount}/{result.TotalRequested} succeeded."));
    }
}

// =============================================================================
// 7. Market Holiday & Working Days Controller (/api/v1/mi/core/market-holidays)
// =============================================================================
[ApiController]
[Route("api/v1/mi/core/market-holidays")]
[RequiresClientModule(ClientModules.MiCoreMaster)]
public sealed class MiMarketHolidaysController(MiMarketHolidayRepository repo) : ControllerBase
{
    [HttpPost("generate-working-days")]
    [HasPermission(Permissions.MiCoreMaster.Manage)]
    public async Task<ActionResult<ApiResponse<GenerateWorkingDaysResultDto>>> GenerateWorkingDays(
        [FromBody] GenerateWorkingDaysRequest req,
        CancellationToken ct)
    {
        var result = await repo.GenerateWorkingDaysAsync(req, ct);
        return Ok(ApiResponse<GenerateWorkingDaysResultDto>.Ok(result,
            $"Generated {result.TotalDaysGenerated} calendar days for {result.MarketCode} ({result.HolidayCount} holidays, {result.WeekendCount} weekend days)."));
    }

    [HttpGet("working-days")]
    [HasPermission(Permissions.MiCoreMaster.View)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<WorkingDayCalendarDto>>>> GetWorkingDays(
        [FromQuery] Guid marketId,
        [FromQuery] DateOnly fromDate,
        [FromQuery] DateOnly toDate,
        CancellationToken ct)
    {
        var result = await repo.GetWorkingDaysAsync(marketId, fromDate, toDate, ct);
        return Ok(ApiResponse<IReadOnlyList<WorkingDayCalendarDto>>.Ok(result));
    }

    [HttpGet("add-business-days")]
    [HasPermission(Permissions.MiCoreMaster.View)]
    public async Task<ActionResult<ApiResponse<AddBusinessDaysResultDto>>> AddBusinessDays(
        [FromQuery] DateOnly startDate,
        [FromQuery] int offsetDays = 2,
        [FromQuery] Guid? marketId = null,
        CancellationToken ct = default)
    {
        var result = await repo.AddBusinessDaysAsync(startDate, offsetDays, marketId, ct);
        return Ok(ApiResponse<AddBusinessDaysResultDto>.Ok(result));
    }

    [HttpGet]
    [HasPermission(Permissions.MiCoreMaster.View)]
    public async Task<ActionResult<ApiResponse<MiListResultDto<MiMarketHolidayDto>>>> GetList(
        [FromQuery] ApprovalStatus? status = null,
        [FromQuery] Guid? marketId = null,
        [FromQuery] DateOnly? fromDate = null,
        [FromQuery] DateOnly? toDate = null,
        [FromQuery] string? search = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        var result = await repo.GetListAsync(status, marketId, fromDate, toDate, search, page, pageSize, ct);
        return Ok(ApiResponse<MiListResultDto<MiMarketHolidayDto>>.Ok(result));
    }

    [HttpPost]
    [HasPermission(Permissions.MiCoreMaster.Create)]
    public async Task<ActionResult<ApiResponse<MiMarketHolidayDto>>> Create([FromBody] UpsertMiMarketHolidayRequest req, CancellationToken ct)
    {
        var result = await repo.CreateAsync(req, ct);
        return StatusCode(StatusCodes.Status201Created, ApiResponse<MiMarketHolidayDto>.Ok(result,
            req.SubmitImmediately ? "Market Holiday created and submitted for approval." : "Market Holiday saved as Draft."));
    }

    [HttpPut("{id:guid}")]
    [HasPermission(Permissions.MiCoreMaster.Edit)]
    public async Task<ActionResult<ApiResponse<MiMarketHolidayDto>>> Update(Guid id, [FromBody] UpsertMiMarketHolidayRequest req, CancellationToken ct)
    {
        var result = await repo.UpdateAsync(id, req, ct);
        return Ok(ApiResponse<MiMarketHolidayDto>.Ok(result, "Draft Market Holiday updated."));
    }

    [HttpDelete("{id:guid}")]
    [HasPermission(Permissions.MiCoreMaster.Delete)]
    public async Task<ActionResult<ApiResponse<bool>>> Delete(Guid id, CancellationToken ct)
    {
        var result = await repo.DeleteAsync(id, ct);
        return Ok(ApiResponse<bool>.Ok(result, "Draft Market Holiday deleted."));
    }

    [HttpPost("{id:guid}/submit")]
    [HasPermission(Permissions.MiCoreMaster.Submit)]
    public async Task<ActionResult<ApiResponse<MiMarketHolidayDto>>> Submit(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
    {
        var result = await repo.SubmitAsync(id, req?.Remarks, ct);
        return Ok(ApiResponse<MiMarketHolidayDto>.Ok(result, $"Market Holiday transitioned to {result.ApprovalStatus}."));
    }

    [HttpPost("{id:guid}/approve")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiMarketHolidayDto>>> Approve(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
    {
        var result = await repo.ApproveAsync(id, req?.Remarks, ct);
        return Ok(ApiResponse<MiMarketHolidayDto>.Ok(result, $"Market Holiday approved ({result.ApprovalStatus})."));
    }

    [HttpPost("{id:guid}/reject")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiMarketHolidayDto>>> Reject(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
    {
        var result = await repo.RejectAsync(id, req.Remarks ?? string.Empty, ct);
        return Ok(ApiResponse<MiMarketHolidayDto>.Ok(result, "Market Holiday rejected (Final)."));
    }

    [HttpPost("{id:guid}/void")]
    [HasPermission(Permissions.MiCoreMaster.Void)]
    public async Task<ActionResult<ApiResponse<MiMarketHolidayDto>>> Void(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
    {
        var result = await repo.VoidAsync(id, req.Remarks ?? string.Empty, ct);
        return Ok(ApiResponse<MiMarketHolidayDto>.Ok(result, "Market Holiday voided (Final)."));
    }

    [HttpPost("bulk")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiBulkActionResultDto>>> Bulk([FromBody] MiBulkActionRequest req, CancellationToken ct)
    {
        var result = await repo.BulkActionAsync(req, ct);
        return Ok(ApiResponse<MiBulkActionResultDto>.Ok(result, $"Bulk {req.Action}: {result.SucceededCount}/{result.TotalRequested} succeeded."));
    }
}

// =============================================================================
// 8. S-INVEST & OJK Fee Setup Controller (/api/v1/mi/core/sinvest-setups)
// =============================================================================
[ApiController]
[Route("api/v1/mi/core/sinvest-setups")]
[RequiresClientModule(ClientModules.MiCoreMaster)]
public sealed class MiSinvestSetupsController(MiSinvestSetupRepository repo) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.MiCoreMaster.View)]
    public async Task<ActionResult<ApiResponse<MiListResultDto<MiSinvestSetupDto>>>> GetList(
        [FromQuery] ApprovalStatus? status = null,
        [FromQuery] string? search = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        var result = await repo.GetListAsync(status, search, page, pageSize, ct);
        return Ok(ApiResponse<MiListResultDto<MiSinvestSetupDto>>.Ok(result));
    }

    [HttpPost]
    [HasPermission(Permissions.MiCoreMaster.Create)]
    public async Task<ActionResult<ApiResponse<MiSinvestSetupDto>>> Create([FromBody] UpsertMiSinvestSetupRequest req, CancellationToken ct)
    {
        var result = await repo.CreateAsync(req, ct);
        return StatusCode(StatusCodes.Status201Created, ApiResponse<MiSinvestSetupDto>.Ok(result,
            req.SubmitImmediately ? "S-INVEST Fee Setup created and submitted for approval." : "S-INVEST Fee Setup saved as Draft."));
    }

    [HttpPut("{id:guid}")]
    [HasPermission(Permissions.MiCoreMaster.Edit)]
    public async Task<ActionResult<ApiResponse<MiSinvestSetupDto>>> Update(Guid id, [FromBody] UpsertMiSinvestSetupRequest req, CancellationToken ct)
    {
        var result = await repo.UpdateAsync(id, req, ct);
        return Ok(ApiResponse<MiSinvestSetupDto>.Ok(result, "Draft S-INVEST Fee Setup updated."));
    }

    [HttpDelete("{id:guid}")]
    [HasPermission(Permissions.MiCoreMaster.Delete)]
    public async Task<ActionResult<ApiResponse<bool>>> Delete(Guid id, CancellationToken ct)
    {
        var result = await repo.DeleteAsync(id, ct);
        return Ok(ApiResponse<bool>.Ok(result, "Draft S-INVEST Fee Setup deleted."));
    }

    [HttpPost("{id:guid}/submit")]
    [HasPermission(Permissions.MiCoreMaster.Submit)]
    public async Task<ActionResult<ApiResponse<MiSinvestSetupDto>>> Submit(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
    {
        var result = await repo.SubmitAsync(id, req?.Remarks, ct);
        return Ok(ApiResponse<MiSinvestSetupDto>.Ok(result, $"S-INVEST Fee Setup transitioned to {result.ApprovalStatus}."));
    }

    [HttpPost("{id:guid}/approve")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiSinvestSetupDto>>> Approve(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
    {
        var result = await repo.ApproveAsync(id, req?.Remarks, ct);
        return Ok(ApiResponse<MiSinvestSetupDto>.Ok(result, $"S-INVEST Fee Setup approved ({result.ApprovalStatus})."));
    }

    [HttpPost("{id:guid}/reject")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiSinvestSetupDto>>> Reject(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
    {
        var result = await repo.RejectAsync(id, req.Remarks ?? string.Empty, ct);
        return Ok(ApiResponse<MiSinvestSetupDto>.Ok(result, "S-INVEST Fee Setup rejected (Final)."));
    }

    [HttpPost("{id:guid}/void")]
    [HasPermission(Permissions.MiCoreMaster.Void)]
    public async Task<ActionResult<ApiResponse<MiSinvestSetupDto>>> Void(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
    {
        var result = await repo.VoidAsync(id, req.Remarks ?? string.Empty, ct);
        return Ok(ApiResponse<MiSinvestSetupDto>.Ok(result, "S-INVEST Fee Setup voided (Final)."));
    }

    [HttpPost("bulk")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiBulkActionResultDto>>> Bulk([FromBody] MiBulkActionRequest req, CancellationToken ct)
    {
        var result = await repo.BulkActionAsync(req, ct);
        return Ok(ApiResponse<MiBulkActionResultDto>.Ok(result, $"Bulk {req.Action}: {result.SucceededCount}/{result.TotalRequested} succeeded."));
    }
}
