using EnterpriseBase.Domain.Entities.ProductMi;

namespace EnterpriseBase.Application.Features.ProductMi;

// =========================================================================
// Regular Instructions & Projects
// =========================================================================
public sealed record MiRegularInstructionProjectDto(
    Guid Id, string ProjectCode, string Name, Guid? BankId, string? BankName, string? Description, MiApprovableMeta Workflow);
public sealed record SaveMiRegularInstructionProjectRequest(
    string ProjectCode, string Name, string? Description, bool SubmitImmediately = false, Guid? BankId = null);

public sealed record MiRegularInstructionDto(
    Guid Id, Guid FundClientId, string ClientCode, string ClientName, string? ClientIfua,
    Guid FundId, string FundCode, Guid? FundCashAccountId, string? CashAccountNo,
    Guid? ProjectId, string? ProjectName,
    MiUnitTransactionType TransactionType, DateOnly StartDate, DateOnly ExpirationDate, int DebitDayOfMonth,
    decimal GrossAmount, MiFeeType FeeType, decimal FeeValue, decimal NetAmount,
    DateOnly? LastGeneratedDate, int GeneratedCount, bool IsActive, string? Notes, MiApprovableMeta Workflow);
public sealed record SaveMiRegularInstructionRequest(
    Guid FundClientId, Guid FundId, Guid? FundCashAccountId, Guid? ProjectId,
    MiUnitTransactionType TransactionType, DateOnly StartDate, DateOnly ExpirationDate, int DebitDayOfMonth,
    decimal GrossAmount, MiFeeType FeeType, decimal FeeValue, bool IsActive, string? Notes, bool SubmitImmediately = false);

public sealed record GenerateRegularInstructionRequest(
    DateOnly ExecutionDate, Guid? ProjectId, Guid? FundId, bool SubmitImmediately = false);

public sealed record GenerateRegularInstructionPreviewRowDto(
    Guid RegularInstructionId, string DocumentNumber, DateOnly ExecutionDate,
    string? ProjectName, string? ClientIfua, string ClientCode, string ClientName,
    string FundCode, string CurrencyCode, decimal GrossAmount, decimal FeeAmount, decimal NetAmount,
    string? BankName, string? AccountNumber, string? AccountName, bool AlreadyGenerated);

public sealed record GenerateRegularInstructionResultDto(
    DateOnly ExecutionDate, int GeneratedCount, int SkippedCount, decimal TotalGrossAmount,
    IReadOnlyList<string> CreatedDocumentNumbers);

// =========================================================================
// APERD Staging (Transaction From APERD)
// =========================================================================
public sealed record MiAperdStagingRowDto(
    Guid Id, Guid BatchId, DateOnly ValueDate, DateOnly? PaymentDate,
    string SellingAgentCode, string? SellingAgentName, string SaReferenceNo, string? ReferenceNo,
    string FundCode, Guid? ResolvedFundId, string? CounterpartFundCode, Guid? ResolvedCounterpartFundId,
    string? ClientSid, string? IfuaNo, Guid? ResolvedFundClientId, string? ResolvedClientName,
    MiUnitTransactionType TransactionType, decimal GrossAmount, decimal FeePct, decimal FeeAmount, decimal NetAmount, decimal? UnitAmount,
    string PaymentStatus, MiAperdStagingStatus ProcessingStatus, string? ValidationError, Guid? PromotedUnitTransactionId);

public sealed record MiAperdImportBatchDto(
    Guid Id, string BatchNumber, DateOnly ValueDate, string SellingAgentCode, string? FileName,
    int TotalRows, int ValidRows, int PromotedRows, int FailedRows, string? Notes, DateTime CreatedAt,
    IReadOnlyList<MiAperdStagingRowDto> Rows);

public sealed record ImportAperdRowInput(
    string SaReferenceNo, string FundCode, string? ClientSid, string? IfuaNo,
    MiUnitTransactionType TransactionType, decimal GrossAmount, decimal FeeAmount, decimal? UnitAmount,
    string PaymentStatus = "PAID", DateOnly? PaymentDate = null, decimal FeePct = 0m,
    string? ReferenceNo = null, string? CounterpartFundCode = null, string? RowSellingAgentCode = null);

public sealed record CreateAperdImportBatchRequest(
    DateOnly ValueDate, string SellingAgentCode, string? FileName, string? Notes,
    IReadOnlyList<ImportAperdRowInput> Rows);

public sealed record ImportAperdTextRequest(
    DateOnly ValueDate, string? SellingAgentCode, string? FileName, string RawText, string? Notes = null);

public sealed record PromoteAperdRequest(
    DateOnly? ValueDate = null, IReadOnlyList<Guid>? RowIds = null, bool SubmitImmediately = true);

public sealed record PromoteAperdResultDto(int PromotedCount, int SkippedCount, int ReplacedPendingCount, IReadOnlyList<string> CreatedDocumentNumbers);

// =========================================================================
// Unified Unit Transactions (Subscription, Redemption, Switching, Transfer)
// =========================================================================
public sealed record UnitTransferRecipientInput(Guid RecipientClientId, decimal Units, string? Remarks = null);

public sealed record MiUnitTransactionDto(
    Guid Id, DateOnly EntryDate, DateOnly NavDate, DateOnly? PaymentDate,
    MiUnitTransactionType TransactionType, MiUnitTransactionChannel TransactionChannel, string TransactionSubType,
    Guid FundId, string FundCode, string FundName, Guid? FundCashAccountId, string? FundCashAccountSummary,
    Guid? CounterpartFundId, string? CounterpartFundCode, Guid? CounterpartCashAccountId, Guid? LinkedSwitchPairId,
    Guid? TransferGroupId, string? TransferDirection, Guid? CounterpartClientId, string? CounterpartClientName,
    Guid FundClientId, string ClientCode, string ClientName, string? ClientIfua, Guid? ClientBankAccountId, string? ClientBankSummary,
    Guid? AgentId, string? AgentName, Guid CurrencyId, string CurrencyCode,
    MiUnitInputMode InputMode, decimal GrossAmount, MiFeeType FeeType, MiFeeCalculationType FeeCalculationType,
    decimal FeePct, decimal FeeAmount, decimal TaxAmount, decimal NetAmount, decimal TotalCashAmount,
    decimal NavPerUnit, decimal EstimatedUnits, decimal SettledUnits,
    string? PaymentMethod, string? TransferType, string? SinvestReference, string? Description,
    bool IsHighRiskBreached, string? BreachReason,
    MiPostingStatus PostingStatus, DateTime? PostedAt, string? PostedBy, DateTime? RevisedAt, string? RevisedBy,
    Guid? DistributedIncomeId, Guid? RegularInstructionId,
    MiApprovableMeta Workflow);

public sealed record CreateMiUnitTransactionRequest(
    DateOnly EntryDate, DateOnly NavDate, DateOnly? PaymentDate,
    MiUnitTransactionType TransactionType, MiUnitTransactionChannel TransactionChannel,
    Guid FundId, Guid? FundCashAccountId,
    Guid? CounterpartFundId, Guid? CounterpartCashAccountId,
    Guid FundClientId, Guid? ClientBankAccountId, Guid? AgentId,
    MiUnitInputMode InputMode, decimal InputValue, // Gross Amount if InputMode=Amount, Units if InputMode=Unit
    MiFeeType FeeType, MiFeeCalculationType FeeCalculationType, decimal FeeInputValue,
    decimal? OverrideNavPerUnit, decimal? CounterpartNavPerUnit,
    string? PaymentMethod, string? TransferType, string? SinvestReference, string? Description,
    bool SubmitImmediately = false,
    IReadOnlyList<UnitTransferRecipientInput>? TransferRecipients = null,
    decimal TaxAmount = 0m);

public sealed record ImportUnitTrxTextRequest(
    MiUnitTransactionType TransactionType, MiUnitTransactionChannel TransactionChannel,
    string RawText, bool SubmitImmediately = false);

public sealed record ImportUnitTrxResultDto(int ImportedCount, int SkippedCount, IReadOnlyList<string> Messages);

public sealed record MiUnitTransactionPreviewContextDto(
    Guid FundId, string FundCode, string CurrencyCode,
    decimal NavPerUnit, string NavSource, decimal? CounterpartNavPerUnit,
    decimal ClientCurrentUnits, bool IsInitialSubscription,
    DateOnly DefaultPaymentDate, int DefaultRedemptionPaymentDays,
    Guid? DefaultClientBankAccountId, Guid? DefaultAgentId,
    bool ClientIsSuspended, bool ClientCantSubscribe, bool ClientCantRedeem, bool ClientCantSwitch,
    bool ClientIsWatchlistFlagged, string? ClientEffectiveRiskCode, string? FundRequiredRiskCode,
    bool FundAllowSwitching, bool FundIsDormant,
    decimal MinInitialSubscription, decimal MinSubsequentSubscription,
    decimal MinRedemptionAmount, decimal MinRemainingBalanceUnits, decimal MinRemainingBalanceAmount,
    decimal? MaxRedemptionPerDayAmount, decimal? MaxSwitchingPerDayAmount,
    decimal MinSwitchOutAmount, decimal MinSwitchInAmount,
    decimal DefaultSubscriptionFeePct, decimal DefaultRedemptionFeePct, decimal DefaultSwitchingFeePct,
    decimal MaxSubscriptionFeePct, decimal MaxRedemptionFeePct, decimal MaxSwitchingFeePct,
    int NavDecimalPrecision, int UnitDecimalPlaces,
    IReadOnlyList<MiClientBankAccountDto> ClientBankAccounts,
    IReadOnlyList<MiFundCashAccountDto> FundCashAccounts);

// =========================================================================
// Distributed Income & Allocations
// =========================================================================
public sealed record MiDistributedIncomeAllocationDto(
    Guid Id, Guid FundClientId, string ClientCode, string ClientName,
    string? ClientSid, string? ClientIfua, MiSalesChannel SalesChannel, string? AgentCode, string? AgentName,
    decimal EligibleUnits, decimal GrossIncomeAmount, decimal TaxAmount, decimal NetIncomeAmount,
    MiDistributionPolicyType PayoutMode, decimal ReinvestedUnits);

public sealed record MiDistributedIncomeDto(
    Guid Id, Guid FundId, string FundCode, string FundName,
    DateOnly CumDate, DateOnly ExDate, DateOnly PaymentDate,
    MiDistributionPolicyType DistributionPolicyType, string DistributionMode, string CalculationBasis,
    DateOnly NavDate, decimal NavPerUnit, decimal EligibleUnitPosition, decimal TotalCashAmount, decimal IncomePerUnit, decimal? CashThresholdAmount,
    MiPostingStatus PostingStatus, DateTime? PostedAt, string? PostedBy, DateTime? RevisedAt, string? RevisedBy,
    string? Notes, int AllocationCount, IReadOnlyList<MiDistributedIncomeAllocationDto> Allocations, MiApprovableMeta Workflow);

public sealed record CreateMiDistributedIncomeRequest(
    Guid FundId, DateOnly CumDate, DateOnly ExDate, DateOnly PaymentDate,
    MiDistributionPolicyType DistributionPolicyType, DateOnly NavDate, decimal NavPerUnit,
    decimal IncomePerUnit, decimal? CashThresholdAmount, string? Notes, bool SubmitImmediately = false,
    string DistributionMode = "Confirmed", string CalculationBasis = "PerUnit", decimal? TotalCashAmountInput = null);

public sealed record DistributedIncomePreviewCalcDto(
    Guid FundId, string FundCode, DateOnly CumDate, DateOnly NavDate,
    decimal ResolvedNavPerUnit, string NavSource, decimal EligibleUnitPosition,
    int EligibleDirectClients, int EligibleAperdClients,
    decimal ComputedIncomePerUnit, decimal ComputedTotalCashAmount);

// =========================================================================
// FCP, Unit Fee Summary & Unit Reconcile
// =========================================================================
public sealed record MiUnitClientPositionDto(
    Guid Id, DateOnly PositionDate, MiSalesChannel PositionScope,
    Guid FundId, string FundCode, Guid FundClientId, string ClientCode, string ClientName,
    string? ClientSid, string? ClientIfua,
    decimal OpeningUnits, decimal SubscriptionUnits, decimal RedemptionUnits,
    decimal SwitchInUnits, decimal SwitchOutUnits, decimal DividendUnits, decimal ClosingUnits,
    decimal NavPerUnit, decimal MarketValue, decimal AverageUnitCostNav, string? BatchTag);

public sealed record GenerateFcpRequest(DateOnly AsOfDate, Guid? FundId, decimal? DefaultNavPerUnit);
public sealed record GenerateFcpResultDto(DateOnly AsOfDate, int GeneratedRows, string BatchTag);

public sealed record MiUnitFeeSummaryDto(
    Guid Id, DateOnly PeriodFrom, DateOnly PeriodTo, DateOnly PositionDate,
    Guid FundId, string FundCode, Guid FundClientId, string ClientCode, string ClientName,
    string? ClientSid, string? ClientIfua,
    Guid? AgentId, string? AgentName, string FeeScope,
    decimal ClosingUnits, decimal AumValue,
    decimal ManagementFeePct, decimal ManagementFeeAmount, decimal SharingFeePct, decimal SharingFeeAmount,
    bool UseDsc, int? DscHoldingDays, decimal DscFeePct, decimal DscFeeAmount, string? BatchTag);

public sealed record GenerateUnitFeeSummaryRequest(
    DateOnly PeriodFrom, DateOnly PeriodTo, Guid? FundId, Guid? FundClientId,
    string FeeScope = "Direct", bool UseDsc = false);

public sealed record MiUnitReconcileItemDto(
    Guid Id, Guid FundId, string FundCode, Guid FundClientId, string ClientCode, string ClientName,
    string? ExternalAccountRef, decimal InternalUnits, decimal ExternalUnits, decimal VarianceUnits, decimal AdjustmentUnits,
    MiReconcileMatchStatus MatchStatus, string? AdjustmentRemarks, DateTime? AdjustedAt, string? AdjustedBy);

public sealed record MiUnitReconcileBatchDto(
    Guid Id, string BatchNumber, DateOnly AsOfDate, MiUnitReconcileSource SourceType,
    int TotalItems, int MatchedCount, int VarianceCount, int AdjustedCount, string? Notes, DateTime CreatedAt,
    IReadOnlyList<MiUnitReconcileItemDto> Items);

public sealed record UnitReconcileRowInput(Guid FundId, Guid FundClientId, string? ExternalAccountRef, decimal ExternalUnits);
public sealed record CreateUnitReconcileRequest(DateOnly AsOfDate, MiUnitReconcileSource SourceType, string? Notes, IReadOnlyList<UnitReconcileRowInput> Rows);
public sealed record ImportUnitReconcileTextRequest(DateOnly AsOfDate, MiUnitReconcileSource SourceType, string RawText, string? Notes = null);
public sealed record AdjustUnitReconcileItemRequest(string Remarks, decimal? AdjustmentUnits = null);
