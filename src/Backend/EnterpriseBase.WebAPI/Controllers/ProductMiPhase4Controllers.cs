using EnterpriseBase.Application.Common.Models;
using EnterpriseBase.Application.Features.ProductMi;
using EnterpriseBase.Domain.Constants;
using EnterpriseBase.Infrastructure.Services;
using EnterpriseBase.WebAPI.Security;
using Microsoft.AspNetCore.Mvc;

namespace EnterpriseBase.WebAPI.Controllers;

// =========================================================================
// 1. EOD Trails Engine, Portfolio Valuations & Close NAV
// =========================================================================
[ApiController]
[Route("api/v1/mi/eod-nav")]
[RequiresClientModule(ClientModules.MiFundAccounting)]
public sealed class MiEodNavController(ProductMiFundAccountingService svc) : ControllerBase
{
    [HttpGet("batches")]
    [HasPermission(Permissions.MiEodNav.View)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<MiEodBatchRunDto>>>> GetBatches(CancellationToken ct)
        => Ok(ApiResponse<IReadOnlyList<MiEodBatchRunDto>>.Ok(await svc.GetEodBatchesAsync(ct)));

    [HttpPost("run")]
    [HasPermission(Permissions.MiEodNav.RunEod)]
    public async Task<ActionResult<ApiResponse<MiEodBatchRunDto>>> RunEod([FromBody] RunEodRequest req, CancellationToken ct)
        => StatusCode(201, ApiResponse<MiEodBatchRunDto>.Ok(await svc.RunEodAsync(req, ct), "EOD batch completed."));

    [HttpPost("batches/{id:guid}/void")]
    [HasPermission(Permissions.MiEodNav.ReviseVoid)]
    public async Task<ActionResult<ApiResponse<MiEodBatchRunDto>>> VoidBatch(Guid id, [FromBody] VoidEodBatchRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiEodBatchRunDto>.Ok(await svc.VoidEodBatchAsync(id, req, ct), "EOD batch voided and journals reversed."));

    [HttpGet("valuations")]
    [HasPermission(Permissions.MiEodNav.View)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<MiPortfolioValuationDto>>>> GetValuations([FromQuery] DateOnly? date, [FromQuery] Guid? fundId, CancellationToken ct)
        => Ok(ApiResponse<IReadOnlyList<MiPortfolioValuationDto>>.Ok(await svc.GetPortfolioValuationsAsync(date, fundId, ct)));

    [HttpGet("close-navs")]
    [HasPermission(Permissions.MiEodNav.View)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<MiCloseNavDto>>>> GetCloseNavs([FromQuery] DateOnly? date, [FromQuery] Guid? fundId, CancellationToken ct)
        => Ok(ApiResponse<IReadOnlyList<MiCloseNavDto>>.Ok(await svc.GetCloseNavsAsync(date, fundId, ct)));

    [HttpPost("close-navs")]
    [HasPermission(Permissions.MiEodNav.RunEod)]
    public async Task<ActionResult<ApiResponse<MiCloseNavDto>>> SaveCloseNav([FromBody] SaveMiCloseNavRequest req, CancellationToken ct)
        => StatusCode(201, ApiResponse<MiCloseNavDto>.Ok(await svc.SaveCloseNavAsync(req, ct), "Close NAV saved."));

    [HttpPost("close-navs/{id:guid}/workflow/{actionName}")]
    [HasPermission(Permissions.MiEodNav.ApproveNav)]
    public async Task<ActionResult<ApiResponse<MiCloseNavDto>>> WorkflowCloseNav(Guid id, string actionName, [FromBody] MiWorkflowActionRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiCloseNavDto>.Ok(await svc.WorkflowCloseNavAsync(id, actionName, req?.Remarks, ct), $"Close NAV workflow '{actionName}' completed."));
}

// =========================================================================
// 2. Fund Journals & Dynamic COA / TB Mapping
// =========================================================================
[ApiController]
[Route("api/v1/mi/journals")]
[RequiresClientModule(ClientModules.MiFundAccounting)]
public sealed class MiJournalsController(ProductMiFundAccountingService svc) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.MiFundJournal.View)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<MiJournalHeaderDto>>>> GetJournals([FromQuery] Guid? fundId, [FromQuery] DateOnly? date, CancellationToken ct)
        => Ok(ApiResponse<IReadOnlyList<MiJournalHeaderDto>>.Ok(await svc.GetJournalsAsync(fundId, date, ct)));

    [HttpPost("{id:guid}/reverse")]
    [HasPermission(Permissions.MiFundJournal.Reverse)]
    public async Task<ActionResult<ApiResponse<MiJournalHeaderDto>>> ReverseJournal(Guid id, [FromBody] ReverseJournalRequest req, CancellationToken ct)
        => StatusCode(201, ApiResponse<MiJournalHeaderDto>.Ok(await svc.ReverseJournalAsync(id, req, ct), "Balanced reversal journal posted."));

    [HttpGet("coa-mappings")]
    [HasPermission(Permissions.MiFundJournal.View)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<MiChartOfAccountMappingDto>>>> GetMappings(CancellationToken ct)
        => Ok(ApiResponse<IReadOnlyList<MiChartOfAccountMappingDto>>.Ok(await svc.GetCoaMappingsAsync(ct)));

    [HttpPost("coa-mappings")]
    [HasPermission(Permissions.MiFundJournal.ManageMapping)]
    public async Task<ActionResult<ApiResponse<MiChartOfAccountMappingDto>>> SaveMapping([FromBody] SaveMiCoaMappingRequest req, CancellationToken ct)
        => StatusCode(201, ApiResponse<MiChartOfAccountMappingDto>.Ok(await svc.SaveCoaMappingAsync(req, ct), "COA mapping saved."));
}

// =========================================================================
// 3. TB Reconcile with Bank Kustodian (Multishare / Non-Multishare) & Locks
// =========================================================================
[ApiController]
[Route("api/v1/mi/tb-reconcile")]
[RequiresClientModule(ClientModules.MiFundAccounting)]
public sealed class MiTbReconcileController(ProductMiFundAccountingService svc) : ControllerBase
{
    [HttpGet("batches")]
    [HasPermission(Permissions.MiTbReconcile.View)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<MiTbReconcileBatchDto>>>> GetBatches(CancellationToken ct)
        => Ok(ApiResponse<IReadOnlyList<MiTbReconcileBatchDto>>.Ok(await svc.GetTbReconcileBatchesAsync(ct)));

    [HttpPost("run")]
    [HasPermission(Permissions.MiTbReconcile.Import)]
    public async Task<ActionResult<ApiResponse<MiTbReconcileBatchDto>>> RunReconcile([FromBody] RunTbReconcileRequest req, CancellationToken ct)
        => StatusCode(201, ApiResponse<MiTbReconcileBatchDto>.Ok(await svc.RunTbReconcileAsync(req, ct), "TB Reconcile processed."));

    [HttpGet("locks")]
    [HasPermission(Permissions.MiTbReconcile.View)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<MiTbReconcileLockDto>>>> GetLocks(CancellationToken ct)
        => Ok(ApiResponse<IReadOnlyList<MiTbReconcileLockDto>>.Ok(await svc.GetTbLocksAsync(ct)));

    [HttpPost("locks")]
    [HasPermission(Permissions.MiTbReconcile.Unlock)]
    public async Task<ActionResult<ApiResponse<MiTbReconcileLockDto>>> ToggleLock([FromBody] ToggleTbLockRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiTbReconcileLockDto>.Ok(await svc.ToggleTbLockAsync(req, ct), req.IsLocked ? "TB period locked." : "TB period unlocked."));
}

// =========================================================================
// 4. Regulatory & Executive Reports
// =========================================================================
[ApiController]
[Route("api/v1/mi/reports")]
[RequiresClientModule(ClientModules.MiFundAccounting)]
public sealed class MiReportsController(ProductMiFundAccountingService svc) : ControllerBase
{
    [HttpGet("risk-profile-monitoring")]
    [HasPermission(Permissions.MiReports.View)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<MiRiskProfileMonitoringRowDto>>>> RiskProfileMonitoring([FromQuery] DateOnly? asOfDate, CancellationToken ct)
        => Ok(ApiResponse<IReadOnlyList<MiRiskProfileMonitoringRowDto>>.Ok(await svc.GetRiskProfileMonitoringReportAsync(asOfDate, ct)));

    [HttpGet("pvr")]
    [HasPermission(Permissions.MiReports.View)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<MiPvrReportRowDto>>>> Pvr([FromQuery] DateOnly? date, [FromQuery] Guid? fundId, CancellationToken ct)
        => Ok(ApiResponse<IReadOnlyList<MiPvrReportRowDto>>.Ok(await svc.GetPvrReportAsync(date, fundId, ct)));

    [HttpGet("trial-balance")]
    [HasPermission(Permissions.MiReports.View)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<MiTrialBalanceRowDto>>>> TrialBalance([FromQuery] DateOnly? asOfDate, [FromQuery] Guid? fundId, CancellationToken ct)
        => Ok(ApiResponse<IReadOnlyList<MiTrialBalanceRowDto>>.Ok(await svc.GetTrialBalanceReportAsync(asOfDate, fundId, ct)));
}
