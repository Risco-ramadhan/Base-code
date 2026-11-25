using EnterpriseBase.Domain.Common;

namespace EnterpriseBase.Domain.Entities.ProductMi;

public class MiFund : ApprovableEntity<Guid>
{
    public string FundCode { get; set; } = string.Empty;
    public string FundName { get; set; } = string.Empty;
    public MiFundType FundType { get; set; } = MiFundType.Equity;
    public Guid CurrencyId { get; set; }
    public MiCurrency Currency { get; set; } = null!;
    public Guid? CustodianBankId { get; set; }
    public MiBank? CustodianBank { get; set; }
    public string? SafekeepingAccountNo { get; set; }
    public string? SinvestCode { get; set; }
    public DateOnly LaunchDate { get; set; }
    public bool IsDormant { get; set; }
    public bool IsMultishareParent { get; set; }
    public bool IsSyariah { get; set; }

    public decimal ManagementFeePct { get; set; }
    public decimal CustodyFeePct { get; set; }
    public decimal MaxSubscriptionFeePct { get; set; }
    public decimal MaxRedemptionFeePct { get; set; }
    public decimal MaxSwitchingFeePct { get; set; }
    public int NavDecimalPrecision { get; set; } = 4;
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
    public bool OnlineFlag { get; set; }
    public string? AssetOwner { get; set; }
    public bool IsSellingAgent { get; set; }
    public string? SellingAgentCode { get; set; }
    public string? KycStatementType { get; set; }
    public string? Description { get; set; }
    public DateTime? LastAmendmentAt { get; set; }

    // Synchronized KYC Risk Appetite
    public Guid? ActiveRiskAssessmentId { get; set; }
    public Guid? EffectiveRiskTierId { get; set; }
    public MiRiskAppetiteTier? EffectiveRiskTier { get; set; }
    public string? EffectiveRiskAppetiteCode { get; set; }

    // Watchlist screening summary
    public bool IsWatchlistFlagged { get; set; }
    public string? WatchlistMatchSummary { get; set; }

    public MiFundClientIndividualProfile? IndividualProfile { get; set; }
    public MiFundClientInstitutionProfile? InstitutionProfile { get; set; }
    public ICollection<MiFundClientBankAccount> BankAccounts { get; set; } = [];
    public ICollection<MiFundClientBeneficialOwner> BeneficialOwners { get; set; } = [];
    public ICollection<MiFundClientDocument> Documents { get; set; } = [];
    public ICollection<MiClientRiskAssessment> RiskAssessments { get; set; } = [];
    public ICollection<MiClientAmendmentSnapshot> AmendmentSnapshots { get; set; } = [];
}

public class MiFundClientIndividualProfile : AuditableEntity<Guid>
{
    public Guid FundClientId { get; set; }
    public MiFundClient FundClient { get; set; } = null!;

    public string FullName { get; set; } = string.Empty;
    public string? NikNumber { get; set; }
    public string? PassportNumber { get; set; }
    public string? NpwpNumber { get; set; }
    public string? BirthPlace { get; set; }
    public DateOnly? BirthDate { get; set; }
    public string? Gender { get; set; }
    public string Nationality { get; set; } = "ID";
    public string? IdentityCity { get; set; }
    public string? IdentityAddress { get; set; }
    public string? CorrespondenceAddress { get; set; }
    public string? Email { get; set; }
    public string? PhoneNumber { get; set; }
    public string? Occupation { get; set; }
    public string? EmployerName { get; set; }
    public string? IncomeBracket { get; set; }
    public string? SourceOfFund { get; set; }
    public bool IsPep { get; set; }
    public string? FamilyRelationshipSummary { get; set; }
}

public class MiFundClientInstitutionProfile : AuditableEntity<Guid>
{
    public Guid FundClientId { get; set; }
    public MiFundClient FundClient { get; set; } = null!;

    public string CompanyName { get; set; } = string.Empty;
    public string? DeedNumber { get; set; }
    public DateOnly? DeedDate { get; set; }
    public string? NpwpNumber { get; set; }
    public string? NibNumber { get; set; }
    public string DomicileCountry { get; set; } = "ID";
    public string? LegalForm { get; set; }
    public string? IndustrySector { get; set; }
    public string? AssetSizeBracket { get; set; }
    public string? IncomeBracket { get; set; }
    public decimal? AnnualRevenue { get; set; }
    public string? OfficeAddress { get; set; }
    public string? ContactPersonName { get; set; }
    public string? ContactEmail { get; set; }
    public string? ContactPhone { get; set; }
    public string? AuthorizedSignatoryName { get; set; }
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
    public bool IsDefaultRedemption { get; set; }
}

public class MiFundClientBeneficialOwner : AuditableEntity<Guid>
{
    public Guid FundClientId { get; set; }
    public MiFundClient FundClient { get; set; } = null!;
    public string FullName { get; set; } = string.Empty;
    public string? Relationship { get; set; }
    public string? IdentityType { get; set; } // KTP / Passport
    public string? IdentityNumber { get; set; }
    public string? Nationality { get; set; }
    public decimal? OwnershipPct { get; set; }
    public bool IsPep { get; set; }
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
