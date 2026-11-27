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
public sealed record MiMasterValueDto(
    Guid Id, string TypeCode, string Code, string DescOne, string? DescTwo,
    int Priority, decimal? Score, bool IsHighRisk, bool IsActive, MiApprovableMeta Workflow);
public sealed record SaveMiMasterValueRequest(
    string TypeCode, string Code, string DescOne, string? DescTwo,
    int Priority, decimal? Score, bool IsHighRisk, bool IsActive = true, bool SubmitImmediately = false);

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
    string CountryCode, string? SapCustId,
    MiInterestDaysBasis InterestDaysBasis, MiInterestPaymentType InterestPaymentType, int? SpecificPaymentDay,
    bool IsCustodian, bool IsTimeDepositEligible, MiApprovableMeta Workflow);
public sealed record SaveMiBankRequest(
    string Code, string Name, string? SwiftCode, string? BiCode,
    MiInterestDaysBasis InterestDaysBasis, MiInterestPaymentType InterestPaymentType, int? SpecificPaymentDay,
    bool IsCustodian, bool IsTimeDepositEligible, bool SubmitImmediately = false,
    string? CountryCode = "ID", string? SapCustId = null);

public sealed record MiBankBranchDto(
    Guid Id, Guid BankId, string BankCode, string BankName, bool BankIsCustodian,
    string BranchCode, string Name, string? City, string? Address, bool IsDefaultBankBranch, MiApprovableMeta Workflow);
public sealed record SaveMiBankBranchRequest(
    Guid BankId, string BranchCode, string Name, string? City, string? Address, bool SubmitImmediately = false,
    bool IsDefaultBankBranch = false);

public sealed record MiCounterpartDto(
    Guid Id, string Code, string Name, MiCounterpartType CounterpartType,
    string? OffshoreName, string? SinvestCode, string? MarketCode,
    int DecimalPlaces, MiRoundingMode RoundingMode,
    decimal? StampDutyFee, decimal? LimitTransactionStampDuty,
    string? ContactPerson, string? Fax, string? Description,
    string CountryCode, Guid? CurrencyId, string? CurrencyCode,
    string? SafekeepingAccountNo, string? PlaceOfSettlement,
    string? Npwp, string? BicCode, string? Email, string? Phone, string? Address, MiApprovableMeta Workflow);
public sealed record SaveMiCounterpartRequest(
    string Code, string Name, MiCounterpartType CounterpartType, string? Npwp, string? BicCode, string? Email, string? Phone, string? Address, bool SubmitImmediately = false,
    string? OffshoreName = null, string? SinvestCode = null, string? MarketCode = null,
    int DecimalPlaces = 2, MiRoundingMode RoundingMode = MiRoundingMode.HalfUp,
    decimal? StampDutyFee = null, decimal? LimitTransactionStampDuty = null,
    string? ContactPerson = null, string? Fax = null, string? Description = null,
    string? CountryCode = "ID", Guid? CurrencyId = null,
    string? SafekeepingAccountNo = null, string? PlaceOfSettlement = null);

public sealed record MiCounterpartCommissionDto(
    Guid Id, string? CommissionCode, DateOnly EffectiveDate, Guid CounterpartId, string CounterpartLabel, Guid? FundId, string? FundCode,
    Guid CurrencyId, string CurrencyCode, MiBoardType BoardType, bool DefaultTax,
    decimal BrokerageFeePct, decimal CommissionPct, decimal LevyPct, decimal KpeiPct, decimal VatPct, decimal WhtPct,
    decimal IncomeTaxSellPct, string? OtcType, decimal? OtcValue,
    MiRoundingMode RoundingCommission, int DecimalCommission,
    MiRoundingMode RoundingLevy, int DecimalLevy,
    MiRoundingMode RoundingKpei, int DecimalKpei,
    MiRoundingMode RoundingVat, int DecimalVat,
    MiRoundingMode RoundingWht, int DecimalWht,
    MiRoundingMode RoundingIncomeTaxSell, int DecimalIncomeTaxSell,
    MiApprovableMeta Workflow);
public sealed record SaveMiCounterpartCommissionRequest(
    DateOnly EffectiveDate, Guid CounterpartId, Guid? FundId, Guid CurrencyId, MiBoardType BoardType,
    decimal BrokerageFeePct, decimal CommissionPct, decimal LevyPct, decimal KpeiPct, decimal VatPct, decimal WhtPct, bool SubmitImmediately = false,
    string? CommissionCode = null, bool DefaultTax = true, decimal IncomeTaxSellPct = 0.10m,
    string? OtcType = null, decimal? OtcValue = null,
    MiRoundingMode RoundingCommission = MiRoundingMode.HalfUp, int DecimalCommission = 2,
    MiRoundingMode RoundingLevy = MiRoundingMode.HalfUp, int DecimalLevy = 2,
    MiRoundingMode RoundingKpei = MiRoundingMode.HalfUp, int DecimalKpei = 2,
    MiRoundingMode RoundingVat = MiRoundingMode.HalfUp, int DecimalVat = 2,
    MiRoundingMode RoundingWht = MiRoundingMode.HalfUp, int DecimalWht = 2,
    MiRoundingMode RoundingIncomeTaxSell = MiRoundingMode.HalfUp, int DecimalIncomeTaxSell = 2);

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
    Guid Id, string Code, string Name, string? ShortName, string? IsinCode, string? BloombergIsin, string? BloombergCode,
    string? Sedol, string CountryCode, MiInstrumentGroup InstrumentGroup, MiInstrumentSubType SubType,
    Guid? IssuerId, string? IssuerName, Guid? SubSectorId, string? SubSectorName, Guid? InstrumentUniverseId, string? UniverseName,
    Guid CurrencyId, string CurrencyCode, string MarketCode, int LotSize, int LotInShare,
    decimal? CouponRatePct, DateOnly? IssueDate, DateOnly? MaturityDate, int? CouponFrequencyPerYear,
    MiInterestDaysBasis? InterestDaysBasis, bool IsAffiliated, bool IsOffshore, bool IsActive, MiApprovableMeta Workflow);
public sealed record SaveMiInstrumentRequest(
    string Code, string Name, string? IsinCode, MiInstrumentGroup InstrumentGroup, MiInstrumentSubType SubType,
    Guid? IssuerId, Guid? SubSectorId, Guid? InstrumentUniverseId, Guid CurrencyId, string MarketCode, int LotSize,
    decimal? CouponRatePct, DateOnly? IssueDate, DateOnly? MaturityDate, int? CouponFrequencyPerYear,
    MiInterestDaysBasis? InterestDaysBasis, bool IsOffshore, bool IsActive, bool SubmitImmediately = false,
    string? ShortName = null, string? BloombergIsin = null, string? BloombergCode = null,
    string? Sedol = null, string? CountryCode = "ID", int? LotInShare = null, bool IsAffiliated = false);

public sealed record MiInstrumentSyariahDto(Guid Id, DateOnly EffectiveDate, Guid InstrumentId, string InstrumentCode, string InstrumentName, string PeriodLabel, bool IsSyariahCompliant, MiApprovableMeta Workflow);
public sealed record SaveMiInstrumentSyariahRequest(DateOnly EffectiveDate, Guid InstrumentId, string PeriodLabel, bool IsSyariahCompliant, bool SubmitImmediately = false);

public sealed record MiBenchmarkIndexDto(Guid Id, DateOnly IndexDate, string IndexCode, string IndexName, decimal IndexValue, string? Source, MiApprovableMeta Workflow);
public sealed record SaveMiBenchmarkIndexRequest(DateOnly IndexDate, string IndexCode, string IndexName, decimal IndexValue, string? Source, bool SubmitImmediately = false);

public sealed record MiClosePriceDto(
    Guid Id, DateOnly PriceDate, Guid InstrumentId, string InstrumentCode, string InstrumentName,
    MiPriceSource PriceSource, decimal ClosePrice, decimal? LowPrice, decimal? HighPrice,
    decimal? BidPrice, decimal? AskPrice, decimal? DirtyPrice, decimal? AccruedInterest, MiApprovableMeta Workflow);
public sealed record SaveMiClosePriceRequest(
    DateOnly PriceDate, Guid InstrumentId, MiPriceSource PriceSource, decimal ClosePrice, decimal? BidPrice, decimal? AskPrice, decimal? DirtyPrice, decimal? AccruedInterest, bool SubmitImmediately = false,
    decimal? LowPrice = null, decimal? HighPrice = null);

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
    string? FundCategory, string? FundTypeInternal,
    Guid CurrencyId, string CurrencyCode,
    Guid? CustodianBankId, string? CustodianBankName,
    Guid? CustodianBankBranchId, string? CustodianBankBranchName,
    string? SafekeepingAccountNo, string? SinvestCode, string? FundSid,
    string? InternalCode, string? BloombergCode, string? IsinCode, string? NkpdName,
    string? Npwp, string? OjkLetterNo, decimal? MaxUnits,
    DateOnly? IssueDate, DateOnly? EffectiveDate, DateOnly LaunchDate, DateOnly? MaturityDate,
    bool IsDormant, bool IsMultishareParent, bool IsSyariah,
    bool NeedRecon, bool UseSinvestFee, bool UseInternalClosePrice,
    bool IsHighRiskInvestment, bool IsNonWht, bool AllowSwitching,
    decimal ManagementFeePct, decimal CustodyFeePct,
    decimal MaxSubscriptionFeePct, decimal MaxRedemptionFeePct, decimal MaxSwitchingFeePct,
    decimal DefaultSubscriptionFeePct, decimal DefaultRedemptionFeePct, decimal DefaultSwitchingFeePct,
    string? ManagementFeeMethod, string? SharingFeeCalculation,
    int DefaultRedemptionPaymentDays,
    MiRoundingMode NavRoundingMode, int NavDecimalPrecision,
    MiRoundingMode UnitRoundingMode, int UnitDecimalPlaces,
    decimal MinInitialSubscription, decimal MinSubsequentSubscription,
    decimal MinRedemptionAmount, decimal MinRemainingBalanceUnits, decimal MinRemainingBalanceAmount,
    decimal? MaxRedemptionPerDayPct, decimal? MaxRedemptionPerDayAmount, decimal? MaxSwitchingPerDayAmount,
    decimal MinSwitchOutAmount, decimal MinSwitchInAmount,
    string? Description, MiApprovableMeta Workflow);

public sealed record SaveMiFundRequest(
    string FundCode, string FundName, MiFundType FundType,
    Guid CurrencyId, Guid? CustodianBankId, string? SafekeepingAccountNo, string? SinvestCode, DateOnly LaunchDate,
    bool IsDormant, bool IsMultishareParent, bool IsSyariah,
    decimal ManagementFeePct, decimal CustodyFeePct, decimal MaxSubscriptionFeePct, decimal MaxRedemptionFeePct, decimal MaxSwitchingFeePct,
    int NavDecimalPrecision, string? Description, bool SubmitImmediately = false,
    string? FundCategory = null, string? FundTypeInternal = null, Guid? CustodianBankBranchId = null,
    string? FundSid = null, string? InternalCode = null, string? BloombergCode = null,
    string? IsinCode = null, string? NkpdName = null, string? Npwp = null, string? OjkLetterNo = null, decimal? MaxUnits = null,
    DateOnly? IssueDate = null, DateOnly? EffectiveDate = null, DateOnly? MaturityDate = null,
    bool NeedRecon = true, bool UseSinvestFee = false, bool UseInternalClosePrice = false,
    bool IsHighRiskInvestment = false, bool IsNonWht = false, bool AllowSwitching = true,
    decimal DefaultSubscriptionFeePct = 0m, decimal DefaultRedemptionFeePct = 0m, decimal DefaultSwitchingFeePct = 0m,
    string? ManagementFeeMethod = "DailyNav", string? SharingFeeCalculation = "DailyAum",
    int DefaultRedemptionPaymentDays = 2,
    MiRoundingMode NavRoundingMode = MiRoundingMode.HalfUp,
    MiRoundingMode UnitRoundingMode = MiRoundingMode.RoundDown,
    int UnitDecimalPlaces = 4,
    decimal MinInitialSubscription = 100_000m, decimal MinSubsequentSubscription = 100_000m,
    decimal MinRedemptionAmount = 0m, decimal MinRemainingBalanceUnits = 0m, decimal MinRemainingBalanceAmount = 0m,
    decimal? MaxRedemptionPerDayPct = null, decimal? MaxRedemptionPerDayAmount = null, decimal? MaxSwitchingPerDayAmount = null,
    decimal MinSwitchOutAmount = 0m, decimal MinSwitchInAmount = 0m);

public sealed record MiFundCashAccountDto(
    Guid Id, Guid FundId, string FundCode, Guid BankId, string BankName, Guid? BankBranchId, string? BankBranchName,
    Guid CurrencyId, string CurrencyCode, Guid? AgentId, string? AgentCode, string? AgentName,
    string AccountNumber, string AccountName, MiCashAccountPurpose Purpose,
    bool IsPublic, bool IsDefaultInvestment, MiApprovableMeta Workflow);
public sealed record SaveMiFundCashAccountRequest(
    Guid FundId, Guid BankId, Guid? BankBranchId, Guid CurrencyId, string AccountNumber, string AccountName,
    MiCashAccountPurpose Purpose, bool IsPublic, bool IsDefaultInvestment, bool SubmitImmediately = false,
    Guid? AgentId = null);

public sealed record MiFundMultiShareClassDto(
    Guid Id, DateOnly EffectiveDate, Guid ParentFundId, string ParentFundCode, Guid ChildFundId, string ChildFundCode,
    string ShareClassCode, decimal? AllocationRatioPct, MiApprovableMeta Workflow);
public sealed record SaveMiFundMultiShareClassRequest(
    DateOnly EffectiveDate, Guid ParentFundId, Guid ChildFundId, string ShareClassCode, decimal? AllocationRatioPct, bool SubmitImmediately = false);

public sealed record MiAgentDto(
    Guid Id, string AgentCode, string Name, MiAgentType AgentType, string? Email, string? Phone, string? Fax, string? Address,
    string? Npwp, Guid? BankId, string? BankName, string? BankAccountNo, bool IsActive,
    string? ManagementFeeCalculation, string? SharingFeeCalculation,
    bool UsePph23, bool UsePph21, bool UsePpn,
    DateOnly? ActiveDate, string? AgentLevel, string? AgentGroup,
    Guid? ParentAgentId, string? ParentAgentCode, string? ParentAgentName,
    DateOnly? ParentEffectiveDate, int Depth, bool AllowedFifo, string? Description,
    MiApprovableMeta Workflow);
public sealed record SaveMiAgentRequest(
    string AgentCode, string Name, MiAgentType AgentType, string? Email, string? Phone, string? Fax, string? Address,
    string? Npwp, Guid? BankId, string? BankAccountNo, bool IsActive, bool SubmitImmediately = false,
    string? ManagementFeeCalculation = null, string? SharingFeeCalculation = null,
    bool UsePph23 = false, bool UsePph21 = false, bool UsePpn = false,
    DateOnly? ActiveDate = null, string? AgentLevel = null, string? AgentGroup = null,
    Guid? ParentAgentId = null, DateOnly? ParentEffectiveDate = null, int Depth = 0,
    bool AllowedFifo = true, string? Description = null);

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

// Fund Clients & KYC (Complex Freedcamp-Parity Structures)
public sealed record MiClientIndividualProfileDto(
    string FullName, string? NikNumber, string? PassportNumber, string? NpwpNumber, string? BirthPlace, DateOnly? BirthDate,
    string? Gender, string Nationality, string? IdentityCity, string? IdentityAddress, string? CorrespondenceAddress,
    string? Email, string? PhoneNumber, string? Occupation, string? EmployerName, string? IncomeBracket, string? SourceOfFund,
    bool IsPep, string? FamilyRelationshipSummary,
    string? FirstName = null, string? MiddleName = null, string? LastName = null,
    string? IdentityType = "KTP", DateOnly? IdentityRegDate = null, DateOnly? IdentityExpDate = null, bool IdentityLifetime = true,
    DateOnly? NpwpRegDate = null, string? BirthCountry = "ID", string? Religion = null, string? MaritalStatus = null,
    string? Education = null, string? MothersMaidenName = null, string? MobilePhone = null, string? FaxNumber = null,
    string? IdentityCountry = "ID", string? IdentityProvince = null, string? IdentityDistrict = null, string? IdentitySubDistrict = null,
    string? IdentityRt = null, string? IdentityRw = null, string? IdentityZipCode = null,
    bool CorrespondenceSameAsIdentity = true, string? CorrespondenceCountry = "ID", string? CorrespondenceProvince = null,
    string? CorrespondenceCity = null, string? CorrespondenceDistrict = null, string? CorrespondenceSubDistrict = null,
    string? CorrespondenceRt = null, string? CorrespondenceRw = null, string? CorrespondenceZipCode = null,
    bool DomicileSameAsIdentity = true, string? DomicileCountry = "ID", string? DomicileProvince = null,
    string? DomicileCity = null, string? DomicileDistrict = null, string? DomicileSubDistrict = null,
    string? DomicileRt = null, string? DomicileRw = null, string? DomicileZipCode = null, string? DomicileAddress = null,
    string? JobPosition = null, int? LengthOfEmploymentMonths = null, string? AdditionalIncomeBracket = null,
    string? SourceOfFundOther = null, string? InvestmentObjective = null, string? InvestmentObjectiveOther = null,
    string? OfficeCountry = "ID", string? OfficeProvince = null, string? OfficeCity = null,
    string? OfficeDistrict = null, string? OfficeSubDistrict = null, string? OfficeZipCode = null,
    string? OfficeAddress = null, string? OfficePhone = null,
    bool IsUsPerson = false, string? FatcaStatus = null, string? TinNumber = null, string? ForeignTinNumber = null, string? TinIssuanceCountry = null,
    string? SpouseName = null);

public sealed record MiClientInstitutionProfileDto(
    string CompanyName, string? DeedNumber, DateOnly? DeedDate, string? NpwpNumber, string? NibNumber, string DomicileCountry,
    string? LegalForm, string? IndustrySector, string? AssetSizeBracket, string? IncomeBracket, decimal? AnnualRevenue,
    string? OfficeAddress, string? ContactPersonName, string? ContactEmail, string? ContactPhone, string? AuthorizedSignatoryName,
    string? CompanyType = null, string? Characteristic = null, string? LineOfBusiness = null, string? LineOfBusinessOther = null,
    string? EstablishmentPlace = null, DateOnly? EstablishmentDate = null, string? EstablishmentCountry = "ID",
    DateOnly? NpwpRegDate = null, string? SiupNumber = null, DateOnly? SiupExpDate = null, string? SkdNumber = null, DateOnly? SkdExpDate = null,
    decimal? AssetLast1Year = null, decimal? AssetLast2Year = null, decimal? AssetLast3Year = null,
    decimal? OperatingProfitLast1Year = null, decimal? OperatingProfitLast2Year = null, decimal? OperatingProfitLast3Year = null,
    string? SourceOfFund = null, string? SourceOfFundOther = null, string? InvestmentObjective = null, string? InvestmentObjectiveOther = null,
    string? CompanyCountry = "ID", string? CompanyProvince = null, string? CompanyCity = null,
    string? CompanyDistrict = null, string? CompanySubDistrict = null, string? CompanyZipCode = null,
    bool DomicileSameAsCompany = true, string? DomicileProvince = null, string? DomicileCity = null,
    string? DomicileDistrict = null, string? DomicileSubDistrict = null, string? DomicileZipCode = null, string? DomicileAddress = null,
    string? FaxNumber = null, string? Website = null,
    string? FatcaStatus = null, string? GiinNumber = null,
    string? SubstantialUsOwnerName = null, string? SubstantialUsOwnerAddress = null, string? SubstantialUsOwnerTin = null);

public sealed record MiClientBankAccountDto(
    Guid Id, Guid BankId, string BankName, Guid? BankBranchId, string? BankBranchName,
    Guid CurrencyId, string CurrencyCode, string AccountNumber, string AccountHolderName,
    string? BicCode, string? BiMemberCode, bool IsDefaultRedemption,
    bool ActiveStatus = true, int NoBank = 1);
public sealed record SaveMiClientBankAccountInput(
    Guid BankId, Guid? BankBranchId, Guid CurrencyId, string AccountNumber, string AccountHolderName, bool IsDefaultRedemption,
    string? BicCode = null, string? BiMemberCode = null, bool ActiveStatus = true);

public sealed record MiClientBeneficialOwnerDto(
    Guid Id, string BoKind, string FullName, string? Relationship, string? IdentityType, string? IdentityNumber, DateOnly? IdentityExpDate,
    string? Nationality, string? BirthPlace, DateOnly? BirthDate, string? Email, string? PhoneNumber,
    string? Occupation, string? IncomeBracket, string? SourceOfFund, string? Address,
    string? CompanyType, string? Characteristic, string? LineOfBusiness, string? NibNumber, string? NpwpNumber,
    decimal? OwnershipPct, bool IsPep);
public sealed record SaveMiClientBeneficialOwnerInput(
    string FullName, string? Relationship, string? IdentityType, string? IdentityNumber, string? Nationality, decimal? OwnershipPct, bool IsPep,
    string BoKind = "Individual", DateOnly? IdentityExpDate = null, string? BirthPlace = null, DateOnly? BirthDate = null,
    string? Email = null, string? PhoneNumber = null, string? Occupation = null, string? IncomeBracket = null,
    string? SourceOfFund = null, string? Address = null, string? CompanyType = null, string? Characteristic = null,
    string? LineOfBusiness = null, string? NibNumber = null, string? NpwpNumber = null);

public sealed record MiClientFamilyMemberDto(
    Guid Id, string Relationship, string FullName, string? MobilePhone, string? BirthPlace, DateOnly? BirthDate,
    string? IdentityType, string? IdentityNumber, string? Occupation, string? IncomeBracket,
    string? SourceOfFund, string? OfficeName, string? JobPosition, string? Address);
public sealed record SaveMiClientFamilyMemberInput(
    string Relationship, string FullName, string? MobilePhone = null, string? BirthPlace = null, DateOnly? BirthDate = null,
    string? IdentityType = null, string? IdentityNumber = null, string? Occupation = null, string? IncomeBracket = null,
    string? SourceOfFund = null, string? OfficeName = null, string? JobPosition = null, string? Address = null);

public sealed record MiClientHeirDto(
    Guid Id, string FullName, string Relationship, string? IdentityType, string? IdentityNumber,
    string? PhoneNumber, decimal? AllocationPct, string? Address,
    string? RelationshipOther = null, string? Email = null);
public sealed record SaveMiClientHeirInput(
    string FullName, string Relationship, string? IdentityType = null, string? IdentityNumber = null,
    string? PhoneNumber = null, decimal? AllocationPct = null, string? Address = null,
    string? RelationshipOther = null, string? Email = null);

public sealed record MiClientShareholderDto(
    Guid Id, string ShareholderType, string FullName, string? Nationality, string? IdentityOrNibNumber,
    DateOnly? RegistrationDate, decimal OwnershipPct, bool IsPep, string? RegisteredAddress);
public sealed record SaveMiClientShareholderInput(
    string ShareholderType, string FullName, decimal OwnershipPct, string? Nationality = "ID",
    string? IdentityOrNibNumber = null, DateOnly? RegistrationDate = null, bool IsPep = false, string? RegisteredAddress = null);

public sealed record MiClientKeyPersonDto(
    Guid Id, string RoleType, string FullName, string? PositionTitle, string? Email, string? PhoneNumber,
    string? BirthPlace, DateOnly? BirthDate, string? Nationality, string? IdentityType, string? IdentityNumber,
    DateOnly? IdentityExpDate, string? NpwpNumber, bool IsPep, string? Address);
public sealed record SaveMiClientKeyPersonInput(
    string RoleType, string FullName, string? PositionTitle = null, string? Email = null, string? PhoneNumber = null,
    string? BirthPlace = null, DateOnly? BirthDate = null, string? Nationality = "ID", string? IdentityType = "KTP",
    string? IdentityNumber = null, DateOnly? IdentityExpDate = null, string? NpwpNumber = null, bool IsPep = false, string? Address = null);

public sealed record MiClientAgentAssignmentDto(
    Guid Id, Guid AgentId, string AgentCode, string AgentName, DateOnly EffectiveDate, bool IsPrimary, string? Remarks);
public sealed record SaveMiClientAgentAssignmentInput(
    Guid AgentId, DateOnly EffectiveDate, bool IsPrimary = false, string? Remarks = null);

public sealed record MiClientDocumentDto(
    Guid Id, string DocumentType, string DocumentNumber, string? FileName, string? StoragePath, DateOnly? ExpiryDate, bool IsVerified);
public sealed record SaveMiClientDocumentInput(
    string DocumentType, string DocumentNumber, string? FileName = null, string? StoragePath = null, DateOnly? ExpiryDate = null, bool IsVerified = false);

public sealed record MiClientRiskAssessmentDto(
    Guid Id, DateTime AssessmentDate, int TotalScore, Guid ComputedRiskTierId, string ComputedRiskTierCode, string ComputedRiskTierName,
    string? PortfolioOverrideTierCode, string AnswersJson, bool IsActive, string? Notes);

public sealed record MiClientAmendmentSnapshotDto(
    Guid Id, int VersionNumber, string ChangeType, string SnapshotJson, string? Remarks, string RecordedBy, DateTime RecordedAt);

public sealed record MiFundClientListItemDto(
    Guid Id, string ClientCode, string? CifNumber, MiInvestorType InvestorType, MiSalesChannel SalesChannel,
    Guid? AgentId, string? AgentName, string DisplayName, string? SidNumber, string? IfuaNumber, MiIfuaStatus IfuaStatus,
    bool IsActive, bool IsSuspended, bool CantSubscribe, bool CantRedeem, bool CantSwitch, bool IsAffiliated,
    bool OnlineFlag, string? EffectiveRiskAppetiteCode, decimal? WeightedRiskScore,
    bool IsWatchlistFlagged, string? WatchlistMatchSummary, DateTime? LastAmendmentAt, MiApprovableMeta Workflow);

public sealed record MiFundClientDetailDto(
    Guid Id, string ClientCode, string? CifNumber, MiInvestorType InvestorType, MiSalesChannel SalesChannel,
    Guid? AgentId, string? AgentName, string DisplayName, string? SidNumber, string? IfuaNumber, MiIfuaStatus IfuaStatus,
    bool IsActive, bool IsSuspended, string? SuspensionReason,
    bool CantSubscribe, bool CantRedeem, bool CantSwitch, bool IsAffiliated,
    DateOnly? OpeningDateSinvest, DateOnly? DeactivationDate, string? ActiveStatusMaster, string? ActiveStatusSubRek,
    bool OnlineFlag, string? AssetOwner,
    bool IsSellingAgent, string? SellingAgentCode, string? KycStatementType, string? Description,
    DateTime? LastAmendmentAt, Guid? ActiveRiskAssessmentId, Guid? EffectiveRiskTierId, string? EffectiveRiskAppetiteCode, decimal? WeightedRiskScore,
    bool IsWatchlistFlagged, string? WatchlistMatchSummary,
    MiClientIndividualProfileDto? IndividualProfile,
    MiClientInstitutionProfileDto? InstitutionProfile,
    IReadOnlyList<MiClientBankAccountDto> BankAccounts,
    IReadOnlyList<MiClientBeneficialOwnerDto> BeneficialOwners,
    IReadOnlyList<MiClientFamilyMemberDto> FamilyMembers,
    IReadOnlyList<MiClientHeirDto> Heirs,
    IReadOnlyList<MiClientShareholderDto> Shareholders,
    IReadOnlyList<MiClientKeyPersonDto> KeyPersons,
    IReadOnlyList<MiClientAgentAssignmentDto> AgentAssignments,
    IReadOnlyList<MiClientDocumentDto> Documents,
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
    bool SubmitImmediately = false,
    bool CantSubscribe = false, bool CantRedeem = false, bool CantSwitch = false, bool IsAffiliated = false,
    DateOnly? OpeningDateSinvest = null, DateOnly? DeactivationDate = null,
    string? ActiveStatusMaster = "Active", string? ActiveStatusSubRek = "Active",
    IReadOnlyList<SaveMiClientFamilyMemberInput>? FamilyMembers = null,
    IReadOnlyList<SaveMiClientHeirInput>? Heirs = null,
    IReadOnlyList<SaveMiClientShareholderInput>? Shareholders = null,
    IReadOnlyList<SaveMiClientKeyPersonInput>? KeyPersons = null,
    IReadOnlyList<SaveMiClientAgentAssignmentInput>? AgentAssignments = null,
    IReadOnlyList<SaveMiClientDocumentInput>? Documents = null);

public sealed record UpdateClientSidIfuaRequest(string? SidNumber, string? IfuaNumber, MiIfuaStatus IfuaStatus, string? Remarks);
public sealed record ToggleClientSuspendRequest(bool IsSuspended, string Reason);
public sealed record SubmitClientRiskAssessmentRequest(IReadOnlyList<Guid> SelectedOptionIds, string? Notes);
public sealed record GenerateWeightedRiskProfileRequest(
    decimal Factor1Score, // Individual: Occupation (1-5) | Institution: Characteristic (1-5)
    decimal Factor2Score, // Individual: FundType (1-5)   | Institution: LineOfBusiness (1-5)
    decimal Factor3Score, // Individual: Domicile (1-5)   | Institution: FundType (1-5)
    decimal Factor4Score, // Individual: Channel (1-5)    | Institution: Domicile (1-5)
    decimal? Factor5Score = null, // Institution only: Channel (1-5)
    string? Notes = null);

public sealed record MiTextExportFileDto(string FileName, string ContentType, string Content, int RowCount);
public sealed record BulkSidIfuaImportRequest(MiInvestorType InvestorType, string RawText);
public sealed record BulkSidIfuaImportResultDto(int UpdatedCount, int SkippedCount, IReadOnlyList<string> Messages);
public sealed record BatchRiskProfileRequest(DateOnly PositionDate, MiInvestorType InvestorType, IReadOnlyList<Guid>? ClientIds = null);
public sealed record BatchRiskProfileRowDto(
    DateOnly PositionDate, Guid FundClientId, string ClientCode, string? SidNumber, string? IfuaNumber, string DisplayName,
    string? OccupationOrCompanyType, decimal WeightedScore, string RiskProfileCode, string RiskProfileName);
