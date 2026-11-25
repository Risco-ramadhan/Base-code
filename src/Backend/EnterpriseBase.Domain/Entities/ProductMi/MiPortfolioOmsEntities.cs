using EnterpriseBase.Domain.Common;

namespace EnterpriseBase.Domain.Entities.ProductMi;

// =========================================================================
// Cluster D — Front Office OMS, Pre-Trade Compliance, Dealing, Settlement,
//             Corporate Action, Exercise, Asset Movement & Risk/AML Alerts
// =========================================================================

public class MiFundExposureLimit : ApprovableEntity<Guid>
{
    public Guid? FundId { get; set; } // null = Global default rule across all funds
    public MiFund? Fund { get; set; }
    public MiExposureRuleCategory RuleCategory { get; set; } = MiExposureRuleCategory.SingleIssuer;
    public string TargetCode { get; set; } = string.Empty; // e.g. "ISSUER_MAX", "Equity", "Bond", "CASH"
    public string? MinRating { get; set; }
    public decimal? MinPct { get; set; }
    public decimal? MaxPct { get; set; }
    public bool IsHardBlock { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public string? Notes { get; set; }
}

/// <summary>
/// Normalized Investment Order Header replacing the monolithic legacy INVESTMENT table.
/// Instrument-specific attributes live in 1-to-1 extension tables below.
/// </summary>
public class MiInvestmentOrder : ApprovableEntity<Guid>
{
    public DateOnly OrderDate { get; set; }
    public DateOnly ValueDate { get; set; }
    public Guid FundId { get; set; }
    public MiFund Fund { get; set; } = null!;
    public Guid? FundCashAccountId { get; set; }
    public MiFundCashAccount? FundCashAccount { get; set; }
    public Guid InstrumentId { get; set; }
    public MiInstrument Instrument { get; set; } = null!;
    public Guid CurrencyId { get; set; }
    public MiCurrency Currency { get; set; } = null!;

    public MiInstrumentGroup InstrumentGroup { get; set; } = MiInstrumentGroup.Equity;
    public MiOrderAction OrderAction { get; set; } = MiOrderAction.Buy;
    public MiOrderInputMethod InputMethod { get; set; } = MiOrderInputMethod.Lot;

    public decimal OrderQuantity { get; set; } // decimal(24,10) — shares / nominal / units
    public decimal TargetPrice { get; set; } // decimal(24,10)
    public decimal OrderGrossAmount { get; set; } // decimal(22,4)

    // Point-in-time Front Office KPI snapshots
    public decimal CashAvailableSnapshot { get; set; }
    public decimal AumNettSnapshot { get; set; }

    public MiDealingStatus DealingStatus { get; set; } = MiDealingStatus.Open;
    public MiSettlementStatus SettlementStatus { get; set; } = MiSettlementStatus.Pending;

    public bool IsExposureBreached { get; set; }
    public string? BreachNotes { get; set; }
    public string? Remarks { get; set; }

    public MiOrderEquityDetail? EquityDetail { get; set; }
    public MiOrderBondDetail? BondDetail { get; set; }
    public MiOrderTimeDepositDetail? TimeDepositDetail { get; set; }
    public MiOrderMutualFundDetail? MutualFundDetail { get; set; }
    public ICollection<MiInvestmentExecution> Executions { get; set; } = [];
}

public class MiOrderEquityDetail : BaseEntity<Guid>
{
    public Guid InvestmentOrderId { get; set; }
    public MiInvestmentOrder InvestmentOrder { get; set; } = null!;
    public decimal OrderLots { get; set; } // decimal(24,10)
    public MiBoardType BoardType { get; set; } = MiBoardType.RG;
    public bool IsOffshore { get; set; }
    public Guid? FxCurrencyId { get; set; }
    public MiCurrency? FxCurrency { get; set; }
    public decimal? FxRate { get; set; } // decimal(24,10)
    public Guid? IndicativeBrokerId { get; set; }
    public MiCounterpart? IndicativeBroker { get; set; }
}

public class MiOrderBondDetail : BaseEntity<Guid>
{
    public Guid InvestmentOrderId { get; set; }
    public MiInvestmentOrder InvestmentOrder { get; set; } = null!;
    public MiInstrumentSubType BondSubType { get; set; } = MiInstrumentSubType.GovBond; // GovBond, CorpBond, SRBI, Sukuk
    public decimal NominalAmount { get; set; } // decimal(22,4)
    public decimal CleanPrice { get; set; } // decimal(24,10) e.g. 99.8425
    public decimal? YieldPct { get; set; }
    public int AccruedDays { get; set; }
    public decimal AccruedInterest { get; set; }
    public bool IsNettMode { get; set; }
    public bool IsCrossFund { get; set; }
    public Guid? CounterpartFundId { get; set; }
    public MiFund? CounterpartFund { get; set; }
}

public class MiOrderTimeDepositDetail : BaseEntity<Guid>
{
    public Guid InvestmentOrderId { get; set; }
    public MiInvestmentOrder InvestmentOrder { get; set; } = null!;
    public Guid BankId { get; set; }
    public MiBank Bank { get; set; } = null!;
    public Guid? BankBranchId { get; set; }
    public MiBankBranch? BankBranch { get; set; }
    public Guid? ParentDepositOrderId { get; set; } // Links Rollover / Liquidate to original placement
    public decimal PrincipalAmount { get; set; } // decimal(22,4)
    public decimal InterestRatePct { get; set; }
    public MiInterestDaysBasis InterestDaysBasis { get; set; } = MiInterestDaysBasis.Actual365;
    public DateOnly PlacementDate { get; set; }
    public DateOnly MaturityDate { get; set; }
    public int TenorDays { get; set; }
    public MiInterestPaymentType InterestPaymentType { get; set; } = MiInterestPaymentType.Maturity;
    /// <summary>
    /// Enforced to 0 automatically for Liquidate orders (fixes legacy bug #65335409).
    /// </summary>
    public decimal AmountToTransfer { get; set; }
}

public class MiOrderMutualFundDetail : BaseEntity<Guid>
{
    public Guid InvestmentOrderId { get; set; }
    public MiInvestmentOrder InvestmentOrder { get; set; } = null!;
    public decimal EstimatedNav { get; set; } // decimal(24,10)
    public decimal EstimatedUnits { get; set; } // decimal(24,10)
    public decimal FeePct { get; set; }
    public decimal FeeAmount { get; set; }
}

/// <summary>
/// Dealing Instruction execution record supporting partial fills, multi-broker split,
/// automatic commission/tax calculation, and Bond acquisition tax history.
/// </summary>
public class MiInvestmentExecution : ApprovableEntity<Guid>
{
    public Guid InvestmentOrderId { get; set; }
    public MiInvestmentOrder InvestmentOrder { get; set; } = null!;
    public Guid CounterpartId { get; set; } // Executing Broker or Bank
    public MiCounterpart Counterpart { get; set; } = null!;
    public Guid? CounterpartCommissionId { get; set; }
    public MiCounterpartCommission? CounterpartCommission { get; set; }

    public DateOnly DealDate { get; set; }
    public decimal DonePrice { get; set; } // decimal(24,10)
    public decimal DoneLot { get; set; } // decimal(24,10)
    public decimal DoneVolume { get; set; } // decimal(24,10) — auto DoneLot * LotSize for Equity
    public decimal PrincipalAmount { get; set; } // decimal(22,4)

    // Bond acquisition tax data (replaces InvestmentTaxDataAcq)
    public DateOnly? AcqDate { get; set; }
    public decimal? AcqPrice { get; set; }
    public decimal? AcqVolume { get; set; }

    // Computed fees & taxes
    public decimal CommissionAmount { get; set; }
    public decimal LevyAmount { get; set; }
    public decimal KpeiAmount { get; set; }
    public decimal VatAmount { get; set; }
    public decimal WhtAmount { get; set; }
    public decimal CapitalGainTaxAmount { get; set; }
    public decimal NetProceeds { get; set; } // Total cash debit (Buy) or credit (Sell)
    public string? BrokerReference { get; set; }

    public ICollection<MiInvestmentSettlement> Settlements { get; set; } = [];
}

public class MiInvestmentSettlement : ApprovableEntity<Guid>
{
    public Guid InvestmentExecutionId { get; set; }
    public MiInvestmentExecution InvestmentExecution { get; set; } = null!;
    public DateOnly ScheduledSettlementDate { get; set; }
    public DateOnly? ActualSettlementDate { get; set; }
    public MiSettlementMode SettlementMode { get; set; } = MiSettlementMode.DVP;
    public Guid? FundCashAccountId { get; set; }
    public MiFundCashAccount? FundCashAccount { get; set; }
    public decimal SettlementAmount { get; set; } // decimal(22,4)
    public bool IsMaturedDeposit { get; set; }
    public DateTime? PtpExportedAt { get; set; }
    public MiSettlementStatus SettlementStatus { get; set; } = MiSettlementStatus.Pending;
    public string? SettlementReference { get; set; }
    public string? Notes { get; set; }
}

public class MiCorporateAction : ApprovableEntity<Guid>
{
    public Guid InstrumentId { get; set; }
    public MiInstrument Instrument { get; set; } = null!;
    public MiCorporateActionType ActionType { get; set; } = MiCorporateActionType.CashDividend;
    public DateOnly CumDate { get; set; }
    public DateOnly ExDate { get; set; }
    public DateOnly RecordingDate { get; set; }
    public DateOnly PaymentDate { get; set; }
    public decimal? RatioNumerator { get; set; }
    public decimal? RatioDenominator { get; set; }
    public decimal AmountPerUnit { get; set; } // decimal(24,10)
    public decimal TaxRatePct { get; set; }
    public bool AccountingGenerated { get; set; }
    public string? Notes { get; set; }

    public ICollection<MiCorporateActionEntitlement> Entitlements { get; set; } = [];
}

public class MiCorporateActionEntitlement : AuditableEntity<Guid>
{
    public Guid CorporateActionId { get; set; }
    public MiCorporateAction CorporateAction { get; set; } = null!;
    public Guid FundId { get; set; }
    public MiFund Fund { get; set; } = null!;
    public decimal EligibleQuantity { get; set; } // decimal(24,10)
    public decimal GrossEntitlementAmount { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal NetEntitlementAmount { get; set; }
    public decimal AdditionalUnits { get; set; } // For stock dividend / split / bonus
}

public class MiExercise : ApprovableEntity<Guid>
{
    public DateOnly ExerciseDate { get; set; }
    public Guid FundId { get; set; }
    public MiFund Fund { get; set; } = null!;
    public Guid SourceInstrumentId { get; set; } // Rights / Warrant
    public MiInstrument SourceInstrument { get; set; } = null!;
    public Guid TargetInstrumentId { get; set; } // Resulting Stock / Bond
    public MiInstrument TargetInstrument { get; set; } = null!;
    public decimal ExerciseQuantity { get; set; }
    public decimal ExercisePrice { get; set; }
    public decimal TotalExerciseAmount { get; set; }
    public string? Notes { get; set; }
}

/// <summary>
/// Partial or full asset transfer / balance adjustment between Funds or Instruments (Freedcamp #68356010).
/// </summary>
public class MiAssetMovement : ApprovableEntity<Guid>
{
    public DateOnly MovementDate { get; set; }
    public Guid FromFundId { get; set; }
    public MiFund FromFund { get; set; } = null!;
    public Guid ToFundId { get; set; }
    public MiFund ToFund { get; set; } = null!;
    public Guid InstrumentId { get; set; }
    public MiInstrument Instrument { get; set; } = null!;
    public MiInstrumentGroup InstrumentGroup { get; set; } = MiInstrumentGroup.Equity;
    public decimal CurrentBalanceUnits { get; set; } // decimal(24,10)
    public decimal MovePercentage { get; set; } // e.g. 50.0000%
    public decimal MoveUnits { get; set; } // decimal(24,10)
    public decimal ValuationPrice { get; set; } // decimal(24,10)
    public decimal MoveValue { get; set; } // decimal(22,4)
    public string? Reason { get; set; }
}

public class MiHighRiskAlert : AuditableEntity<Guid>
{
    public DateTime AlertDate { get; set; } = DateTime.UtcNow;
    public string AlertSource { get; set; } = "OMS_PRETRADE"; // OMS_PRETRADE, UR_TRANSACTION, WATCHLIST
    public string AlertCategory { get; set; } = string.Empty; // ExposureBreach, RiskMismatch, BlacklistHit
    public string ReferenceEntityType { get; set; } = string.Empty;
    public Guid? ReferenceEntityId { get; set; }
    public string? ReferenceDocNo { get; set; }
    public Guid? FundId { get; set; }
    public MiFund? Fund { get; set; }
    public Guid? FundClientId { get; set; }
    public MiFundClient? FundClient { get; set; }
    public string TriggerReason { get; set; } = string.Empty;
    public MiAlertResolutionStatus ResolutionStatus { get; set; } = MiAlertResolutionStatus.Open;
    public string? ResolutionNotes { get; set; }
    public string? ResolvedBy { get; set; }
    public DateTime? ResolvedAt { get; set; }
}

public class MiAmlTransactionAlert : AuditableEntity<Guid>
{
    public DateTime AlertDate { get; set; } = DateTime.UtcNow;
    public Guid? FundId { get; set; }
    public MiFund? Fund { get; set; }
    public Guid? FundClientId { get; set; }
    public MiFundClient? FundClient { get; set; }
    public string AmlRuleCode { get; set; } = string.Empty; // e.g. CASH_THRESHOLD_500M, STRUCTURING, PEP_ACTIVITY
    public decimal TransactionAmount { get; set; } // decimal(22,4)
    public string TriggerSummary { get; set; } = string.Empty;
    public MiAlertResolutionStatus ResolutionStatus { get; set; } = MiAlertResolutionStatus.Open;
    public string? ResolutionNotes { get; set; }
    public string? ResolvedBy { get; set; }
    public DateTime? ResolvedAt { get; set; }
}
