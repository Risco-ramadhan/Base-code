using EnterpriseBase.Domain.Common;

namespace EnterpriseBase.Domain.Entities.ProductMi;

// =========================================================================
// Cluster E — Middle/Back Office: EOD Trails, Portfolio Valuation,
//             Close NAV, Dynamic COA / Fund Journal & TB Reconcile with BK
// =========================================================================

/// <summary>
/// Immutable versioned unit-of-work for daily EOD execution.
/// Replaces fragile legacy EndDayTrails void/revise logic by tagging all downstream
/// valuations, NAVs, and journals with EodBatchRunId.
/// </summary>
public class MiEodBatchRun : AuditableEntity<Guid>
{
    public string BatchNumber { get; set; } = string.Empty;
    public DateOnly ValuationDate { get; set; }
    public Guid? FundId { get; set; } // null = All active funds
    public MiFund? Fund { get; set; }
    public MiEodBatchScope BatchScope { get; set; } = MiEodBatchScope.FullEod;
    public MiEodBatchStatus RunStatus { get; set; } = MiEodBatchStatus.Completed;
    public string StepSummaryJson { get; set; } = "{}";
    public string? LogMessages { get; set; }
    public Guid? SupersededByBatchId { get; set; }
    public string? VoidReason { get; set; }
    public string? VoidedBy { get; set; }
    public DateTime? VoidedAt { get; set; }
}

public class MiPortfolioValuation : AuditableEntity<Guid>
{
    public Guid? EodBatchRunId { get; set; }
    public MiEodBatchRun? EodBatchRun { get; set; }
    public DateOnly ValuationDate { get; set; }
    public Guid FundId { get; set; }
    public MiFund Fund { get; set; } = null!;
    public Guid InstrumentId { get; set; }
    public MiInstrument Instrument { get; set; } = null!;

    public decimal HoldingUnits { get; set; } // decimal(24,10)
    public decimal AvgCostPrice { get; set; } // decimal(24,10)
    public decimal AvgFxRate { get; set; } = 1.0000000000m; // decimal(24,10)
    public decimal MarketClosePrice { get; set; } // decimal(24,10)
    public decimal MarketValueBase { get; set; } // decimal(22,4)
    public decimal UnrealizedGainLoss { get; set; } // decimal(22,4)
    public decimal AccruedCouponOrInterest { get; set; } // decimal(22,4)
}

public class MiCloseNav : ApprovableEntity<Guid>
{
    public Guid? EodBatchRunId { get; set; }
    public MiEodBatchRun? EodBatchRun { get; set; }
    public DateOnly NavDate { get; set; }
    public Guid FundId { get; set; }
    public MiFund Fund { get; set; } = null!;

    public decimal TotalAssets { get; set; } // decimal(22,4)
    public decimal TotalLiabilities { get; set; } // decimal(22,4)
    public decimal NetAssetValue { get; set; } // AUM Fund — decimal(22,4)
    public decimal OutstandingUnits { get; set; } // decimal(24,10)
    public decimal NavPerUnit { get; set; } // decimal(24,10)
    public MiNavSource NavSource { get; set; } = MiNavSource.Calculated;
    public bool IsSyncedToClosePrice { get; set; }
    public string? Notes { get; set; }
}

public class MiChartOfAccountMapping : ApprovableEntity<Guid>
{
    public Guid? CustodianBankId { get; set; }
    public MiBank? CustodianBank { get; set; }
    public string CustodianAccountCode { get; set; } = string.Empty;
    public string CustodianAccountName { get; set; } = string.Empty;
    public string InternalAccountCode { get; set; } = string.Empty;
    public string InternalAccountName { get; set; } = string.Empty;
    public MiNormalBalance NormalBalance { get; set; } = MiNormalBalance.Debit;
    public decimal ToleranceAmount { get; set; } // decimal(22,4)
    public MiJournalEventCode? JournalEventCode { get; set; }
    public bool IsActive { get; set; } = true;
}

public class MiJournalHeader : AuditableEntity<Guid>
{
    public string JournalNumber { get; set; } = string.Empty;
    public Guid? EodBatchRunId { get; set; }
    public MiEodBatchRun? EodBatchRun { get; set; }
    public DateOnly PostingDate { get; set; }
    public Guid FundId { get; set; }
    public MiFund Fund { get; set; } = null!;
    public MiJournalEventCode JournalEventCode { get; set; } = MiJournalEventCode.SUBS;
    public string? SourceEntityType { get; set; }
    public Guid? SourceEntityId { get; set; }
    public string Description { get; set; } = string.Empty;
    public decimal TotalDebit { get; set; } // Invariant: TotalDebit == TotalCredit
    public decimal TotalCredit { get; set; }
    public bool IsReversal { get; set; }
    public Guid? ReversedJournalId { get; set; }

    public ICollection<MiJournalLine> Lines { get; set; } = [];
}

public class MiJournalLine : BaseEntity<Guid>
{
    public Guid JournalHeaderId { get; set; }
    public MiJournalHeader JournalHeader { get; set; } = null!;
    public int LineNo { get; set; }
    public string InternalAccountCode { get; set; } = string.Empty;
    public string AccountName { get; set; } = string.Empty;
    public decimal DebitAmount { get; set; } // decimal(22,4)
    public decimal CreditAmount { get; set; } // decimal(22,4)
    public Guid CurrencyId { get; set; }
    public MiCurrency Currency { get; set; } = null!;
    public decimal FxRate { get; set; } = 1.0000000000m;
    public decimal BaseAmount { get; set; } // decimal(22,4)
}

public class MiTbReconcileBatch : ApprovableEntity<Guid>
{
    public DateOnly ValueDate { get; set; }
    public Guid CustodianBankId { get; set; }
    public MiBank CustodianBank { get; set; } = null!;
    public Guid FundId { get; set; }
    public MiFund Fund { get; set; } = null!;
    public bool IsMultishareParent { get; set; }
    public int TotalAccounts { get; set; }
    public int MatchedCount { get; set; }
    public int WithinToleranceCount { get; set; }
    public int MismatchCount { get; set; }
    public string? Notes { get; set; }

    public ICollection<MiTbReconcileItem> Items { get; set; } = [];
}

public class MiTbReconcileItem : AuditableEntity<Guid>
{
    public Guid BatchId { get; set; }
    public MiTbReconcileBatch Batch { get; set; } = null!;
    public string InternalAccountCode { get; set; } = string.Empty;
    public string AccountName { get; set; } = string.Empty;
    public string? CustodianAccountCode { get; set; }
    public decimal GlBalance { get; set; } // decimal(22,4)
    public decimal BkBalance { get; set; } // decimal(22,4)
    public decimal Variance { get; set; } // decimal(22,4)
    public decimal ToleranceAmount { get; set; } // decimal(22,4)
    public MiTbMatchStatus MatchStatus { get; set; } = MiTbMatchStatus.Matched;
}

public class MiTbReconcileLock : AuditableEntity<Guid>
{
    public DateOnly ValueDate { get; set; }
    public Guid FundId { get; set; }
    public MiFund Fund { get; set; } = null!;
    public bool IsLocked { get; set; } = true;
    public DateTime? LockedAt { get; set; }
    public string? LockedBy { get; set; }
    public DateTime? UnlockedAt { get; set; }
    public string? UnlockedBy { get; set; }
    public string? Remarks { get; set; }
}
