using EnterpriseBase.Domain.Common;

namespace EnterpriseBase.Domain.Entities.ProductMi;

public class MiFund : ApprovableEntity<Guid>
{
    public string FundCode { get; set; } = string.Empty;
    public string FundName { get; set; } = string.Empty;
    public MiFundType FundType { get; set; } = MiFundType.Equity;
    public string? FundCategory { get; set; } // OpenEnd, CloseEnd, RDPT, ETF, KPD, DINFRA
    public string? FundTypeInternal { get; set; } // Retail, Institutional, Private
    public Guid CurrencyId { get; set; }
    public MiCurrency Currency { get; set; } = null!;
    public Guid? CustodianBankId { get; set; }
    public MiBank? CustodianBank { get; set; }
    public Guid? CustodianBankBranchId { get; set; }
    public MiBankBranch? CustodianBankBranch { get; set; }
    public string? SafekeepingAccountNo { get; set; }
    public string? SinvestCode { get; set; }
    public string? FundSid { get; set; }
    public string? InternalCode { get; set; }
    public string? BloombergCode { get; set; }
    public string? IsinCode { get; set; }
    public string? NkpdName { get; set; }
    public string? Npwp { get; set; }
    public string? OjkLetterNo { get; set; }
    public decimal? MaxUnits { get; set; }

    public DateOnly? IssueDate { get; set; }
    public DateOnly? EffectiveDate { get; set; }
    public DateOnly LaunchDate { get; set; }
    public DateOnly? MaturityDate { get; set; }

    // Behavior Flags (Freedcamp Bit* parity)
    public bool IsDormant { get; set; }
    public bool IsMultishareParent { get; set; }
    public bool IsSyariah { get; set; }
    public bool NeedRecon { get; set; } = true;
    public bool UseSinvestFee { get; set; }
    public bool UseInternalClosePrice { get; set; }
    public bool IsHighRiskInvestment { get; set; }
    public bool IsNonWht { get; set; }
    public bool AllowSwitching { get; set; } = true;

    // Fee, Settlement & Rounding
    public decimal ManagementFeePct { get; set; }
    public decimal CustodyFeePct { get; set; }
    public decimal MaxSubscriptionFeePct { get; set; }
    public decimal MaxRedemptionFeePct { get; set; }
    public decimal MaxSwitchingFeePct { get; set; }
    public decimal DefaultSubscriptionFeePct { get; set; }
    public decimal DefaultRedemptionFeePct { get; set; }
    public decimal DefaultSwitchingFeePct { get; set; }
    public string? ManagementFeeMethod { get; set; } // DailyNav, AverageNav, Tiered
    public string? SharingFeeCalculation { get; set; } // DailyAum, MonthlyAum, NetFee
    public int DefaultRedemptionPaymentDays { get; set; } = 2; // T+N business days
    public MiRoundingMode NavRoundingMode { get; set; } = MiRoundingMode.HalfUp;
    public int NavDecimalPrecision { get; set; } = 4;
    public MiRoundingMode UnitRoundingMode { get; set; } = MiRoundingMode.RoundDown;
    public int UnitDecimalPlaces { get; set; } = 4;

    // Transaction Limit & Threshold Validation Rules (Freedcamp parity)
    public decimal MinInitialSubscription { get; set; } = 100_000m;
    public decimal MinSubsequentSubscription { get; set; } = 100_000m;
    public decimal MinRedemptionAmount { get; set; }
    public decimal MinRemainingBalanceUnits { get; set; }
    public decimal MinRemainingBalanceAmount { get; set; }
    public decimal? MaxRedemptionPerDayPct { get; set; }
    public decimal? MaxRedemptionPerDayAmount { get; set; }
    public decimal? MaxSwitchingPerDayAmount { get; set; }
    public decimal MinSwitchOutAmount { get; set; }
    public decimal MinSwitchInAmount { get; set; }

    public string? Description { get; set; }

    public ICollection<MiFundCashAccount> CashAccounts { get; set; } = [];
    public ICollection<MiFundMultiShareClass> ChildShareClasses { get; set; } = [];
}

public class MiFundCashAccount : ApprovableEntity<Guid>
{
    public Guid FundId { get; set; }
    public MiFund Fund { get; set; } = null!;
    public Guid BankId { get; set; }
    public MiBank Bank { get; set; } = null!;
    public Guid? BankBranchId { get; set; }
    public MiBankBranch? BankBranch { get; set; }
    public Guid CurrencyId { get; set; }
    public MiCurrency Currency { get; set; } = null!;
    public Guid? AgentId { get; set; } // Freedcamp #66229935 Selling Agent binding
    public MiAgent? Agent { get; set; }

    public string AccountNumber { get; set; } = string.Empty;
    public string AccountName { get; set; } = string.Empty;
    public MiCashAccountPurpose Purpose { get; set; } = MiCashAccountPurpose.Subscription;
    public bool IsPublic { get; set; } = true;
    public bool IsDefaultInvestment { get; set; }
}

public class MiFundMultiShareClass : ApprovableEntity<Guid>
{
    public DateOnly EffectiveDate { get; set; }
    public Guid ParentFundId { get; set; }
    public MiFund ParentFund { get; set; } = null!;
    public Guid ChildFundId { get; set; }
    public MiFund ChildFund { get; set; } = null!;
    public string ShareClassCode { get; set; } = string.Empty; // e.g. "CLASS-A"
    public decimal? AllocationRatioPct { get; set; }
}

public class MiAgent : ApprovableEntity<Guid>
{
    public string AgentCode { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public MiAgentType AgentType { get; set; } = MiAgentType.DirectSales;
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string? Fax { get; set; }
    public string? Address { get; set; }
    public string? Npwp { get; set; }
    public Guid? BankId { get; set; }
    public MiBank? Bank { get; set; }
    public string? BankAccountNo { get; set; }
    public bool IsActive { get; set; } = true;

    // Freedcamp #62886981: Fee calculation, tax flags & agent hierarchy
    public string? ManagementFeeCalculation { get; set; } // DailyNav, AverageNav, NetNav
    public string? SharingFeeCalculation { get; set; } // DailyAum, MonthlyAum, NetFee
    public bool UsePph23 { get; set; }
    public bool UsePph21 { get; set; }
    public bool UsePpn { get; set; }
    public DateOnly? ActiveDate { get; set; }
    public string? AgentLevel { get; set; } // HQ, Region, Branch, Team, Individual
    public string? AgentGroup { get; set; } // Internal, BankAPERD, FintechAPERD, SecuritiesAPERD
    public Guid? ParentAgentId { get; set; }
    public MiAgent? ParentAgent { get; set; }
    public DateOnly? ParentEffectiveDate { get; set; }
    public int Depth { get; set; }
    public bool AllowedFifo { get; set; } = true;
    public string? Description { get; set; }

    public ICollection<MiAgent> ChildAgents { get; set; } = [];
    public ICollection<MiAgentFeeRule> FeeRules { get; set; } = [];
}

public class MiAgentFeeRule : ApprovableEntity<Guid>
{
    public Guid AgentId { get; set; }
    public MiAgent Agent { get; set; } = null!;
    public Guid? FundId { get; set; }
    public MiFund? Fund { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public MiSharingFeeType SharingFeeType { get; set; } = MiSharingFeeType.ManagementFee;
    public decimal SharePct { get; set; }
    public bool IsDirect { get; set; } = true;
}

public class MiBlacklistEntry : ApprovableEntity<Guid>
{
    public MiWatchlistSource WatchlistSource { get; set; } = MiWatchlistSource.DTTOT;
    public string ExternalCode { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string? AliasName { get; set; }
    public string? KtpNumber { get; set; }
    public string? PassportNumber { get; set; }
    public string? Occupation { get; set; }
    public string? AccountNumber { get; set; }
    public string? BankName { get; set; }
    public string? Description { get; set; }
}

public class MiRiskAppetiteTier : ApprovableEntity<Guid>
{
    public string Code { get; set; } = string.Empty; // CONSERVATIVE, MODERATE, AGGRESSIVE
    public string Name { get; set; } = string.Empty;
    public int MinScore { get; set; }
    public int MaxScore { get; set; }
    public int RiskLevelOrder { get; set; }
    public string? Description { get; set; }
}

public class MiRiskQuestionnaire : ApprovableEntity<Guid>
{
    public string QuestionCode { get; set; } = string.Empty;
    public int SortOrder { get; set; }
    public MiInvestorType? TargetInvestorType { get; set; } // null = applies to both Individual & Institution
    public string QuestionText { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;

    public ICollection<MiRiskQuestionOption> Options { get; set; } = [];
}

public class MiRiskQuestionOption : AuditableEntity<Guid>
{
    public Guid QuestionnaireId { get; set; }
    public MiRiskQuestionnaire Questionnaire { get; set; } = null!;
    public string OptionCode { get; set; } = string.Empty;
    public string OptionText { get; set; } = string.Empty;
    public int ScoreWeight { get; set; }
    public int SortOrder { get; set; }
}

public class MiFundRiskProfileRule : ApprovableEntity<Guid>
{
    public Guid FundId { get; set; }
    public MiFund Fund { get; set; } = null!;
    public Guid RiskAppetiteTierId { get; set; }
    public MiRiskAppetiteTier RiskAppetiteTier { get; set; } = null!;
    public string? Notes { get; set; }
}

/// <summary>
/// Unified Investor Master supporting both Individual & Institution and Direct & APERD channels.
/// Single source of truth for approval status — eliminates legacy child status desync.
/// </summary>
public class MiFundClient : ApprovableEntity<Guid>
{
    public string ClientCode { get; set; } = string.Empty;
    public string? CifNumber { get; set; }
    public MiInvestorType InvestorType { get; set; } = MiInvestorType.Individual;
    public MiSalesChannel SalesChannel { get; set; } = MiSalesChannel.Direct;
    public Guid? AgentId { get; set; }
    public MiAgent? Agent { get; set; }

    public string DisplayName { get; set; } = string.Empty;
    public string? SidNumber { get; set; }
    public string? IfuaNumber { get; set; }
    public MiIfuaStatus IfuaStatus { get; set; } = MiIfuaStatus.Pending;
    public bool IsActive { get; set; } = true;
    public bool IsSuspended { get; set; }
    public string? SuspensionReason { get; set; }
    public bool CantSubscribe { get; set; }
    public bool CantRedeem { get; set; }
    public bool CantSwitch { get; set; }
    public bool IsAffiliated { get; set; }
    public DateOnly? OpeningDateSinvest { get; set; }
    public DateOnly? DeactivationDate { get; set; }
    public string? ActiveStatusMaster { get; set; } = "Active";
    public string? ActiveStatusSubRek { get; set; } = "Active";

    public bool OnlineFlag { get; set; }
    public string? AssetOwner { get; set; }
    public bool IsSellingAgent { get; set; }
    public string? SellingAgentCode { get; set; }
    public string? KycStatementType { get; set; }
    public string? Description { get; set; }
    public DateTime? LastAmendmentAt { get; set; }

    // Synchronized KYC Risk Appetite & Weighted Score (25% Individual / 20% Institution formula)
    public Guid? ActiveRiskAssessmentId { get; set; }
    public Guid? EffectiveRiskTierId { get; set; }
    public MiRiskAppetiteTier? EffectiveRiskTier { get; set; }
    public string? EffectiveRiskAppetiteCode { get; set; }
    public decimal? WeightedRiskScore { get; set; }

    // Watchlist screening summary
    public bool IsWatchlistFlagged { get; set; }
    public string? WatchlistMatchSummary { get; set; }

    public MiFundClientIndividualProfile? IndividualProfile { get; set; }
    public MiFundClientInstitutionProfile? InstitutionProfile { get; set; }
    public ICollection<MiFundClientBankAccount> BankAccounts { get; set; } = [];
    public ICollection<MiFundClientBeneficialOwner> BeneficialOwners { get; set; } = [];
    public ICollection<MiFundClientFamilyMember> FamilyMembers { get; set; } = [];
    public ICollection<MiFundClientHeir> Heirs { get; set; } = [];
    public ICollection<MiFundClientShareholder> Shareholders { get; set; } = [];
    public ICollection<MiFundClientKeyPerson> KeyPersons { get; set; } = [];
    public ICollection<MiFundClientAgentAssignment> AgentAssignments { get; set; } = [];
    public ICollection<MiFundClientDocument> Documents { get; set; } = [];
    public ICollection<MiClientRiskAssessment> RiskAssessments { get; set; } = [];
    public ICollection<MiClientAmendmentSnapshot> AmendmentSnapshots { get; set; } = [];
}

public class MiFundClientIndividualProfile : AuditableEntity<Guid>
{
    public Guid FundClientId { get; set; }
    public MiFundClient FundClient { get; set; } = null!;

    // Personal Identity
    public string FullName { get; set; } = string.Empty;
    public string? FirstName { get; set; }
    public string? MiddleName { get; set; }
    public string? LastName { get; set; }
    public string? IdentityType { get; set; } = "KTP"; // KTP, Passport, KITAS
    public string? NikNumber { get; set; }
    public string? PassportNumber { get; set; }
    public DateOnly? IdentityRegDate { get; set; }
    public DateOnly? IdentityExpDate { get; set; }
    public bool IdentityLifetime { get; set; } = true;
    public string? NpwpNumber { get; set; }
    public DateOnly? NpwpRegDate { get; set; }
    public string? BirthPlace { get; set; }
    public DateOnly? BirthDate { get; set; }
    public string? BirthCountry { get; set; } = "ID";
    public string? Gender { get; set; }
    public string? Religion { get; set; }
    public string? MaritalStatus { get; set; }
    public string? Education { get; set; }
    public string? MothersMaidenName { get; set; }
    public string? SpouseName { get; set; } // Freedcamp #68214536
    public string Nationality { get; set; } = "ID";
    public string? Email { get; set; }
    public string? PhoneNumber { get; set; }
    public string? MobilePhone { get; set; }
    public string? FaxNumber { get; set; }

    // Address 1: Identity Address (Hierarchical)
    public string? IdentityCountry { get; set; } = "ID";
    public string? IdentityProvince { get; set; }
    public string? IdentityCity { get; set; }
    public string? IdentityDistrict { get; set; }
    public string? IdentitySubDistrict { get; set; }
    public string? IdentityRt { get; set; }
    public string? IdentityRw { get; set; }
    public string? IdentityZipCode { get; set; }
    public string? IdentityAddress { get; set; }

    // Address 2: Correspondence Address (Hierarchical)
    public bool CorrespondenceSameAsIdentity { get; set; } = true;
    public string? CorrespondenceCountry { get; set; } = "ID";
    public string? CorrespondenceProvince { get; set; }
    public string? CorrespondenceCity { get; set; }
    public string? CorrespondenceDistrict { get; set; }
    public string? CorrespondenceSubDistrict { get; set; }
    public string? CorrespondenceRt { get; set; }
    public string? CorrespondenceRw { get; set; }
    public string? CorrespondenceZipCode { get; set; }
    public string? CorrespondenceAddress { get; set; }

    // Address 3: Domicile Address (Hierarchical)
    public bool DomicileSameAsIdentity { get; set; } = true;
    public string? DomicileCountry { get; set; } = "ID";
    public string? DomicileProvince { get; set; }
    public string? DomicileCity { get; set; }
    public string? DomicileDistrict { get; set; }
    public string? DomicileSubDistrict { get; set; }
    public string? DomicileRt { get; set; }
    public string? DomicileRw { get; set; }
    public string? DomicileZipCode { get; set; }
    public string? DomicileAddress { get; set; }

    // Employment & Financial
    public string? Occupation { get; set; }
    public string? EmployerName { get; set; }
    public string? JobPosition { get; set; }
    public int? LengthOfEmploymentMonths { get; set; }
    public string? IncomeBracket { get; set; }
    public string? AdditionalIncomeBracket { get; set; }
    public string? SourceOfFund { get; set; }
    public string? SourceOfFundOther { get; set; }
    public string? InvestmentObjective { get; set; }
    public string? InvestmentObjectiveOther { get; set; }
    public string? OfficeCountry { get; set; } = "ID";
    public string? OfficeProvince { get; set; }
    public string? OfficeCity { get; set; }
    public string? OfficeDistrict { get; set; }
    public string? OfficeSubDistrict { get; set; }
    public string? OfficeZipCode { get; set; }
    public string? OfficeAddress { get; set; }
    public string? OfficePhone { get; set; }

    // FATCA / CRS & Compliance
    public bool IsPep { get; set; }
    public bool IsUsPerson { get; set; }
    public string? FatcaStatus { get; set; } // NonUS, USPerson, Recalcitrant
    public string? TinNumber { get; set; }
    public string? ForeignTinNumber { get; set; }
    public string? TinIssuanceCountry { get; set; }
    public string? FamilyRelationshipSummary { get; set; }
}

public class MiFundClientInstitutionProfile : AuditableEntity<Guid>
{
    public Guid FundClientId { get; set; }
    public MiFundClient FundClient { get; set; } = null!;

    // Legal Entity Core (~45 Freedcamp fields)
    public string CompanyName { get; set; } = string.Empty;
    public string? CompanyType { get; set; } // PT, Yayasan, Dana Pensiun, Asuransi, Koperasi, Bank
    public string? Characteristic { get; set; } // Private, BUMN, Multinational, FinancialInstitution, Government
    public string? LineOfBusiness { get; set; }
    public string? LineOfBusinessOther { get; set; }
    public string? DeedNumber { get; set; }
    public DateOnly? DeedDate { get; set; }
    public string? EstablishmentPlace { get; set; }
    public DateOnly? EstablishmentDate { get; set; }
    public string? EstablishmentCountry { get; set; } = "ID";
    public string? NpwpNumber { get; set; }
    public DateOnly? NpwpRegDate { get; set; }
    public string? NibNumber { get; set; }
    public string? SiupNumber { get; set; }
    public DateOnly? SiupExpDate { get; set; }
    public string? SkdNumber { get; set; }
    public DateOnly? SkdExpDate { get; set; }
    public string DomicileCountry { get; set; } = "ID";
    public string? LegalForm { get; set; }
    public string? IndustrySector { get; set; }

    // Financial Data (3-Year Assets & Operating Profit)
    public string? AssetSizeBracket { get; set; }
    public string? IncomeBracket { get; set; }
    public decimal? AnnualRevenue { get; set; }
    public decimal? AssetLast1Year { get; set; }
    public decimal? AssetLast2Year { get; set; }
    public decimal? AssetLast3Year { get; set; }
    public decimal? OperatingProfitLast1Year { get; set; }
    public decimal? OperatingProfitLast2Year { get; set; }
    public decimal? OperatingProfitLast3Year { get; set; }
    public string? SourceOfFund { get; set; }
    public string? SourceOfFundOther { get; set; }
    public string? InvestmentObjective { get; set; }
    public string? InvestmentObjectiveOther { get; set; }

    // Company Address (Hierarchical)
    public string? CompanyCountry { get; set; } = "ID";
    public string? CompanyProvince { get; set; }
    public string? CompanyCity { get; set; }
    public string? CompanyDistrict { get; set; }
    public string? CompanySubDistrict { get; set; }
    public string? CompanyZipCode { get; set; }
    public string? OfficeAddress { get; set; }

    // Domicile Address (Hierarchical)
    public bool DomicileSameAsCompany { get; set; } = true;
    public string? DomicileProvince { get; set; }
    public string? DomicileCity { get; set; }
    public string? DomicileDistrict { get; set; }
    public string? DomicileSubDistrict { get; set; }
    public string? DomicileZipCode { get; set; }
    public string? DomicileAddress { get; set; }

    // Contact & Signatory
    public string? ContactPersonName { get; set; }
    public string? ContactEmail { get; set; }
    public string? ContactPhone { get; set; }
    public string? FaxNumber { get; set; }
    public string? Website { get; set; }
    public string? AuthorizedSignatoryName { get; set; }

    // FATCA / CRS Entity
    public string? FatcaStatus { get; set; } // ActiveNFFE, PassiveNFFE, ParticipatingFFI, USPerson
    public string? GiinNumber { get; set; }
    public string? SubstantialUsOwnerName { get; set; }
    public string? SubstantialUsOwnerAddress { get; set; }
    public string? SubstantialUsOwnerTin { get; set; }
}

public class MiFundClientBankAccount : AuditableEntity<Guid>
{
    public Guid FundClientId { get; set; }
    public MiFundClient FundClient { get; set; } = null!;
    public Guid BankId { get; set; }
    public MiBank Bank { get; set; } = null!;
    public Guid? BankBranchId { get; set; }
    public MiBankBranch? BankBranch { get; set; }
    public Guid CurrencyId { get; set; }
    public MiCurrency Currency { get; set; } = null!;

    public string AccountNumber { get; set; } = string.Empty;
    public string AccountHolderName { get; set; } = string.Empty;
    public string? BicCode { get; set; }
    public string? BiMemberCode { get; set; }
    public bool ActiveStatus { get; set; } = true; // Freedcamp #63436235
    public int NoBank { get; set; } = 1; // Sequential per client
    public bool IsDefaultRedemption { get; set; }
}

public class MiFundClientBeneficialOwner : AuditableEntity<Guid>
{
    public Guid FundClientId { get; set; }
    public MiFundClient FundClient { get; set; } = null!;
    public string BoKind { get; set; } = "Individual"; // Individual | Entity
    public string FullName { get; set; } = string.Empty;
    public string? Relationship { get; set; }
    public string? IdentityType { get; set; } // KTP / Passport / NIB
    public string? IdentityNumber { get; set; }
    public DateOnly? IdentityExpDate { get; set; }
    public string? Nationality { get; set; }
    public string? BirthPlace { get; set; }
    public DateOnly? BirthDate { get; set; }
    public string? Email { get; set; }
    public string? PhoneNumber { get; set; }
    public string? Occupation { get; set; }
    public string? IncomeBracket { get; set; }
    public string? SourceOfFund { get; set; }
    public string? Address { get; set; }
    // Entity BO fields
    public string? CompanyType { get; set; }
    public string? Characteristic { get; set; }
    public string? LineOfBusiness { get; set; }
    public string? NibNumber { get; set; }
    public string? NpwpNumber { get; set; }
    public decimal? OwnershipPct { get; set; }
    public bool IsPep { get; set; }
}

public class MiFundClientFamilyMember : AuditableEntity<Guid>
{
    public Guid FundClientId { get; set; }
    public MiFundClient FundClient { get; set; } = null!;
    public string Relationship { get; set; } = string.Empty; // Spouse, Father, Mother, Child, Sibling
    public string FullName { get; set; } = string.Empty;
    public string? MobilePhone { get; set; }
    public string? BirthPlace { get; set; }
    public DateOnly? BirthDate { get; set; }
    public string? IdentityType { get; set; }
    public string? IdentityNumber { get; set; }
    public string? Occupation { get; set; }
    public string? IncomeBracket { get; set; }
    public string? SourceOfFund { get; set; }
    public string? OfficeName { get; set; }
    public string? JobPosition { get; set; }
    public string? Address { get; set; }
}

public class MiFundClientHeir : AuditableEntity<Guid>
{
    public Guid FundClientId { get; set; }
    public MiFundClient FundClient { get; set; } = null!;
    public string FullName { get; set; } = string.Empty;
    public string Relationship { get; set; } = string.Empty;
    public string? RelationshipOther { get; set; } // Freedcamp #63436235
    public string? Email { get; set; } // Freedcamp #63436235
    public string? IdentityType { get; set; }
    public string? IdentityNumber { get; set; }
    public string? PhoneNumber { get; set; }
    public decimal? AllocationPct { get; set; }
    public string? Address { get; set; }
}

public class MiFundClientShareholder : AuditableEntity<Guid>
{
    public Guid FundClientId { get; set; }
    public MiFundClient FundClient { get; set; } = null!;
    public string ShareholderType { get; set; } = "Individual"; // Individual | Entity
    public string FullName { get; set; } = string.Empty;
    public string? Nationality { get; set; } = "ID";
    public string? IdentityOrNibNumber { get; set; }
    public DateOnly? RegistrationDate { get; set; }
    public decimal OwnershipPct { get; set; }
    public bool IsPep { get; set; }
    public string? RegisteredAddress { get; set; }
}

public class MiFundClientKeyPerson : AuditableEntity<Guid>
{
    public Guid FundClientId { get; set; }
    public MiFundClient FundClient { get; set; } = null!;
    public string RoleType { get; set; } = "BoD"; // BoD | AuthorizedOfficer
    public string FullName { get; set; } = string.Empty;
    public string? PositionTitle { get; set; }
    public string? Email { get; set; }
    public string? PhoneNumber { get; set; }
    public string? BirthPlace { get; set; }
    public DateOnly? BirthDate { get; set; }
    public string? Nationality { get; set; } = "ID";
    public string? IdentityType { get; set; } = "KTP";
    public string? IdentityNumber { get; set; }
    public DateOnly? IdentityExpDate { get; set; }
    public string? NpwpNumber { get; set; }
    public bool IsPep { get; set; }
    public string? Address { get; set; }
}

public class MiFundClientAgentAssignment : AuditableEntity<Guid>
{
    public Guid FundClientId { get; set; }
    public MiFundClient FundClient { get; set; } = null!;
    public Guid AgentId { get; set; }
    public MiAgent Agent { get; set; } = null!;
    public DateOnly EffectiveDate { get; set; }
    public bool IsPrimary { get; set; }
    public string? Remarks { get; set; }
}

public class MiFundClientDocument : AuditableEntity<Guid>
{
    public Guid FundClientId { get; set; }
    public MiFundClient FundClient { get; set; } = null!;
    public string DocumentType { get; set; } = string.Empty; // KTP, NPWP, AKTA, FORM_KYC
    public string DocumentNumber { get; set; } = string.Empty;
    public string? FileName { get; set; }
    public string? StoragePath { get; set; }
    public DateOnly? ExpiryDate { get; set; }
    public bool IsVerified { get; set; }
}

public class MiClientRiskAssessment : AuditableEntity<Guid>
{
    public Guid FundClientId { get; set; }
    public MiFundClient FundClient { get; set; } = null!;
    public DateTime AssessmentDate { get; set; } = DateTime.UtcNow;
    public int TotalScore { get; set; }
    public Guid ComputedRiskTierId { get; set; }
    public MiRiskAppetiteTier ComputedRiskTier { get; set; } = null!;
    public string ComputedRiskTierCode { get; set; } = string.Empty;
    public string? PortfolioOverrideTierCode { get; set; }
    public string AnswersJson { get; set; } = "[]";
    public bool IsActive { get; set; } = true;
    public string? Notes { get; set; }
}

public class MiClientAmendmentSnapshot : BaseEntity<Guid>
{
    public Guid FundClientId { get; set; }
    public MiFundClient FundClient { get; set; } = null!;
    public int VersionNumber { get; set; }
    public string ChangeType { get; set; } = string.Empty; // CREATE, UPDATE, SID_IFUA, SUSPEND, RISK_ASSESSMENT
    public string SnapshotJson { get; set; } = "{}";
    public string? Remarks { get; set; }
    public string RecordedBy { get; set; } = string.Empty;
    public DateTime RecordedAt { get; set; } = DateTime.UtcNow;
}
