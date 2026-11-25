using EnterpriseBase.Domain.Entities.ProductMi;

namespace EnterpriseBase.Application.Features.ProductMi;

// =========================================================================
// Pre-Trade Fund Exposure Limits & Risk/AML Alerts
// =========================================================================
public sealed record MiFundExposureLimitDto(
    Guid Id, Guid? FundId, string? FundCode, MiExposureRuleCategory RuleCategory, string TargetCode,
    string? MinRating, decimal? MinPct, decimal? MaxPct, bool IsHardBlock,
    DateOnly EffectiveFrom, DateOnly? EffectiveTo, string? Notes, MiApprovableMeta Workflow);

public sealed record SaveMiFundExposureLimitRequest(
    Guid? FundId, MiExposureRuleCategory RuleCategory, string TargetCode,
    string? MinRating, decimal? MinPct, decimal? MaxPct, bool IsHardBlock,
    DateOnly EffectiveFrom, DateOnly? EffectiveTo, string? Notes, bool SubmitImmediately = false);

public sealed record MiHighRiskAlertDto(
    Guid Id, DateTime AlertDate, string AlertSource, string AlertCategory,
    string ReferenceEntityType, Guid? ReferenceEntityId, string? ReferenceDocNo,
    Guid? FundId, string? FundCode, Guid? FundClientId, string? ClientName,
    string TriggerReason, MiAlertResolutionStatus ResolutionStatus,
    string? ResolutionNotes, string? ResolvedBy, DateTime? ResolvedAt);

public sealed record MiAmlTransactionAlertDto(
    Guid Id, DateTime AlertDate, Guid? FundId, string? FundCode, Guid? FundClientId, string? ClientName,
    string AmlRuleCode, decimal TransactionAmount, string TriggerSummary,
    MiAlertResolutionStatus ResolutionStatus, string? ResolutionNotes, string? ResolvedBy, DateTime? ResolvedAt);

public sealed record ResolveAlertRequest(MiAlertResolutionStatus ResolutionStatus, string ResolutionNotes);

// =========================================================================
// OMS Investment Orders (Header + 4 Specialized Extension Details)
// =========================================================================
public sealed record MiOrderEquityDetailDto(
    decimal OrderLots, MiBoardType BoardType, bool IsOffshore, Guid? FxCurrencyId, decimal? FxRate, Guid? IndicativeBrokerId, string? IndicativeBrokerName);

public sealed record MiOrderBondDetailDto(
    MiInstrumentSubType BondSubType, decimal NominalAmount, decimal CleanPrice, decimal? YieldPct,
    int AccruedDays, decimal AccruedInterest, bool IsNettMode, bool IsCrossFund, Guid? CounterpartFundId, string? CounterpartFundCode);

public sealed record MiOrderTimeDepositDetailDto(
    Guid BankId, string BankName, Guid? BankBranchId, Guid? ParentDepositOrderId,
    decimal PrincipalAmount, decimal InterestRatePct, MiInterestDaysBasis InterestDaysBasis,
    DateOnly PlacementDate, DateOnly MaturityDate, int TenorDays, MiInterestPaymentType InterestPaymentType, decimal AmountToTransfer);

public sealed record MiOrderMutualFundDetailDto(
    decimal EstimatedNav, decimal EstimatedUnits, decimal FeePct, decimal FeeAmount);

public sealed record MiInvestmentOrderDto(
    Guid Id, DateOnly OrderDate, DateOnly ValueDate,
    Guid FundId, string FundCode, string FundName, Guid? FundCashAccountId,
    Guid InstrumentId, string InstrumentCode, string InstrumentName, MiInstrumentSubType InstrumentSubType,
    Guid CurrencyId, string CurrencyCode, MiInstrumentGroup InstrumentGroup, MiOrderAction OrderAction, MiOrderInputMethod InputMethod,
    decimal OrderQuantity, decimal TargetPrice, decimal OrderGrossAmount,
    decimal CashAvailableSnapshot, decimal AumNettSnapshot,
    MiDealingStatus DealingStatus, MiSettlementStatus SettlementStatus,
    bool IsExposureBreached, string? BreachNotes, string? Remarks,
    MiOrderEquityDetailDto? EquityDetail,
    MiOrderBondDetailDto? BondDetail,
    MiOrderTimeDepositDetailDto? TimeDepositDetail,
    MiOrderMutualFundDetailDto? MutualFundDetail,
    int ExecutionCount,
    MiApprovableMeta Workflow);

public sealed record CreateMiInvestmentOrderRequest(
    DateOnly OrderDate, DateOnly ValueDate, Guid FundId, Guid? FundCashAccountId,
    Guid InstrumentId, MiOrderAction OrderAction, MiOrderInputMethod InputMethod,
    decimal OrderQuantity, decimal TargetPrice, decimal? CashAvailableSnapshot, decimal? AumNettSnapshot, string? Remarks,
    // Equity optional fields
    decimal? OrderLots, MiBoardType? BoardType, bool IsOffshore, Guid? IndicativeBrokerId,
    // Bond optional fields
    decimal? NominalAmount, decimal? CleanPrice, decimal? YieldPct, int? AccruedDays, decimal? AccruedInterest, bool IsNettMode, bool IsCrossFund, Guid? CounterpartFundId,
    // Time Deposit optional fields
    Guid? BankId, Guid? BankBranchId, Guid? ParentDepositOrderId, decimal? InterestRatePct, MiInterestDaysBasis? InterestDaysBasis,
    DateOnly? PlacementDate, DateOnly? MaturityDate, MiInterestPaymentType? InterestPaymentType, decimal? AmountToTransfer,
    // Mutual Fund optional fields
    decimal? FeePct,
    bool SubmitImmediately = false);

// =========================================================================
// Dealing Execution & Settlement Instruction
// =========================================================================
public sealed record MiInvestmentExecutionDto(
    Guid Id, Guid InvestmentOrderId, string OrderDocNo, string FundCode, string InstrumentCode, MiInstrumentGroup InstrumentGroup, MiOrderAction OrderAction,
    Guid CounterpartId, string CounterpartName, DateOnly DealDate,
    decimal DonePrice, decimal DoneLot, decimal DoneVolume, decimal PrincipalAmount,
    DateOnly? AcqDate, decimal? AcqPrice, decimal? AcqVolume,
    decimal CommissionAmount, decimal LevyAmount, decimal KpeiAmount, decimal VatAmount, decimal WhtAmount, decimal CapitalGainTaxAmount,
    decimal NetProceeds, string? BrokerReference, int SettlementCount, MiApprovableMeta Workflow);

public sealed record CreateMiInvestmentExecutionRequest(
    Guid InvestmentOrderId, Guid CounterpartId, DateOnly DealDate,
    decimal DonePrice, decimal DoneLot, decimal? OverrideDoneVolume,
    DateOnly? AcqDate, decimal? AcqPrice, decimal? AcqVolume,
    string? BrokerReference, bool SubmitImmediately = false);

public sealed record MiInvestmentSettlementDto(
    Guid Id, Guid InvestmentExecutionId, string ExecutionDocNo, string OrderDocNo, string FundCode, string InstrumentCode, MiInstrumentGroup InstrumentGroup,
    DateOnly ScheduledSettlementDate, DateOnly? ActualSettlementDate, MiSettlementMode SettlementMode,
    Guid? FundCashAccountId, string? CashAccountNo, decimal SettlementAmount,
    bool IsMaturedDeposit, DateTime? PtpExportedAt, MiSettlementStatus SettlementStatus,
    string? SettlementReference, string? Notes, MiApprovableMeta Workflow);

public sealed record CreateMiInvestmentSettlementRequest(
    Guid InvestmentExecutionId, DateOnly ScheduledSettlementDate, MiSettlementMode SettlementMode,
    Guid? FundCashAccountId, bool IsMaturedDeposit, string? SettlementReference, string? Notes, bool SubmitImmediately = false);

public sealed record ConfirmSettlementRequest(DateOnly ActualSettlementDate, string? SettlementReference, bool ExportPtp = false);

// =========================================================================
// Corporate Action, Exercise & Asset Movement
// =========================================================================
public sealed record MiCorporateActionEntitlementDto(
    Guid Id, Guid FundId, string FundCode, decimal EligibleQuantity,
    decimal GrossEntitlementAmount, decimal TaxAmount, decimal NetEntitlementAmount, decimal AdditionalUnits);

public sealed record MiCorporateActionDto(
    Guid Id, Guid InstrumentId, string InstrumentCode, string InstrumentName, MiCorporateActionType ActionType,
    DateOnly CumDate, DateOnly ExDate, DateOnly RecordingDate, DateOnly PaymentDate,
    decimal? RatioNumerator, decimal? RatioDenominator, decimal AmountPerUnit, decimal TaxRatePct,
    bool AccountingGenerated, string? Notes, IReadOnlyList<MiCorporateActionEntitlementDto> Entitlements, MiApprovableMeta Workflow);

public sealed record CreateMiCorporateActionRequest(
    Guid InstrumentId, MiCorporateActionType ActionType, DateOnly CumDate, DateOnly ExDate, DateOnly RecordingDate, DateOnly PaymentDate,
    decimal? RatioNumerator, decimal? RatioDenominator, decimal AmountPerUnit, decimal TaxRatePct, string? Notes,
    Guid? SampleFundId, decimal? SampleEligibleQuantity, bool SubmitImmediately = false);

public sealed record MiExerciseDto(
    Guid Id, DateOnly ExerciseDate, Guid FundId, string FundCode,
    Guid SourceInstrumentId, string SourceInstrumentCode, Guid TargetInstrumentId, string TargetInstrumentCode,
    decimal ExerciseQuantity, decimal ExercisePrice, decimal TotalExerciseAmount, string? Notes, MiApprovableMeta Workflow);

public sealed record CreateMiExerciseRequest(
    DateOnly ExerciseDate, Guid FundId, Guid SourceInstrumentId, Guid TargetInstrumentId,
    decimal ExerciseQuantity, decimal ExercisePrice, string? Notes, bool SubmitImmediately = false);

public sealed record MiAssetMovementDto(
    Guid Id, DateOnly MovementDate, Guid FromFundId, string FromFundCode, Guid ToFundId, string ToFundCode,
    Guid InstrumentId, string InstrumentCode, MiInstrumentGroup InstrumentGroup,
    decimal CurrentBalanceUnits, decimal MovePercentage, decimal MoveUnits, decimal ValuationPrice, decimal MoveValue,
    string? Reason, MiApprovableMeta Workflow);

public sealed record CreateMiAssetMovementRequest(
    DateOnly MovementDate, Guid FromFundId, Guid ToFundId, Guid InstrumentId,
    decimal CurrentBalanceUnits, decimal MovePercentage, decimal ValuationPrice, string? Reason, bool SubmitImmediately = false);
