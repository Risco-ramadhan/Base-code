using EnterpriseBase.Application.Common.CQRS;
using EnterpriseBase.Application.Common.Models;
using EnterpriseBase.Application.Features.Hris;
using EnterpriseBase.Domain.Constants;
using EnterpriseBase.Domain.Entities;
using EnterpriseBase.WebAPI.Security;
using Microsoft.AspNetCore.Mvc;

namespace EnterpriseBase.WebAPI.Controllers;

[ApiController]
[Route("api/v1/hris/payroll-setup")]
[RequiresClientModule(ClientModules.HrisPayroll)]
public sealed class HrisPayrollSetupController(IDispatcher dispatcher) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.Hris.PayrollSetupView)]
    public async Task<ActionResult<ApiResponse<PayrollSetupDto>>> GetSetup(
        [FromQuery] Guid? companyId = null,
        CancellationToken ct = default)
        => Ok(ApiResponse<PayrollSetupDto>.Ok(await dispatcher.QueryAsync<GetPayrollSetupQuery, PayrollSetupDto>(new GetPayrollSetupQuery(companyId), ct)));

    [HttpPut("compensation")]
    [HasPermission(Permissions.Hris.PayrollSetupManage)]
    public async Task<ActionResult<ApiResponse<EmployeeCompensationDto>>> UpsertCompensation(
        [FromBody] UpsertEmployeeCompensationCommand cmd,
        CancellationToken ct)
        => Ok(ApiResponse<EmployeeCompensationDto>.Ok(
            await dispatcher.SendAsync<UpsertEmployeeCompensationCommand, EmployeeCompensationDto>(cmd, ct),
            "Employee compensation saved."));

    [HttpPost("periods")]
    [HasPermission(Permissions.Hris.PayrollSetupManage)]
    public async Task<ActionResult<ApiResponse<PayrollPeriodDto>>> CreatePeriod(
        [FromBody] CreatePayrollPeriodCommand cmd,
        CancellationToken ct)
        => StatusCode(201, ApiResponse<PayrollPeriodDto>.Ok(
            await dispatcher.SendAsync<CreatePayrollPeriodCommand, PayrollPeriodDto>(cmd, ct),
            "Payroll period created."));
}

[ApiController]
[Route("api/v1/hris/payroll-runs")]
[RequiresClientModule(ClientModules.HrisPayroll)]
public sealed class HrisPayrollRunsController(IDispatcher dispatcher) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.Hris.PayrollRunsView)]
    public async Task<ActionResult<ApiResponse<PayrollRunListResultDto>>> GetList(
        [FromQuery] Guid? companyId = null,
        [FromQuery] ApprovalStatus? status = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 15,
        CancellationToken ct = default)
        => Ok(ApiResponse<PayrollRunListResultDto>.Ok(await dispatcher.QueryAsync<GetPayrollRunsQuery, PayrollRunListResultDto>(
            new GetPayrollRunsQuery(companyId, status, page, pageSize), ct)));

    [HttpGet("{id:guid}")]
    [HasPermission(Permissions.Hris.PayrollRunsView)]
    public async Task<ActionResult<ApiResponse<PayrollRunDetailDto>>> GetDetail(Guid id, CancellationToken ct)
        => Ok(ApiResponse<PayrollRunDetailDto>.Ok(await dispatcher.QueryAsync<GetPayrollRunDetailQuery, PayrollRunDetailDto>(
            new GetPayrollRunDetailQuery(id), ct)));

    [HttpGet("{id:guid}/export-bank-csv")]
    [HasPermission(Permissions.Hris.PayrollRunsView)]
    public async Task<IActionResult> ExportBankCsv(Guid id, CancellationToken ct)
    {
        var export = await dispatcher.QueryAsync<ExportPayrollBankCsvQuery, PayrollCsvExportDto>(new ExportPayrollBankCsvQuery(id), ct);
        var bytes = System.Text.Encoding.UTF8.GetPreamble().Concat(System.Text.Encoding.UTF8.GetBytes(export.CsvContent)).ToArray();
        return File(bytes, export.ContentType, export.FileName);
    }

    [HttpPost("generate")]
    [HasPermission(Permissions.Hris.PayrollRunsGenerate)]
    public async Task<ActionResult<ApiResponse<PayrollRunDetailDto>>> Generate(
        [FromBody] GeneratePayrollRunCommand cmd,
        CancellationToken ct)
        => StatusCode(201, ApiResponse<PayrollRunDetailDto>.Ok(
            await dispatcher.SendAsync<GeneratePayrollRunCommand, PayrollRunDetailDto>(cmd, ct),
            cmd.SubmitImmediately ? "Payroll run generated and submitted for approval." : "Draft payroll run generated."));

    [HttpDelete("{id:guid}")]
    [HasPermission(Permissions.Hris.PayrollRunsGenerate)]
    public async Task<ActionResult<ApiResponse<bool>>> Delete(Guid id, CancellationToken ct)
        => Ok(ApiResponse<bool>.Ok(await dispatcher.SendAsync<DeletePayrollRunCommand, bool>(new DeletePayrollRunCommand(id), ct), "Draft payroll run deleted."));

    [HttpPost("{id:guid}/submit")]
    [HasPermission(Permissions.Hris.PayrollRunsSubmit)]
    public async Task<ActionResult<ApiResponse<PayrollRunDetailDto>>> Submit(Guid id, [FromBody] RemarksDto? req, CancellationToken ct)
        => Ok(ApiResponse<PayrollRunDetailDto>.Ok(await dispatcher.SendAsync<SubmitPayrollRunCommand, PayrollRunDetailDto>(new SubmitPayrollRunCommand(id, req?.Remarks), ct), "Payroll run submitted for approval."));

    [HttpPost("{id:guid}/approve")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<PayrollRunDetailDto>>> Approve(Guid id, [FromBody] RemarksDto? req, CancellationToken ct)
        => Ok(ApiResponse<PayrollRunDetailDto>.Ok(await dispatcher.SendAsync<ApprovePayrollRunCommand, PayrollRunDetailDto>(new ApprovePayrollRunCommand(id, req?.Remarks), ct), "Payroll run step approved."));

    [HttpPost("{id:guid}/reject")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<PayrollRunDetailDto>>> Reject(Guid id, [FromBody] RemarksDto req, CancellationToken ct)
        => Ok(ApiResponse<PayrollRunDetailDto>.Ok(await dispatcher.SendAsync<RejectPayrollRunCommand, PayrollRunDetailDto>(new RejectPayrollRunCommand(id, req.Remarks ?? string.Empty), ct), "Payroll run rejected (Final)."));

    [HttpPost("{id:guid}/void")]
    [HasPermission(Permissions.Hris.PayrollRunsVoid)]
    public async Task<ActionResult<ApiResponse<PayrollRunDetailDto>>> Void(Guid id, [FromBody] RemarksDto req, CancellationToken ct)
        => Ok(ApiResponse<PayrollRunDetailDto>.Ok(await dispatcher.SendAsync<VoidPayrollRunCommand, PayrollRunDetailDto>(new VoidPayrollRunCommand(id, req.Remarks ?? string.Empty), ct), "Payroll run voided (Final) & ledgers reverted."));

    public sealed record RemarksDto(string? Remarks);
}

[ApiController]
[Route("api/v1/hris/loans")]
[RequiresClientModule(ClientModules.HrisPayroll)]
public sealed class HrisLoansController(IDispatcher dispatcher) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.Hris.LoansView)]
    public async Task<ActionResult<ApiResponse<EmployeeLoanListResultDto>>> GetList(
        [FromQuery] Guid? companyId = null,
        [FromQuery] ApprovalStatus? status = null,
        [FromQuery] string? search = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 15,
        CancellationToken ct = default)
        => Ok(ApiResponse<EmployeeLoanListResultDto>.Ok(await dispatcher.QueryAsync<GetEmployeeLoansQuery, EmployeeLoanListResultDto>(
            new GetEmployeeLoansQuery(companyId, status, search, page, pageSize), ct)));

    [HttpPost]
    [HasPermission(Permissions.Hris.LoansCreate)]
    public async Task<ActionResult<ApiResponse<EmployeeLoanItemDto>>> Create([FromBody] CreateEmployeeLoanCommand cmd, CancellationToken ct)
        => StatusCode(201, ApiResponse<EmployeeLoanItemDto>.Ok(
            await dispatcher.SendAsync<CreateEmployeeLoanCommand, EmployeeLoanItemDto>(cmd, ct),
            cmd.SubmitImmediately ? "Loan request submitted for approval." : "Loan request saved as Draft."));

    [HttpDelete("{id:guid}")]
    [HasPermission(Permissions.Hris.LoansCreate)]
    public async Task<ActionResult<ApiResponse<bool>>> Delete(Guid id, CancellationToken ct)
        => Ok(ApiResponse<bool>.Ok(await dispatcher.SendAsync<DeleteEmployeeLoanCommand, bool>(new DeleteEmployeeLoanCommand(id), ct), "Draft loan deleted."));

    [HttpPost("{id:guid}/submit")]
    [HasPermission(Permissions.Hris.LoansSubmit)]
    public async Task<ActionResult<ApiResponse<EmployeeLoanItemDto>>> Submit(Guid id, [FromBody] RemarksDto? req, CancellationToken ct)
        => Ok(ApiResponse<EmployeeLoanItemDto>.Ok(await dispatcher.SendAsync<SubmitEmployeeLoanCommand, EmployeeLoanItemDto>(new SubmitEmployeeLoanCommand(id, req?.Remarks), ct), "Loan submitted for approval."));

    [HttpPost("{id:guid}/approve")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<EmployeeLoanItemDto>>> Approve(Guid id, [FromBody] RemarksDto? req, CancellationToken ct)
        => Ok(ApiResponse<EmployeeLoanItemDto>.Ok(await dispatcher.SendAsync<ApproveEmployeeLoanCommand, EmployeeLoanItemDto>(new ApproveEmployeeLoanCommand(id, req?.Remarks), ct), "Loan approved."));

    [HttpPost("{id:guid}/reject")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<EmployeeLoanItemDto>>> Reject(Guid id, [FromBody] RemarksDto req, CancellationToken ct)
        => Ok(ApiResponse<EmployeeLoanItemDto>.Ok(await dispatcher.SendAsync<RejectEmployeeLoanCommand, EmployeeLoanItemDto>(new RejectEmployeeLoanCommand(id, req.Remarks ?? string.Empty), ct), "Loan rejected (Final)."));

    [HttpPost("{id:guid}/void")]
    [HasPermission(Permissions.Hris.LoansVoid)]
    public async Task<ActionResult<ApiResponse<EmployeeLoanItemDto>>> Void(Guid id, [FromBody] RemarksDto req, CancellationToken ct)
        => Ok(ApiResponse<EmployeeLoanItemDto>.Ok(await dispatcher.SendAsync<VoidEmployeeLoanCommand, EmployeeLoanItemDto>(new VoidEmployeeLoanCommand(id, req.Remarks ?? string.Empty), ct), "Loan voided (Final)."));

    public sealed record RemarksDto(string? Remarks);
}

[ApiController]
[Route("api/v1/hris/expenses")]
[RequiresClientModule(ClientModules.HrisPayroll)]
public sealed class HrisExpensesController(IDispatcher dispatcher) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.Hris.ExpensesView)]
    public async Task<ActionResult<ApiResponse<ExpenseClaimListResultDto>>> GetList(
        [FromQuery] Guid? companyId = null,
        [FromQuery] ApprovalStatus? status = null,
        [FromQuery] string? search = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 15,
        CancellationToken ct = default)
        => Ok(ApiResponse<ExpenseClaimListResultDto>.Ok(await dispatcher.QueryAsync<GetExpenseClaimsQuery, ExpenseClaimListResultDto>(
            new GetExpenseClaimsQuery(companyId, status, search, page, pageSize), ct)));

    [HttpPost]
    [HasPermission(Permissions.Hris.ExpensesCreate)]
    public async Task<ActionResult<ApiResponse<ExpenseClaimItemDto>>> Create([FromBody] CreateExpenseClaimCommand cmd, CancellationToken ct)
        => StatusCode(201, ApiResponse<ExpenseClaimItemDto>.Ok(
            await dispatcher.SendAsync<CreateExpenseClaimCommand, ExpenseClaimItemDto>(cmd, ct),
            cmd.SubmitImmediately ? "Expense claim submitted for approval." : "Expense claim saved as Draft."));

    [HttpDelete("{id:guid}")]
    [HasPermission(Permissions.Hris.ExpensesCreate)]
    public async Task<ActionResult<ApiResponse<bool>>> Delete(Guid id, CancellationToken ct)
        => Ok(ApiResponse<bool>.Ok(await dispatcher.SendAsync<DeleteExpenseClaimCommand, bool>(new DeleteExpenseClaimCommand(id), ct), "Draft expense claim deleted."));

    [HttpPost("{id:guid}/submit")]
    [HasPermission(Permissions.Hris.ExpensesSubmit)]
    public async Task<ActionResult<ApiResponse<ExpenseClaimItemDto>>> Submit(Guid id, [FromBody] RemarksDto? req, CancellationToken ct)
        => Ok(ApiResponse<ExpenseClaimItemDto>.Ok(await dispatcher.SendAsync<SubmitExpenseClaimCommand, ExpenseClaimItemDto>(new SubmitExpenseClaimCommand(id, req?.Remarks), ct), "Expense claim submitted."));

    [HttpPost("{id:guid}/approve")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<ExpenseClaimItemDto>>> Approve(Guid id, [FromBody] RemarksDto? req, CancellationToken ct)
        => Ok(ApiResponse<ExpenseClaimItemDto>.Ok(await dispatcher.SendAsync<ApproveExpenseClaimCommand, ExpenseClaimItemDto>(new ApproveExpenseClaimCommand(id, req?.Remarks), ct), "Expense claim approved."));

    [HttpPost("{id:guid}/reject")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<ExpenseClaimItemDto>>> Reject(Guid id, [FromBody] RemarksDto req, CancellationToken ct)
        => Ok(ApiResponse<ExpenseClaimItemDto>.Ok(await dispatcher.SendAsync<RejectExpenseClaimCommand, ExpenseClaimItemDto>(new RejectExpenseClaimCommand(id, req.Remarks ?? string.Empty), ct), "Expense claim rejected (Final)."));

    [HttpPost("{id:guid}/void")]
    [HasPermission(Permissions.Hris.ExpensesVoid)]
    public async Task<ActionResult<ApiResponse<ExpenseClaimItemDto>>> Void(Guid id, [FromBody] RemarksDto req, CancellationToken ct)
        => Ok(ApiResponse<ExpenseClaimItemDto>.Ok(await dispatcher.SendAsync<VoidExpenseClaimCommand, ExpenseClaimItemDto>(new VoidExpenseClaimCommand(id, req.Remarks ?? string.Empty), ct), "Expense claim voided (Final)."));

    public sealed record RemarksDto(string? Remarks);
}
