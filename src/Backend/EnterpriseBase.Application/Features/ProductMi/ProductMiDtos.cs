using EnterpriseBase.Domain.Entities;
using EnterpriseBase.Domain.Entities.ProductMi;

namespace EnterpriseBase.Application.Features.ProductMi;

public sealed record MiWorkflowActionRequest(string? Remarks);

public sealed record MiApprovableMeta(
    string DocumentNumber,
    ApprovalStatus ApprovalStatus,
    int CurrentStepOrder,
    int TotalSteps,
    Guid? ApprovalInstanceId,
    DateTime CreatedAt,
    string? CreatedBy,
    DateTime? UpdatedAt,
    string? UpdatedBy,
    DateTime? SubmittedAt,
    string? SubmittedBy,
    DateTime? FinalizedAt,
    string? FinalizedBy,
    string? StatusRemarks,
    bool IsEditable);

// =========================================================================
// Cluster A — Reference & Market Data DTOs
// =========================================================================
public sealed record MiCurrencyDto(
    Guid Id, string Code, string Name, string? Symbol, int DecimalPrecision, bool IsBaseCurrency, MiApprovableMeta Workflow);
public sealed record SaveMiCurrencyRequest(
    string Code, string Name, string? Symbol, int DecimalPrecision, bool IsBaseCurrency, bool SubmitImmediately = false);

public sealed record MiCurrencyRateDto(
    Guid Id, DateOnly RateDate, Guid FromCurrencyId, string FromCurrencyCode, Guid ToCurrencyId, string ToCurrencyCode,
    MiRateType RateType, decimal Rate, string? SourceTemplate, MiApprovableMeta Workflow);
public sealed record SaveMiCurrencyRateRequest(
    DateOnly RateDate, Guid FromCurrencyId, Guid ToCurrencyId, MiRateType RateType, decimal Rate, string? SourceTemplate, bool SubmitImmediately = false);

public sealed record MiMarketHolidayDto(
    Guid Id, DateOnly HolidayDate, string MarketCode, string Description, bool IsSettlementHoliday, bool IsTradingHoliday, MiApprovableMeta Workflow);
public sealed record SaveMiMarketHolidayRequest(
    DateOnly HolidayDate, string MarketCode, string Description, bool IsSettlementHoliday, bool IsTradingHoliday, bool SubmitImmediately = false);

public sealed record MiCompanyDto(Guid Id, string Code, string Name, string? Npwp, string? Email, string? Phone, string? Fax, string? Address);
public sealed record SaveMiCompanyRequest(string Code, string Name, string? Npwp, string? Email, string? Phone, string? Fax, string? Address);

public sealed record MiDepartmentDto(Guid Id, Guid? CompanyId, string? CompanyName, string Code, string Name, string? Description);
public sealed record SaveMiDepartmentRequest(Guid? CompanyId, string Code, string Name, string? Description);

public sealed record MiBankDto(
    Guid Id, string Code, string Name, string? SwiftCode, string? BiCode,
    MiInterestDaysBasis InterestDaysBasis, MiInterestPaymentType InterestPaymentType, int? SpecificPaymentDay,
    bool IsCustodian, bool IsTimeDepositEligible, MiApprovableMeta Workflow);
public sealed record SaveMiBankRequest(
    string Code, string Name, string? SwiftCode, string? BiCode,
    MiInterestDaysBasis InterestDaysBasis, MiInterestPaymentType InterestPaymentType, int? SpecificPaymentDay,
    bool IsCustodian, bool IsTimeDepositEligible, bool SubmitImmediately = false);

public sealed record MiBankBranchDto(
    Guid Id, Guid BankId, string BankCode, string BankName, string BranchCode, string Name, string? City, string? Address, MiApprovableMeta Workflow);
public sealed record SaveMiBankBranchRequest(
    Guid BankId, string BranchCode, string Name, string? City, string? Address, bool SubmitImmediately = false);

public sealed record MiCounterpartDto(
    Guid Id, string Code, string Name, MiCounterpartType CounterpartType, string? Npwp, string? BicCode, string? Email, string? Phone, string? Address, MiApprovableMeta Workflow);
public sealed record SaveMiCounterpartRequest(
    string Code, string Name, MiCounterpartType CounterpartType, string? Npwp, string? BicCode, string? Email, string? Phone, string? Address, bool SubmitImmediately = false);

public sealed record MiCounterpartCommissionDto(
    Guid Id, DateOnly EffectiveDate, Guid CounterpartId, string CounterpartLabel, Guid? FundId, string? FundCode,
    Guid CurrencyId, string CurrencyCode, MiBoardType BoardType,
    decimal BrokerageFeePct, decimal CommissionPct, decimal LevyPct, decimal KpeiPct, decimal VatPct, decimal WhtPct, MiApprovableMeta Workflow);
public sealed record SaveMiCounterpartCommissionRequest(
    DateOnly EffectiveDate, Guid CounterpartId, Guid? FundId, Guid CurrencyId, MiBoardType BoardType,
    decimal BrokerageFeePct, decimal CommissionPct, decimal LevyPct, decimal KpeiPct, decimal VatPct, decimal WhtPct, bool SubmitImmediately = false);

// Instruments & Market Data
public sealed record MiHoldingDto(Guid Id, string Code, string Name, MiApprovableMeta Workflow);
public sealed record SaveMiCodeNameRequest(string Code, string Name, bool SubmitImmediately = false);

public sealed record MiIssuerDto(Guid Id, Guid? HoldingId, string? HoldingName, string Code, string Name, string? Rating, string CountryCode, MiApprovableMeta Workflow);
public sealed record SaveMiIssuerRequest(Guid? HoldingId, string Code, string Name, string? Rating, string CountryCode, bool SubmitImmediately = false);

public sealed record MiSectorDto(Guid Id, string Code, string Name, MiApprovableMeta Workflow);
public sealed record MiSubSectorDto(Guid Id, Guid SectorId, string SectorName, string Code, string Name, MiApprovableMeta Workflow);
public sealed record SaveMiSubSectorRequest(Guid SectorId, string Code, string Name, bool SubmitImmediately = false);

public sealed record MiInstrumentUniverseDto(Guid Id, string Code, string Name, string? Description, MiApprovableMeta Workflow);
public sealed record SaveMiInstrumentUniverseRequest(string Code, string Name, string? Description, bool SubmitImmediately = false);

public sealed record MiInstrumentDto(
    Guid Id, string Code, string Name, string? IsinCode, MiInstrumentGroup InstrumentGroup, MiInstrumentSubType SubType,
    Guid? IssuerId, string? IssuerName, Guid? SubSectorId, string? SubSectorName, Guid? InstrumentUniverseId, string? UniverseName,
    Guid CurrencyId, string CurrencyCode, string MarketCode, int LotSize,
    decimal? CouponRatePct, DateOnly? IssueDate, DateOnly? MaturityDate, int? CouponFrequencyPerYear,
    MiInterestDaysBasis? InterestDaysBasis, bool IsOffshore, bool IsActive, MiApprovableMeta Workflow);
public sealed record SaveMiInstrumentRequest(
    string Code, string Name, string? IsinCode, MiInstrumentGroup InstrumentGroup, MiInstrumentSubType SubType,
    Guid? IssuerId, Guid? SubSectorId, Guid? InstrumentUniverseId, Guid CurrencyId, string MarketCode, int LotSize,
    decimal? CouponRatePct, DateOnly? IssueDate, DateOnly? MaturityDate, int? CouponFrequencyPerYear,
    MiInterestDaysBasis? InterestDaysBasis, bool IsOffshore, bool IsActive, bool SubmitImmediately = false);

public sealed record MiInstrumentSyariahDto(Guid Id, DateOnly EffectiveDate, Guid InstrumentId, string InstrumentCode, string InstrumentName, string PeriodLabel, bool IsSyariahCompliant, MiApprovableMeta Workflow);
public sealed record SaveMiInstrumentSyariahRequest(DateOnly EffectiveDate, Guid InstrumentId, string PeriodLabel, bool IsSyariahCompliant, bool SubmitImmediately = false);

public sealed record MiBenchmarkIndexDto(Guid Id, DateOnly IndexDate, string IndexCode, string IndexName, decimal IndexValue, string? Source, MiApprovableMeta Workflow);
public sealed record SaveMiBenchmarkIndexRequest(DateOnly IndexDate, string IndexCode, string IndexName, decimal IndexValue, string? Source, bool SubmitImmediately = false);

public sealed record MiClosePriceDto(
    Guid Id, DateOnly PriceDate, Guid InstrumentId, string InstrumentCode, string InstrumentName,
    MiPriceSource PriceSource, decimal ClosePrice, decimal? BidPrice, decimal? AskPrice, decimal? DirtyPrice, decimal? AccruedInterest, MiApprovableMeta Workflow);
public sealed record SaveMiClosePriceRequest(
    DateOnly PriceDate, Guid InstrumentId, MiPriceSource PriceSource, decimal ClosePrice, decimal? BidPrice, decimal? AskPrice, decimal? DirtyPrice, decimal? AccruedInterest, bool SubmitImmediately = false);

public sealed record MiInternalClosePriceDto(
    Guid Id, DateOnly PriceDate, Guid FundId, string FundCode, Guid InstrumentId, string InstrumentCode, string InstrumentName,
    decimal ClosePrice, string? Remarks, MiApprovableMeta Workflow);
public sealed record SaveMiInternalClosePriceRequest(
    DateOnly PriceDate, Guid FundId, Guid InstrumentId, decimal ClosePrice, string? Remarks, bool SubmitImmediately = false);

public sealed record MiAumMarketDto(
    Guid Id, DateOnly ReportDate, string FundManagerCode, string FundManagerName, string? FundCategory,
    decimal TotalAumAmount, Guid CurrencyId, string CurrencyCode, MiApprovableMeta Workflow);
public sealed record SaveMiAumMarketRequest(
    DateOnly ReportDate, string FundManagerCode, string FundManagerName, string? FundCategory,
    decimal TotalAumAmount, Guid CurrencyId, bool SubmitImmediately = false);

// =========================================================================
// Cluster B — Funds, Agents, Compliance & Investor KYC DTOs
// =========================================================================
public sealed record MiFundDto(
    Guid Id, string FundCode, string FundName, MiFundType FundType,
    Guid CurrencyId, string CurrencyCode, Guid? CustodianBankId, string? CustodianBankName,
    string? SafekeepingAccountNo, string? SinvestCode, DateOnly LaunchDate,
    bool IsDormant, bool IsMultishareParent, bool IsSyariah,
    decimal ManagementFeePct, decimal CustodyFeePct, decimal MaxSubscriptionFeePct, decimal MaxRedemptionFeePct, decimal MaxSwitchingFeePct,
    int NavDecimalPrecision, string? Description, MiApprovableMeta Workflow);
public sealed record SaveMiFundRequest(
    string FundCode, string FundName, MiFundType FundType,
    Guid CurrencyId, Guid? CustodianBankId, string? SafekeepingAccountNo, string? SinvestCode, DateOnly LaunchDate,
    bool IsDormant, bool IsMultishareParent, bool IsSyariah,
    decimal ManagementFeePct, decimal CustodyFeePct, decimal MaxSubscriptionFeePct, decimal MaxRedemptionFeePct, decimal MaxSwitchingFeePct,
    int NavDecimalPrecision, string? Description, bool SubmitImmediately = false);

public sealed record MiFundCashAccountDto(
    Guid Id, Guid FundId, string FundCode, Guid BankId, string BankName, Guid? BankBranchId, string? BankBranchName,
    Guid CurrencyId, string CurrencyCode, string AccountNumber, string AccountName, MiCashAccountPurpose Purpose,
    bool IsPublic, bool IsDefaultInvestment, MiApprovableMeta Workflow);
public sealed record SaveMiFundCashAccountRequest(
    Guid FundId, Guid BankId, Guid? BankBranchId, Guid CurrencyId, string AccountNumber, string AccountName,
    MiCashAccountPurpose Purpose, bool IsPublic, bool IsDefaultInvestment, bool SubmitImmediately = false);

public sealed record MiFundMultiShareClassDto(
    Guid Id, DateOnly EffectiveDate, Guid ParentFundId, string ParentFundCode, Guid ChildFundId, string ChildFundCode,
    string ShareClassCode, decimal? AllocationRatioPct, MiApprovableMeta Workflow);
public sealed record SaveMiFundMultiShareClassRequest(
    DateOnly EffectiveDate, Guid ParentFundId, Guid ChildFundId, string ShareClassCode, decimal? AllocationRatioPct, bool SubmitImmediately = false);

public sealed record MiAgentDto(
    Guid Id, string AgentCode, string Name, MiAgentType AgentType, string? Email, string? Phone, string? Fax, string? Address,
    string? Npwp, Guid? BankId, string? BankName, string? BankAccountNo, bool IsActive, MiApprovableMeta Workflow);
public sealed record SaveMiAgentRequest(
    string AgentCode, string Name, MiAgentType AgentType, string? Email, string? Phone, string? Fax, string? Address,
    string? Npwp, Guid? BankId, string? BankAccountNo, bool IsActive, bool SubmitImmediately = false);

public sealed record MiAgentFeeRuleDto(
    Guid Id, Guid AgentId, string AgentCode, string AgentName, Guid? FundId, string? FundCode,
    DateOnly EffectiveFrom, MiSharingFeeType SharingFeeType, decimal SharePct, bool IsDirect, MiApprovableMeta Workflow);
public sealed record SaveMiAgentFeeRuleRequest(
    Guid AgentId, Guid? FundId, DateOnly EffectiveFrom, MiSharingFeeType SharingFeeType, decimal SharePct, bool IsDirect, bool SubmitImmediately = false);

public sealed record MiBlacklistEntryDto(
    Guid Id, MiWatchlistSource WatchlistSource, string ExternalCode, string FullName, string? AliasName,
    string? KtpNumber, string? PassportNumber, string? Occupation, string? AccountNumber, string? BankName, string? Description, MiApprovableMeta Workflow);
public sealed record SaveMiBlacklistEntryRequest(
    MiWatchlistSource WatchlistSource, string ExternalCode, string FullName, string? AliasName,
    string? KtpNumber, string? PassportNumber, string? Occupation, string? AccountNumber, string? BankName, string? Description, bool SubmitImmediately = false);

public sealed record MiWatchlistScreenRequest(string? Name, string? IdentityNumber, string? AccountNumber);
public sealed record MiWatchlistMatchDto(Guid EntryId, MiWatchlistSource WatchlistSource, string ExternalCode, string FullName, string? KtpNumber, string? AccountNumber, string MatchedField);
public sealed record MiWatchlistScreenResultDto(bool IsHit, IReadOnlyList<MiWatchlistMatchDto> Matches);

public sealed record MiRiskAppetiteTierDto(
    Guid Id, string Code, string Name, int MinScore, int MaxScore, int RiskLevelOrder, string? Description, MiApprovableMeta Workflow);
public sealed record SaveMiRiskAppetiteTierRequest(
    string Code, string Name, int MinScore, int MaxScore, int RiskLevelOrder, string? Description, bool SubmitImmediately = false);

public sealed record MiRiskQuestionOptionDto(Guid Id, string OptionCode, string OptionText, int ScoreWeight, int SortOrder);
public sealed record SaveMiRiskQuestionOptionInput(string OptionCode, string OptionText, int ScoreWeight, int SortOrder);
public sealed record MiRiskQuestionnaireDto(
    Guid Id, string QuestionCode, int SortOrder, MiInvestorType? TargetInvestorType, string QuestionText, bool IsActive,
    IReadOnlyList<MiRiskQuestionOptionDto> Options, MiApprovableMeta Workflow);
public sealed record SaveMiRiskQuestionnaireRequest(
    string QuestionCode, int SortOrder, MiInvestorType? TargetInvestorType, string QuestionText, bool IsActive,
    IReadOnlyList<SaveMiRiskQuestionOptionInput> Options, bool SubmitImmediately = false);

public sealed record MiFundRiskProfileRuleDto(
    Guid Id, Guid FundId, string FundCode, string FundName, Guid RiskAppetiteTierId, string RiskTierCode, string RiskTierName, string? Notes, MiApprovableMeta Workflow);
public sealed record SaveMiFundRiskProfileRuleRequest(
    Guid FundId, Guid RiskAppetiteTierId, string? Notes, bool SubmitImmediately = false);

// Fund Clients & KYC
public sealed record MiClientIndividualProfileDto(
    string FullName, string? NikNumber, string? PassportNumber, string? NpwpNumber, string? BirthPlace, DateOnly? BirthDate,
    string? Gender, string Nationality, string? IdentityCity, string? IdentityAddress, string? CorrespondenceAddress,
    string? Email, string? PhoneNumber, string? Occupation, string? EmployerName, string? IncomeBracket, string? SourceOfFund,
    bool IsPep, string? FamilyRelationshipSummary);

public sealed record MiClientInstitutionProfileDto(
    string CompanyName, string? DeedNumber, DateOnly? DeedDate, string? NpwpNumber, string? NibNumber, string DomicileCountry,
    string? LegalForm, string? IndustrySector, string? AssetSizeBracket, string? IncomeBracket, decimal? AnnualRevenue,
    string? OfficeAddress, string? ContactPersonName, string? ContactEmail, string? ContactPhone, string? AuthorizedSignatoryName);

public sealed record MiClientBankAccountDto(
    Guid Id, Guid BankId, string BankName, Guid? BankBranchId, string? BankBranchName,
    Guid CurrencyId, string CurrencyCode, string AccountNumber, string AccountHolderName, bool IsDefaultRedemption);
public sealed record SaveMiClientBankAccountInput(
    Guid BankId, Guid? BankBranchId, Guid CurrencyId, string AccountNumber, string AccountHolderName, bool IsDefaultRedemption);

public sealed record MiClientBeneficialOwnerDto(
    Guid Id, string FullName, string? Relationship, string? IdentityType, string? IdentityNumber, string? Nationality, decimal? OwnershipPct, bool IsPep);
public sealed record SaveMiClientBeneficialOwnerInput(
    string FullName, string? Relationship, string? IdentityType, string? IdentityNumber, string? Nationality, decimal? OwnershipPct, bool IsPep);

public sealed record MiClientRiskAssessmentDto(
    Guid Id, DateTime AssessmentDate, int TotalScore, Guid ComputedRiskTierId, string ComputedRiskTierCode, string ComputedRiskTierName,
    string? PortfolioOverrideTierCode, string AnswersJson, bool IsActive, string? Notes);

public sealed record MiClientAmendmentSnapshotDto(
    Guid Id, int VersionNumber, string ChangeType, string SnapshotJson, string? Remarks, string RecordedBy, DateTime RecordedAt);

public sealed record MiFundClientListItemDto(
    Guid Id, string ClientCode, string? CifNumber, MiInvestorType InvestorType, MiSalesChannel SalesChannel,
    Guid? AgentId, string? AgentName, string DisplayName, string? SidNumber, string? IfuaNumber, MiIfuaStatus IfuaStatus,
    bool IsActive, bool IsSuspended, bool OnlineFlag, string? EffectiveRiskAppetiteCode,
    bool IsWatchlistFlagged, string? WatchlistMatchSummary, DateTime? LastAmendmentAt, MiApprovableMeta Workflow);

public sealed record MiFundClientDetailDto(
    Guid Id, string ClientCode, string? CifNumber, MiInvestorType InvestorType, MiSalesChannel SalesChannel,
    Guid? AgentId, string? AgentName, string DisplayName, string? SidNumber, string? IfuaNumber, MiIfuaStatus IfuaStatus,
    bool IsActive, bool IsSuspended, string? SuspensionReason, bool OnlineFlag, string? AssetOwner,
    bool IsSellingAgent, string? SellingAgentCode, string? KycStatementType, string? Description,
    DateTime? LastAmendmentAt, Guid? ActiveRiskAssessmentId, Guid? EffectiveRiskTierId, string? EffectiveRiskAppetiteCode,
    bool IsWatchlistFlagged, string? WatchlistMatchSummary,
    MiClientIndividualProfileDto? IndividualProfile,
    MiClientInstitutionProfileDto? InstitutionProfile,
    IReadOnlyList<MiClientBankAccountDto> BankAccounts,
    IReadOnlyList<MiClientBeneficialOwnerDto> BeneficialOwners,
    IReadOnlyList<MiClientRiskAssessmentDto> RiskAssessments,
    IReadOnlyList<MiClientAmendmentSnapshotDto> Amendments,
    MiApprovableMeta Workflow);

public sealed record SaveMiFundClientRequest(
    string ClientCode, string? CifNumber, MiInvestorType InvestorType, MiSalesChannel SalesChannel,
    Guid? AgentId, string DisplayName, string? SidNumber, string? IfuaNumber,
    bool OnlineFlag, string? AssetOwner, bool IsSellingAgent, string? SellingAgentCode,
    string? KycStatementType, string? Description,
    MiClientIndividualProfileDto? IndividualProfile,
    MiClientInstitutionProfileDto? InstitutionProfile,
    IReadOnlyList<SaveMiClientBankAccountInput> BankAccounts,
    IReadOnlyList<SaveMiClientBeneficialOwnerInput> BeneficialOwners,
    bool SubmitImmediately = false);

public sealed record UpdateClientSidIfuaRequest(string? SidNumber, string? IfuaNumber, MiIfuaStatus IfuaStatus, string? Remarks);
public sealed record ToggleClientSuspendRequest(bool IsSuspended, string Reason);
public sealed record SubmitClientRiskAssessmentRequest(IReadOnlyList<Guid> SelectedOptionIds, string? Notes);
