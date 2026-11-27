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
// 1. Reference, Banks, Holidays & Counterparts
// =========================================================================
[ApiController]
[Route("api/v1/mi/reference")]
[RequiresClientModule(ClientModules.MiMasterData)]
public sealed class MiReferenceController(ProductMiReferenceService svc) : ControllerBase
{
    [HttpGet("master-values")]
    [HasPermission(Permissions.MiReference.View)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<MiMasterValueDto>>>> GetMasterValues(
        [FromQuery] string? typeCode, [FromQuery] ApprovalStatus? status, [FromQuery] string? search, [FromQuery] bool? onlyActive, CancellationToken ct)
        => Ok(ApiResponse<IReadOnlyList<MiMasterValueDto>>.Ok(await svc.GetMasterValuesAsync(typeCode, status, search, onlyActive, ct)));

    [HttpGet("master-values/types")]
    [HasPermission(Permissions.MiReference.View)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<string>>>> GetMasterValueTypes(CancellationToken ct)
        => Ok(ApiResponse<IReadOnlyList<string>>.Ok(await svc.GetMasterValueTypesAsync(ct)));

    [HttpPost("master-values")]
    [HasPermission(Permissions.MiReference.Manage)]
    public async Task<ActionResult<ApiResponse<MiMasterValueDto>>> CreateMasterValue([FromBody] SaveMiMasterValueRequest req, CancellationToken ct)
        => StatusCode(201, ApiResponse<MiMasterValueDto>.Ok(await svc.SaveMasterValueAsync(null, req, ct), "Master value saved."));

    [HttpPut("master-values/{id:guid}")]
    [HasPermission(Permissions.MiReference.Manage)]
    public async Task<ActionResult<ApiResponse<MiMasterValueDto>>> UpdateMasterValue(Guid id, [FromBody] SaveMiMasterValueRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiMasterValueDto>.Ok(await svc.SaveMasterValueAsync(id, req, ct), "Master value updated."));

    [HttpPost("master-values/{id:guid}/workflow/{actionName}")]
    [HasPermission(Permissions.MiReference.Approve)]
    public async Task<ActionResult<ApiResponse<MiMasterValueDto>>> WorkflowMasterValue(Guid id, string actionName, [FromBody] MiWorkflowActionRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiMasterValueDto>.Ok(await svc.WorkflowMasterValueAsync(id, actionName, req?.Remarks, ct), $"Master value workflow '{actionName}' completed."));

    [HttpGet("currencies")]
    [HasPermission(Permissions.MiReference.View)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<MiCurrencyDto>>>> GetCurrencies([FromQuery] ApprovalStatus? status, [FromQuery] string? search, CancellationToken ct)
        => Ok(ApiResponse<IReadOnlyList<MiCurrencyDto>>.Ok(await svc.GetCurrenciesAsync(status, search, ct)));

    [HttpPost("currencies")]
    [HasPermission(Permissions.MiReference.Manage)]
    public async Task<ActionResult<ApiResponse<MiCurrencyDto>>> CreateCurrency([FromBody] SaveMiCurrencyRequest req, CancellationToken ct)
        => StatusCode(201, ApiResponse<MiCurrencyDto>.Ok(await svc.SaveCurrencyAsync(null, req, ct), "Currency saved."));

    [HttpPut("currencies/{id:guid}")]
    [HasPermission(Permissions.MiReference.Manage)]
    public async Task<ActionResult<ApiResponse<MiCurrencyDto>>> UpdateCurrency(Guid id, [FromBody] SaveMiCurrencyRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiCurrencyDto>.Ok(await svc.SaveCurrencyAsync(id, req, ct), "Currency updated."));

    [HttpPost("currencies/{id:guid}/workflow/{actionName}")]
    [HasPermission(Permissions.MiReference.Approve)]
    public async Task<ActionResult<ApiResponse<MiCurrencyDto>>> WorkflowCurrency(Guid id, string actionName, [FromBody] MiWorkflowActionRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiCurrencyDto>.Ok(await svc.WorkflowCurrencyAsync(id, actionName, req?.Remarks, ct), $"Currency workflow '{actionName}' completed."));

    [HttpGet("currency-rates")]
    [HasPermission(Permissions.MiReference.View)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<MiCurrencyRateDto>>>> GetCurrencyRates([FromQuery] ApprovalStatus? status, [FromQuery] DateOnly? date, CancellationToken ct)
        => Ok(ApiResponse<IReadOnlyList<MiCurrencyRateDto>>.Ok(await svc.GetCurrencyRatesAsync(status, date, ct)));

    [HttpPost("currency-rates")]
    [HasPermission(Permissions.MiReference.Manage)]
    public async Task<ActionResult<ApiResponse<MiCurrencyRateDto>>> CreateCurrencyRate([FromBody] SaveMiCurrencyRateRequest req, CancellationToken ct)
        => StatusCode(201, ApiResponse<MiCurrencyRateDto>.Ok(await svc.SaveCurrencyRateAsync(null, req, ct), "FX rate saved."));

    [HttpPut("currency-rates/{id:guid}")]
    [HasPermission(Permissions.MiReference.Manage)]
    public async Task<ActionResult<ApiResponse<MiCurrencyRateDto>>> UpdateCurrencyRate(Guid id, [FromBody] SaveMiCurrencyRateRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiCurrencyRateDto>.Ok(await svc.SaveCurrencyRateAsync(id, req, ct), "FX rate updated."));

    [HttpPost("currency-rates/{id:guid}/workflow/{actionName}")]
    [HasPermission(Permissions.MiReference.Approve)]
    public async Task<ActionResult<ApiResponse<MiCurrencyRateDto>>> WorkflowCurrencyRate(Guid id, string actionName, [FromBody] MiWorkflowActionRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiCurrencyRateDto>.Ok(await svc.WorkflowCurrencyRateAsync(id, actionName, req?.Remarks, ct), $"FX rate workflow '{actionName}' completed."));

    [HttpGet("holidays")]
    [HasPermission(Permissions.MiReference.View)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<MiMarketHolidayDto>>>> GetHolidays([FromQuery] ApprovalStatus? status, CancellationToken ct)
        => Ok(ApiResponse<IReadOnlyList<MiMarketHolidayDto>>.Ok(await svc.GetMarketHolidaysAsync(status, ct)));

    [HttpPost("holidays")]
    [HasPermission(Permissions.MiReference.Manage)]
    public async Task<ActionResult<ApiResponse<MiMarketHolidayDto>>> CreateHoliday([FromBody] SaveMiMarketHolidayRequest req, CancellationToken ct)
        => StatusCode(201, ApiResponse<MiMarketHolidayDto>.Ok(await svc.SaveMarketHolidayAsync(null, req, ct), "Holiday saved."));

    [HttpPost("holidays/{id:guid}/workflow/{actionName}")]
    [HasPermission(Permissions.MiReference.Approve)]
    public async Task<ActionResult<ApiResponse<MiMarketHolidayDto>>> WorkflowHoliday(Guid id, string actionName, [FromBody] MiWorkflowActionRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiMarketHolidayDto>.Ok(await svc.WorkflowMarketHolidayAsync(id, actionName, req?.Remarks, ct), $"Holiday workflow '{actionName}' completed."));

    [HttpGet("companies")]
    [HasPermission(Permissions.MiReference.View)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<MiCompanyDto>>>> GetCompanies(CancellationToken ct)
        => Ok(ApiResponse<IReadOnlyList<MiCompanyDto>>.Ok(await svc.GetCompaniesAsync(ct)));

    [HttpPost("companies")]
    [HasPermission(Permissions.MiReference.Manage)]
    public async Task<ActionResult<ApiResponse<MiCompanyDto>>> SaveCompany([FromBody] SaveMiCompanyRequest req, CancellationToken ct)
        => StatusCode(201, ApiResponse<MiCompanyDto>.Ok(await svc.SaveCompanyAsync(null, req, ct), "Company saved."));

    [HttpGet("departments")]
    [HasPermission(Permissions.MiReference.View)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<MiDepartmentDto>>>> GetDepartments(CancellationToken ct)
        => Ok(ApiResponse<IReadOnlyList<MiDepartmentDto>>.Ok(await svc.GetDepartmentsAsync(ct)));

    [HttpPost("departments")]
    [HasPermission(Permissions.MiReference.Manage)]
    public async Task<ActionResult<ApiResponse<MiDepartmentDto>>> SaveDepartment([FromBody] SaveMiDepartmentRequest req, CancellationToken ct)
        => StatusCode(201, ApiResponse<MiDepartmentDto>.Ok(await svc.SaveDepartmentAsync(null, req, ct), "Department saved."));

    [HttpGet("banks")]
    [HasPermission(Permissions.MiReference.View)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<MiBankDto>>>> GetBanks([FromQuery] ApprovalStatus? status, [FromQuery] string? search, CancellationToken ct)
        => Ok(ApiResponse<IReadOnlyList<MiBankDto>>.Ok(await svc.GetBanksAsync(status, search, ct)));

    [HttpPost("banks")]
    [HasPermission(Permissions.MiReference.Manage)]
    public async Task<ActionResult<ApiResponse<MiBankDto>>> CreateBank([FromBody] SaveMiBankRequest req, CancellationToken ct)
        => StatusCode(201, ApiResponse<MiBankDto>.Ok(await svc.SaveBankAsync(null, req, ct), "Bank saved."));

    [HttpPut("banks/{id:guid}")]
    [HasPermission(Permissions.MiReference.Manage)]
    public async Task<ActionResult<ApiResponse<MiBankDto>>> UpdateBank(Guid id, [FromBody] SaveMiBankRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiBankDto>.Ok(await svc.SaveBankAsync(id, req, ct), "Bank updated."));

    [HttpPost("banks/{id:guid}/workflow/{actionName}")]
    [HasPermission(Permissions.MiReference.Approve)]
    public async Task<ActionResult<ApiResponse<MiBankDto>>> WorkflowBank(Guid id, string actionName, [FromBody] MiWorkflowActionRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiBankDto>.Ok(await svc.WorkflowBankAsync(id, actionName, req?.Remarks, ct), $"Bank workflow '{actionName}' completed."));

    [HttpGet("bank-branches")]
    [HasPermission(Permissions.MiReference.View)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<MiBankBranchDto>>>> GetBankBranches([FromQuery] Guid? bankId, [FromQuery] ApprovalStatus? status, CancellationToken ct)
        => Ok(ApiResponse<IReadOnlyList<MiBankBranchDto>>.Ok(await svc.GetBankBranchesAsync(bankId, status, ct)));

    [HttpPost("bank-branches")]
    [HasPermission(Permissions.MiReference.Manage)]
    public async Task<ActionResult<ApiResponse<MiBankBranchDto>>> CreateBankBranch([FromBody] SaveMiBankBranchRequest req, CancellationToken ct)
        => StatusCode(201, ApiResponse<MiBankBranchDto>.Ok(await svc.SaveBankBranchAsync(null, req, ct), "Bank branch saved."));

    [HttpPut("bank-branches/{id:guid}")]
    [HasPermission(Permissions.MiReference.Manage)]
    public async Task<ActionResult<ApiResponse<MiBankBranchDto>>> UpdateBankBranch(Guid id, [FromBody] SaveMiBankBranchRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiBankBranchDto>.Ok(await svc.SaveBankBranchAsync(id, req, ct), "Bank branch updated."));

    [HttpPost("bank-branches/{id:guid}/workflow/{actionName}")]
    [HasPermission(Permissions.MiReference.Approve)]
    public async Task<ActionResult<ApiResponse<MiBankBranchDto>>> WorkflowBankBranch(Guid id, string actionName, [FromBody] MiWorkflowActionRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiBankBranchDto>.Ok(await svc.WorkflowBankBranchAsync(id, actionName, req?.Remarks, ct), $"Bank branch workflow '{actionName}' completed."));

    [HttpGet("counterparts")]
    [HasPermission(Permissions.MiReference.View)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<MiCounterpartDto>>>> GetCounterparts([FromQuery] ApprovalStatus? status, CancellationToken ct)
        => Ok(ApiResponse<IReadOnlyList<MiCounterpartDto>>.Ok(await svc.GetCounterpartsAsync(status, ct)));

    [HttpPost("counterparts")]
    [HasPermission(Permissions.MiReference.Manage)]
    public async Task<ActionResult<ApiResponse<MiCounterpartDto>>> CreateCounterpart([FromBody] SaveMiCounterpartRequest req, CancellationToken ct)
        => StatusCode(201, ApiResponse<MiCounterpartDto>.Ok(await svc.SaveCounterpartAsync(null, req, ct), "Counterpart saved."));

    [HttpPut("counterparts/{id:guid}")]
    [HasPermission(Permissions.MiReference.Manage)]
    public async Task<ActionResult<ApiResponse<MiCounterpartDto>>> UpdateCounterpart(Guid id, [FromBody] SaveMiCounterpartRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiCounterpartDto>.Ok(await svc.SaveCounterpartAsync(id, req, ct), "Counterpart updated."));

    [HttpPost("counterparts/{id:guid}/workflow/{actionName}")]
    [HasPermission(Permissions.MiReference.Approve)]
    public async Task<ActionResult<ApiResponse<MiCounterpartDto>>> WorkflowCounterpart(Guid id, string actionName, [FromBody] MiWorkflowActionRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiCounterpartDto>.Ok(await svc.WorkflowCounterpartAsync(id, actionName, req?.Remarks, ct), $"Counterpart workflow '{actionName}' completed."));

    [HttpGet("counterpart-commissions")]
    [HasPermission(Permissions.MiReference.View)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<MiCounterpartCommissionDto>>>> GetCommissions([FromQuery] ApprovalStatus? status, CancellationToken ct)
        => Ok(ApiResponse<IReadOnlyList<MiCounterpartCommissionDto>>.Ok(await svc.GetCounterpartCommissionsAsync(status, ct)));

    [HttpPost("counterpart-commissions")]
    [HasPermission(Permissions.MiReference.Manage)]
    public async Task<ActionResult<ApiResponse<MiCounterpartCommissionDto>>> CreateCommission([FromBody] SaveMiCounterpartCommissionRequest req, CancellationToken ct)
        => StatusCode(201, ApiResponse<MiCounterpartCommissionDto>.Ok(await svc.SaveCounterpartCommissionAsync(null, req, ct), "Commission rule saved."));

    [HttpPut("counterpart-commissions/{id:guid}")]
    [HasPermission(Permissions.MiReference.Manage)]
    public async Task<ActionResult<ApiResponse<MiCounterpartCommissionDto>>> UpdateCommission(Guid id, [FromBody] SaveMiCounterpartCommissionRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiCounterpartCommissionDto>.Ok(await svc.SaveCounterpartCommissionAsync(id, req, ct), "Commission rule updated."));

    [HttpPost("counterpart-commissions/{id:guid}/workflow/{actionName}")]
    [HasPermission(Permissions.MiReference.Approve)]
    public async Task<ActionResult<ApiResponse<MiCounterpartCommissionDto>>> WorkflowCommission(Guid id, string actionName, [FromBody] MiWorkflowActionRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiCounterpartCommissionDto>.Ok(await svc.WorkflowCounterpartCommissionAsync(id, actionName, req?.Remarks, ct), $"Commission workflow '{actionName}' completed."));
}

// =========================================================================
// 2. Instruments, Issuers, Sectors & Market Prices
// =========================================================================
[ApiController]
[Route("api/v1/mi/instruments")]
[RequiresClientModule(ClientModules.MiMasterData)]
public sealed class MiInstrumentsController(ProductMiReferenceService svc) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.MiInstruments.View)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<MiInstrumentDto>>>> GetInstruments(
        [FromQuery] ApprovalStatus? status, [FromQuery] MiInstrumentGroup? group, [FromQuery] MiInstrumentSubType? subType, [FromQuery] string? search, CancellationToken ct)
        => Ok(ApiResponse<IReadOnlyList<MiInstrumentDto>>.Ok(await svc.GetInstrumentsAsync(status, group, subType, search, ct)));

    [HttpPost]
    [HasPermission(Permissions.MiInstruments.Manage)]
    public async Task<ActionResult<ApiResponse<MiInstrumentDto>>> CreateInstrument([FromBody] SaveMiInstrumentRequest req, CancellationToken ct)
        => StatusCode(201, ApiResponse<MiInstrumentDto>.Ok(await svc.SaveInstrumentAsync(null, req, ct), "Instrument saved."));

    [HttpPut("{id:guid}")]
    [HasPermission(Permissions.MiInstruments.Manage)]
    public async Task<ActionResult<ApiResponse<MiInstrumentDto>>> UpdateInstrument(Guid id, [FromBody] SaveMiInstrumentRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiInstrumentDto>.Ok(await svc.SaveInstrumentAsync(id, req, ct), "Instrument updated."));

    [HttpPost("{id:guid}/workflow/{actionName}")]
    [HasPermission(Permissions.MiInstruments.Approve)]
    public async Task<ActionResult<ApiResponse<MiInstrumentDto>>> WorkflowInstrument(Guid id, string actionName, [FromBody] MiWorkflowActionRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiInstrumentDto>.Ok(await svc.WorkflowInstrumentAsync(id, actionName, req?.Remarks, ct), $"Instrument workflow '{actionName}' completed."));

    [HttpGet("holdings")]
    [HasPermission(Permissions.MiInstruments.View)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<MiHoldingDto>>>> GetHoldings(CancellationToken ct)
        => Ok(ApiResponse<IReadOnlyList<MiHoldingDto>>.Ok(await svc.GetHoldingsAsync(ct)));

    [HttpPost("holdings")]
    [HasPermission(Permissions.MiInstruments.Manage)]
    public async Task<ActionResult<ApiResponse<MiHoldingDto>>> SaveHolding([FromBody] SaveMiCodeNameRequest req, CancellationToken ct)
        => StatusCode(201, ApiResponse<MiHoldingDto>.Ok(await svc.SaveHoldingAsync(null, req, ct), "Holding saved."));

    [HttpGet("issuers")]
    [HasPermission(Permissions.MiInstruments.View)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<MiIssuerDto>>>> GetIssuers(CancellationToken ct)
        => Ok(ApiResponse<IReadOnlyList<MiIssuerDto>>.Ok(await svc.GetIssuersAsync(ct)));

    [HttpPost("issuers")]
    [HasPermission(Permissions.MiInstruments.Manage)]
    public async Task<ActionResult<ApiResponse<MiIssuerDto>>> SaveIssuer([FromBody] SaveMiIssuerRequest req, CancellationToken ct)
        => StatusCode(201, ApiResponse<MiIssuerDto>.Ok(await svc.SaveIssuerAsync(null, req, ct), "Issuer saved."));

    [HttpGet("sectors")]
    [HasPermission(Permissions.MiInstruments.View)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<MiSectorDto>>>> GetSectors(CancellationToken ct)
        => Ok(ApiResponse<IReadOnlyList<MiSectorDto>>.Ok(await svc.GetSectorsAsync(ct)));

    [HttpPost("sectors")]
    [HasPermission(Permissions.MiInstruments.Manage)]
    public async Task<ActionResult<ApiResponse<MiSectorDto>>> SaveSector([FromBody] SaveMiCodeNameRequest req, CancellationToken ct)
        => StatusCode(201, ApiResponse<MiSectorDto>.Ok(await svc.SaveSectorAsync(null, req, ct), "Sector saved."));

    [HttpGet("sub-sectors")]
    [HasPermission(Permissions.MiInstruments.View)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<MiSubSectorDto>>>> GetSubSectors(CancellationToken ct)
        => Ok(ApiResponse<IReadOnlyList<MiSubSectorDto>>.Ok(await svc.GetSubSectorsAsync(ct)));

    [HttpPost("sub-sectors")]
    [HasPermission(Permissions.MiInstruments.Manage)]
    public async Task<ActionResult<ApiResponse<MiSubSectorDto>>> SaveSubSector([FromBody] SaveMiSubSectorRequest req, CancellationToken ct)
        => StatusCode(201, ApiResponse<MiSubSectorDto>.Ok(await svc.SaveSubSectorAsync(null, req, ct), "Sub-sector saved."));

    [HttpGet("universes")]
    [HasPermission(Permissions.MiInstruments.View)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<MiInstrumentUniverseDto>>>> GetUniverses(CancellationToken ct)
        => Ok(ApiResponse<IReadOnlyList<MiInstrumentUniverseDto>>.Ok(await svc.GetInstrumentUniversesAsync(ct)));

    [HttpPost("universes")]
    [HasPermission(Permissions.MiInstruments.Manage)]
    public async Task<ActionResult<ApiResponse<MiInstrumentUniverseDto>>> SaveUniverse([FromBody] SaveMiInstrumentUniverseRequest req, CancellationToken ct)
        => StatusCode(201, ApiResponse<MiInstrumentUniverseDto>.Ok(await svc.SaveInstrumentUniverseAsync(null, req, ct), "Universe saved."));

    [HttpGet("syariah")]
    [HasPermission(Permissions.MiInstruments.View)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<MiInstrumentSyariahDto>>>> GetSyariah(CancellationToken ct)
        => Ok(ApiResponse<IReadOnlyList<MiInstrumentSyariahDto>>.Ok(await svc.GetInstrumentSyariahAsync(ct)));

    [HttpPost("syariah")]
    [HasPermission(Permissions.MiInstruments.Manage)]
    public async Task<ActionResult<ApiResponse<MiInstrumentSyariahDto>>> SaveSyariah([FromBody] SaveMiInstrumentSyariahRequest req, CancellationToken ct)
        => StatusCode(201, ApiResponse<MiInstrumentSyariahDto>.Ok(await svc.SaveInstrumentSyariahAsync(null, req, ct), "Syariah entry saved."));

    [HttpGet("benchmarks")]
    [HasPermission(Permissions.MiInstruments.View)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<MiBenchmarkIndexDto>>>> GetBenchmarks(CancellationToken ct)
        => Ok(ApiResponse<IReadOnlyList<MiBenchmarkIndexDto>>.Ok(await svc.GetBenchmarkIndicesAsync(ct)));

    [HttpPost("benchmarks")]
    [HasPermission(Permissions.MiInstruments.Manage)]
    public async Task<ActionResult<ApiResponse<MiBenchmarkIndexDto>>> SaveBenchmark([FromBody] SaveMiBenchmarkIndexRequest req, CancellationToken ct)
        => StatusCode(201, ApiResponse<MiBenchmarkIndexDto>.Ok(await svc.SaveBenchmarkIndexAsync(null, req, ct), "Benchmark saved."));

    [HttpGet("close-prices")]
    [HasPermission(Permissions.MiInstruments.View)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<MiClosePriceDto>>>> GetClosePrices([FromQuery] ApprovalStatus? status, [FromQuery] DateOnly? date, CancellationToken ct)
        => Ok(ApiResponse<IReadOnlyList<MiClosePriceDto>>.Ok(await svc.GetClosePricesAsync(status, date, ct)));

    [HttpPost("close-prices")]
    [HasPermission(Permissions.MiInstruments.Manage)]
    public async Task<ActionResult<ApiResponse<MiClosePriceDto>>> SaveClosePrice([FromBody] SaveMiClosePriceRequest req, CancellationToken ct)
        => StatusCode(201, ApiResponse<MiClosePriceDto>.Ok(await svc.SaveClosePriceAsync(null, req, ct), "Close price saved."));

    [HttpPut("close-prices/{id:guid}")]
    [HasPermission(Permissions.MiInstruments.Manage)]
    public async Task<ActionResult<ApiResponse<MiClosePriceDto>>> UpdateClosePrice(Guid id, [FromBody] SaveMiClosePriceRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiClosePriceDto>.Ok(await svc.SaveClosePriceAsync(id, req, ct), "Close price updated."));

    [HttpPost("close-prices/{id:guid}/workflow/{actionName}")]
    [HasPermission(Permissions.MiInstruments.Approve)]
    public async Task<ActionResult<ApiResponse<MiClosePriceDto>>> WorkflowClosePrice(Guid id, string actionName, [FromBody] MiWorkflowActionRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiClosePriceDto>.Ok(await svc.WorkflowClosePriceAsync(id, actionName, req?.Remarks, ct), $"Close price workflow '{actionName}' completed."));

    [HttpGet("internal-close-prices")]
    [HasPermission(Permissions.MiInstruments.View)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<MiInternalClosePriceDto>>>> GetInternalClosePrices([FromQuery] ApprovalStatus? status, [FromQuery] DateOnly? date, CancellationToken ct)
        => Ok(ApiResponse<IReadOnlyList<MiInternalClosePriceDto>>.Ok(await svc.GetInternalClosePricesAsync(status, date, ct)));

    [HttpPost("internal-close-prices")]
    [HasPermission(Permissions.MiInstruments.Manage)]
    public async Task<ActionResult<ApiResponse<MiInternalClosePriceDto>>> SaveInternalClosePrice([FromBody] SaveMiInternalClosePriceRequest req, CancellationToken ct)
        => StatusCode(201, ApiResponse<MiInternalClosePriceDto>.Ok(await svc.SaveInternalClosePriceAsync(null, req, ct), "Internal close price saved."));

    [HttpPost("internal-close-prices/{id:guid}/workflow/{actionName}")]
    [HasPermission(Permissions.MiInstruments.Approve)]
    public async Task<ActionResult<ApiResponse<MiInternalClosePriceDto>>> WorkflowInternalClosePrice(Guid id, string actionName, [FromBody] MiWorkflowActionRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiInternalClosePriceDto>.Ok(await svc.WorkflowInternalClosePriceAsync(id, actionName, req?.Remarks, ct), $"Internal close price workflow '{actionName}' completed."));

    [HttpGet("aum-market")]
    [HasPermission(Permissions.MiInstruments.View)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<MiAumMarketDto>>>> GetAumMarkets(CancellationToken ct)
        => Ok(ApiResponse<IReadOnlyList<MiAumMarketDto>>.Ok(await svc.GetAumMarketsAsync(ct)));

    [HttpPost("aum-market")]
    [HasPermission(Permissions.MiInstruments.Manage)]
    public async Task<ActionResult<ApiResponse<MiAumMarketDto>>> SaveAumMarket([FromBody] SaveMiAumMarketRequest req, CancellationToken ct)
        => StatusCode(201, ApiResponse<MiAumMarketDto>.Ok(await svc.SaveAumMarketAsync(null, req, ct), "AUM Market saved."));
}

// =========================================================================
// 3. Funds, Cash Refs, Multi-Share Class & Agents
// =========================================================================
[ApiController]
[Route("api/v1/mi/funds")]
[RequiresClientModule(ClientModules.MiMasterData)]
public sealed class MiFundsController(ProductMiFundAndKycService svc) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.MiFunds.View)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<MiFundDto>>>> GetFunds([FromQuery] ApprovalStatus? status, [FromQuery] bool? includeDormant, [FromQuery] string? search, CancellationToken ct)
        => Ok(ApiResponse<IReadOnlyList<MiFundDto>>.Ok(await svc.GetFundsAsync(status, includeDormant, search, ct)));

    [HttpPost]
    [HasPermission(Permissions.MiFunds.Manage)]
    public async Task<ActionResult<ApiResponse<MiFundDto>>> CreateFund([FromBody] SaveMiFundRequest req, CancellationToken ct)
        => StatusCode(201, ApiResponse<MiFundDto>.Ok(await svc.SaveFundAsync(null, req, ct), "Fund saved."));

    [HttpPut("{id:guid}")]
    [HasPermission(Permissions.MiFunds.Manage)]
    public async Task<ActionResult<ApiResponse<MiFundDto>>> UpdateFund(Guid id, [FromBody] SaveMiFundRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiFundDto>.Ok(await svc.SaveFundAsync(id, req, ct), "Fund updated."));

    [HttpPost("{id:guid}/workflow/{actionName}")]
    [HasPermission(Permissions.MiFunds.Approve)]
    public async Task<ActionResult<ApiResponse<MiFundDto>>> WorkflowFund(Guid id, string actionName, [FromBody] MiWorkflowActionRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiFundDto>.Ok(await svc.WorkflowFundAsync(id, actionName, req?.Remarks, ct), $"Fund workflow '{actionName}' completed."));

    [HttpGet("cash-accounts")]
    [HasPermission(Permissions.MiFunds.View)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<MiFundCashAccountDto>>>> GetCashAccounts([FromQuery] Guid? fundId, CancellationToken ct)
        => Ok(ApiResponse<IReadOnlyList<MiFundCashAccountDto>>.Ok(await svc.GetFundCashAccountsAsync(fundId, ct)));

    [HttpPost("cash-accounts")]
    [HasPermission(Permissions.MiFunds.Manage)]
    public async Task<ActionResult<ApiResponse<MiFundCashAccountDto>>> SaveCashAccount([FromBody] SaveMiFundCashAccountRequest req, CancellationToken ct)
        => StatusCode(201, ApiResponse<MiFundCashAccountDto>.Ok(await svc.SaveFundCashAccountAsync(null, req, ct), "Fund cash account saved."));

    [HttpPut("cash-accounts/{id:guid}")]
    [HasPermission(Permissions.MiFunds.Manage)]
    public async Task<ActionResult<ApiResponse<MiFundCashAccountDto>>> UpdateCashAccount(Guid id, [FromBody] SaveMiFundCashAccountRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiFundCashAccountDto>.Ok(await svc.SaveFundCashAccountAsync(id, req, ct), "Fund cash account updated."));

    [HttpPost("cash-accounts/{id:guid}/workflow/{actionName}")]
    [HasPermission(Permissions.MiFunds.Approve)]
    public async Task<ActionResult<ApiResponse<MiFundCashAccountDto>>> WorkflowCashAccount(Guid id, string actionName, [FromBody] MiWorkflowActionRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiFundCashAccountDto>.Ok(await svc.WorkflowFundCashAccountAsync(id, actionName, req?.Remarks, ct), $"Cash account workflow '{actionName}' completed."));

    [HttpGet("multi-share-classes")]
    [HasPermission(Permissions.MiFunds.View)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<MiFundMultiShareClassDto>>>> GetMultiShare(CancellationToken ct)
        => Ok(ApiResponse<IReadOnlyList<MiFundMultiShareClassDto>>.Ok(await svc.GetMultiShareClassesAsync(ct)));

    [HttpPost("multi-share-classes")]
    [HasPermission(Permissions.MiFunds.Manage)]
    public async Task<ActionResult<ApiResponse<MiFundMultiShareClassDto>>> SaveMultiShare([FromBody] SaveMiFundMultiShareClassRequest req, CancellationToken ct)
        => StatusCode(201, ApiResponse<MiFundMultiShareClassDto>.Ok(await svc.SaveMultiShareClassAsync(null, req, ct), "Multi-share class mapping saved."));

    [HttpPost("multi-share-classes/{id:guid}/workflow/{actionName}")]
    [HasPermission(Permissions.MiFunds.Approve)]
    public async Task<ActionResult<ApiResponse<MiFundMultiShareClassDto>>> WorkflowMultiShare(Guid id, string actionName, [FromBody] MiWorkflowActionRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiFundMultiShareClassDto>.Ok(await svc.WorkflowMultiShareClassAsync(id, actionName, req?.Remarks, ct), $"Multi-share workflow '{actionName}' completed."));

    [HttpGet("agents")]
    [HasPermission(Permissions.MiFunds.View)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<MiAgentDto>>>> GetAgents([FromQuery] ApprovalStatus? status, CancellationToken ct)
        => Ok(ApiResponse<IReadOnlyList<MiAgentDto>>.Ok(await svc.GetAgentsAsync(status, ct)));

    [HttpPost("agents")]
    [HasPermission(Permissions.MiFunds.Manage)]
    public async Task<ActionResult<ApiResponse<MiAgentDto>>> CreateAgent([FromBody] SaveMiAgentRequest req, CancellationToken ct)
        => StatusCode(201, ApiResponse<MiAgentDto>.Ok(await svc.SaveAgentAsync(null, req, ct), "Agent saved."));

    [HttpPut("agents/{id:guid}")]
    [HasPermission(Permissions.MiFunds.Manage)]
    public async Task<ActionResult<ApiResponse<MiAgentDto>>> UpdateAgent(Guid id, [FromBody] SaveMiAgentRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiAgentDto>.Ok(await svc.SaveAgentAsync(id, req, ct), "Agent updated."));

    [HttpPost("agents/{id:guid}/workflow/{actionName}")]
    [HasPermission(Permissions.MiFunds.Approve)]
    public async Task<ActionResult<ApiResponse<MiAgentDto>>> WorkflowAgent(Guid id, string actionName, [FromBody] MiWorkflowActionRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiAgentDto>.Ok(await svc.WorkflowAgentAsync(id, actionName, req?.Remarks, ct), $"Agent workflow '{actionName}' completed."));

    [HttpGet("agent-fee-rules")]
    [HasPermission(Permissions.MiFunds.View)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<MiAgentFeeRuleDto>>>> GetAgentFees([FromQuery] Guid? agentId, CancellationToken ct)
        => Ok(ApiResponse<IReadOnlyList<MiAgentFeeRuleDto>>.Ok(await svc.GetAgentFeeRulesAsync(agentId, ct)));

    [HttpPost("agent-fee-rules")]
    [HasPermission(Permissions.MiFunds.Manage)]
    public async Task<ActionResult<ApiResponse<MiAgentFeeRuleDto>>> SaveAgentFee([FromBody] SaveMiAgentFeeRuleRequest req, CancellationToken ct)
        => StatusCode(201, ApiResponse<MiAgentFeeRuleDto>.Ok(await svc.SaveAgentFeeRuleAsync(null, req, ct), "Agent fee rule saved."));
}

// =========================================================================
// 4. Compliance: Blacklist, Watchlist Screening & Risk Matrix
// =========================================================================
[ApiController]
[Route("api/v1/mi/compliance")]
[RequiresClientModule(ClientModules.MiCompliance)]
public sealed class MiComplianceController(ProductMiFundAndKycService svc) : ControllerBase
{
    [HttpGet("blacklist")]
    [HasPermission(Permissions.MiCompliance.View)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<MiBlacklistEntryDto>>>> GetBlacklist(
        [FromQuery] ApprovalStatus? status, [FromQuery] MiWatchlistSource? source, [FromQuery] string? search, CancellationToken ct)
        => Ok(ApiResponse<IReadOnlyList<MiBlacklistEntryDto>>.Ok(await svc.GetBlacklistAsync(status, source, search, ct)));

    [HttpPost("blacklist")]
    [HasPermission(Permissions.MiCompliance.Manage)]
    public async Task<ActionResult<ApiResponse<MiBlacklistEntryDto>>> CreateBlacklist([FromBody] SaveMiBlacklistEntryRequest req, CancellationToken ct)
        => StatusCode(201, ApiResponse<MiBlacklistEntryDto>.Ok(await svc.SaveBlacklistEntryAsync(null, req, ct), "Blacklist entry saved."));

    [HttpPut("blacklist/{id:guid}")]
    [HasPermission(Permissions.MiCompliance.Manage)]
    public async Task<ActionResult<ApiResponse<MiBlacklistEntryDto>>> UpdateBlacklist(Guid id, [FromBody] SaveMiBlacklistEntryRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiBlacklistEntryDto>.Ok(await svc.SaveBlacklistEntryAsync(id, req, ct), "Blacklist entry updated."));

    [HttpPost("blacklist/{id:guid}/workflow/{actionName}")]
    [HasPermission(Permissions.MiCompliance.Approve)]
    public async Task<ActionResult<ApiResponse<MiBlacklistEntryDto>>> WorkflowBlacklist(Guid id, string actionName, [FromBody] MiWorkflowActionRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiBlacklistEntryDto>.Ok(await svc.WorkflowBlacklistEntryAsync(id, actionName, req?.Remarks, ct), $"Blacklist workflow '{actionName}' completed."));

    [HttpPost("blacklist/screen")]
    [HasPermission(Permissions.MiCompliance.View)]
    public async Task<ActionResult<ApiResponse<MiWatchlistScreenResultDto>>> Screen([FromBody] MiWatchlistScreenRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiWatchlistScreenResultDto>.Ok(await svc.ScreenWatchlistAsync(req, ct)));

    [HttpGet("risk-tiers")]
    [HasPermission(Permissions.MiCompliance.View)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<MiRiskAppetiteTierDto>>>> GetRiskTiers(CancellationToken ct)
        => Ok(ApiResponse<IReadOnlyList<MiRiskAppetiteTierDto>>.Ok(await svc.GetRiskTiersAsync(ct)));

    [HttpPost("risk-tiers")]
    [HasPermission(Permissions.MiCompliance.Manage)]
    public async Task<ActionResult<ApiResponse<MiRiskAppetiteTierDto>>> SaveRiskTier([FromBody] SaveMiRiskAppetiteTierRequest req, CancellationToken ct)
        => StatusCode(201, ApiResponse<MiRiskAppetiteTierDto>.Ok(await svc.SaveRiskTierAsync(null, req, ct), "Risk appetite tier saved."));

    [HttpGet("questionnaires")]
    [HasPermission(Permissions.MiCompliance.View)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<MiRiskQuestionnaireDto>>>> GetQuestionnaires(CancellationToken ct)
        => Ok(ApiResponse<IReadOnlyList<MiRiskQuestionnaireDto>>.Ok(await svc.GetRiskQuestionnairesAsync(ct)));

    [HttpPost("questionnaires")]
    [HasPermission(Permissions.MiCompliance.Manage)]
    public async Task<ActionResult<ApiResponse<MiRiskQuestionnaireDto>>> SaveQuestionnaire([FromBody] SaveMiRiskQuestionnaireRequest req, CancellationToken ct)
        => StatusCode(201, ApiResponse<MiRiskQuestionnaireDto>.Ok(await svc.SaveRiskQuestionnaireAsync(null, req, ct), "Risk questionnaire saved."));

    [HttpGet("fund-risk-rules")]
    [HasPermission(Permissions.MiCompliance.View)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<MiFundRiskProfileRuleDto>>>> GetFundRiskRules(CancellationToken ct)
        => Ok(ApiResponse<IReadOnlyList<MiFundRiskProfileRuleDto>>.Ok(await svc.GetFundRiskProfileRulesAsync(ct)));

    [HttpPost("fund-risk-rules")]
    [HasPermission(Permissions.MiCompliance.Manage)]
    public async Task<ActionResult<ApiResponse<MiFundRiskProfileRuleDto>>> SaveFundRiskRule([FromBody] SaveMiFundRiskProfileRuleRequest req, CancellationToken ct)
        => StatusCode(201, ApiResponse<MiFundRiskProfileRuleDto>.Ok(await svc.SaveFundRiskProfileRuleAsync(null, req, ct), "Fund risk profile rule saved."));
}

// =========================================================================
// 5. Fund Clients & KYC (Individual & Institution, Direct & APERD)
// =========================================================================
[ApiController]
[Route("api/v1/mi/clients")]
[RequiresClientModule(ClientModules.MiUnitRegistry)]
public sealed class MiClientsController(ProductMiFundAndKycService svc) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.MiClients.View)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<MiFundClientListItemDto>>>> GetClients(
        [FromQuery] ApprovalStatus? status,
        [FromQuery] MiInvestorType? investorType,
        [FromQuery] MiSalesChannel? salesChannel,
        [FromQuery] MiIfuaStatus? ifuaStatus,
        [FromQuery] string? search,
        [FromQuery] string? viewMode,
        CancellationToken ct)
        => Ok(ApiResponse<IReadOnlyList<MiFundClientListItemDto>>.Ok(await svc.GetClientsAsync(status, investorType, salesChannel, ifuaStatus, search, ct, viewMode)));

    [HttpGet("{id:guid}")]
    [HasPermission(Permissions.MiClients.View)]
    public async Task<ActionResult<ApiResponse<MiFundClientDetailDto>>> GetDetail(Guid id, CancellationToken ct)
        => Ok(ApiResponse<MiFundClientDetailDto>.Ok(await svc.GetClientDetailAsync(id, ct)));

    [HttpPost]
    [HasPermission(Permissions.MiClients.Manage)]
    public async Task<ActionResult<ApiResponse<MiFundClientDetailDto>>> CreateClient([FromBody] SaveMiFundClientRequest req, CancellationToken ct)
        => StatusCode(201, ApiResponse<MiFundClientDetailDto>.Ok(await svc.SaveClientAsync(null, req, ct), "Fund client saved."));

    [HttpPut("{id:guid}")]
    [HasPermission(Permissions.MiClients.Manage)]
    public async Task<ActionResult<ApiResponse<MiFundClientDetailDto>>> UpdateClient(Guid id, [FromBody] SaveMiFundClientRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiFundClientDetailDto>.Ok(await svc.SaveClientAsync(id, req, ct), "Fund client updated."));

    [HttpPost("{id:guid}/workflow/{actionName}")]
    [HasPermission(Permissions.MiClients.Submit)]
    public async Task<ActionResult<ApiResponse<MiFundClientDetailDto>>> WorkflowClient(Guid id, string actionName, [FromBody] MiWorkflowActionRequest? req, CancellationToken ct)
        => Ok(ApiResponse<MiFundClientDetailDto>.Ok(await svc.WorkflowClientAsync(id, actionName, req?.Remarks, ct), $"Client workflow '{actionName}' completed."));

    [HttpPut("{id:guid}/sid-ifua")]
    [HasPermission(Permissions.MiClients.Manage)]
    public async Task<ActionResult<ApiResponse<MiFundClientDetailDto>>> UpdateSidIfua(Guid id, [FromBody] UpdateClientSidIfuaRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiFundClientDetailDto>.Ok(await svc.UpdateClientSidIfuaAsync(id, req, ct), "SID/IFUA updated."));

    [HttpPost("{id:guid}/suspend")]
    [HasPermission(Permissions.MiClients.Void)]
    public async Task<ActionResult<ApiResponse<MiFundClientDetailDto>>> ToggleSuspend(Guid id, [FromBody] ToggleClientSuspendRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiFundClientDetailDto>.Ok(await svc.ToggleClientSuspendAsync(id, req, ct), req.IsSuspended ? "Account suspended." : "Account reactivated."));

    [HttpPost("{id:guid}/risk-assessment")]
    [HasPermission(Permissions.MiClients.AssessRisk)]
    public async Task<ActionResult<ApiResponse<MiFundClientDetailDto>>> AssessRisk(Guid id, [FromBody] SubmitClientRiskAssessmentRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiFundClientDetailDto>.Ok(await svc.SubmitClientRiskAssessmentAsync(id, req, ct), "KYC Risk Appetite computed & synchronized."));

    [HttpPost("{id:guid}/weighted-risk-profile")]
    [HasPermission(Permissions.MiClients.AssessRisk)]
    public async Task<ActionResult<ApiResponse<MiFundClientDetailDto>>> GenerateWeightedRiskProfile(Guid id, [FromBody] GenerateWeightedRiskProfileRequest req, CancellationToken ct)
        => Ok(ApiResponse<MiFundClientDetailDto>.Ok(await svc.GenerateWeightedRiskProfileAsync(id, req, ct), "Weighted KYC Risk Profile generated & synchronized."));

    [HttpGet("export-sinvest")]
    [HasPermission(Permissions.MiClients.View)]
    public async Task<ActionResult<ApiResponse<MiTextExportFileDto>>> ExportSinvest(
        [FromQuery] string exportType,
        [FromQuery] MiInvestorType investorType,
        [FromQuery] DateOnly dateFrom,
        [FromQuery] DateOnly dateTo,
        CancellationToken ct)
        => Ok(ApiResponse<MiTextExportFileDto>.Ok(await svc.ExportSinvestClientsAsync(exportType, investorType, dateFrom, dateTo, ct), "S-INVEST PTP export generated."));

    [HttpPost("import-sid-ifua")]
    [HasPermission(Permissions.MiClients.Manage)]
    public async Task<ActionResult<ApiResponse<BulkSidIfuaImportResultDto>>> ImportSidIfua([FromBody] BulkSidIfuaImportRequest req, CancellationToken ct)
        => Ok(ApiResponse<BulkSidIfuaImportResultDto>.Ok(await svc.ImportSidIfuaTextAsync(req, ct), "Bulk SID/IFUA import processed."));

    [HttpPost("batch-risk-profile")]
    [HasPermission(Permissions.MiClients.AssessRisk)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<BatchRiskProfileRowDto>>>> BatchRiskProfile([FromBody] BatchRiskProfileRequest req, CancellationToken ct)
        => Ok(ApiResponse<IReadOnlyList<BatchRiskProfileRowDto>>.Ok(await svc.BatchGenerateRiskProfileFromFcpAsync(req, ct), "Batch FCP Risk Profile generated."));
}
