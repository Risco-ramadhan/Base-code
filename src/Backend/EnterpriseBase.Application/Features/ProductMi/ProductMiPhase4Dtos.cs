using EnterpriseBase.Domain.Entities.ProductMi;

namespace EnterpriseBase.Application.Features.ProductMi;

// =========================================================================
// EOD Batch Runs, Portfolio Valuation & Close NAV
// =========================================================================
public sealed record MiEodBatchRunDto(
    Guid Id, string BatchNumber, DateOnly ValuationDate, Guid? FundId, string? FundCode,
    MiEodBatchScope BatchScope, MiEodBatchStatus RunStatus, string StepSummaryJson, string? LogMessages,
    string? VoidReason, string? VoidedBy, DateTime? VoidedAt, DateTime CreatedAt);

public sealed record RunEodRequest(DateOnly ValuationDate, Guid? FundId, MiEodBatchScope BatchScope);
public sealed record VoidEodBatchRequest(string Reason);

public sealed record MiPortfolioValuationDto(
    Guid Id, Guid? EodBatchRunId, DateOnly ValuationDate, Guid FundId, string FundCode,
    Guid InstrumentId, string InstrumentCode, string InstrumentName, MiInstrumentGroup InstrumentGroup,
    decimal HoldingUnits, decimal AvgCostPrice, decimal AvgFxRate, decimal MarketClosePrice,
    decimal MarketValueBase, decimal UnrealizedGainLoss, decimal AccruedCouponOrInterest);

public sealed record MiCloseNavDto(
    Guid Id, Guid? EodBatchRunId, DateOnly NavDate, Guid FundId, string FundCode, string FundName,
    decimal TotalAssets, decimal TotalLiabilities, decimal NetAssetValue, decimal OutstandingUnits,
    decimal NavPerUnit, MiNavSource NavSource, bool IsSyncedToClosePrice, string? Notes, MiApprovableMeta Workflow);

public sealed record SaveMiCloseNavRequest(
    DateOnly NavDate, Guid FundId, decimal TotalAssets, decimal TotalLiabilities,
    decimal OutstandingUnits, MiNavSource NavSource, string? Notes, bool SubmitImmediately = false);

// =========================================================================
// COA Mapping & Fund Journal
// =========================================================================
public sealed record MiChartOfAccountMappingDto(
    Guid Id, Guid? CustodianBankId, string? CustodianBankCode, string CustodianAccountCode, string CustodianAccountName,
    string InternalAccountCode, string InternalAccountName, MiNormalBalance NormalBalance,
    decimal ToleranceAmount, MiJournalEventCode? JournalEventCode, bool IsActive, MiApprovableMeta Workflow);

public sealed record SaveMiCoaMappingRequest(
    Guid? CustodianBankId, string CustodianAccountCode, string CustodianAccountName,
    string InternalAccountCode, string InternalAccountName, MiNormalBalance NormalBalance,
    decimal ToleranceAmount, MiJournalEventCode? JournalEventCode, bool IsActive, bool SubmitImmediately = false);

public sealed record MiJournalLineDto(
    Guid Id, int LineNo, string InternalAccountCode, string AccountName,
    decimal DebitAmount, decimal CreditAmount, Guid CurrencyId, string CurrencyCode, decimal FxRate, decimal BaseAmount);

public sealed record MiJournalHeaderDto(
    Guid Id, string JournalNumber, Guid? EodBatchRunId, DateOnly PostingDate, Guid FundId, string FundCode,
    MiJournalEventCode JournalEventCode, string? SourceEntityType, string Description,
    decimal TotalDebit, decimal TotalCredit, bool IsReversal, Guid? ReversedJournalId,
    DateTime CreatedAt, IReadOnlyList<MiJournalLineDto> Lines);

public sealed record ReverseJournalRequest(string Reason);

// =========================================================================
// TB Reconcile with Bank Kustodian & Period Lock
// =========================================================================
public sealed record MiTbReconcileItemDto(
    Guid Id, string InternalAccountCode, string AccountName, string? CustodianAccountCode,
    decimal GlBalance, decimal BkBalance, decimal Variance, decimal ToleranceAmount, MiTbMatchStatus MatchStatus);

public sealed record MiTbReconcileBatchDto(
    Guid Id, DateOnly ValueDate, Guid CustodianBankId, string CustodianBankName,
    Guid FundId, string FundCode, string FundName, bool IsMultishareParent,
    int TotalAccounts, int MatchedCount, int WithinToleranceCount, int MismatchCount,
    string? Notes, IReadOnlyList<MiTbReconcileItemDto> Items, MiApprovableMeta Workflow);

public sealed record TbImportLineInput(string CustodianAccountCode, decimal BkBalance);
public sealed record RunTbReconcileRequest(
    DateOnly ValueDate, Guid CustodianBankId, Guid FundId, string? Notes,
    IReadOnlyList<TbImportLineInput> BkLines, bool SubmitImmediately = false);

public sealed record MiTbReconcileLockDto(
    Guid Id, DateOnly ValueDate, Guid FundId, string FundCode, bool IsLocked,
    DateTime? LockedAt, string? LockedBy, DateTime? UnlockedAt, string? UnlockedBy, string? Remarks);

public sealed record ToggleTbLockRequest(DateOnly ValueDate, Guid FundId, bool IsLocked, string Remarks);

// =========================================================================
// Regulatory & Executive Reports
// =========================================================================
public sealed record MiRiskProfileMonitoringRowDto(
    string? SidNumber, string? IfuaNumber, string ClientCode, string ClientName,
    string FundCode, string? InvestorRiskProfile, string? FundRiskProfile,
    decimal UnitPosition, decimal CashPosition, bool IsRiskMismatch);

public sealed record MiPvrReportRowDto(
    DateOnly ValuationDate, string FundCode, string InstrumentCode, string InstrumentName, string InstrumentGroup,
    decimal HoldingUnits, decimal AvgCostPrice, decimal AvgFxRate, decimal MarketClosePrice,
    decimal MarketValueBase, decimal UnrealizedGainLoss, decimal WeightPct);

public sealed record MiTrialBalanceRowDto(
    string FundCode, string InternalAccountCode, string AccountName,
    decimal TotalDebit, decimal TotalCredit, decimal NetBalance);
