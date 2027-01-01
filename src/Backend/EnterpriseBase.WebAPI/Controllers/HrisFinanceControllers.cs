using System.Text;
using EnterpriseBase.Application.Common.CQRS;
using EnterpriseBase.Application.Common.Models;
using EnterpriseBase.Application.Features.HrisFinance;
using EnterpriseBase.Domain.Constants;
using EnterpriseBase.Domain.Entities;
using EnterpriseBase.WebAPI.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EnterpriseBase.WebAPI.Controllers;

[ApiController]
[Route("api/v1/hris/files")]
[Authorize]
public sealed class HrisFilesController(IDispatcher dispatcher) : ControllerBase
{
    [HttpPost("upload")]
    [RequestSizeLimit(12 * 1024 * 1024)]
    public async Task<ActionResult<ApiResponse<StoredFileDto>>> Upload(
        [FromForm] IFormFile file,
        [FromForm] string entityType = "ReimbursementReceipt",
        [FromForm] Guid? ownerEmployeeId = null,
        CancellationToken ct = default)
    {
        if (file is null || file.Length == 0)
            return BadRequest(ApiResponse<StoredFileDto>.Fail("No file provided."));

        using var ms = new MemoryStream();
        await file.CopyToAsync(ms, ct);
        var result = await dispatcher.SendAsync<UploadFileCommand, StoredFileDto>(
            new UploadFileCommand(entityType, ownerEmployeeId, file.FileName, file.ContentType, ms.ToArray()), ct);
        return StatusCode(StatusCodes.Status201Created, ApiResponse<StoredFileDto>.Ok(result, "File uploaded."));
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Download(Guid id, CancellationToken ct)
    {
        var file = await dispatcher.QueryAsync<DownloadFileQuery, StoredFileDownloadDto>(new DownloadFileQuery(id), ct);
        return File(file.Content, file.ContentType, file.OriginalFileName);
    }
}

[ApiController]
[Route("api/v1/hris/reimbursements")]
[RequiresClientModule(ClientModules.HrisReimbursement)]
public sealed class HrisReimbursementsController(IDispatcher dispatcher) : ControllerBase
{
    [HttpGet("types")]
    [HasPermission(Permissions.HrisReimbursement.View)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<ReimbursementTypeDto>>>> GetTypes(CancellationToken ct)
    {
        var res = await dispatcher.QueryAsync<GetReimbursementTypesQuery, IReadOnlyList<ReimbursementTypeDto>>(new GetReimbursementTypesQuery(), ct);
        return Ok(ApiResponse<IReadOnlyList<ReimbursementTypeDto>>.Ok(res));
    }

    [HttpPost("types")]
    [HasPermission(Permissions.HrisReimbursement.ManagePolicies)]
    public async Task<ActionResult<ApiResponse<ReimbursementTypeDto>>> SaveType([FromBody] SaveReimbursementTypeCommand cmd, CancellationToken ct)
    {
        var res = await dispatcher.SendAsync<SaveReimbursementTypeCommand, ReimbursementTypeDto>(cmd, ct);
        return Ok(ApiResponse<ReimbursementTypeDto>.Ok(res, "Reimbursement type saved."));
    }

    [HttpGet("policies")]
    [HasPermission(Permissions.HrisReimbursement.View)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<ReimbursementPolicyDto>>>> GetPolicies([FromQuery] Guid? typeId = null, CancellationToken ct = default)
    {
        var res = await dispatcher.QueryAsync<GetReimbursementPoliciesQuery, IReadOnlyList<ReimbursementPolicyDto>>(new GetReimbursementPoliciesQuery(typeId), ct);
        return Ok(ApiResponse<IReadOnlyList<ReimbursementPolicyDto>>.Ok(res));
    }

    [HttpPost("policies")]
    [HasPermission(Permissions.HrisReimbursement.ManagePolicies)]
    public async Task<ActionResult<ApiResponse<ReimbursementPolicyDto>>> SavePolicy([FromBody] SaveReimbursementPolicyCommand cmd, CancellationToken ct)
    {
        var res = await dispatcher.SendAsync<SaveReimbursementPolicyCommand, ReimbursementPolicyDto>(cmd, ct);
        return Ok(ApiResponse<ReimbursementPolicyDto>.Ok(res, "Reimbursement policy saved."));
    }

    [HttpGet("quotas")]
    [HasPermission(Permissions.HrisReimbursement.View)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<ReimbursementQuotaDto>>>> GetQuotas([FromQuery] Guid? employeeId = null, CancellationToken ct = default)
    {
        var res = await dispatcher.QueryAsync<GetReimbursementQuotasQuery, IReadOnlyList<ReimbursementQuotaDto>>(new GetReimbursementQuotasQuery(employeeId), ct);
        return Ok(ApiResponse<IReadOnlyList<ReimbursementQuotaDto>>.Ok(res));
    }

    [HttpGet("claims")]
    [HasPermission(Permissions.HrisReimbursement.View)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<ReimbursementClaimDto>>>> GetClaims(
        [FromQuery] ApprovalStatus? status = null, [FromQuery] Guid? employeeId = null, CancellationToken ct = default)
    {
        var res = await dispatcher.QueryAsync<GetReimbursementClaimsQuery, IReadOnlyList<ReimbursementClaimDto>>(new GetReimbursementClaimsQuery(status, employeeId), ct);
        return Ok(ApiResponse<IReadOnlyList<ReimbursementClaimDto>>.Ok(res));
    }

    [HttpGet("claims/{id:guid}")]
    [HasPermission(Permissions.HrisReimbursement.View)]
    public async Task<ActionResult<ApiResponse<ReimbursementClaimDetailDto>>> GetClaimDetail(Guid id, CancellationToken ct)
    {
        var res = await dispatcher.QueryAsync<GetReimbursementClaimDetailQuery, ReimbursementClaimDetailDto>(new GetReimbursementClaimDetailQuery(id), ct);
        return Ok(ApiResponse<ReimbursementClaimDetailDto>.Ok(res));
    }

    [HttpPost("claims")]
    [HasPermission(Permissions.HrisReimbursement.Submit)]
    public async Task<ActionResult<ApiResponse<ReimbursementClaimDetailDto>>> CreateClaim([FromBody] CreateReimbursementClaimCommand cmd, CancellationToken ct)
    {
        var res = await dispatcher.SendAsync<CreateReimbursementClaimCommand, ReimbursementClaimDetailDto>(cmd, ct);
        return StatusCode(StatusCodes.Status201Created, ApiResponse<ReimbursementClaimDetailDto>.Ok(res, "Reimbursement claim created."));
    }

    [HttpPost("claims/{id:guid}/submit")]
    [HasPermission(Permissions.HrisReimbursement.Submit)]
    public async Task<ActionResult<ApiResponse<ReimbursementClaimDetailDto>>> SubmitClaim(Guid id, CancellationToken ct)
    {
        var res = await dispatcher.SendAsync<SubmitReimbursementClaimCommand, ReimbursementClaimDetailDto>(new SubmitReimbursementClaimCommand(id), ct);
        return Ok(ApiResponse<ReimbursementClaimDetailDto>.Ok(res, "Claim submitted."));
    }

    [HttpPost("claims/{id:guid}/act")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<ReimbursementClaimDetailDto>>> ActOnClaim(Guid id, [FromBody] ActClaimRequest req, CancellationToken ct)
    {
        var res = await dispatcher.SendAsync<ActOnReimbursementClaimCommand, ReimbursementClaimDetailDto>(
            new ActOnReimbursementClaimCommand(id, req.Decision, req.Comments, req.ItemApprovals), ct);
        return Ok(ApiResponse<ReimbursementClaimDetailDto>.Ok(res, $"Claim {req.Decision.ToLowerInvariant()}."));
    }

    [HttpPost("claims/{id:guid}/void")]
    [HasPermission(Permissions.HrisReimbursement.Disburse)]
    public async Task<ActionResult<ApiResponse<ReimbursementClaimDetailDto>>> VoidClaim(Guid id, [FromBody] ReasonRequest req, CancellationToken ct)
    {
        var res = await dispatcher.SendAsync<VoidReimbursementClaimCommand, ReimbursementClaimDetailDto>(new VoidReimbursementClaimCommand(id, req.Reason), ct);
        return Ok(ApiResponse<ReimbursementClaimDetailDto>.Ok(res, "Claim voided."));
    }

    [HttpPost("claims/{id:guid}/queue-payroll")]
    [HasPermission(Permissions.HrisReimbursement.Disburse)]
    public async Task<ActionResult<ApiResponse<ReimbursementClaimDto>>> QueueToPayroll(Guid id, [FromBody] QueuePayrollRequest req, CancellationToken ct)
    {
        var res = await dispatcher.SendAsync<QueueClaimToPayrollCommand, ReimbursementClaimDto>(new QueueClaimToPayrollCommand(id, req.PayrollRunId), ct);
        return Ok(ApiResponse<ReimbursementClaimDto>.Ok(res, "Claim queued to payroll run."));
    }

    [HttpPost("claims/mark-paid")]
    [HasPermission(Permissions.HrisReimbursement.Disburse)]
    public async Task<ActionResult<ApiResponse<int>>> MarkPaid([FromBody] MarkClaimsPaidCommand cmd, CancellationToken ct)
    {
        var count = await dispatcher.SendAsync<MarkClaimsPaidCommand, int>(cmd, ct);
        return Ok(ApiResponse<int>.Ok(count, $"Marked {count} claim(s) as Paid."));
    }

    [HttpGet("claims/export-bank-csv")]
    [HasPermission(Permissions.HrisReimbursement.Disburse)]
    public async Task<IActionResult> ExportBankCsv(CancellationToken ct)
    {
        var file = await dispatcher.QueryAsync<ExportReimbursementBankCsvQuery, FinanceCsvExportDto>(new ExportReimbursementBankCsvQuery(), ct);
        return File(Encoding.UTF8.GetBytes(file.Content), file.ContentType, file.FileName);
    }

    public sealed record ActClaimRequest(string Decision, string? Comments, IReadOnlyList<ClaimItemApprovalDto>? ItemApprovals);
    public sealed record QueuePayrollRequest(Guid PayrollRunId);
    public sealed record ReasonRequest(string Reason);
}

[ApiController]
[Route("api/v1/hris/loans")]
[RequiresClientModule(ClientModules.HrisLoans)]
public sealed class HrisLoansController(IDispatcher dispatcher) : ControllerBase
{
    [HttpGet("policies")]
    [HasPermission(Permissions.HrisLoans.View)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<LoanPolicyDto>>>> GetPolicies(CancellationToken ct)
    {
        var res = await dispatcher.QueryAsync<GetLoanPoliciesQuery, IReadOnlyList<LoanPolicyDto>>(new GetLoanPoliciesQuery(), ct);
        return Ok(ApiResponse<IReadOnlyList<LoanPolicyDto>>.Ok(res));
    }

    [HttpPost("policies")]
    [HasPermission(Permissions.HrisLoans.ManagePolicies)]
    public async Task<ActionResult<ApiResponse<LoanPolicyDto>>> SavePolicy([FromBody] SaveLoanPolicyCommand cmd, CancellationToken ct)
    {
        var res = await dispatcher.SendAsync<SaveLoanPolicyCommand, LoanPolicyDto>(cmd, ct);
        return Ok(ApiResponse<LoanPolicyDto>.Ok(res, "Loan policy saved."));
    }

    [HttpPost("simulate")]
    [HasPermission(Permissions.HrisLoans.View)]
    public async Task<ActionResult<ApiResponse<LoanSimulationDto>>> Simulate([FromBody] SimulateLoanQuery query, CancellationToken ct)
    {
        var res = await dispatcher.QueryAsync<SimulateLoanQuery, LoanSimulationDto>(query, ct);
        return Ok(ApiResponse<LoanSimulationDto>.Ok(res));
    }

    [HttpGet("requests")]
    [HasPermission(Permissions.HrisLoans.View)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<EmployeeLoanDto>>>> GetLoans(
        [FromQuery] Guid? employeeId = null, [FromQuery] string? status = null, CancellationToken ct = default)
    {
        var res = await dispatcher.QueryAsync<GetEmployeeLoansQuery, IReadOnlyList<EmployeeLoanDto>>(new GetEmployeeLoansQuery(employeeId, status), ct);
        return Ok(ApiResponse<IReadOnlyList<EmployeeLoanDto>>.Ok(res));
    }

    [HttpGet("requests/{id:guid}")]
    [HasPermission(Permissions.HrisLoans.View)]
    public async Task<ActionResult<ApiResponse<EmployeeLoanDetailDto>>> GetLoanDetail(Guid id, CancellationToken ct)
    {
        var res = await dispatcher.QueryAsync<GetEmployeeLoanDetailQuery, EmployeeLoanDetailDto>(new GetEmployeeLoanDetailQuery(id), ct);
        return Ok(ApiResponse<EmployeeLoanDetailDto>.Ok(res));
    }

    [HttpPost("requests")]
    [HasPermission(Permissions.HrisLoans.Request)]
    public async Task<ActionResult<ApiResponse<EmployeeLoanDetailDto>>> CreateLoan([FromBody] CreateEmployeeLoanCommand cmd, CancellationToken ct)
    {
        var res = await dispatcher.SendAsync<CreateEmployeeLoanCommand, EmployeeLoanDetailDto>(cmd, ct);
        return StatusCode(StatusCodes.Status201Created, ApiResponse<EmployeeLoanDetailDto>.Ok(res, "Loan request created."));
    }

    [HttpPost("requests/{id:guid}/submit")]
    [HasPermission(Permissions.HrisLoans.Request)]
    public async Task<ActionResult<ApiResponse<EmployeeLoanDetailDto>>> SubmitLoan(Guid id, CancellationToken ct)
    {
        var res = await dispatcher.SendAsync<SubmitEmployeeLoanCommand, EmployeeLoanDetailDto>(new SubmitEmployeeLoanCommand(id), ct);
        return Ok(ApiResponse<EmployeeLoanDetailDto>.Ok(res, "Loan request submitted."));
    }

    [HttpPost("requests/{id:guid}/act")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<EmployeeLoanDetailDto>>> ActOnLoan(Guid id, [FromBody] DecisionRequest req, CancellationToken ct)
    {
        var res = await dispatcher.SendAsync<ActOnEmployeeLoanCommand, EmployeeLoanDetailDto>(new ActOnEmployeeLoanCommand(id, req.Decision, req.Comments), ct);
        return Ok(ApiResponse<EmployeeLoanDetailDto>.Ok(res, $"Loan request {req.Decision.ToLowerInvariant()}."));
    }

    [HttpPost("requests/{id:guid}/disburse")]
    [HasPermission(Permissions.HrisLoans.Disburse)]
    public async Task<ActionResult<ApiResponse<EmployeeLoanDetailDto>>> DisburseLoan(Guid id, CancellationToken ct)
    {
        var res = await dispatcher.SendAsync<DisburseEmployeeLoanCommand, EmployeeLoanDetailDto>(new DisburseEmployeeLoanCommand(id), ct);
        return Ok(ApiResponse<EmployeeLoanDetailDto>.Ok(res, "Loan disbursed and auto-linked to payroll deductions."));
    }

    [HttpPost("requests/{id:guid}/skip-installment")]
    [HasPermission(Permissions.HrisLoans.Disburse)]
    public async Task<ActionResult<ApiResponse<EmployeeLoanDetailDto>>> SkipInstallment(Guid id, [FromBody] HrisReimbursementsController.ReasonRequest req, CancellationToken ct)
    {
        var res = await dispatcher.SendAsync<SkipLoanInstallmentCommand, EmployeeLoanDetailDto>(new SkipLoanInstallmentCommand(id, req.Reason), ct);
        return Ok(ApiResponse<EmployeeLoanDetailDto>.Ok(res, "Next installment deferred by 1 month."));
    }

    [HttpPost("requests/{id:guid}/early-settle")]
    [HasPermission(Permissions.HrisLoans.Disburse)]
    public async Task<ActionResult<ApiResponse<EmployeeLoanDetailDto>>> EarlySettle(Guid id, [FromBody] SettleRequest req, CancellationToken ct)
    {
        var res = await dispatcher.SendAsync<EarlySettleLoanCommand, EmployeeLoanDetailDto>(new EarlySettleLoanCommand(id, req.SettlementReference), ct);
        return Ok(ApiResponse<EmployeeLoanDetailDto>.Ok(res, "Loan early settled and marked PaidOff."));
    }

    [HttpPost("requests/{id:guid}/void")]
    [HasPermission(Permissions.HrisLoans.Disburse)]
    public async Task<ActionResult<ApiResponse<EmployeeLoanDetailDto>>> VoidLoan(Guid id, [FromBody] HrisReimbursementsController.ReasonRequest req, CancellationToken ct)
    {
        var res = await dispatcher.SendAsync<VoidEmployeeLoanCommand, EmployeeLoanDetailDto>(new VoidEmployeeLoanCommand(id, req.Reason), ct);
        return Ok(ApiResponse<EmployeeLoanDetailDto>.Ok(res, "Loan voided."));
    }

    public sealed record DecisionRequest(string Decision, string? Comments);
    public sealed record SettleRequest(string SettlementReference);
}
