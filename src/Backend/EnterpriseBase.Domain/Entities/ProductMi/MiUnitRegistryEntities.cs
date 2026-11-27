using EnterpriseBase.Domain.Common;

namespace EnterpriseBase.Domain.Entities.ProductMi;

// =========================================================================
// Cluster C — Unit Registry Core, APERD, Distributed Income, FCP & Reconcile
// =========================================================================

public class MiRegularInstructionProject : ApprovableEntity<Guid>
{
    public string ProjectCode { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public Guid? BankId { get; set; } // Freedcamp #63818937
    public MiBank? Bank { get; set; }
    public string? Description { get; set; }

    public ICollection<MiRegularInstruction> Instructions { get; set; } = [];
}

public class MiRegularInstruction : ApprovableEntity<Guid>
{
    public Guid FundClientId { get; set; }
    public MiFundClient FundClient { get; set; } = null!;
    public Guid FundId { get; set; }
    public MiFund Fund { get; set; } = null!;
    public Guid? FundCashAccountId { get; set; }
    public MiFundCashAccount? FundCashAccount { get; set; }
    public Guid? ProjectId { get; set; }
    public MiRegularInstructionProject? Project { get; set; }

    public MiUnitTransactionType TransactionType { get; set; } = MiUnitTransactionType.Subscription;
    public DateOnly StartDate { get; set; }
    public DateOnly ExpirationDate { get; set; }
    public int DebitDayOfMonth { get; set; } = 1;
    public decimal GrossAmount { get; set; } // decimal(22,4)
    public MiFeeType FeeType { get; set; } = MiFeeType.Percent;
    public decimal FeeValue { get; set; } // Percent or Fixed Amount
    public decimal NetAmount { get; set; } // decimal(22,4) — Freedcamp #63816910
    public DateOnly? LastGeneratedDate { get; set; }
    public int GeneratedCount { get; set; }
    public bool IsActive { get; set; } = true;
    public string? Notes { get; set; }
}

public class MiAperdImportBatch : AuditableEntity<Guid>
{
    public string BatchNumber { get; set; } = string.Empty;
    public DateOnly ValueDate { get; set; }
    public string SellingAgentCode { get; set; } = string.Empty;
    public string? FileName { get; set; }
    public int TotalRows { get; set; }
    public int ValidRows { get; set; }
    public int PromotedRows { get; set; }
    public int FailedRows { get; set; }
    public string? Notes { get; set; }

    public ICollection<MiAperdTransactionStaging> Rows { get; set; } = [];
}

public class MiAperdTransactionStaging : AuditableEntity<Guid>
{
    public Guid BatchId { get; set; }
    public MiAperdImportBatch Batch { get; set; } = null!;
    public DateOnly ValueDate { get; set; }
    public DateOnly? PaymentDate { get; set; } // Freedcamp #63172256
    public string SellingAgentCode { get; set; } = string.Empty;
    public string SaReferenceNo { get; set; } = string.Empty;
    public string? ReferenceNo { get; set; } // S-INVEST Reference No (#63172256)
    public string FundCode { get; set; } = string.Empty;
    public Guid? ResolvedFundId { get; set; }
    public MiFund? ResolvedFund { get; set; }
    public string? CounterpartFundCode { get; set; } // For APERD Switching
    public Guid? ResolvedCounterpartFundId { get; set; }

    public string? ClientSid { get; set; }
    public string? IfuaNo { get; set; }
    public Guid? ResolvedFundClientId { get; set; }
    public MiFundClient? ResolvedFundClient { get; set; }

    public MiUnitTransactionType TransactionType { get; set; } = MiUnitTransactionType.Subscription;
    public decimal GrossAmount { get; set; }
    public decimal FeePct { get; set; } // Freedcamp #63172256 / #71811324
    public decimal FeeAmount { get; set; }
    public decimal NetAmount { get; set; }
    public decimal? UnitAmount { get; set; }
    public string PaymentStatus { get; set; } = "PAID";
    public MiAperdStagingStatus ProcessingStatus { get; set; } = MiAperdStagingStatus.Staged;
    public string? ValidationError { get; set; }
    public Guid? PromotedUnitTransactionId { get; set; }
}

/// <summary>
/// Unified Investor Unit Transaction table for Direct, APERD, and RegularInstruction channels.
/// Replaces 6 duplicated legacy tables (ClientSubscription/Redemption/Switching + ...APERD).
/// </summary>
public class MiUnitTransaction : ApprovableEntity<Guid>
{
    public DateOnly EntryDate { get; set; }
    public DateOnly NavDate { get; set; }
    public DateOnly? PaymentDate { get; set; }

    public MiUnitTransactionType TransactionType { get; set; } = MiUnitTransactionType.Subscription;
    public MiUnitTransactionChannel TransactionChannel { get; set; } = MiUnitTransactionChannel.Direct;

    public Guid FundId { get; set; }
    public MiFund Fund { get; set; } = null!;
    public Guid? FundCashAccountId { get; set; }
    public MiFundCashAccount? FundCashAccount { get; set; }

    // For Switching (links SwitchingOut <-> SwitchingIn atomically)
    public Guid? CounterpartFundId { get; set; }
    public MiFund? CounterpartFund { get; set; }
    public Guid? CounterpartCashAccountId { get; set; }
    public MiFundCashAccount? CounterpartCashAccount { get; set; }
    public Guid? LinkedSwitchPairId { get; set; }

    // For Unit Transfer / Inheritance split (1 Source OUT -> 1..N Recipient IN)
    public Guid? TransferGroupId { get; set; }
    public string? TransferDirection { get; set; } // "OUT" | "IN"
    public Guid? CounterpartClientId { get; set; }
    public MiFundClient? CounterpartClient { get; set; }

    public Guid FundClientId { get; set; }
    public MiFundClient FundClient { get; set; } = null!;
    public Guid? ClientBankAccountId { get; set; }
    public MiFundClientBankAccount? ClientBankAccount { get; set; }
    public Guid? AgentId { get; set; }
    public MiAgent? Agent { get; set; }
    public Guid CurrencyId { get; set; }
    public MiCurrency Currency { get; set; } = null!;

    public MiUnitInputMode InputMode { get; set; } = MiUnitInputMode.Amount;
    public decimal GrossAmount { get; set; } // decimal(22,4)
    public MiFeeType FeeType { get; set; } = MiFeeType.Percent;
    public MiFeeCalculationType FeeCalculationType { get; set; } = MiFeeCalculationType.Include;
    public decimal FeePct { get; set; }
    public decimal FeeAmount { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal NetAmount { get; set; }
    public decimal TotalCashAmount { get; set; }

    public decimal NavPerUnit { get; set; } // decimal(24,10)
    public decimal EstimatedUnits { get; set; } // decimal(24,10)
    public decimal SettledUnits { get; set; } // decimal(24,10)

    public string? PaymentMethod { get; set; } // Transfer, VirtualAccount, Autodebit, InternalSwitch
    public string? TransferType { get; set; } // RTGS, SKN, BI-FAST, Overbooking
    public string? SinvestReference { get; set; }
    public string? Description { get; set; }

    // Compliance & Risk Pre-Check flags (never blocks Draft save like legacy bug #64641342)
    public bool IsHighRiskBreached { get; set; }
    public string? BreachReason { get; set; }

    // Posting & Revise Lifecycle + SubType + Cross-Links (Freedcamp #69796994, #71810030, #71811181)
    public string TransactionSubType { get; set; } = "Ordinary"; // Ordinary | TransferUnit | Dividend | DividendCash
    public MiPostingStatus PostingStatus { get; set; } = MiPostingStatus.Draft;
    public DateTime? PostedAt { get; set; }
    public string? PostedBy { get; set; }
    public DateTime? RevisedAt { get; set; }
    public string? RevisedBy { get; set; }
    public Guid? DistributedIncomeId { get; set; }
    public MiDistributedIncome? DistributedIncome { get; set; }
    public Guid? RegularInstructionId { get; set; }
    public MiRegularInstruction? RegularInstruction { get; set; }

    public Guid? AperdStagingId { get; set; }
}

public class MiDistributedIncome : ApprovableEntity<Guid>
{
    public Guid FundId { get; set; }
    public MiFund Fund { get; set; } = null!;

    public DateOnly CumDate { get; set; }
    public DateOnly ExDate { get; set; }
    public DateOnly PaymentDate { get; set; }
    public MiDistributionPolicyType DistributionPolicyType { get; set; } = MiDistributionPolicyType.Cash;
    public string DistributionMode { get; set; } = "Confirmed"; // Confirmed | Projection (#66830230)
    public string CalculationBasis { get; set; } = "PerUnit"; // PerUnit | TotalCash (#63792835)
    public DateOnly NavDate { get; set; }
    public decimal NavPerUnit { get; set; } // decimal(24,10)
    public decimal EligibleUnitPosition { get; set; } // decimal(24,10)
    public decimal TotalCashAmount { get; set; } // decimal(22,4)
    public decimal IncomePerUnit { get; set; } // decimal(24,10)
    public decimal? CashThresholdAmount { get; set; } // Optional: If > threshold then Cash, else Reinvest

    public MiPostingStatus PostingStatus { get; set; } = MiPostingStatus.Draft;
    public DateTime? PostedAt { get; set; }
    public string? PostedBy { get; set; }
    public DateTime? RevisedAt { get; set; }
    public string? RevisedBy { get; set; }
    public string? Notes { get; set; }

    public ICollection<MiDistributedIncomeAllocation> Allocations { get; set; } = [];
}

public class MiDistributedIncomeAllocation : AuditableEntity<Guid>
{
    public Guid DistributedIncomeId { get; set; }
    public MiDistributedIncome DistributedIncome { get; set; } = null!;
    public Guid FundClientId { get; set; }
    public MiFundClient FundClient { get; set; } = null!;

    public decimal EligibleUnits { get; set; } // decimal(24,10)
    public decimal GrossIncomeAmount { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal NetIncomeAmount { get; set; }
    public MiDistributionPolicyType PayoutMode { get; set; } = MiDistributionPolicyType.Cash;
    public decimal ReinvestedUnits { get; set; } // decimal(24,10)
}

/// <summary>
/// Unified Fund Client Position (FCP) supporting both Direct and APERD position scopes.
/// </summary>
public class MiUnitClientPosition : AuditableEntity<Guid>
{
    public DateOnly PositionDate { get; set; }
    public MiSalesChannel PositionScope { get; set; } = MiSalesChannel.Direct;
    public Guid FundId { get; set; }
    public MiFund Fund { get; set; } = null!;
    public Guid FundClientId { get; set; }
    public MiFundClient FundClient { get; set; } = null!;

    public decimal OpeningUnits { get; set; } // decimal(24,10)
    public decimal SubscriptionUnits { get; set; }
    public decimal RedemptionUnits { get; set; }
    public decimal SwitchInUnits { get; set; }
    public decimal SwitchOutUnits { get; set; }
    public decimal DividendUnits { get; set; }
    public decimal ClosingUnits { get; set; } // decimal(24,10)

    public decimal NavPerUnit { get; set; } // decimal(24,10)
    public decimal MarketValue { get; set; } // decimal(22,4)
    public decimal AverageUnitCostNav { get; set; } // decimal(24,10)
    public string? BatchTag { get; set; }
}

public class MiUnitFeeSummary : AuditableEntity<Guid>
{
    public DateOnly PeriodFrom { get; set; }
    public DateOnly PeriodTo { get; set; }
    public DateOnly PositionDate { get; set; }
    public Guid FundId { get; set; }
    public MiFund Fund { get; set; } = null!;
    public Guid FundClientId { get; set; }
    public MiFundClient FundClient { get; set; } = null!;
    public Guid? AgentId { get; set; }
    public MiAgent? Agent { get; set; }

    public decimal ClosingUnits { get; set; } // decimal(24,10)
    public decimal AumValue { get; set; } // decimal(22,4)
    public decimal ManagementFeePct { get; set; }
    public decimal ManagementFeeAmount { get; set; } // decimal(22,4)
    public decimal SharingFeePct { get; set; }
    public decimal SharingFeeAmount { get; set; } // decimal(22,4)
    public string FeeScope { get; set; } = "Direct"; // Direct | InDirect (#66533215 / #66533218)
    public bool UseDsc { get; set; } // Freedcamp #73672895 / #73673019
    public int? DscHoldingDays { get; set; }
    public decimal DscFeePct { get; set; }
    public decimal DscFeeAmount { get; set; }
    public string? BatchTag { get; set; }
}

public class MiUnitReconcileBatch : AuditableEntity<Guid>
{
    public string BatchNumber { get; set; } = string.Empty;
    public DateOnly AsOfDate { get; set; }
    public MiUnitReconcileSource SourceType { get; set; } = MiUnitReconcileSource.IFUA;
    public int TotalItems { get; set; }
    public int MatchedCount { get; set; }
    public int VarianceCount { get; set; }
    public int AdjustedCount { get; set; }
    public string? Notes { get; set; }

    public ICollection<MiUnitReconcileItem> Items { get; set; } = [];
}

public class MiUnitReconcileItem : AuditableEntity<Guid>
{
    public Guid BatchId { get; set; }
    public MiUnitReconcileBatch Batch { get; set; } = null!;
    public Guid FundId { get; set; }
    public MiFund Fund { get; set; } = null!;
    public Guid FundClientId { get; set; }
    public MiFundClient FundClient { get; set; } = null!;

    public string? ExternalAccountRef { get; set; } // IFUA or SA Client Code
    public decimal InternalUnits { get; set; } // decimal(24,10)
    public decimal ExternalUnits { get; set; } // decimal(24,10)
    public decimal VarianceUnits { get; set; } // decimal(24,10)
    public decimal AdjustmentUnits { get; set; } // decimal(24,10) — Freedcamp #63175393
    public MiReconcileMatchStatus MatchStatus { get; set; } = MiReconcileMatchStatus.Matched;
    public string? AdjustmentRemarks { get; set; }
    public DateTime? AdjustedAt { get; set; }
    public string? AdjustedBy { get; set; }
}
