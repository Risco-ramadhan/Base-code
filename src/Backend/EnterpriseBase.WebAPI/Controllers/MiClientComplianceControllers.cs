using EnterpriseBase.Application.Common.Models;
using EnterpriseBase.Application.Features.ProductMiV2;
using EnterpriseBase.Domain.Constants;
using EnterpriseBase.Domain.Entities;
using EnterpriseBase.Domain.Exceptions;
using EnterpriseBase.Infrastructure.Repositories.ProductMiV2;
using EnterpriseBase.WebAPI.Security;
using Microsoft.AspNetCore.Mvc;

namespace EnterpriseBase.WebAPI.Controllers;

// =============================================================================
// 0. Unified Lookups Controller (/api/v1/mi/compliance/lookups)
// =============================================================================
[ApiController]
[Route("api/v1/mi/compliance/lookups")]
[RequiresClientModule(ClientModules.MiClientCompliance)]
public sealed class MiClientComplianceLookupsController(MiClientComplianceLookupRepository repo) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.MiClientCompliance.View)]
    public async Task<ActionResult<ApiResponse<MiClientComplianceLookupsDto>>> GetLookups(CancellationToken ct)
        => Ok(ApiResponse<MiClientComplianceLookupsDto>.Ok(await repo.GetLookupsAsync(ct)));
}

// =============================================================================
// 1. Office & Branch Controller (/api/v1/mi/compliance/offices)
// =============================================================================
[ApiController]
[Route("api/v1/mi/compliance/offices")]
[RequiresClientModule(ClientModules.MiClientCompliance)]
public sealed class MiOfficesController(MiOfficeRepository repo) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.MiClientCompliance.View)]
    public async Task<ActionResult<ApiResponse<MiListResultDto<MiOfficeDto>>>> GetList(
        [FromQuery] ApprovalStatus? status = null, [FromQuery] string? search = null,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 15, CancellationToken ct = default)
        => Ok(ApiResponse<MiListResultDto<MiOfficeDto>>.Ok(await repo.GetListAsync(status, search, page, pageSize, ct)));

    [HttpPost]
    [HasPermission(Permissions.MiClientCompliance.Create)]
    public async Task<ActionResult<ApiResponse<MiOfficeDto>>> Create([FromBody] UpsertMiOfficeRequest req, CancellationToken ct)
        => StatusCode(StatusCodes.Status201Created, ApiResponse<MiOfficeDto>.Ok(await repo.CreateAsync(req, ct),
            req.SubmitImmediately ? "Office created and submitted." : "Office saved as Draft."));

    [HttpPut("{id:guid}")]
    [HasPermission(Permissions.MiClientCompliance.Edit)]
    public async Task<ActionResult<ApiResponse<MiOfficeDto>>> Update(Guid id, [FromBody] UpsertMiOfficeRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiOfficeDto>.Ok(await repo.UpdateAsync(id, req, ct), "Draft office updated."));

    [HttpDelete("{id:guid}")]
    [HasPermission(Permissions.MiClientCompliance.Delete)]
    public async Task<ActionResult<ApiResponse<bool>>> Delete(Guid id, CancellationToken ct)
        => Ok(ApiResponse<bool>.Ok(await repo.DeleteAsync(id, ct), "Draft office deleted."));

    [HttpPost("{id:guid}/submit")]
    [HasPermission(Permissions.MiClientCompliance.Submit)]
    public async Task<ActionResult<ApiResponse<MiOfficeDto>>> Submit(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiOfficeDto>.Ok(await repo.WorkflowAsync(id, "submit", req?.Remarks, ct), "Office submitted."));

    [HttpPost("{id:guid}/approve")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiOfficeDto>>> Approve(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiOfficeDto>.Ok(await repo.WorkflowAsync(id, "approve", req?.Remarks, ct), "Office approved."));

    [HttpPost("{id:guid}/reject")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiOfficeDto>>> Reject(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiOfficeDto>.Ok(await repo.WorkflowAsync(id, "reject", req.Remarks, ct), "Office rejected."));

    [HttpPost("{id:guid}/void")]
    [HasPermission(Permissions.MiClientCompliance.Void)]
    public async Task<ActionResult<ApiResponse<MiOfficeDto>>> Void(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiOfficeDto>.Ok(await repo.WorkflowAsync(id, "void", req.Remarks, ct), "Office voided."));

    [HttpPost("bulk")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiBulkActionResultDto>>> Bulk([FromBody] MiBulkActionRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiBulkActionResultDto>.Ok(await repo.BulkActionAsync(req, ct)));
}

// =============================================================================
// 2. Employee & Officer Controller (/api/v1/mi/compliance/employees)
// =============================================================================
[ApiController]
[Route("api/v1/mi/compliance/employees")]
[RequiresClientModule(ClientModules.MiClientCompliance)]
public sealed class MiEmployeesController(MiEmployeeRepository repo) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.MiClientCompliance.View)]
    public async Task<ActionResult<ApiResponse<MiListResultDto<MiEmployeeDto>>>> GetList(
        [FromQuery] ApprovalStatus? status = null, [FromQuery] string? search = null,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 15, CancellationToken ct = default)
        => Ok(ApiResponse<MiListResultDto<MiEmployeeDto>>.Ok(await repo.GetListAsync(status, search, page, pageSize, ct)));

    [HttpGet("expiring")]
    [HasPermission(Permissions.MiClientCompliance.View)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<ExpiringEmployeeLicenseDto>>>> GetExpiring(
        [FromQuery] int withinDays = 90, CancellationToken ct = default)
        => Ok(ApiResponse<IReadOnlyList<ExpiringEmployeeLicenseDto>>.Ok(await repo.GetExpiringLicensesAsync(withinDays, ct)));

    [HttpPost]
    [HasPermission(Permissions.MiClientCompliance.Create)]
    public async Task<ActionResult<ApiResponse<MiEmployeeDto>>> Create([FromBody] UpsertMiEmployeeRequest req, CancellationToken ct)
        => StatusCode(StatusCodes.Status201Created, ApiResponse<MiEmployeeDto>.Ok(await repo.CreateAsync(req, ct),
            req.SubmitImmediately ? "Employee created and submitted." : "Employee saved as Draft."));

    [HttpPut("{id:guid}")]
    [HasPermission(Permissions.MiClientCompliance.Edit)]
    public async Task<ActionResult<ApiResponse<MiEmployeeDto>>> Update(Guid id, [FromBody] UpsertMiEmployeeRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiEmployeeDto>.Ok(await repo.UpdateAsync(id, req, ct), "Draft employee updated."));

    [HttpDelete("{id:guid}")]
    [HasPermission(Permissions.MiClientCompliance.Delete)]
    public async Task<ActionResult<ApiResponse<bool>>> Delete(Guid id, CancellationToken ct)
        => Ok(ApiResponse<bool>.Ok(await repo.DeleteAsync(id, ct), "Draft employee deleted."));

    [HttpPost("{id:guid}/submit")]
    [HasPermission(Permissions.MiClientCompliance.Submit)]
    public async Task<ActionResult<ApiResponse<MiEmployeeDto>>> Submit(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiEmployeeDto>.Ok(await repo.WorkflowAsync(id, "submit", req?.Remarks, ct), "Employee submitted."));

    [HttpPost("{id:guid}/approve")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiEmployeeDto>>> Approve(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiEmployeeDto>.Ok(await repo.WorkflowAsync(id, "approve", req?.Remarks, ct), "Employee approved."));

    [HttpPost("{id:guid}/reject")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiEmployeeDto>>> Reject(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiEmployeeDto>.Ok(await repo.WorkflowAsync(id, "reject", req.Remarks, ct), "Employee rejected."));

    [HttpPost("{id:guid}/void")]
    [HasPermission(Permissions.MiClientCompliance.Void)]
    public async Task<ActionResult<ApiResponse<MiEmployeeDto>>> Void(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiEmployeeDto>.Ok(await repo.WorkflowAsync(id, "void", req.Remarks, ct), "Employee voided."));

    [HttpPost("bulk")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiBulkActionResultDto>>> Bulk([FromBody] MiBulkActionRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiBulkActionResultDto>.Ok(await repo.BulkActionAsync(req, ct)));
}

// =============================================================================
// 3. Authorized Signature Controller (/api/v1/mi/compliance/signatures)
// =============================================================================
[ApiController]
[Route("api/v1/mi/compliance/signatures")]
[RequiresClientModule(ClientModules.MiClientCompliance)]
public sealed class MiSignaturesController(MiSignatureRepository repo) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.MiClientCompliance.View)]
    public async Task<ActionResult<ApiResponse<MiListResultDto<MiSignatureDto>>>> GetList(
        [FromQuery] ApprovalStatus? status = null, [FromQuery] string? search = null,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 15, CancellationToken ct = default)
        => Ok(ApiResponse<MiListResultDto<MiSignatureDto>>.Ok(await repo.GetListAsync(status, search, page, pageSize, ct)));

    [HttpPost]
    [HasPermission(Permissions.MiClientCompliance.Create)]
    public async Task<ActionResult<ApiResponse<MiSignatureDto>>> Create([FromBody] UpsertMiSignatureRequest req, CancellationToken ct)
        => StatusCode(StatusCodes.Status201Created, ApiResponse<MiSignatureDto>.Ok(await repo.CreateAsync(req, ct),
            req.SubmitImmediately ? "Signature created and submitted." : "Signature saved as Draft."));

    [HttpPut("{id:guid}")]
    [HasPermission(Permissions.MiClientCompliance.Edit)]
    public async Task<ActionResult<ApiResponse<MiSignatureDto>>> Update(Guid id, [FromBody] UpsertMiSignatureRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiSignatureDto>.Ok(await repo.UpdateAsync(id, req, ct), "Draft signature updated."));

    [HttpDelete("{id:guid}")]
    [HasPermission(Permissions.MiClientCompliance.Delete)]
    public async Task<ActionResult<ApiResponse<bool>>> Delete(Guid id, CancellationToken ct)
        => Ok(ApiResponse<bool>.Ok(await repo.DeleteAsync(id, ct), "Draft signature deleted."));

    [HttpPost("{id:guid}/submit")]
    [HasPermission(Permissions.MiClientCompliance.Submit)]
    public async Task<ActionResult<ApiResponse<MiSignatureDto>>> Submit(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiSignatureDto>.Ok(await repo.WorkflowAsync(id, "submit", req?.Remarks, ct), "Signature submitted."));

    [HttpPost("{id:guid}/approve")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiSignatureDto>>> Approve(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiSignatureDto>.Ok(await repo.WorkflowAsync(id, "approve", req?.Remarks, ct), "Signature approved."));

    [HttpPost("{id:guid}/reject")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiSignatureDto>>> Reject(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiSignatureDto>.Ok(await repo.WorkflowAsync(id, "reject", req.Remarks, ct), "Signature rejected."));

    [HttpPost("{id:guid}/void")]
    [HasPermission(Permissions.MiClientCompliance.Void)]
    public async Task<ActionResult<ApiResponse<MiSignatureDto>>> Void(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiSignatureDto>.Ok(await repo.WorkflowAsync(id, "void", req.Remarks, ct), "Signature voided."));

    [HttpPost("bulk")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiBulkActionResultDto>>> Bulk([FromBody] MiBulkActionRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiBulkActionResultDto>.Ok(await repo.BulkActionAsync(req, ct)));
}

// =============================================================================
// 4. Direct Investor KYC Controller (/api/v1/mi/compliance/fund-clients)
// =============================================================================
[ApiController]
[Route("api/v1/mi/compliance/fund-clients")]
[RequiresClientModule(ClientModules.MiClientCompliance)]
public sealed class MiFundClientsController(MiFundClientMasterRepository repo) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.MiClientCompliance.View)]
    public async Task<ActionResult<ApiResponse<MiListResultDto<MiFundClientMasterDto>>>> GetList(
        [FromQuery] ApprovalStatus? status = null, [FromQuery] int? investorType = null,
        [FromQuery] string? search = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 15, CancellationToken ct = default)
        => Ok(ApiResponse<MiListResultDto<MiFundClientMasterDto>>.Ok(await repo.GetListAsync(status, investorType, search, page, pageSize, ct)));

    [HttpPost]
    [HasPermission(Permissions.MiClientCompliance.Create)]
    public async Task<ActionResult<ApiResponse<MiFundClientMasterDto>>> Create([FromBody] UpsertMiFundClientMasterRequest req, CancellationToken ct)
        => StatusCode(StatusCodes.Status201Created, ApiResponse<MiFundClientMasterDto>.Ok(await repo.CreateAsync(req, ct),
            req.SubmitImmediately ? "Investor created and submitted." : "Investor saved as Draft."));

    [HttpPut("{id:guid}")]
    [HasPermission(Permissions.MiClientCompliance.Edit)]
    public async Task<ActionResult<ApiResponse<MiFundClientMasterDto>>> Update(Guid id, [FromBody] UpsertMiFundClientMasterRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiFundClientMasterDto>.Ok(await repo.UpdateAsync(id, req, ct), "Draft investor updated."));

    [HttpDelete("{id:guid}")]
    [HasPermission(Permissions.MiClientCompliance.Delete)]
    public async Task<ActionResult<ApiResponse<bool>>> Delete(Guid id, CancellationToken ct)
        => Ok(ApiResponse<bool>.Ok(await repo.DeleteAsync(id, ct), "Draft investor deleted."));

    [HttpPost("{id:guid}/submit")]
    [HasPermission(Permissions.MiClientCompliance.Submit)]
    public async Task<ActionResult<ApiResponse<MiFundClientMasterDto>>> Submit(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiFundClientMasterDto>.Ok(await repo.WorkflowAsync(id, "submit", req?.Remarks, ct), "Investor submitted."));

    [HttpPost("{id:guid}/approve")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiFundClientMasterDto>>> Approve(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiFundClientMasterDto>.Ok(await repo.WorkflowAsync(id, "approve", req?.Remarks, ct), "Investor approved."));

    [HttpPost("{id:guid}/reject")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiFundClientMasterDto>>> Reject(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiFundClientMasterDto>.Ok(await repo.WorkflowAsync(id, "reject", req.Remarks, ct), "Investor rejected."));

    [HttpPost("{id:guid}/void")]
    [HasPermission(Permissions.MiClientCompliance.Void)]
    public async Task<ActionResult<ApiResponse<MiFundClientMasterDto>>> Void(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiFundClientMasterDto>.Ok(await repo.WorkflowAsync(id, "void", req.Remarks, ct), "Investor voided."));

    [HttpPost("bulk")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiBulkActionResultDto>>> Bulk([FromBody] MiBulkActionRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiBulkActionResultDto>.Ok(await repo.BulkActionAsync(req, ct)));

    // Child 1: Sub-Accounts / IFUA
    [HttpPost("{id:guid}/accounts")]
    [HasPermission(Permissions.MiClientCompliance.Edit)]
    public async Task<ActionResult<ApiResponse<MiFundClientAccountDto>>> AddAccount(Guid id, [FromBody] UpsertMiFundClientAccountRequest req, CancellationToken ct)
        => StatusCode(StatusCodes.Status201Created, ApiResponse<MiFundClientAccountDto>.Ok(await repo.AddAccountAsync(id, req, ct), "Sub-account added."));

    [HttpDelete("{id:guid}/accounts/{accountId:guid}")]
    [HasPermission(Permissions.MiClientCompliance.Edit)]
    public async Task<ActionResult<ApiResponse<bool>>> DeleteAccount(Guid id, Guid accountId, CancellationToken ct)
        => Ok(ApiResponse<bool>.Ok(await repo.DeleteAccountAsync(id, accountId, ct), "Sub-account removed."));

    // Child 2: Settlement Bank Accounts
    [HttpPost("{id:guid}/banks")]
    [HasPermission(Permissions.MiClientCompliance.Edit)]
    public async Task<ActionResult<ApiResponse<MiFundClientBankDto>>> AddBank(Guid id, [FromBody] UpsertMiFundClientBankRequest req, CancellationToken ct)
        => StatusCode(StatusCodes.Status201Created, ApiResponse<MiFundClientBankDto>.Ok(await repo.AddBankAsync(id, req, ct), "Bank account added."));

    [HttpDelete("{id:guid}/banks/{bankId:guid}")]
    [HasPermission(Permissions.MiClientCompliance.Edit)]
    public async Task<ActionResult<ApiResponse<bool>>> DeleteBank(Guid id, Guid bankId, CancellationToken ct)
        => Ok(ApiResponse<bool>.Ok(await repo.DeleteBankAsync(id, bankId, ct), "Bank account removed."));

    // Child 3: Related Parties (Shareholder, BOD, AuthorizedOfficer, BeneficialOwner, Heir)
    [HttpPost("{id:guid}/parties")]
    [HasPermission(Permissions.MiClientCompliance.Edit)]
    public async Task<ActionResult<ApiResponse<MiFundClientPartyDto>>> AddParty(Guid id, [FromBody] UpsertMiFundClientPartyRequest req, CancellationToken ct)
        => StatusCode(StatusCodes.Status201Created, ApiResponse<MiFundClientPartyDto>.Ok(await repo.AddPartyAsync(id, req, ct), "Related party added."));

    [HttpDelete("{id:guid}/parties/{partyId:guid}")]
    [HasPermission(Permissions.MiClientCompliance.Edit)]
    public async Task<ActionResult<ApiResponse<bool>>> DeleteParty(Guid id, Guid partyId, CancellationToken ct)
        => Ok(ApiResponse<bool>.Ok(await repo.DeletePartyAsync(id, partyId, ct), "Related party removed."));

    // Child 4: Risk Questionnaire Answers & Auto Risk Appetite Mapping
    [HttpPost("{id:guid}/risk-answers")]
    [HasPermission(Permissions.MiClientCompliance.Edit)]
    public async Task<ActionResult<ApiResponse<ClientRiskScoreSummaryDto>>> SaveRiskAnswers(Guid id, [FromBody] SaveClientRiskAnswersRequest req, CancellationToken ct)
        => Ok(ApiResponse<ClientRiskScoreSummaryDto>.Ok(await repo.SaveRiskAnswersAsync(id, req, ct), "Risk questionnaire scored and saved."));
}

// =============================================================================
// 5. APERD Investor KYC Controller (/api/v1/mi/compliance/fund-client-aperds)
// =============================================================================
[ApiController]
[Route("api/v1/mi/compliance/fund-client-aperds")]
[RequiresClientModule(ClientModules.MiClientCompliance)]
public sealed class MiFundClientAperdsController(MiFundClientAperdRepository repo) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.MiClientCompliance.View)]
    public async Task<ActionResult<ApiResponse<MiListResultDto<MiFundClientAperdDto>>>> GetList(
        [FromQuery] ApprovalStatus? status = null, [FromQuery] Guid? agentId = null,
        [FromQuery] string? search = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 15, CancellationToken ct = default)
        => Ok(ApiResponse<MiListResultDto<MiFundClientAperdDto>>.Ok(await repo.GetListAsync(status, agentId, search, page, pageSize, ct)));

    [HttpPost]
    [HasPermission(Permissions.MiClientCompliance.Create)]
    public async Task<ActionResult<ApiResponse<MiFundClientAperdDto>>> Create([FromBody] UpsertMiFundClientAperdRequest req, CancellationToken ct)
        => StatusCode(StatusCodes.Status201Created, ApiResponse<MiFundClientAperdDto>.Ok(await repo.CreateAsync(req, ct),
            req.SubmitImmediately ? "APERD investor created and submitted." : "APERD investor saved as Draft."));

    [HttpPut("{id:guid}")]
    [HasPermission(Permissions.MiClientCompliance.Edit)]
    public async Task<ActionResult<ApiResponse<MiFundClientAperdDto>>> Update(Guid id, [FromBody] UpsertMiFundClientAperdRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiFundClientAperdDto>.Ok(await repo.UpdateAsync(id, req, ct), "Draft APERD investor updated."));

    [HttpDelete("{id:guid}")]
    [HasPermission(Permissions.MiClientCompliance.Delete)]
    public async Task<ActionResult<ApiResponse<bool>>> Delete(Guid id, CancellationToken ct)
        => Ok(ApiResponse<bool>.Ok(await repo.DeleteAsync(id, ct), "Draft APERD investor deleted."));

    [HttpPost("{id:guid}/submit")]
    [HasPermission(Permissions.MiClientCompliance.Submit)]
    public async Task<ActionResult<ApiResponse<MiFundClientAperdDto>>> Submit(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiFundClientAperdDto>.Ok(await repo.WorkflowAsync(id, "submit", req?.Remarks, ct), "APERD investor submitted."));

    [HttpPost("{id:guid}/approve")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiFundClientAperdDto>>> Approve(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiFundClientAperdDto>.Ok(await repo.WorkflowAsync(id, "approve", req?.Remarks, ct), "APERD investor approved."));

    [HttpPost("{id:guid}/reject")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiFundClientAperdDto>>> Reject(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiFundClientAperdDto>.Ok(await repo.WorkflowAsync(id, "reject", req.Remarks, ct), "APERD investor rejected."));

    [HttpPost("{id:guid}/void")]
    [HasPermission(Permissions.MiClientCompliance.Void)]
    public async Task<ActionResult<ApiResponse<MiFundClientAperdDto>>> Void(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiFundClientAperdDto>.Ok(await repo.WorkflowAsync(id, "void", req.Remarks, ct), "APERD investor voided."));

    [HttpPost("bulk")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiBulkActionResultDto>>> Bulk([FromBody] MiBulkActionRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiBulkActionResultDto>.Ok(await repo.BulkActionAsync(req, ct)));

    [HttpPost("{id:guid}/officers")]
    [HasPermission(Permissions.MiClientCompliance.Edit)]
    public async Task<ActionResult<ApiResponse<MiFundClientAperdOfficerDto>>> AddOfficer(Guid id, [FromBody] UpsertMiFundClientAperdOfficerRequest req, CancellationToken ct)
        => StatusCode(StatusCodes.Status201Created, ApiResponse<MiFundClientAperdOfficerDto>.Ok(await repo.AddOfficerAsync(id, req, ct), "Officer added."));

    [HttpDelete("{id:guid}/officers/{officerId:guid}")]
    [HasPermission(Permissions.MiClientCompliance.Edit)]
    public async Task<ActionResult<ApiResponse<bool>>> DeleteOfficer(Guid id, Guid officerId, CancellationToken ct)
        => Ok(ApiResponse<bool>.Ok(await repo.DeleteOfficerAsync(id, officerId, ct), "Officer removed."));

    [HttpPost("{id:guid}/banks")]
    [HasPermission(Permissions.MiClientCompliance.Edit)]
    public async Task<ActionResult<ApiResponse<MiFundClientAperdBankDto>>> AddBank(Guid id, [FromBody] UpsertMiFundClientAperdBankRequest req, CancellationToken ct)
        => StatusCode(StatusCodes.Status201Created, ApiResponse<MiFundClientAperdBankDto>.Ok(await repo.AddBankAsync(id, req, ct), "Bank added."));

    [HttpDelete("{id:guid}/banks/{bankId:guid}")]
    [HasPermission(Permissions.MiClientCompliance.Edit)]
    public async Task<ActionResult<ApiResponse<bool>>> DeleteBank(Guid id, Guid bankId, CancellationToken ct)
        => Ok(ApiResponse<bool>.Ok(await repo.DeleteBankAsync(id, bankId, ct), "Bank removed."));
}

// =============================================================================
// 6. Investor KYC Document Controller (/api/v1/mi/compliance/fund-client-documents)
// =============================================================================
[ApiController]
[Route("api/v1/mi/compliance/fund-client-documents")]
[RequiresClientModule(ClientModules.MiClientCompliance)]
public sealed class MiFundClientDocumentsController(MiFundClientDocumentRepository repo) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.MiClientCompliance.View)]
    public async Task<ActionResult<ApiResponse<MiListResultDto<MiFundClientDocumentDto>>>> GetList(
        [FromQuery] ApprovalStatus? status = null, [FromQuery] Guid? fundClientMasterId = null,
        [FromQuery] string? search = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 15, CancellationToken ct = default)
        => Ok(ApiResponse<MiListResultDto<MiFundClientDocumentDto>>.Ok(await repo.GetListAsync(status, fundClientMasterId, search, page, pageSize, ct)));

    [HttpPost]
    [HasPermission(Permissions.MiClientCompliance.Create)]
    public async Task<ActionResult<ApiResponse<MiFundClientDocumentDto>>> Create([FromBody] UpsertMiFundClientDocumentRequest req, CancellationToken ct)
        => StatusCode(StatusCodes.Status201Created, ApiResponse<MiFundClientDocumentDto>.Ok(await repo.CreateAsync(req, ct),
            req.SubmitImmediately ? "KYC document created and submitted." : "KYC document saved as Draft."));

    [HttpPut("{id:guid}")]
    [HasPermission(Permissions.MiClientCompliance.Edit)]
    public async Task<ActionResult<ApiResponse<MiFundClientDocumentDto>>> Update(Guid id, [FromBody] UpsertMiFundClientDocumentRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiFundClientDocumentDto>.Ok(await repo.UpdateAsync(id, req, ct), "Draft KYC document updated."));

    [HttpPost("{id:guid}/upload")]
    [HasPermission(Permissions.MiClientCompliance.Edit)]
    [RequestSizeLimit(20_000_000)]
    public async Task<ActionResult<ApiResponse<MiFundClientDocumentDto>>> Upload(Guid id, IFormFile file, CancellationToken ct)
    {
        if (file is null || file.Length == 0)
            throw new ValidationException("Please select a non-empty KYC document file.");
        await using var stream = file.OpenReadStream();
        var dto = await repo.AttachFileAsync(id, file.FileName, file.ContentType, stream, ct);
        return Ok(ApiResponse<MiFundClientDocumentDto>.Ok(dto, "Document file uploaded."));
    }

    [HttpGet("{id:guid}/download")]
    [HasPermission(Permissions.MiClientCompliance.View)]
    public async Task<IActionResult> Download(Guid id, CancellationToken ct)
    {
        var (bytes, fileName, contentType) = await repo.DownloadFileAsync(id, ct);
        return File(bytes, contentType, fileName);
    }

    [HttpDelete("{id:guid}")]
    [HasPermission(Permissions.MiClientCompliance.Delete)]
    public async Task<ActionResult<ApiResponse<bool>>> Delete(Guid id, CancellationToken ct)
        => Ok(ApiResponse<bool>.Ok(await repo.DeleteAsync(id, ct), "Draft KYC document deleted."));

    [HttpPost("{id:guid}/submit")]
    [HasPermission(Permissions.MiClientCompliance.Submit)]
    public async Task<ActionResult<ApiResponse<MiFundClientDocumentDto>>> Submit(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiFundClientDocumentDto>.Ok(await repo.WorkflowAsync(id, "submit", req?.Remarks, ct), "KYC document submitted."));

    [HttpPost("{id:guid}/approve")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiFundClientDocumentDto>>> Approve(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiFundClientDocumentDto>.Ok(await repo.WorkflowAsync(id, "approve", req?.Remarks, ct), "KYC document approved."));

    [HttpPost("{id:guid}/reject")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiFundClientDocumentDto>>> Reject(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiFundClientDocumentDto>.Ok(await repo.WorkflowAsync(id, "reject", req.Remarks, ct), "KYC document rejected."));

    [HttpPost("{id:guid}/void")]
    [HasPermission(Permissions.MiClientCompliance.Void)]
    public async Task<ActionResult<ApiResponse<MiFundClientDocumentDto>>> Void(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiFundClientDocumentDto>.Ok(await repo.WorkflowAsync(id, "void", req.Remarks, ct), "KYC document voided."));

    [HttpPost("bulk")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiBulkActionResultDto>>> Bulk([FromBody] MiBulkActionRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiBulkActionResultDto>.Ok(await repo.BulkActionAsync(req, ct)));
}

// =============================================================================
// 7. Risk Profile & Scoring Controller (/api/v1/mi/compliance/risk-scores)
//    3 Sub-Resources: appetite/*, kyc-cdd/*, fund-profiles/*
// =============================================================================
[ApiController]
[Route("api/v1/mi/compliance/risk-scores")]
[RequiresClientModule(ClientModules.MiClientCompliance)]
public sealed class MiRiskScoresController(
    MiRiskProfileScoreRepository appetiteRepo,
    MiKycRiskProfileScoreRepository kycCddRepo,
    MiFundRiskProfileRepository fundRiskRepo) : ControllerBase
{
    // --- Tab 1: Risk Appetite Scores ---
    [HttpGet("appetite")]
    [HasPermission(Permissions.MiClientCompliance.View)]
    public async Task<ActionResult<ApiResponse<MiListResultDto<MiRiskProfileScoreDto>>>> GetAppetiteList(
        [FromQuery] ApprovalStatus? status = null, [FromQuery] int? investorType = null,
        [FromQuery] string? search = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 15, CancellationToken ct = default)
        => Ok(ApiResponse<MiListResultDto<MiRiskProfileScoreDto>>.Ok(await appetiteRepo.GetListAsync(status, investorType, search, page, pageSize, ct)));

    [HttpPost("appetite")]
    [HasPermission(Permissions.MiClientCompliance.Create)]
    public async Task<ActionResult<ApiResponse<MiRiskProfileScoreDto>>> CreateAppetite([FromBody] UpsertMiRiskProfileScoreRequest req, CancellationToken ct)
        => StatusCode(StatusCodes.Status201Created, ApiResponse<MiRiskProfileScoreDto>.Ok(await appetiteRepo.CreateAsync(req, ct)));

    [HttpPut("appetite/{id:guid}")]
    [HasPermission(Permissions.MiClientCompliance.Edit)]
    public async Task<ActionResult<ApiResponse<MiRiskProfileScoreDto>>> UpdateAppetite(Guid id, [FromBody] UpsertMiRiskProfileScoreRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiRiskProfileScoreDto>.Ok(await appetiteRepo.UpdateAsync(id, req, ct)));

    [HttpDelete("appetite/{id:guid}")]
    [HasPermission(Permissions.MiClientCompliance.Delete)]
    public async Task<ActionResult<ApiResponse<bool>>> DeleteAppetite(Guid id, CancellationToken ct)
        => Ok(ApiResponse<bool>.Ok(await appetiteRepo.DeleteAsync(id, ct)));

    [HttpPost("appetite/{id:guid}/submit")]
    [HasPermission(Permissions.MiClientCompliance.Submit)]
    public async Task<ActionResult<ApiResponse<MiRiskProfileScoreDto>>> SubmitAppetite(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiRiskProfileScoreDto>.Ok(await appetiteRepo.WorkflowAsync(id, "submit", req?.Remarks, ct)));

    [HttpPost("appetite/{id:guid}/approve")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiRiskProfileScoreDto>>> ApproveAppetite(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiRiskProfileScoreDto>.Ok(await appetiteRepo.WorkflowAsync(id, "approve", req?.Remarks, ct)));

    [HttpPost("appetite/{id:guid}/reject")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiRiskProfileScoreDto>>> RejectAppetite(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiRiskProfileScoreDto>.Ok(await appetiteRepo.WorkflowAsync(id, "reject", req.Remarks, ct)));

    [HttpPost("appetite/{id:guid}/void")]
    [HasPermission(Permissions.MiClientCompliance.Void)]
    public async Task<ActionResult<ApiResponse<MiRiskProfileScoreDto>>> VoidAppetite(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiRiskProfileScoreDto>.Ok(await appetiteRepo.WorkflowAsync(id, "void", req.Remarks, ct)));

    [HttpPost("appetite/bulk")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiBulkActionResultDto>>> BulkAppetite([FromBody] MiBulkActionRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiBulkActionResultDto>.Ok(await appetiteRepo.BulkActionAsync(req, ct)));

    // --- Tab 2: AML CDD Risk Profile Scores ---
    [HttpGet("kyc-cdd")]
    [HasPermission(Permissions.MiClientCompliance.View)]
    public async Task<ActionResult<ApiResponse<MiListResultDto<MiKycRiskProfileScoreDto>>>> GetKycCddList(
        [FromQuery] ApprovalStatus? status = null, [FromQuery] string? search = null,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 15, CancellationToken ct = default)
        => Ok(ApiResponse<MiListResultDto<MiKycRiskProfileScoreDto>>.Ok(await kycCddRepo.GetListAsync(status, search, page, pageSize, ct)));

    [HttpPost("kyc-cdd")]
    [HasPermission(Permissions.MiClientCompliance.Create)]
    public async Task<ActionResult<ApiResponse<MiKycRiskProfileScoreDto>>> CreateKycCdd([FromBody] UpsertMiKycRiskProfileScoreRequest req, CancellationToken ct)
        => StatusCode(StatusCodes.Status201Created, ApiResponse<MiKycRiskProfileScoreDto>.Ok(await kycCddRepo.CreateAsync(req, ct)));

    [HttpPut("kyc-cdd/{id:guid}")]
    [HasPermission(Permissions.MiClientCompliance.Edit)]
    public async Task<ActionResult<ApiResponse<MiKycRiskProfileScoreDto>>> UpdateKycCdd(Guid id, [FromBody] UpsertMiKycRiskProfileScoreRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiKycRiskProfileScoreDto>.Ok(await kycCddRepo.UpdateAsync(id, req, ct)));

    [HttpDelete("kyc-cdd/{id:guid}")]
    [HasPermission(Permissions.MiClientCompliance.Delete)]
    public async Task<ActionResult<ApiResponse<bool>>> DeleteKycCdd(Guid id, CancellationToken ct)
        => Ok(ApiResponse<bool>.Ok(await kycCddRepo.DeleteAsync(id, ct)));

    [HttpPost("kyc-cdd/{id:guid}/submit")]
    [HasPermission(Permissions.MiClientCompliance.Submit)]
    public async Task<ActionResult<ApiResponse<MiKycRiskProfileScoreDto>>> SubmitKycCdd(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiKycRiskProfileScoreDto>.Ok(await kycCddRepo.WorkflowAsync(id, "submit", req?.Remarks, ct)));

    [HttpPost("kyc-cdd/{id:guid}/approve")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiKycRiskProfileScoreDto>>> ApproveKycCdd(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiKycRiskProfileScoreDto>.Ok(await kycCddRepo.WorkflowAsync(id, "approve", req?.Remarks, ct)));

    [HttpPost("kyc-cdd/{id:guid}/reject")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiKycRiskProfileScoreDto>>> RejectKycCdd(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiKycRiskProfileScoreDto>.Ok(await kycCddRepo.WorkflowAsync(id, "reject", req.Remarks, ct)));

    [HttpPost("kyc-cdd/{id:guid}/void")]
    [HasPermission(Permissions.MiClientCompliance.Void)]
    public async Task<ActionResult<ApiResponse<MiKycRiskProfileScoreDto>>> VoidKycCdd(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiKycRiskProfileScoreDto>.Ok(await kycCddRepo.WorkflowAsync(id, "void", req.Remarks, ct)));

    [HttpPost("kyc-cdd/bulk")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiBulkActionResultDto>>> BulkKycCdd([FromBody] MiBulkActionRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiBulkActionResultDto>.Ok(await kycCddRepo.BulkActionAsync(req, ct)));

    // --- Tab 3: Fund Risk Profiles ---
    [HttpGet("fund-profiles")]
    [HasPermission(Permissions.MiClientCompliance.View)]
    public async Task<ActionResult<ApiResponse<MiListResultDto<MiFundRiskProfileDto>>>> GetFundProfileList(
        [FromQuery] ApprovalStatus? status = null, [FromQuery] string? search = null,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 15, CancellationToken ct = default)
        => Ok(ApiResponse<MiListResultDto<MiFundRiskProfileDto>>.Ok(await fundRiskRepo.GetListAsync(status, search, page, pageSize, ct)));

    [HttpPost("fund-profiles")]
    [HasPermission(Permissions.MiClientCompliance.Create)]
    public async Task<ActionResult<ApiResponse<MiFundRiskProfileDto>>> CreateFundProfile([FromBody] UpsertMiFundRiskProfileRequest req, CancellationToken ct)
        => StatusCode(StatusCodes.Status201Created, ApiResponse<MiFundRiskProfileDto>.Ok(await fundRiskRepo.CreateAsync(req, ct)));

    [HttpPut("fund-profiles/{id:guid}")]
    [HasPermission(Permissions.MiClientCompliance.Edit)]
    public async Task<ActionResult<ApiResponse<MiFundRiskProfileDto>>> UpdateFundProfile(Guid id, [FromBody] UpsertMiFundRiskProfileRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiFundRiskProfileDto>.Ok(await fundRiskRepo.UpdateAsync(id, req, ct)));

    [HttpDelete("fund-profiles/{id:guid}")]
    [HasPermission(Permissions.MiClientCompliance.Delete)]
    public async Task<ActionResult<ApiResponse<bool>>> DeleteFundProfile(Guid id, CancellationToken ct)
        => Ok(ApiResponse<bool>.Ok(await fundRiskRepo.DeleteAsync(id, ct)));

    [HttpPost("fund-profiles/{id:guid}/submit")]
    [HasPermission(Permissions.MiClientCompliance.Submit)]
    public async Task<ActionResult<ApiResponse<MiFundRiskProfileDto>>> SubmitFundProfile(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiFundRiskProfileDto>.Ok(await fundRiskRepo.WorkflowAsync(id, "submit", req?.Remarks, ct)));

    [HttpPost("fund-profiles/{id:guid}/approve")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiFundRiskProfileDto>>> ApproveFundProfile(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiFundRiskProfileDto>.Ok(await fundRiskRepo.WorkflowAsync(id, "approve", req?.Remarks, ct)));

    [HttpPost("fund-profiles/{id:guid}/reject")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiFundRiskProfileDto>>> RejectFundProfile(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiFundRiskProfileDto>.Ok(await fundRiskRepo.WorkflowAsync(id, "reject", req.Remarks, ct)));

    [HttpPost("fund-profiles/{id:guid}/void")]
    [HasPermission(Permissions.MiClientCompliance.Void)]
    public async Task<ActionResult<ApiResponse<MiFundRiskProfileDto>>> VoidFundProfile(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiFundRiskProfileDto>.Ok(await fundRiskRepo.WorkflowAsync(id, "void", req.Remarks, ct)));

    [HttpPost("fund-profiles/bulk")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiBulkActionResultDto>>> BulkFundProfile([FromBody] MiBulkActionRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiBulkActionResultDto>.Ok(await fundRiskRepo.BulkActionAsync(req, ct)));
}

// =============================================================================
// 8. Risk Questionnaire Controller (/api/v1/mi/compliance/risk-questionnaires)
// =============================================================================
[ApiController]
[Route("api/v1/mi/compliance/risk-questionnaires")]
[RequiresClientModule(ClientModules.MiClientCompliance)]
public sealed class MiRiskQuestionnairesController(MiRiskQuestionnaireRepository repo) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.MiClientCompliance.View)]
    public async Task<ActionResult<ApiResponse<MiListResultDto<MiRiskQuestionnaireDto>>>> GetList(
        [FromQuery] ApprovalStatus? status = null, [FromQuery] int? investorType = null,
        [FromQuery] string? search = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 15, CancellationToken ct = default)
        => Ok(ApiResponse<MiListResultDto<MiRiskQuestionnaireDto>>.Ok(await repo.GetListAsync(status, investorType, search, page, pageSize, ct)));

    [HttpGet("active")]
    [HasPermission(Permissions.MiClientCompliance.View)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<MiRiskQuestionnaireDto>>>> GetActive(
        [FromQuery] int investorType = 1, CancellationToken ct = default)
        => Ok(ApiResponse<IReadOnlyList<MiRiskQuestionnaireDto>>.Ok(await repo.GetActiveForInvestorTypeAsync(investorType, ct)));

    [HttpPost]
    [HasPermission(Permissions.MiClientCompliance.Create)]
    public async Task<ActionResult<ApiResponse<MiRiskQuestionnaireDto>>> Create([FromBody] UpsertMiRiskQuestionnaireRequest req, CancellationToken ct)
        => StatusCode(StatusCodes.Status201Created, ApiResponse<MiRiskQuestionnaireDto>.Ok(await repo.CreateAsync(req, ct)));

    [HttpPut("{id:guid}")]
    [HasPermission(Permissions.MiClientCompliance.Edit)]
    public async Task<ActionResult<ApiResponse<MiRiskQuestionnaireDto>>> Update(Guid id, [FromBody] UpsertMiRiskQuestionnaireRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiRiskQuestionnaireDto>.Ok(await repo.UpdateAsync(id, req, ct)));

    [HttpDelete("{id:guid}")]
    [HasPermission(Permissions.MiClientCompliance.Delete)]
    public async Task<ActionResult<ApiResponse<bool>>> Delete(Guid id, CancellationToken ct)
        => Ok(ApiResponse<bool>.Ok(await repo.DeleteAsync(id, ct)));

    [HttpPost("{id:guid}/submit")]
    [HasPermission(Permissions.MiClientCompliance.Submit)]
    public async Task<ActionResult<ApiResponse<MiRiskQuestionnaireDto>>> Submit(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiRiskQuestionnaireDto>.Ok(await repo.WorkflowAsync(id, "submit", req?.Remarks, ct)));

    [HttpPost("{id:guid}/approve")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiRiskQuestionnaireDto>>> Approve(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiRiskQuestionnaireDto>.Ok(await repo.WorkflowAsync(id, "approve", req?.Remarks, ct)));

    [HttpPost("{id:guid}/reject")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiRiskQuestionnaireDto>>> Reject(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiRiskQuestionnaireDto>.Ok(await repo.WorkflowAsync(id, "reject", req.Remarks, ct)));

    [HttpPost("{id:guid}/void")]
    [HasPermission(Permissions.MiClientCompliance.Void)]
    public async Task<ActionResult<ApiResponse<MiRiskQuestionnaireDto>>> Void(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiRiskQuestionnaireDto>.Ok(await repo.WorkflowAsync(id, "void", req.Remarks, ct)));

    [HttpPost("bulk")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiBulkActionResultDto>>> Bulk([FromBody] MiBulkActionRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiBulkActionResultDto>.Ok(await repo.BulkActionAsync(req, ct)));

    [HttpPost("{id:guid}/answers")]
    [HasPermission(Permissions.MiClientCompliance.Edit)]
    public async Task<ActionResult<ApiResponse<MiRiskQuestionnaireAnswerDto>>> AddAnswer(Guid id, [FromBody] UpsertMiRiskQuestionnaireAnswerRequest req, CancellationToken ct)
        => StatusCode(StatusCodes.Status201Created, ApiResponse<MiRiskQuestionnaireAnswerDto>.Ok(await repo.AddAnswerAsync(id, req, ct), "Answer option added."));

    [HttpDelete("{id:guid}/answers/{answerId:guid}")]
    [HasPermission(Permissions.MiClientCompliance.Edit)]
    public async Task<ActionResult<ApiResponse<bool>>> DeleteAnswer(Guid id, Guid answerId, CancellationToken ct)
        => Ok(ApiResponse<bool>.Ok(await repo.DeleteAnswerAsync(id, answerId, ct), "Answer option removed."));
}

// =============================================================================
// 9. AML Watchlist, High-Risk Values & Alert PIC Controller (/api/v1/mi/compliance/aml)
// =============================================================================
[ApiController]
[Route("api/v1/mi/compliance/aml")]
[RequiresClientModule(ClientModules.MiClientCompliance)]
public sealed class MiAmlWatchlistController(
    MiBlackListNameRepository blacklistRepo,
    MiHighRiskValueRepository highRiskRepo,
    MiHighRiskAlertPicRepository alertPicRepo) : ControllerBase
{
    // --- Tab 1: Watchlist (DTTOT / PEP / Sanctions) + Fuzzy Screening Engine ---
    [HttpGet("blacklist")]
    [HasPermission(Permissions.MiClientCompliance.View)]
    public async Task<ActionResult<ApiResponse<MiListResultDto<MiBlackListNameDto>>>> GetBlackList(
        [FromQuery] ApprovalStatus? status = null, [FromQuery] string? watchlistType = null,
        [FromQuery] string? search = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 15, CancellationToken ct = default)
        => Ok(ApiResponse<MiListResultDto<MiBlackListNameDto>>.Ok(await blacklistRepo.GetListAsync(status, watchlistType, search, page, pageSize, ct)));

    [HttpPost("blacklist")]
    [HasPermission(Permissions.MiClientCompliance.Create)]
    public async Task<ActionResult<ApiResponse<MiBlackListNameDto>>> CreateBlackList([FromBody] UpsertMiBlackListNameRequest req, CancellationToken ct)
        => StatusCode(StatusCodes.Status201Created, ApiResponse<MiBlackListNameDto>.Ok(await blacklistRepo.CreateAsync(req, ct)));

    [HttpPut("blacklist/{id:guid}")]
    [HasPermission(Permissions.MiClientCompliance.Edit)]
    public async Task<ActionResult<ApiResponse<MiBlackListNameDto>>> UpdateBlackList(Guid id, [FromBody] UpsertMiBlackListNameRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiBlackListNameDto>.Ok(await blacklistRepo.UpdateAsync(id, req, ct)));

    [HttpDelete("blacklist/{id:guid}")]
    [HasPermission(Permissions.MiClientCompliance.Delete)]
    public async Task<ActionResult<ApiResponse<bool>>> DeleteBlackList(Guid id, CancellationToken ct)
        => Ok(ApiResponse<bool>.Ok(await blacklistRepo.DeleteAsync(id, ct)));

    [HttpPost("blacklist/{id:guid}/submit")]
    [HasPermission(Permissions.MiClientCompliance.Submit)]
    public async Task<ActionResult<ApiResponse<MiBlackListNameDto>>> SubmitBlackList(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiBlackListNameDto>.Ok(await blacklistRepo.WorkflowAsync(id, "submit", req?.Remarks, ct)));

    [HttpPost("blacklist/{id:guid}/approve")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiBlackListNameDto>>> ApproveBlackList(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiBlackListNameDto>.Ok(await blacklistRepo.WorkflowAsync(id, "approve", req?.Remarks, ct)));

    [HttpPost("blacklist/{id:guid}/reject")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiBlackListNameDto>>> RejectBlackList(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiBlackListNameDto>.Ok(await blacklistRepo.WorkflowAsync(id, "reject", req.Remarks, ct)));

    [HttpPost("blacklist/{id:guid}/void")]
    [HasPermission(Permissions.MiClientCompliance.Void)]
    public async Task<ActionResult<ApiResponse<MiBlackListNameDto>>> VoidBlackList(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiBlackListNameDto>.Ok(await blacklistRepo.WorkflowAsync(id, "void", req.Remarks, ct)));

    [HttpPost("blacklist/bulk")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiBulkActionResultDto>>> BulkBlackList([FromBody] MiBulkActionRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiBulkActionResultDto>.Ok(await blacklistRepo.BulkActionAsync(req, ct)));

    [HttpGet("blacklist/template")]
    [HasPermission(Permissions.MiClientCompliance.View)]
    public IActionResult DownloadBlackListTemplate()
        => File(blacklistRepo.GenerateTemplateExcel(),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            "AML_Watchlist_Template.xlsx");

    [HttpPost("blacklist/import")]
    [HasPermission(Permissions.MiClientCompliance.Create)]
    public async Task<ActionResult<ApiResponse<MiSimpleImportResultDto>>> ImportBlackList(
        IFormFile file, [FromQuery] bool submitImmediately = false, CancellationToken ct = default)
    {
        if (file is null || file.Length == 0)
            throw new ValidationException("Please upload a valid .xlsx Excel file.");
        await using var stream = file.OpenReadStream();
        return Ok(ApiResponse<MiSimpleImportResultDto>.Ok(await blacklistRepo.ImportExcelAsync(stream, submitImmediately, ct)));
    }

    [HttpPost("blacklist/run-screening")]
    [HasPermission(Permissions.MiClientCompliance.Manage)]
    public async Task<ActionResult<ApiResponse<AmlScreeningRunSummaryDto>>> RunScreening(
        [FromBody] RunAmlScreeningRequest? req, CancellationToken ct = default)
        => Ok(ApiResponse<AmlScreeningRunSummaryDto>.Ok(await blacklistRepo.RunScreeningAsync(req ?? new RunAmlScreeningRequest(), ct),
            "AML fuzzy watchlist screening and CDD risk rating completed."));

    [HttpGet("blacklist/screening-logs")]
    [HasPermission(Permissions.MiClientCompliance.View)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<MiAmlScreeningLogDto>>>> GetScreeningLogs(
        [FromQuery] int top = 100, CancellationToken ct = default)
        => Ok(ApiResponse<IReadOnlyList<MiAmlScreeningLogDto>>.Ok(await blacklistRepo.GetScreeningLogsAsync(top, ct)));

    // --- Tab 2: High-Risk Parameter Setup ---
    [HttpGet("high-risk-values")]
    [HasPermission(Permissions.MiClientCompliance.View)]
    public async Task<ActionResult<ApiResponse<MiListResultDto<MiHighRiskValueDto>>>> GetHighRiskValues(
        [FromQuery] ApprovalStatus? status = null, [FromQuery] string? category = null,
        [FromQuery] string? search = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 15, CancellationToken ct = default)
        => Ok(ApiResponse<MiListResultDto<MiHighRiskValueDto>>.Ok(await highRiskRepo.GetListAsync(status, category, search, page, pageSize, ct)));

    [HttpPost("high-risk-values")]
    [HasPermission(Permissions.MiClientCompliance.Create)]
    public async Task<ActionResult<ApiResponse<MiHighRiskValueDto>>> CreateHighRiskValue([FromBody] UpsertMiHighRiskValueRequest req, CancellationToken ct)
        => StatusCode(StatusCodes.Status201Created, ApiResponse<MiHighRiskValueDto>.Ok(await highRiskRepo.CreateAsync(req, ct)));

    [HttpPut("high-risk-values/{id:guid}")]
    [HasPermission(Permissions.MiClientCompliance.Edit)]
    public async Task<ActionResult<ApiResponse<MiHighRiskValueDto>>> UpdateHighRiskValue(Guid id, [FromBody] UpsertMiHighRiskValueRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiHighRiskValueDto>.Ok(await highRiskRepo.UpdateAsync(id, req, ct)));

    [HttpDelete("high-risk-values/{id:guid}")]
    [HasPermission(Permissions.MiClientCompliance.Delete)]
    public async Task<ActionResult<ApiResponse<bool>>> DeleteHighRiskValue(Guid id, CancellationToken ct)
        => Ok(ApiResponse<bool>.Ok(await highRiskRepo.DeleteAsync(id, ct)));

    [HttpPost("high-risk-values/{id:guid}/submit")]
    [HasPermission(Permissions.MiClientCompliance.Submit)]
    public async Task<ActionResult<ApiResponse<MiHighRiskValueDto>>> SubmitHighRiskValue(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiHighRiskValueDto>.Ok(await highRiskRepo.WorkflowAsync(id, "submit", req?.Remarks, ct)));

    [HttpPost("high-risk-values/{id:guid}/approve")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiHighRiskValueDto>>> ApproveHighRiskValue(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiHighRiskValueDto>.Ok(await highRiskRepo.WorkflowAsync(id, "approve", req?.Remarks, ct)));

    [HttpPost("high-risk-values/{id:guid}/reject")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiHighRiskValueDto>>> RejectHighRiskValue(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiHighRiskValueDto>.Ok(await highRiskRepo.WorkflowAsync(id, "reject", req.Remarks, ct)));

    [HttpPost("high-risk-values/{id:guid}/void")]
    [HasPermission(Permissions.MiClientCompliance.Void)]
    public async Task<ActionResult<ApiResponse<MiHighRiskValueDto>>> VoidHighRiskValue(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiHighRiskValueDto>.Ok(await highRiskRepo.WorkflowAsync(id, "void", req.Remarks, ct)));

    [HttpPost("high-risk-values/bulk")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiBulkActionResultDto>>> BulkHighRiskValue([FromBody] MiBulkActionRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiBulkActionResultDto>.Ok(await highRiskRepo.BulkActionAsync(req, ct)));

    // --- Tab 3: High-Risk Alert PIC ---
    [HttpGet("alert-pics")]
    [HasPermission(Permissions.MiClientCompliance.View)]
    public async Task<ActionResult<ApiResponse<MiListResultDto<MiHighRiskAlertPicDto>>>> GetAlertPics(
        [FromQuery] ApprovalStatus? status = null, [FromQuery] string? search = null,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 15, CancellationToken ct = default)
        => Ok(ApiResponse<MiListResultDto<MiHighRiskAlertPicDto>>.Ok(await alertPicRepo.GetListAsync(status, search, page, pageSize, ct)));

    [HttpPost("alert-pics")]
    [HasPermission(Permissions.MiClientCompliance.Create)]
    public async Task<ActionResult<ApiResponse<MiHighRiskAlertPicDto>>> CreateAlertPic([FromBody] UpsertMiHighRiskAlertPicRequest req, CancellationToken ct)
        => StatusCode(StatusCodes.Status201Created, ApiResponse<MiHighRiskAlertPicDto>.Ok(await alertPicRepo.CreateAsync(req, ct)));

    [HttpPut("alert-pics/{id:guid}")]
    [HasPermission(Permissions.MiClientCompliance.Edit)]
    public async Task<ActionResult<ApiResponse<MiHighRiskAlertPicDto>>> UpdateAlertPic(Guid id, [FromBody] UpsertMiHighRiskAlertPicRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiHighRiskAlertPicDto>.Ok(await alertPicRepo.UpdateAsync(id, req, ct)));

    [HttpDelete("alert-pics/{id:guid}")]
    [HasPermission(Permissions.MiClientCompliance.Delete)]
    public async Task<ActionResult<ApiResponse<bool>>> DeleteAlertPic(Guid id, CancellationToken ct)
        => Ok(ApiResponse<bool>.Ok(await alertPicRepo.DeleteAsync(id, ct)));

    [HttpPost("alert-pics/{id:guid}/submit")]
    [HasPermission(Permissions.MiClientCompliance.Submit)]
    public async Task<ActionResult<ApiResponse<MiHighRiskAlertPicDto>>> SubmitAlertPic(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiHighRiskAlertPicDto>.Ok(await alertPicRepo.WorkflowAsync(id, "submit", req?.Remarks, ct)));

    [HttpPost("alert-pics/{id:guid}/approve")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiHighRiskAlertPicDto>>> ApproveAlertPic(Guid id, [FromBody] MiRemarksRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiHighRiskAlertPicDto>.Ok(await alertPicRepo.WorkflowAsync(id, "approve", req?.Remarks, ct)));

    [HttpPost("alert-pics/{id:guid}/reject")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiHighRiskAlertPicDto>>> RejectAlertPic(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiHighRiskAlertPicDto>.Ok(await alertPicRepo.WorkflowAsync(id, "reject", req.Remarks, ct)));

    [HttpPost("alert-pics/{id:guid}/void")]
    [HasPermission(Permissions.MiClientCompliance.Void)]
    public async Task<ActionResult<ApiResponse<MiHighRiskAlertPicDto>>> VoidAlertPic(Guid id, [FromBody] MiRemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiHighRiskAlertPicDto>.Ok(await alertPicRepo.WorkflowAsync(id, "void", req.Remarks, ct)));

    [HttpPost("alert-pics/bulk")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<MiBulkActionResultDto>>> BulkAlertPic([FromBody] MiBulkActionRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiBulkActionResultDto>.Ok(await alertPicRepo.BulkActionAsync(req, ct)));
}
