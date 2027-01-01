using System.Text;
using EnterpriseBase.Application.Common.CQRS;
using EnterpriseBase.Application.Common.Models;
using EnterpriseBase.Application.Features.HrisPayroll;
using EnterpriseBase.Domain.Constants;
using EnterpriseBase.WebAPI.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EnterpriseBase.WebAPI.Controllers;

[ApiController]
[Route("api/v1/hris/payroll")]
[RequiresClientModule(ClientModules.HrisPayroll)]
public sealed class HrisPayrollController(IDispatcher dispatcher) : ControllerBase
{
    // =========================================================================
    // 1. Salary Components & Safe Formula Preview
    // =========================================================================
    [HttpGet("components")]
    [HasPermission(Permissions.HrisPayroll.View)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<SalaryComponentDto>>>> GetComponents(
        [FromQuery] bool includeInactive = true, CancellationToken ct = default)
    {
        var result = await dispatcher.QueryAsync<GetSalaryComponentsQuery, IReadOnlyList<SalaryComponentDto>>(
            new GetSalaryComponentsQuery(includeInactive), ct);
        return Ok(ApiResponse<IReadOnlyList<SalaryComponentDto>>.Ok(result));
    }

    [HttpPost("components")]
    [HasPermission(Permissions.HrisPayroll.ManageComponents)]
    public async Task<ActionResult<ApiResponse<SalaryComponentDto>>> SaveComponent(
        [FromBody] SaveSalaryComponentCommand cmd, CancellationToken ct)
    {
        var result = await dispatcher.SendAsync<SaveSalaryComponentCommand, SalaryComponentDto>(cmd, ct);
        return Ok(ApiResponse<SalaryComponentDto>.Ok(result, cmd.Id.HasValue ? "Component updated." : "Component created."));
    }

    [HttpDelete("components/{id:guid}")]
    [HasPermission(Permissions.HrisPayroll.ManageComponents)]
    public async Task<ActionResult<ApiResponse<bool>>> DeleteComponent(Guid id, CancellationToken ct)
    {
        var result = await dispatcher.SendAsync<DeleteSalaryComponentCommand, bool>(new DeleteSalaryComponentCommand(id), ct);
        return Ok(ApiResponse<bool>.Ok(result, "Component deleted."));
    }

    [HttpPost("components/preview-formula")]
    [HasPermission(Permissions.HrisPayroll.ManageComponents)]
    public async Task<ActionResult<ApiResponse<FormulaPreviewResultDto>>> PreviewFormula(
        [FromBody] PreviewFormulaQuery query, CancellationToken ct)
    {
        var result = await dispatcher.QueryAsync<PreviewFormulaQuery, FormulaPreviewResultDto>(query, ct);
        return Ok(ApiResponse<FormulaPreviewResultDto>.Ok(result));
    }

    // =========================================================================
    // 2. Statutory Rules & PPh 21 / BPJS Simulator
    // =========================================================================
    [HttpGet("statutory-rules")]
    [HasPermission(Permissions.HrisPayroll.View)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<StatutoryRuleVersionDto>>>> GetStatutoryRules(
        [FromQuery] string? category = null, CancellationToken ct = default)
    {
        var result = await dispatcher.QueryAsync<GetStatutoryRulesQuery, IReadOnlyList<StatutoryRuleVersionDto>>(
            new GetStatutoryRulesQuery(category), ct);
        return Ok(ApiResponse<IReadOnlyList<StatutoryRuleVersionDto>>.Ok(result));
    }

    [HttpPost("statutory-rules")]
    [HasPermission(Permissions.HrisPayroll.ManageStatutory)]
    public async Task<ActionResult<ApiResponse<StatutoryRuleVersionDto>>> SaveStatutoryRule(
        [FromBody] SaveStatutoryRuleCommand cmd, CancellationToken ct)
    {
        var result = await dispatcher.SendAsync<SaveStatutoryRuleCommand, StatutoryRuleVersionDto>(cmd, ct);
        return Ok(ApiResponse<StatutoryRuleVersionDto>.Ok(result, "Statutory rule version saved."));
    }

    [HttpPost("statutory-rules/simulate-pph21")]
    [HasPermission(Permissions.HrisPayroll.View)]
    public async Task<ActionResult<ApiResponse<Pph21SimulationResultDto>>> SimulatePph21(
        [FromBody] SimulatePph21Query query, CancellationToken ct)
    {
        var result = await dispatcher.QueryAsync<SimulatePph21Query, Pph21SimulationResultDto>(query, ct);
        return Ok(ApiResponse<Pph21SimulationResultDto>.Ok(result));
    }

    // =========================================================================
    // 3. Employee Compensation (SCD Type-2) & Recurring Adjustments
    // =========================================================================
    [HttpGet("compensations")]
    [HasPermission(Permissions.HrisPayroll.ManageCompensation)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<EmployeeCompensationSummaryDto>>>> GetCompensations(
        [FromQuery] string? search = null, CancellationToken ct = default)
    {
        var result = await dispatcher.QueryAsync<GetEmployeeCompensationsQuery, IReadOnlyList<EmployeeCompensationSummaryDto>>(
            new GetEmployeeCompensationsQuery(search), ct);
        return Ok(ApiResponse<IReadOnlyList<EmployeeCompensationSummaryDto>>.Ok(result));
    }

    [HttpGet("compensations/{employeeId:guid}")]
    [HasPermission(Permissions.HrisPayroll.ManageCompensation)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<EmployeeCompensationDetailDto>>>> GetCompensationHistory(
        Guid employeeId, CancellationToken ct)
    {
        var result = await dispatcher.QueryAsync<GetEmployeeCompensationHistoryQuery, IReadOnlyList<EmployeeCompensationDetailDto>>(
            new GetEmployeeCompensationHistoryQuery(employeeId), ct);
        return Ok(ApiResponse<IReadOnlyList<EmployeeCompensationDetailDto>>.Ok(result));
    }

    [HttpPost("compensations/{employeeId:guid}")]
    [HasPermission(Permissions.HrisPayroll.ManageCompensation)]
    public async Task<ActionResult<ApiResponse<EmployeeCompensationDetailDto>>> SaveCompensation(
        Guid employeeId, [FromBody] SaveCompensationRequest req, CancellationToken ct)
    {
        var result = await dispatcher.SendAsync<SaveEmployeeCompensationCommand, EmployeeCompensationDetailDto>(
            new SaveEmployeeCompensationCommand(
                employeeId, req.EffectiveFrom, req.ChangeReason, req.TaxCalculationMethod,
                req.IsNpwpRegistered, req.JkkRiskGroup, req.ParticipatesBpjsKesehatan,
                req.ParticipatesBpjsJht, req.ParticipatesBpjsJp, req.Currency, req.Notes, req.Lines), ct);
        return StatusCode(StatusCodes.Status201Created, ApiResponse<EmployeeCompensationDetailDto>.Ok(result, "Effective-dated compensation saved."));
    }

    [HttpGet("recurring-adjustments")]
    [HasPermission(Permissions.HrisPayroll.ManageCompensation)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<RecurringAdjustmentDto>>>> GetRecurringAdjustments(
        [FromQuery] Guid? employeeId = null, CancellationToken ct = default)
    {
        var result = await dispatcher.QueryAsync<GetRecurringAdjustmentsQuery, IReadOnlyList<RecurringAdjustmentDto>>(
            new GetRecurringAdjustmentsQuery(employeeId), ct);
        return Ok(ApiResponse<IReadOnlyList<RecurringAdjustmentDto>>.Ok(result));
    }

    [HttpPost("recurring-adjustments")]
    [HasPermission(Permissions.HrisPayroll.ManageCompensation)]
    public async Task<ActionResult<ApiResponse<RecurringAdjustmentDto>>> CreateRecurringAdjustment(
        [FromBody] CreateRecurringAdjustmentCommand cmd, CancellationToken ct)
    {
        var result = await dispatcher.SendAsync<CreateRecurringAdjustmentCommand, RecurringAdjustmentDto>(cmd, ct);
        return StatusCode(StatusCodes.Status201Created, ApiResponse<RecurringAdjustmentDto>.Ok(result, "Recurring adjustment created."));
    }

    [HttpDelete("recurring-adjustments/{id:guid}")]
    [HasPermission(Permissions.HrisPayroll.ManageCompensation)]
    public async Task<ActionResult<ApiResponse<bool>>> DeleteRecurringAdjustment(Guid id, CancellationToken ct)
    {
        var result = await dispatcher.SendAsync<DeleteRecurringAdjustmentCommand, bool>(new DeleteRecurringAdjustmentCommand(id), ct);
        return Ok(ApiResponse<bool>.Ok(result, "Recurring adjustment removed."));
    }

    // =========================================================================
    // 4. Payroll Periods & Runs Lifecycle
    // =========================================================================
    [HttpGet("periods")]
    [HasPermission(Permissions.HrisPayroll.View)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<PayrollPeriodDto>>>> GetPeriods(CancellationToken ct)
    {
        var result = await dispatcher.QueryAsync<GetPayrollPeriodsQuery, IReadOnlyList<PayrollPeriodDto>>(
            new GetPayrollPeriodsQuery(), ct);
        return Ok(ApiResponse<IReadOnlyList<PayrollPeriodDto>>.Ok(result));
    }

    [HttpPost("periods")]
    [HasPermission(Permissions.HrisPayroll.ProcessRun)]
    public async Task<ActionResult<ApiResponse<PayrollPeriodDto>>> SavePeriod(
        [FromBody] SavePayrollPeriodCommand cmd, CancellationToken ct)
    {
        var result = await dispatcher.SendAsync<SavePayrollPeriodCommand, PayrollPeriodDto>(cmd, ct);
        return Ok(ApiResponse<PayrollPeriodDto>.Ok(result, "Payroll period saved."));
    }

    [HttpGet("runs")]
    [HasPermission(Permissions.HrisPayroll.View)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<PayrollRunDto>>>> GetRuns(CancellationToken ct)
    {
        var result = await dispatcher.QueryAsync<GetPayrollRunsQuery, IReadOnlyList<PayrollRunDto>>(
            new GetPayrollRunsQuery(), ct);
        return Ok(ApiResponse<IReadOnlyList<PayrollRunDto>>.Ok(result));
    }

    [HttpGet("runs/{id:guid}")]
    [HasPermission(Permissions.HrisPayroll.View)]
    public async Task<ActionResult<ApiResponse<PayrollRunDetailDto>>> GetRunDetail(Guid id, CancellationToken ct)
    {
        var result = await dispatcher.QueryAsync<GetPayrollRunDetailQuery, PayrollRunDetailDto>(
            new GetPayrollRunDetailQuery(id), ct);
        return Ok(ApiResponse<PayrollRunDetailDto>.Ok(result));
    }

    [HttpPost("runs")]
    [HasPermission(Permissions.HrisPayroll.ProcessRun)]
    public async Task<ActionResult<ApiResponse<PayrollRunDto>>> CreateRun(
        [FromBody] CreatePayrollRunCommand cmd, CancellationToken ct)
    {
        var result = await dispatcher.SendAsync<CreatePayrollRunCommand, PayrollRunDto>(cmd, ct);
        return StatusCode(StatusCodes.Status201Created, ApiResponse<PayrollRunDto>.Ok(result, "Payroll run created."));
    }

    [HttpPost("runs/{id:guid}/calculate")]
    [HasPermission(Permissions.HrisPayroll.ProcessRun)]
    public async Task<ActionResult<ApiResponse<PayrollRunDetailDto>>> CalculateRun(Guid id, CancellationToken ct)
    {
        var result = await dispatcher.SendAsync<CalculatePayrollRunCommand, PayrollRunDetailDto>(
            new CalculatePayrollRunCommand(id), ct);
        return Ok(ApiResponse<PayrollRunDetailDto>.Ok(result, $"Calculated {result.Run.EmployeeCount} employee payslip(s)."));
    }

    [HttpPost("runs/{id:guid}/ad-hoc")]
    [HasPermission(Permissions.HrisPayroll.ProcessRun)]
    public async Task<ActionResult<ApiResponse<AdHocInputDto>>> AddAdHocInput(
        Guid id, [FromBody] AddAdHocRequest req, CancellationToken ct)
    {
        var result = await dispatcher.SendAsync<AddAdHocInputCommand, AdHocInputDto>(
            new AddAdHocInputCommand(id, req.EmployeeId, req.SalaryComponentId, req.Amount, req.Notes), ct);
        return StatusCode(StatusCodes.Status201Created, ApiResponse<AdHocInputDto>.Ok(result, "Ad-hoc adjustment added."));
    }

    [HttpDelete("runs/ad-hoc/{inputId:guid}")]
    [HasPermission(Permissions.HrisPayroll.ProcessRun)]
    public async Task<ActionResult<ApiResponse<bool>>> DeleteAdHocInput(Guid inputId, CancellationToken ct)
    {
        var result = await dispatcher.SendAsync<DeleteAdHocInputCommand, bool>(new DeleteAdHocInputCommand(inputId), ct);
        return Ok(ApiResponse<bool>.Ok(result, "Ad-hoc input removed."));
    }

    [HttpPost("runs/{id:guid}/submit")]
    [HasPermission(Permissions.HrisPayroll.SubmitRun)]
    public async Task<ActionResult<ApiResponse<PayrollRunDto>>> SubmitRun(Guid id, CancellationToken ct)
    {
        var result = await dispatcher.SendAsync<SubmitPayrollRunCommand, PayrollRunDto>(new SubmitPayrollRunCommand(id), ct);
        return Ok(ApiResponse<PayrollRunDto>.Ok(result, "Payroll run submitted for approval."));
    }

    [HttpPost("runs/{id:guid}/act")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<PayrollRunDto>>> ActOnRun(
        Guid id, [FromBody] DecisionRequest req, CancellationToken ct)
    {
        var result = await dispatcher.SendAsync<ActOnPayrollRunCommand, PayrollRunDto>(
            new ActOnPayrollRunCommand(id, req.Decision, req.Comments), ct);
        return Ok(ApiResponse<PayrollRunDto>.Ok(result, $"Payroll run {req.Decision.ToLowerInvariant()}."));
    }

    [HttpPost("runs/{id:guid}/lock")]
    [HasPermission(Permissions.HrisPayroll.LockRun)]
    public async Task<ActionResult<ApiResponse<PayrollRunDto>>> LockRun(Guid id, CancellationToken ct)
    {
        var result = await dispatcher.SendAsync<LockPayrollRunCommand, PayrollRunDto>(new LockPayrollRunCommand(id), ct);
        return Ok(ApiResponse<PayrollRunDto>.Ok(result, "Payroll run locked and marked Paid."));
    }

    [HttpPost("runs/{id:guid}/void")]
    [HasPermission(Permissions.HrisPayroll.VoidRun)]
    public async Task<ActionResult<ApiResponse<PayrollRunDto>>> VoidRun(
        Guid id, [FromBody] VoidRequest req, CancellationToken ct)
    {
        var result = await dispatcher.SendAsync<VoidPayrollRunCommand, PayrollRunDto>(
            new VoidPayrollRunCommand(id, req.Reason), ct);
        return Ok(ApiResponse<PayrollRunDto>.Ok(result, "Payroll run voided and deltas released."));
    }

    // =========================================================================
    // 5. ESS Payslips & Printable HTML
    // =========================================================================
    [HttpGet("my-payslips")]
    [Authorize]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<MyPayslipSummaryDto>>>> GetMyPayslips(CancellationToken ct)
    {
        var result = await dispatcher.QueryAsync<GetMyPayslipsQuery, IReadOnlyList<MyPayslipSummaryDto>>(
            new GetMyPayslipsQuery(), ct);
        return Ok(ApiResponse<IReadOnlyList<MyPayslipSummaryDto>>.Ok(result));
    }

    [HttpGet("runs/{runId:guid}/items/{itemId:guid}")]
    [Authorize]
    public async Task<ActionResult<ApiResponse<PayrollRunItemDto>>> GetPayslipDetail(
        Guid runId, Guid itemId, CancellationToken ct)
    {
        var result = await dispatcher.QueryAsync<GetPayslipDetailQuery, PayrollRunItemDto>(
            new GetPayslipDetailQuery(runId, itemId), ct);
        return Ok(ApiResponse<PayrollRunItemDto>.Ok(result));
    }

    [HttpGet("runs/{runId:guid}/items/{itemId:guid}/payslip-html")]
    [Authorize]
    public async Task<IActionResult> GetPayslipHtml(Guid runId, Guid itemId, CancellationToken ct)
    {
        var html = await dispatcher.QueryAsync<GetPayslipHtmlQuery, string>(
            new GetPayslipHtmlQuery(runId, itemId), ct);
        return Content(html, "text/html; charset=utf-8");
    }

    // =========================================================================
    // 6. Bank Transfer, Coretax & GL CSV Exports
    // =========================================================================
    [HttpGet("bank-templates")]
    [HasPermission(Permissions.HrisPayroll.ExportDisbursement)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<BankExportTemplateDto>>>> GetBankTemplates(CancellationToken ct)
    {
        var result = await dispatcher.QueryAsync<GetBankExportTemplatesQuery, IReadOnlyList<BankExportTemplateDto>>(
            new GetBankExportTemplatesQuery(), ct);
        return Ok(ApiResponse<IReadOnlyList<BankExportTemplateDto>>.Ok(result));
    }

    [HttpGet("runs/{id:guid}/export/bank-csv")]
    [HasPermission(Permissions.HrisPayroll.ExportDisbursement)]
    public async Task<IActionResult> ExportBankCsv(Guid id, [FromQuery] string? templateCode = null, CancellationToken ct = default)
    {
        var file = await dispatcher.QueryAsync<ExportBankCsvQuery, CsvExportFileDto>(
            new ExportBankCsvQuery(id, templateCode), ct);
        return File(Encoding.UTF8.GetBytes(file.Content), file.ContentType, file.FileName);
    }

    [HttpGet("runs/{id:guid}/export/coretax-csv")]
    [HasPermission(Permissions.HrisPayroll.ExportDisbursement)]
    public async Task<IActionResult> ExportCoretaxCsv(Guid id, CancellationToken ct)
    {
        var file = await dispatcher.QueryAsync<ExportCoretaxCsvQuery, CsvExportFileDto>(
            new ExportCoretaxCsvQuery(id), ct);
        return File(Encoding.UTF8.GetBytes(file.Content), file.ContentType, file.FileName);
    }

    [HttpGet("runs/{id:guid}/export/gl-csv")]
    [HasPermission(Permissions.HrisPayroll.ExportDisbursement)]
    public async Task<IActionResult> ExportGlCsv(Guid id, CancellationToken ct)
    {
        var file = await dispatcher.QueryAsync<ExportGlCsvQuery, CsvExportFileDto>(
            new ExportGlCsvQuery(id), ct);
        return File(Encoding.UTF8.GetBytes(file.Content), file.ContentType, file.FileName);
    }

    public sealed record SaveCompensationRequest(
        DateOnly EffectiveFrom,
        string ChangeReason,
        string TaxCalculationMethod,
        bool IsNpwpRegistered,
        int JkkRiskGroup,
        bool ParticipatesBpjsKesehatan,
        bool ParticipatesBpjsJht,
        bool ParticipatesBpjsJp,
        string Currency,
        string? Notes,
        IReadOnlyList<CompensationLineInputDto> Lines);

    public sealed record AddAdHocRequest(Guid EmployeeId, Guid SalaryComponentId, decimal Amount, string? Notes);
    public sealed record DecisionRequest(string Decision, string? Comments);
    public sealed record VoidRequest(string Reason);
}
