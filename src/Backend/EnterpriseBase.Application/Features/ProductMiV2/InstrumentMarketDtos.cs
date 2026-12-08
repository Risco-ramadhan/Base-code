using EnterpriseBase.Domain.Entities;

namespace EnterpriseBase.Application.Features.ProductMiV2;

// =============================================================================
// Sub 3 Shared Lookups & Common Helper DTOs
// =============================================================================
public sealed record MiInstrumentTypeLookupDto(
    Guid Id,
    string Code,
    string Name,
    string TypeCode,
    int GroupType,
    string? BondType);

public sealed record MiInstrumentLookupDto(
    Guid Id,
    string Code,
    string Name,
    int GroupType,
    string InstrumentTypeCode,
    string CurrencyCode);

public sealed record MiInstrumentMarketLookupsDto(
    IReadOnlyList<MiLookupOptionDto> Sectors,
    IReadOnlyList<MiLookupOptionDto> SubSectors,
    IReadOnlyList<MiLookupOptionDto> Industries,
    IReadOnlyList<MiLookupOptionDto> SubIndustries,
    IReadOnlyList<MiInstrumentTypeLookupDto> InstrumentTypes,
    IReadOnlyList<MiLookupOptionDto> Boards,
    IReadOnlyList<MiLookupOptionDto> Issuers,
    IReadOnlyList<MiLookupOptionDto> Holdings,
    IReadOnlyList<MiLookupOptionDto> Banks,
    IReadOnlyList<MiLookupOptionDto> BankBranches,
    IReadOnlyList<MiLookupOptionDto> Markets,
    IReadOnlyList<MiLookupOptionDto> Currencies,
    IReadOnlyList<MiLookupOptionDto> Counterparts,
    IReadOnlyList<MiInstrumentLookupDto> Instruments,
    IReadOnlyList<MiLookupOptionDto> Indices,
    IReadOnlyDictionary<string, IReadOnlyList<MiMasterValueOptionDto>> MasterValues);

public sealed record MiSimpleImportResultDto(
    int TotalRows,
    int ImportedCount,
    int FailedCount,
    IReadOnlyList<string> RowErrors);

// =============================================================================
// 1. Classification Setup (MI_Sectors, MI_SubSectors, MI_Industries, MI_SubIndustries)
// =============================================================================
public sealed record MiSectorDto(
    Guid Id,
    string DocumentNumber,
    string Code,
    string Name,
    string? Description,
    int SubSectorCount,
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

public sealed record UpsertMiSectorRequest(
    string Code,
    string Name,
    string? Description,
    bool SubmitImmediately = false);

public sealed record MiSubSectorDto(
    Guid Id,
    string DocumentNumber,
    Guid SectorId,
    string SectorCode,
    string SectorName,
    string Code,
    string Name,
    string? Description,
    int IndustryCount,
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

public sealed record UpsertMiSubSectorRequest(
    Guid SectorId,
    string Code,
    string Name,
    string? Description,
    bool SubmitImmediately = false);

public sealed record MiIndustryDto(
    Guid Id,
    string DocumentNumber,
    Guid SubSectorId,
    string SubSectorCode,
    string SubSectorName,
    string SectorCode,
    string Code,
    string Name,
    string? Description,
    int SubIndustryCount,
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

public sealed record UpsertMiIndustryRequest(
    Guid SubSectorId,
    string Code,
    string Name,
    string? Description,
    bool SubmitImmediately = false);

public sealed record MiSubIndustryDto(
    Guid Id,
    string DocumentNumber,
    Guid IndustryId,
    string IndustryCode,
    string IndustryName,
    string SubSectorCode,
    string Code,
    string Name,
    string? Description,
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

public sealed record UpsertMiSubIndustryRequest(
    Guid IndustryId,
    string Code,
    string Name,
    string? Description,
    bool SubmitImmediately = false);

// =============================================================================
// 2. Instrument Type & Board (MI_InstrumentTypes, MI_Boards)
// =============================================================================
public sealed record MiInstrumentTypeDto(
    Guid Id,
    string DocumentNumber,
    string Code,
    string Name,
    string TypeCode,
    int GroupType,
    string GroupTypeName,
    string? BondType,
    string? Description,
    int InstrumentCount,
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

public sealed record UpsertMiInstrumentTypeRequest(
    string Code,
    string Name,
    string TypeCode,
    int GroupType,
    string? BondType,
    string? Description,
    bool SubmitImmediately = false);

public sealed record MiBoardDto(
    Guid Id,
    string DocumentNumber,
    string Code,
    string Name,
    string BoardType,
    string? Description,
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

public sealed record UpsertMiBoardRequest(
    string Code,
    string Name,
    string BoardType,
    string? Description,
    bool SubmitImmediately = false);

// =============================================================================
// 3. Instrument + Fee Setups + Coupon Schedule (MI_Instruments, MI_InstrumentFeeSetups)
// =============================================================================
public sealed record MiInstrumentFeeSetupDto(
    Guid Id,
    Guid InstrumentId,
    DateOnly EffectiveDate,
    Guid? FundId,
    string FundLabel,
    string FeeType,
    decimal FeePercent,
    string? Remarks,
    DateTime CreatedAt,
    string? CreatedBy);

public sealed record UpsertMiInstrumentFeeSetupRequest(
    DateOnly EffectiveDate,
    Guid? FundId,
    string? FundLabel,
    string FeeType,
    decimal FeePercent,
    string? Remarks);

public sealed record MiInstrumentDto(
    Guid Id,
    string DocumentNumber,
    string Code,
    string Name,
    string? ShortName,
    Guid InstrumentTypeId,
    string InstrumentTypeCode,
    string InstrumentTypeName,
    int GroupType,
    string? BondType,
    string? ISIN,
    Guid? MarketId,
    string? MarketCode,
    Guid CurrencyId,
    string CurrencyCode,
    string? BloombergCode,
    string? BloombergISIN,
    string? BloombergSecId,
    string? BloombergUniqueId,
    bool IsAffiliated,
    string? CompanyTypeCode,
    Guid? IssuerId,
    string? IssuerCode,
    string? IssuerName,
    Guid? HoldingId,
    string? HoldingCode,
    Guid? SubSectorId,
    string? SubSectorCode,
    string? SubSectorName,
    string? SectorCode,
    DateOnly? IssueDate,
    string? CountryCode,
    string? Sedol,
    decimal LotInShare,
    DateOnly? MaturityDate,
    DateOnly? FirstCouponDate,
    string? InterestDaysType,
    string? InterestType,
    string? InterestPaymentType,
    decimal InterestPercent,
    decimal TaxExpensePercent,
    string? BondRating,
    string? SukukType,
    bool IsBondDefault,
    Guid? BankId,
    string? BankCode,
    string? BankName,
    Guid? BankBranchId,
    string? BankBranchCode,
    string? DepositCategory,
    string? DepositoType,
    string? ReksadanaType,
    decimal RegulatorHaircut,
    string? BankAccountNo,
    byte? DefaultPaymentDate,
    Guid? CounterpartId,
    string? CounterpartCode,
    string? Remarks,
    int FeeSetupCount,
    IReadOnlyList<MiInstrumentFeeSetupDto> FeeSetups,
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

public sealed record UpsertMiInstrumentRequest(
    string Code,
    string Name,
    string? ShortName,
    Guid InstrumentTypeId,
    string? ISIN,
    Guid? MarketId,
    Guid CurrencyId,
    string? BloombergCode,
    string? BloombergISIN,
    string? BloombergSecId,
    string? BloombergUniqueId,
    bool IsAffiliated,
    string? CompanyTypeCode,
    Guid? IssuerId,
    Guid? HoldingId,
    Guid? SubSectorId,
    DateOnly? IssueDate,
    string? CountryCode,
    string? Sedol,
    decimal LotInShare,
    DateOnly? MaturityDate,
    DateOnly? FirstCouponDate,
    string? InterestDaysType,
    string? InterestType,
    string? InterestPaymentType,
    decimal InterestPercent,
    decimal TaxExpensePercent,
    string? BondRating,
    string? SukukType,
    bool IsBondDefault,
    Guid? BankId,
    Guid? BankBranchId,
    string? DepositCategory,
    string? DepositoType,
    string? ReksadanaType,
    decimal RegulatorHaircut,
    string? BankAccountNo,
    byte? DefaultPaymentDate,
    Guid? CounterpartId,
    string? Remarks,
    bool SubmitImmediately = false);

public sealed record CopyMiInstrumentRequest(
    string NewCode,
    string NewName,
    string? NewShortName = null);

public sealed record CouponScheduleRowDto(
    int PeriodNo,
    DateOnly CouponFromDate,
    DateOnly CouponToDate,
    int CouponDays,
    decimal CouponRatePercent,
    string Description);

// =============================================================================
// 4. Instrument Universe (MI_Universes + MI_UniverseItems)
// =============================================================================
public sealed record MiUniverseItemDto(
    Guid Id,
    Guid UniverseId,
    Guid? InstrumentTypeId,
    string? InstrumentTypeCode,
    Guid? InstrumentId,
    string? InstrumentCode,
    string? InstrumentName,
    Guid? BankId,
    string? BankCode,
    string? BankName,
    Guid? IssuerId,
    string? IssuerCode,
    DateOnly ValueDate,
    decimal BankLimit,
    string? Remarks,
    DateTime CreatedAt,
    string? CreatedBy);

public sealed record UpsertMiUniverseItemRequest(
    Guid? InstrumentTypeId,
    Guid? InstrumentId,
    Guid? BankId,
    Guid? IssuerId,
    DateOnly ValueDate,
    decimal BankLimit,
    string? Remarks);

public sealed record MiUniverseDto(
    Guid Id,
    string DocumentNumber,
    string Code,
    string Name,
    string? Description,
    int ItemCount,
    IReadOnlyList<MiUniverseItemDto> Items,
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

public sealed record UpsertMiUniverseRequest(
    string Code,
    string Name,
    string? Description,
    bool SubmitImmediately = false);

// =============================================================================
// 5. Instrument Syariah / DES (MI_InstrumentSyariahs)
// =============================================================================
public sealed record MiInstrumentSyariahDto(
    Guid Id,
    string DocumentNumber,
    DateOnly EffectiveDate,
    Guid InstrumentId,
    string InstrumentCode,
    string InstrumentName,
    string InstrumentTypeCode,
    string? SourceReference,
    string? Remarks,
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

public sealed record UpsertMiInstrumentSyariahRequest(
    DateOnly EffectiveDate,
    Guid InstrumentId,
    string? SourceReference,
    string? Remarks,
    bool SubmitImmediately = false);

// =============================================================================
// 6. Bond Rating (MI_BondRatings)
// =============================================================================
public sealed record MiBondRatingDto(
    Guid Id,
    string DocumentNumber,
    DateOnly EffectiveDate,
    Guid InstrumentId,
    string InstrumentCode,
    string InstrumentName,
    string SourceFrom,
    string Rating,
    string? Outlook,
    string? Remarks,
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

public sealed record UpsertMiBondRatingRequest(
    DateOnly EffectiveDate,
    Guid InstrumentId,
    string SourceFrom,
    string Rating,
    string? Outlook,
    string? Remarks,
    bool SubmitImmediately = false);

// =============================================================================
// 7. Index & Constituents (MI_Indices, MI_InstrumentIndices)
// =============================================================================
public sealed record MiIndexDto(
    Guid Id,
    string DocumentNumber,
    string Code,
    string Name,
    string? Provider,
    string? Description,
    int ConstituentCount,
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

public sealed record UpsertMiIndexRequest(
    string Code,
    string Name,
    string? Provider,
    string? Description,
    bool SubmitImmediately = false);

public sealed record MiInstrumentIndexDto(
    Guid Id,
    string DocumentNumber,
    DateOnly EffectiveDate,
    Guid IndexId,
    string IndexCode,
    string IndexName,
    Guid InstrumentId,
    string InstrumentCode,
    string InstrumentName,
    decimal SharesForIndex,
    decimal LastPrice,
    decimal MarketCap,
    decimal WeightPercent,
    string? Remarks,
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

public sealed record UpsertMiInstrumentIndexRequest(
    DateOnly EffectiveDate,
    Guid IndexId,
    Guid InstrumentId,
    decimal SharesForIndex,
    decimal LastPrice,
    decimal MarketCap,
    decimal WeightPercent,
    string? Remarks,
    bool SubmitImmediately = false);

public sealed record IndexWeightCheckDto(
    DateOnly EffectiveDate,
    Guid IndexId,
    string IndexCode,
    string IndexName,
    int ConstituentCount,
    decimal TotalWeightPercent,
    bool IsBalanced);

// =============================================================================
// 8. Benchmark Index (MI_BenchmarkIndices + Benchmark Control)
// =============================================================================
public sealed record MiBenchmarkIndexDto(
    Guid Id,
    string DocumentNumber,
    DateOnly PriceDate,
    Guid IndexId,
    string IndexCode,
    string IndexName,
    decimal CloseInd,
    string? Remarks,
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

public sealed record UpsertMiBenchmarkIndexRequest(
    DateOnly PriceDate,
    Guid IndexId,
    decimal CloseInd,
    string? Remarks,
    bool SubmitImmediately = false);

public sealed record BenchmarkMissingItemDto(
    Guid IndexId,
    string IndexCode,
    string IndexName,
    DateOnly? LastAvailableDate,
    decimal? LastCloseInd);

public sealed record BenchmarkDailyCountDto(
    DateOnly PriceDate,
    int SubmittedCount,
    int ApprovedCount);

public sealed record BenchmarkControlResultDto(
    DateOnly ReportDate,
    int TotalActiveIndices,
    int TotalMissing,
    IReadOnlyList<BenchmarkMissingItemDto> MissingList,
    IReadOnlyList<BenchmarkDailyCountDto> DailyList);

// =============================================================================
// 9. Close Price & Valuation (MI_ClosePrices, MI_InternalClosePrices, MI_RangePrices, MI_BondPrices)
// =============================================================================
public sealed record MiClosePriceDto(
    Guid Id,
    string DocumentNumber,
    DateOnly PriceDate,
    Guid InstrumentId,
    string InstrumentCode,
    string InstrumentName,
    string InstrumentTypeCode,
    decimal ClosePriceValue,
    decimal LowPriceValue,
    decimal HighPriceValue,
    decimal MidPrice,
    decimal IbpaPriceValue,
    decimal TotalNavReksadana,
    string PriceSource,
    string? Remarks,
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

public sealed record UpsertMiClosePriceRequest(
    DateOnly PriceDate,
    Guid InstrumentId,
    decimal ClosePriceValue,
    decimal LowPriceValue,
    decimal HighPriceValue,
    decimal MidPrice,
    decimal IbpaPriceValue,
    decimal TotalNavReksadana,
    string PriceSource,
    string? Remarks,
    bool SubmitImmediately = false);

public sealed record MiInternalClosePriceDto(
    Guid Id,
    string DocumentNumber,
    DateOnly PriceDate,
    Guid? FundId,
    string FundLabel,
    Guid InstrumentId,
    string InstrumentCode,
    string InstrumentName,
    decimal ClosePriceValue,
    string? Remarks,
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

public sealed record UpsertMiInternalClosePriceRequest(
    DateOnly PriceDate,
    Guid? FundId,
    string? FundLabel,
    Guid InstrumentId,
    decimal ClosePriceValue,
    string? Remarks,
    bool SubmitImmediately = false);

public sealed record MiRangePriceDto(
    Guid Id,
    string DocumentNumber,
    decimal MinPrice,
    decimal MaxPrice,
    decimal MinPricePercent,
    decimal MaxPricePercent,
    string? Remarks,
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

public sealed record UpsertMiRangePriceRequest(
    decimal MinPrice,
    decimal MaxPrice,
    decimal MinPricePercent,
    decimal MaxPricePercent,
    string? Remarks,
    bool SubmitImmediately = false);

public sealed record MiBondPriceDetailDto(
    Guid Id,
    Guid BondPriceId,
    Guid? FundId,
    string FundLabel,
    Guid InstrumentId,
    string InstrumentCode,
    string InstrumentName,
    decimal Holding,
    decimal LastPrice,
    decimal TodayPrice,
    decimal ChangePrice,
    decimal ChangeAmount,
    bool IsOutOfRange);

public sealed record UpsertMiBondPriceDetailItem(
    Guid? FundId,
    string? FundLabel,
    Guid InstrumentId,
    decimal Holding,
    decimal LastPrice,
    decimal TodayPrice);

public sealed record MiBondPriceDto(
    Guid Id,
    string DocumentNumber,
    DateOnly PriceDate,
    string? LogMessage,
    decimal TotalChangeAmount,
    int DetailCount,
    int OutOfRangeCount,
    IReadOnlyList<MiBondPriceDetailDto> Details,
    string? Remarks,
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

public sealed record UpsertMiBondPriceRequest(
    DateOnly PriceDate,
    string? LogMessage,
    string? Remarks,
    IReadOnlyList<UpsertMiBondPriceDetailItem> Details,
    bool SubmitImmediately = false);

// =============================================================================
// 10. Market AUM (MI_MarketAums)
// =============================================================================
public sealed record MiMarketAumDto(
    Guid Id,
    string DocumentNumber,
    DateOnly AumDate,
    decimal Amount,
    string Source,
    string? Remarks,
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

public sealed record UpsertMiMarketAumRequest(
    DateOnly AumDate,
    decimal Amount,
    string Source,
    string? Remarks,
    bool SubmitImmediately = false);
