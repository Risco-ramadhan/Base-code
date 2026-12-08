using EnterpriseBase.Application.Common.Models;
using EnterpriseBase.Domain.Entities;

namespace EnterpriseBase.Application.Features.ProductMiV2;

// =============================================================================
// Shared Workflow & Listing Contracts
// =============================================================================
public sealed record MiStatusCountsDto(
    int Draft,
    int Pending,
    int Approved,
    int Rejected,
    int Void)
{
    public int Total => Draft + Pending + Approved + Rejected + Void;
}

public sealed record MiListResultDto<T>(
    PagedResponse<T> Page,
    MiStatusCountsDto Counts,
    bool RequiresApproval,
    int ApprovalStepCount);

public sealed record MiRemarksRequest(string? Remarks);

public sealed record MiBulkActionRequest(
    IReadOnlyList<Guid> Ids,
    string Action,
    string? Remarks);

public sealed record MiBulkActionItemResultDto(
    Guid Id,
    string? DocumentNumber,
    bool Success,
    string Message,
    ApprovalStatus? NewStatus);

public sealed record MiBulkActionResultDto(
    int TotalRequested,
    int SucceededCount,
    int FailedCount,
    IReadOnlyList<MiBulkActionItemResultDto> Results);

public sealed record MiLookupOptionDto(
    Guid Id,
    string Code,
    string Name,
    string? Extra = null);

// =============================================================================
// 1. Company
// =============================================================================
public sealed record MiCompanyDto(
    Guid Id,
    string DocumentNumber,
    string Code,
    string Name,
    string? NPWP,
    string? NoIDPJK,
    string? ContactPerson,
    string? EmailCP,
    string? Phone,
    string? Fax,
    string? Address,
    string? DirectorOne,
    string? DirectorTwo,
    string? DirectorThree,
    string? MKBDCode,
    string? SinvestFundCode,
    decimal PPEMinimalMKBD,
    decimal MIMinimalMKBD,
    Guid? DefaultCurrencyId,
    string? DefaultCurrencyCode,
    bool IsPrimary,
    ApprovalStatus ApprovalStatus,
    int CurrentStepOrder,
    int TotalSteps,
    Guid? ApprovalInstanceId,
    DateTime? SubmittedAt,
    string? SubmittedBy,
    DateTime? FinalizedAt,
    string? FinalizedBy,
    string? StatusRemarks,
    DateTime CreatedAt,
    string? CreatedBy,
    DateTime? UpdatedAt,
    string? UpdatedBy,
    bool CanCurrentUserApprove);

public sealed record UpsertMiCompanyRequest(
    string Code,
    string Name,
    string? NPWP,
    string? NoIDPJK,
    string? ContactPerson,
    string? EmailCP,
    string? Phone,
    string? Fax,
    string? Address,
    string? DirectorOne,
    string? DirectorTwo,
    string? DirectorThree,
    string? MKBDCode,
    string? SinvestFundCode,
    decimal PPEMinimalMKBD,
    decimal MIMinimalMKBD,
    Guid? DefaultCurrencyId,
    bool IsPrimary,
    bool SubmitImmediately = false);

public sealed record ActiveCompanySummaryDto(
    Guid? Id,
    string? Code,
    string Name,
    string? DefaultCurrencyCode,
    string? MKBDCode,
    string? SinvestFundCode);

// =============================================================================
// 2. Department
// =============================================================================
public sealed record MiDepartmentDto(
    Guid Id,
    string DocumentNumber,
    string Code,
    string Name,
    bool IsGroup,
    int Level,
    Guid? ParentId,
    string? ParentCode,
    string? ParentName,
    int Depth,
    string HierarchyPath,
    bool ShowInFinance,
    ApprovalStatus ApprovalStatus,
    int CurrentStepOrder,
    int TotalSteps,
    Guid? ApprovalInstanceId,
    DateTime? SubmittedAt,
    string? SubmittedBy,
    DateTime? FinalizedAt,
    string? FinalizedBy,
    string? StatusRemarks,
    DateTime CreatedAt,
    string? CreatedBy,
    DateTime? UpdatedAt,
    string? UpdatedBy,
    bool CanCurrentUserApprove);

public sealed record UpsertMiDepartmentRequest(
    string Code,
    string Name,
    bool IsGroup,
    int Level,
    Guid? ParentId,
    bool ShowInFinance,
    bool SubmitImmediately = false);

public sealed record RestructureDepartmentResultDto(
    int UpdatedCount,
    int MaxDepth,
    DateTime ExecutedAt);

// =============================================================================
// 3. Master Value
// =============================================================================
public sealed record MiMasterValueDto(
    Guid Id,
    string DocumentNumber,
    string CategoryCode,
    string? SubType,
    string Code,
    string? ParentCode,
    string DescOne,
    string? DescTwo,
    string? DescThree,
    int Priority,
    decimal? Score,
    bool IsHighRisk,
    string? FrontCode,
    bool FrontSync,
    ApprovalStatus ApprovalStatus,
    int CurrentStepOrder,
    int TotalSteps,
    Guid? ApprovalInstanceId,
    DateTime? SubmittedAt,
    string? SubmittedBy,
    DateTime? FinalizedAt,
    string? FinalizedBy,
    string? StatusRemarks,
    DateTime CreatedAt,
    string? CreatedBy,
    DateTime? UpdatedAt,
    string? UpdatedBy,
    bool CanCurrentUserApprove);

public sealed record UpsertMiMasterValueRequest(
    string CategoryCode,
    string? SubType,
    string Code,
    string? ParentCode,
    string DescOne,
    string? DescTwo,
    string? DescThree,
    int Priority,
    decimal? Score,
    bool IsHighRisk,
    string? FrontCode,
    bool FrontSync,
    bool SubmitImmediately = false);

// =============================================================================
// 4. Currency
// =============================================================================
public sealed record MiCurrencyDto(
    Guid Id,
    string DocumentNumber,
    string Code,
    string Name,
    string? Symbol,
    byte DecimalPrecision,
    bool IsBaseCurrency,
    ApprovalStatus ApprovalStatus,
    int CurrentStepOrder,
    int TotalSteps,
    Guid? ApprovalInstanceId,
    DateTime? SubmittedAt,
    string? SubmittedBy,
    DateTime? FinalizedAt,
    string? FinalizedBy,
    string? StatusRemarks,
    DateTime CreatedAt,
    string? CreatedBy,
    DateTime? UpdatedAt,
    string? UpdatedBy,
    bool CanCurrentUserApprove);

public sealed record UpsertMiCurrencyRequest(
    string Code,
    string Name,
    string? Symbol,
    byte DecimalPrecision,
    bool IsBaseCurrency,
    bool SubmitImmediately = false);

// =============================================================================
// 5. Currency Rate
// =============================================================================
public sealed record MiCurrencyRateDto(
    Guid Id,
    string DocumentNumber,
    DateOnly RateDate,
    Guid FromCurrencyId,
    string FromCurrencyCode,
    string FromCurrencyName,
    Guid ToCurrencyId,
    string ToCurrencyCode,
    string ToCurrencyName,
    decimal Rate,
    string RateSource,
    ApprovalStatus ApprovalStatus,
    int CurrentStepOrder,
    int TotalSteps,
    Guid? ApprovalInstanceId,
    DateTime? SubmittedAt,
    string? SubmittedBy,
    DateTime? FinalizedAt,
    string? FinalizedBy,
    string? StatusRemarks,
    DateTime CreatedAt,
    string? CreatedBy,
    DateTime? UpdatedAt,
    string? UpdatedBy,
    bool CanCurrentUserApprove);

public sealed record UpsertMiCurrencyRateRequest(
    DateOnly RateDate,
    Guid FromCurrencyId,
    Guid ToCurrencyId,
    decimal Rate,
    string RateSource = "Manual",
    bool IgnoreHolidayWarning = false,
    bool SubmitImmediately = false);

public sealed record HolidayCheckResultDto(
    bool IsHoliday,
    bool IsWeekend,
    string? HolidayDescription);

public sealed record ImportCurrencyRateRowResultDto(
    int RowNumber,
    string? RateDate,
    string? FromCode,
    string? ToCode,
    decimal? Rate,
    bool Success,
    string Message,
    string? DocumentNumber);

public sealed record ImportCurrencyRateResultDto(
    int TotalRows,
    int ImportedCount,
    int FailedCount,
    IReadOnlyList<ImportCurrencyRateRowResultDto> Rows);

// =============================================================================
// 6. Market
// =============================================================================
public sealed record MiMarketDto(
    Guid Id,
    string DocumentNumber,
    string Code,
    string Name,
    string CountryCode,
    ApprovalStatus ApprovalStatus,
    int CurrentStepOrder,
    int TotalSteps,
    Guid? ApprovalInstanceId,
    DateTime? SubmittedAt,
    string? SubmittedBy,
    DateTime? FinalizedAt,
    string? FinalizedBy,
    string? StatusRemarks,
    DateTime CreatedAt,
    string? CreatedBy,
    DateTime? UpdatedAt,
    string? UpdatedBy,
    bool CanCurrentUserApprove);

public sealed record UpsertMiMarketRequest(
    string Code,
    string Name,
    string CountryCode = "ID",
    bool SubmitImmediately = false);

// =============================================================================
// 7. Market Holiday & Working Days Calendar
// =============================================================================
public sealed record MiMarketHolidayDto(
    Guid Id,
    string DocumentNumber,
    DateOnly HolidayDate,
    Guid MarketId,
    string MarketCode,
    string MarketName,
    string Description,
    bool IsTradingHoliday,
    bool IsSettlementHoliday,
    ApprovalStatus ApprovalStatus,
    int CurrentStepOrder,
    int TotalSteps,
    Guid? ApprovalInstanceId,
    DateTime? SubmittedAt,
    string? SubmittedBy,
    DateTime? FinalizedAt,
    string? FinalizedBy,
    string? StatusRemarks,
    DateTime CreatedAt,
    string? CreatedBy,
    DateTime? UpdatedAt,
    string? UpdatedBy,
    bool CanCurrentUserApprove);

public sealed record UpsertMiMarketHolidayRequest(
    DateOnly HolidayDate,
    Guid MarketId,
    string Description,
    bool IsTradingHoliday = true,
    bool IsSettlementHoliday = true,
    bool SubmitImmediately = false);

public sealed record GenerateWorkingDaysRequest(
    Guid MarketId,
    DateOnly FromDate,
    DateOnly ToDate);

public sealed record WorkingDayCalendarDto(
    DateOnly CalendarDate,
    Guid MarketId,
    string MarketCode,
    bool IsHoliday,
    bool IsWeekend,
    DateOnly DT1,
    DateOnly DT2,
    DateOnly DT3,
    DateOnly DTM1,
    DateOnly DTM2,
    DateOnly DTM3);

public sealed record GenerateWorkingDaysResultDto(
    Guid MarketId,
    string MarketCode,
    DateOnly FromDate,
    DateOnly ToDate,
    int TotalDaysGenerated,
    int HolidayCount,
    int WeekendCount);

public sealed record AddBusinessDaysResultDto(
    DateOnly StartDate,
    int OffsetDays,
    Guid? MarketId,
    DateOnly ResultDate);

// =============================================================================
// 8. S-INVEST & OJK Fee Setup
// =============================================================================
public sealed record MiSinvestSetupDto(
    Guid Id,
    string DocumentNumber,
    DateOnly EffectiveFrom,
    Guid? FundId,
    string? FundLabel,
    decimal SinvestMoneyMarketFeePercent,
    decimal SinvestBondFeePercent,
    decimal SinvestEquityFeePercent,
    int SInvestFeeDays,
    decimal OJKFeePercent,
    ApprovalStatus ApprovalStatus,
    int CurrentStepOrder,
    int TotalSteps,
    Guid? ApprovalInstanceId,
    DateTime? SubmittedAt,
    string? SubmittedBy,
    DateTime? FinalizedAt,
    string? FinalizedBy,
    string? StatusRemarks,
    DateTime CreatedAt,
    string? CreatedBy,
    DateTime? UpdatedAt,
    string? UpdatedBy,
    bool CanCurrentUserApprove);

public sealed record UpsertMiSinvestSetupRequest(
    DateOnly EffectiveFrom,
    Guid? FundId,
    string? FundLabel,
    decimal SinvestMoneyMarketFeePercent,
    decimal SinvestBondFeePercent,
    decimal SinvestEquityFeePercent,
    int SInvestFeeDays,
    decimal OJKFeePercent,
    bool SubmitImmediately = false);
