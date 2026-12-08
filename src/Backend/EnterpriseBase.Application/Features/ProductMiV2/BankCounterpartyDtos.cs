using EnterpriseBase.Domain.Entities;

namespace EnterpriseBase.Application.Features.ProductMiV2;

// =============================================================================
// Sub 2 Shared Lookups Bundle
// =============================================================================
public sealed record MiBankCounterpartyLookupsDto(
    IReadOnlyList<MiLookupOptionDto> Holdings,
    IReadOnlyList<MiLookupOptionDto> Issuers,
    IReadOnlyList<MiLookupOptionDto> Banks,
    IReadOnlyList<MiLookupOptionDto> BankBranches,
    IReadOnlyList<MiLookupOptionDto> Markets,
    IReadOnlyList<MiLookupOptionDto> Currencies,
    IReadOnlyList<MiLookupOptionDto> Counterparts,
    IReadOnlyDictionary<string, IReadOnlyList<MiMasterValueOptionDto>> MasterValues);

public sealed record MiMasterValueOptionDto(
    string Code,
    string Label,
    string? SubType = null);

// =============================================================================
// 1. Holding (MI_Holdings)
// =============================================================================
public sealed record MiHoldingDto(
    Guid Id,
    string DocumentNumber,
    string Code,
    string Name,
    string? Description,
    int IssuerCount,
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

public sealed record UpsertMiHoldingRequest(
    string Code,
    string Name,
    string? Description,
    bool SubmitImmediately = false);

// =============================================================================
// 2. Issuer (MI_Issuers)
// =============================================================================
public sealed record MiIssuerDto(
    Guid Id,
    string DocumentNumber,
    string Code,
    string Name,
    Guid? HoldingId,
    string? HoldingCode,
    string? HoldingName,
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

public sealed record UpsertMiIssuerRequest(
    string Code,
    string Name,
    Guid? HoldingId,
    string? Description,
    bool SubmitImmediately = false);

// =============================================================================
// 3. Bank (MI_Banks — ClientCode = "00" active fields)
// =============================================================================
public sealed record MiBankDto(
    Guid Id,
    string DocumentNumber,
    string Code,
    string Name,
    string? BICode,
    string? ClearingCode,
    string? RTGSCode,
    string? SinvestCode,
    string? PTPCodeIDR,
    string? PTPCodeUSD,
    string? NKPDCode,
    string CountryCode,
    Guid? IssuerId,
    string? IssuerCode,
    string? IssuerName,
    bool IsSyariah,
    decimal FeeLLG,
    decimal FeeRTGS,
    decimal MinForRTGS,
    decimal StampDuty,
    string JournalRoundingMode,
    byte JournalDecimalPlaces,
    string InterestDaysType,
    string InterestPaymentType,
    byte? PaymentInterestSpecificDay,
    string PaymentModeOnMaturity,
    int BranchCount,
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

public sealed record UpsertMiBankRequest(
    string Code,
    string Name,
    string? BICode,
    string? ClearingCode,
    string? RTGSCode,
    string? SinvestCode,
    string? PTPCodeIDR,
    string? PTPCodeUSD,
    string? NKPDCode,
    string CountryCode,
    Guid? IssuerId,
    bool IsSyariah,
    decimal FeeLLG,
    decimal FeeRTGS,
    decimal MinForRTGS,
    decimal StampDuty,
    string JournalRoundingMode,
    byte JournalDecimalPlaces,
    string InterestDaysType,
    string InterestPaymentType,
    byte? PaymentInterestSpecificDay,
    string PaymentModeOnMaturity,
    bool SubmitImmediately = false);

// =============================================================================
// 4. Bank Branch + Contacts (MI_BankBranches + MI_BankBranchContacts)
// =============================================================================
public sealed record MiBankBranchContactDto(
    Guid Id,
    int SortOrder,
    string ContactName,
    string? Attn,
    string? Phone,
    string? Fax,
    string? Email,
    bool IsPrimary);

public sealed record UpsertMiBankBranchContactItem(
    int SortOrder,
    string ContactName,
    string? Attn,
    string? Phone,
    string? Fax,
    string? Email,
    bool IsPrimary);

public sealed record MiBankBranchDto(
    Guid Id,
    string DocumentNumber,
    string Code,
    string Name,
    Guid BankId,
    string BankCode,
    string BankName,
    string BranchType,
    string? BankAccountNo,
    string? BankAccountName,
    string? PTPCode,
    string? CityName,
    string? Address,
    string? ContactPerson,
    string? InterestDaysType,
    bool IsEnabled,
    bool IsDefault,
    string? Remarks,
    int ContactCount,
    IReadOnlyList<MiBankBranchContactDto> Contacts,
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

public sealed record UpsertMiBankBranchRequest(
    string Code,
    string Name,
    Guid BankId,
    string BranchType,
    string? BankAccountNo,
    string? BankAccountName,
    string? PTPCode,
    string? CityName,
    string? Address,
    string? ContactPerson,
    string? InterestDaysType,
    bool IsEnabled,
    bool IsDefault,
    string? Remarks,
    IReadOnlyList<UpsertMiBankBranchContactItem>? Contacts = null,
    bool SubmitImmediately = false);

// =============================================================================
// 5. Bank Interest Setup (MI_BankInterestSetups)
// =============================================================================
public sealed record MiBankInterestSetupDto(
    Guid Id,
    string DocumentNumber,
    DateOnly EffectiveDate,
    Guid? BankBranchId,
    string? BankBranchCode,
    string? BankBranchName,
    string? BankCode,
    string FeeType,
    decimal MinimumBalance,
    decimal InterestPercent,
    int InterestDays,
    decimal? RangeFrom,
    decimal? RangeTo,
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

public sealed record UpsertMiBankInterestSetupRequest(
    DateOnly EffectiveDate,
    Guid? BankBranchId,
    string FeeType,
    decimal MinimumBalance,
    decimal InterestPercent,
    int InterestDays,
    decimal? RangeFrom,
    decimal? RangeTo,
    string? Remarks,
    bool SubmitImmediately = false);

// =============================================================================
// 6. Counterpart + Fee Setups (MI_Counterparts + MI_CounterpartFeeSetups)
// =============================================================================
public sealed record MiCounterpartFeeSetupDto(
    Guid Id,
    Guid CounterpartId,
    DateOnly EffectiveDate,
    string FeeType,
    decimal RangeFrom,
    decimal? RangeTo,
    decimal PortionPercent,
    decimal PortionAmount,
    string? Remarks,
    DateTime CreatedAt,
    string? CreatedBy,
    DateTime? UpdatedAt,
    string? UpdatedBy);

public sealed record UpsertMiCounterpartFeeSetupRequest(
    DateOnly EffectiveDate,
    string FeeType,
    decimal RangeFrom,
    decimal? RangeTo,
    decimal PortionPercent,
    decimal PortionAmount,
    string? Remarks);

public sealed record MiCounterpartDto(
    Guid Id,
    string DocumentNumber,
    string Code,
    string Name,
    string? BloombergCode,
    string? SinvestCode,
    string CounterpartType,
    Guid? MarketId,
    string? MarketCode,
    string CountryCode,
    Guid? CurrencyId,
    string? CurrencyCode,
    string? SafekeepingAccountNo,
    string? PlaceOfSettlement,
    string? AlternateCode,
    string? AlternateName,
    bool IsBank,
    decimal LimitTrxForStampDuty,
    decimal FeeStampDuty,
    string RoundingMode,
    byte DecimalPlaces,
    string? ContactPerson,
    string? Email,
    string? Phone,
    string? Fax,
    string? Address,
    string? Description,
    int FeeSetupCount,
    IReadOnlyList<MiCounterpartFeeSetupDto> FeeSetups,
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

public sealed record UpsertMiCounterpartRequest(
    string Code,
    string Name,
    string? BloombergCode,
    string? SinvestCode,
    string CounterpartType,
    Guid? MarketId,
    string CountryCode,
    Guid? CurrencyId,
    string? SafekeepingAccountNo,
    string? PlaceOfSettlement,
    string? AlternateCode,
    string? AlternateName,
    bool IsBank,
    decimal LimitTrxForStampDuty,
    decimal FeeStampDuty,
    string RoundingMode,
    byte DecimalPlaces,
    string? ContactPerson,
    string? Email,
    string? Phone,
    string? Fax,
    string? Address,
    string? Description,
    bool SubmitImmediately = false);

// =============================================================================
// 7. Counterpart Commission (MI_CounterpartCommissions)
// =============================================================================
public sealed record ComponentRoundingSpec(
    string RoundingMode = "Normal",
    byte DecimalPlaces = 2);

public sealed record CommissionRoundingMatrixDto(
    ComponentRoundingSpec Commission,
    ComponentRoundingSpec Levy,
    ComponentRoundingSpec Kpei,
    ComponentRoundingSpec Vat,
    ComponentRoundingSpec Wht,
    ComponentRoundingSpec IncomeTaxSell)
{
    public static CommissionRoundingMatrixDto Default => new(
        new ComponentRoundingSpec("Normal", 2),
        new ComponentRoundingSpec("Normal", 2),
        new ComponentRoundingSpec("Normal", 2),
        new ComponentRoundingSpec("Normal", 2),
        new ComponentRoundingSpec("Normal", 2),
        new ComponentRoundingSpec("Normal", 2));
}

public sealed record MiCounterpartCommissionDto(
    Guid Id,
    string DocumentNumber,
    DateOnly EffectiveDate,
    string Code,
    Guid CounterpartId,
    string CounterpartCode,
    string CounterpartName,
    Guid? FundId,
    string? FundLabel,
    Guid CurrencyId,
    string CurrencyCode,
    string BoardType,
    bool IncludeTax,
    decimal BrokerFeePercent,
    decimal CommissionPercent,
    decimal LevyPercent,
    decimal KPEIPercent,
    decimal VATPercent,
    decimal WHTPercent,
    decimal IncomeTaxSellPercent,
    string OtcType,
    decimal OTCPercent,
    decimal OTCAmount,
    CommissionRoundingMatrixDto RoundingMatrix,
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

public sealed record UpsertMiCounterpartCommissionRequest(
    DateOnly EffectiveDate,
    string Code,
    Guid CounterpartId,
    Guid? FundId,
    string? FundLabel,
    Guid CurrencyId,
    string BoardType,
    bool IncludeTax,
    decimal BrokerFeePercent,
    decimal CommissionPercent,
    decimal LevyPercent,
    decimal KPEIPercent,
    decimal VATPercent,
    decimal WHTPercent,
    decimal IncomeTaxSellPercent,
    string OtcType,
    decimal OTCPercent,
    decimal OTCAmount,
    CommissionRoundingMatrixDto? RoundingMatrix,
    string? Remarks,
    bool SubmitImmediately = false);

public sealed record CalculateCommissionBreakdownRequest(
    decimal BrokerFeePercent,
    string CurrencyCode = "IDR",
    decimal VatRatePercent = 11m,
    decimal LevyPercent = 0.043m,
    decimal WhtRateOnCommissionPercent = 2m);

public sealed record CalculateCommissionBreakdownResultDto(
    decimal BrokerFeePercent,
    decimal CommissionPercent,
    decimal LevyPercent,
    decimal KpeiPercent,
    decimal VatPercent,
    decimal WhtPercent,
    string CurrencyCode,
    string FormulaNote);

// =============================================================================
// 8. Consignee (MI_Consignees)
// =============================================================================
public sealed record MiConsigneeDto(
    Guid Id,
    string DocumentNumber,
    string Code,
    string Name,
    string? AccountNo,
    string? BankInformation,
    string? BeneficiaryName,
    string? TaxId,
    Guid? CurrencyId,
    string? CurrencyCode,
    string? TaxTypeCode,
    bool IsPPN,
    decimal TaxPercentage,
    string? IncomeType,
    string? PersonName,
    string? Position,
    string? Phone,
    string? Fax,
    string? Email,
    string? Address,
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

public sealed record UpsertMiConsigneeRequest(
    string Code,
    string Name,
    string? AccountNo,
    string? BankInformation,
    string? BeneficiaryName,
    string? TaxId,
    Guid? CurrencyId,
    string? TaxTypeCode,
    bool IsPPN,
    decimal TaxPercentage,
    string? IncomeType,
    string? PersonName,
    string? Position,
    string? Phone,
    string? Fax,
    string? Email,
    string? Address,
    string? Description,
    bool SubmitImmediately = false);
