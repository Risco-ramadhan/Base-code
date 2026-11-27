using EnterpriseBase.Domain.Common;

namespace EnterpriseBase.Domain.Entities.ProductMi;

/// <summary>
/// Atomic document number sequence generator replacing legacy ISNULL(MAX(PK),0)+1 logic.
/// </summary>
public class DocumentSequence : BaseEntity<Guid>
{
    public string ModuleCode { get; set; } = string.Empty;
    public string Prefix { get; set; } = string.Empty;
    public string PeriodKey { get; set; } = string.Empty; // e.g. "202611" or "GLOBAL"
    public long LastNumber { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public class MiCurrency : ApprovableEntity<Guid>
{
    public string Code { get; set; } = string.Empty; // IDR, USD, SGD
    public string Name { get; set; } = string.Empty;
    public string? Symbol { get; set; }
    public int DecimalPrecision { get; set; } = 2;
    public bool IsBaseCurrency { get; set; }
}

public class MiCurrencyRate : ApprovableEntity<Guid>
{
    public DateOnly RateDate { get; set; }
    public Guid FromCurrencyId { get; set; }
    public MiCurrency FromCurrency { get; set; } = null!;
    public Guid ToCurrencyId { get; set; }
    public MiCurrency ToCurrency { get; set; } = null!;
    public MiRateType RateType { get; set; } = MiRateType.Mid;
    public decimal Rate { get; set; } // decimal(24,10)
    public string? SourceTemplate { get; set; }
}

public class MiMarketHoliday : ApprovableEntity<Guid>
{
    public DateOnly HolidayDate { get; set; }
    public string MarketCode { get; set; } = "IDX"; // IDX, BI, USD
    public string Description { get; set; } = string.Empty;
    public bool IsSettlementHoliday { get; set; } = true;
    public bool IsTradingHoliday { get; set; } = true;
}

public class MiCompany : AuditableEntity<Guid>
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Npwp { get; set; }
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string? Fax { get; set; }
    public string? Address { get; set; }

    public ICollection<MiDepartment> Departments { get; set; } = [];
}

public class MiDepartment : AuditableEntity<Guid>
{
    public Guid? CompanyId { get; set; }
    public MiCompany? Company { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
}

/// <summary>
/// Dynamic Master Value lookup catalog (Country, Bond Rating, KYC Risk, Occupation, Source of Fund, etc.).
/// Follows Freedcamp [65520382]: Type, Code, DescOne, DescTwo, Priority, Score, HighRisk + Approval Workflow.
/// </summary>
public class MiMasterValue : ApprovableEntity<Guid>
{
    public string TypeCode { get; set; } = string.Empty; // e.g. COUNTRY, BOND_RATING, OCCUPATION, SOURCE_OF_FUND
    public string Code { get; set; } = string.Empty;
    public string DescOne { get; set; } = string.Empty;
    public string? DescTwo { get; set; }
    public int Priority { get; set; }
    public decimal? Score { get; set; }
    public bool IsHighRisk { get; set; }
    public bool IsActive { get; set; } = true;
}

public class MiBank : ApprovableEntity<Guid>
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? SwiftCode { get; set; }
    public string? BiCode { get; set; }
    public string CountryCode { get; set; } = "ID";
    public string? SapCustId { get; set; } // Freedcamp #73172331
    public MiInterestDaysBasis InterestDaysBasis { get; set; } = MiInterestDaysBasis.Actual365;
    public MiInterestPaymentType InterestPaymentType { get; set; } = MiInterestPaymentType.Maturity;
    public int? SpecificPaymentDay { get; set; } // 1..31 when InterestPaymentType == SpecificDate
    public bool IsCustodian { get; set; }
    public bool IsTimeDepositEligible { get; set; } = true;

    public ICollection<MiBankBranch> Branches { get; set; } = [];
}

public class MiBankBranch : ApprovableEntity<Guid>
{
    public Guid BankId { get; set; }
    public MiBank Bank { get; set; } = null!;
    public string BranchCode { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? City { get; set; }
    public string? Address { get; set; }
    public bool IsDefaultBankBranch { get; set; } // Freedcamp #67349816 (hidden when Bank.IsCustodian == true)
}

public class MiCounterpart : ApprovableEntity<Guid>
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public MiCounterpartType CounterpartType { get; set; } = MiCounterpartType.Broker;
    public string? OffshoreName { get; set; }
    public string? SinvestCode { get; set; }
    public string? MarketCode { get; set; }
    public int DecimalPlaces { get; set; } = 2;
    public MiRoundingMode RoundingMode { get; set; } = MiRoundingMode.HalfUp;
    public decimal? StampDutyFee { get; set; }
    public decimal? LimitTransactionStampDuty { get; set; }
    public string? ContactPerson { get; set; }
    public string? Fax { get; set; }
    public string? Description { get; set; }
    public string CountryCode { get; set; } = "ID";
    public Guid? CurrencyId { get; set; }
    public MiCurrency? Currency { get; set; }
    public string? SafekeepingAccountNo { get; set; }
    public string? PlaceOfSettlement { get; set; }
    public string? Npwp { get; set; }
    public string? BicCode { get; set; }
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string? Address { get; set; }

    public ICollection<MiCounterpartCommission> Commissions { get; set; } = [];
}

public class MiCounterpartCommission : ApprovableEntity<Guid>
{
    public string? CommissionCode { get; set; }
    public DateOnly EffectiveDate { get; set; }
    public Guid CounterpartId { get; set; }
    public MiCounterpart Counterpart { get; set; } = null!;
    public Guid? FundId { get; set; }
    public MiFund? Fund { get; set; }
    public Guid CurrencyId { get; set; }
    public MiCurrency Currency { get; set; } = null!;
    public MiBoardType BoardType { get; set; } = MiBoardType.RG;
    public bool DefaultTax { get; set; } = true; // Freedcamp #64271636
    public decimal BrokerageFeePct { get; set; }
    public decimal CommissionPct { get; set; }
    public decimal LevyPct { get; set; }
    public decimal KpeiPct { get; set; }
    public decimal VatPct { get; set; }
    public decimal WhtPct { get; set; }
    public decimal IncomeTaxSellPct { get; set; } = 0.10m;
    public string? OtcType { get; set; } // "Percent" | "Amount" | null
    public decimal? OtcValue { get; set; }

    // Per-component rounding & decimal precision
    public MiRoundingMode RoundingCommission { get; set; } = MiRoundingMode.HalfUp;
    public int DecimalCommission { get; set; } = 2;
    public MiRoundingMode RoundingLevy { get; set; } = MiRoundingMode.HalfUp;
    public int DecimalLevy { get; set; } = 2;
    public MiRoundingMode RoundingKpei { get; set; } = MiRoundingMode.HalfUp;
    public int DecimalKpei { get; set; } = 2;
    public MiRoundingMode RoundingVat { get; set; } = MiRoundingMode.HalfUp;
    public int DecimalVat { get; set; } = 2;
    public MiRoundingMode RoundingWht { get; set; } = MiRoundingMode.HalfUp;
    public int DecimalWht { get; set; } = 2;
    public MiRoundingMode RoundingIncomeTaxSell { get; set; } = MiRoundingMode.HalfUp;
    public int DecimalIncomeTaxSell { get; set; } = 2;
}

public class MiHolding : ApprovableEntity<Guid>
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;

    public ICollection<MiIssuer> Issuers { get; set; } = [];
}

public class MiIssuer : ApprovableEntity<Guid>
{
    public Guid? HoldingId { get; set; }
    public MiHolding? Holding { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Rating { get; set; }
    public string CountryCode { get; set; } = "ID";
}

public class MiSector : ApprovableEntity<Guid>
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;

    public ICollection<MiSubSector> SubSectors { get; set; } = [];
}

public class MiSubSector : ApprovableEntity<Guid>
{
    public Guid SectorId { get; set; }
    public MiSector Sector { get; set; } = null!;
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
}

public class MiInstrumentUniverse : ApprovableEntity<Guid>
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
}

public class MiInstrument : ApprovableEntity<Guid>
{
    public string Code { get; set; } = string.Empty; // Ticker / Series (e.g. BBCA, FR0100, SRBI-12M)
    public string Name { get; set; } = string.Empty;
    public string? ShortName { get; set; }
    public string? IsinCode { get; set; }
    public string? BloombergIsin { get; set; }
    public string? BloombergCode { get; set; }
    public string? Sedol { get; set; } // Equity offshore/global identifier (#69034328)
    public string CountryCode { get; set; } = "ID";
    public MiInstrumentGroup InstrumentGroup { get; set; } = MiInstrumentGroup.Equity;
    public MiInstrumentSubType SubType { get; set; } = MiInstrumentSubType.Stock;

    public Guid? IssuerId { get; set; }
    public MiIssuer? Issuer { get; set; }
    public Guid? SubSectorId { get; set; }
    public MiSubSector? SubSector { get; set; }
    public Guid? InstrumentUniverseId { get; set; }
    public MiInstrumentUniverse? InstrumentUniverse { get; set; }
    public Guid CurrencyId { get; set; }
    public MiCurrency Currency { get; set; } = null!;

    public string MarketCode { get; set; } = "IDX";
    public int LotSize { get; set; } = 100;
    public int LotInShare { get; set; } = 100; // Freedcamp #68931503
    public decimal? CouponRatePct { get; set; }
    public DateOnly? IssueDate { get; set; }
    public DateOnly? MaturityDate { get; set; }
    public int? CouponFrequencyPerYear { get; set; }
    public MiInterestDaysBasis? InterestDaysBasis { get; set; }
    public bool IsAffiliated { get; set; }
    public bool IsOffshore { get; set; }
    public bool IsActive { get; set; } = true;
}

public class MiInstrumentSyariah : ApprovableEntity<Guid>
{
    public DateOnly EffectiveDate { get; set; }
    public Guid InstrumentId { get; set; }
    public MiInstrument Instrument { get; set; } = null!;
    public string PeriodLabel { get; set; } = string.Empty; // e.g. "DES OJK 2026-I"
    public bool IsSyariahCompliant { get; set; } = true;
}

public class MiBenchmarkIndex : ApprovableEntity<Guid>
{
    public DateOnly IndexDate { get; set; }
    public string IndexCode { get; set; } = string.Empty; // JCI, LQ45, INDOBeX
    public string IndexName { get; set; } = string.Empty;
    public decimal IndexValue { get; set; } // decimal(24,10)
    public string? Source { get; set; }
}

public class MiClosePrice : ApprovableEntity<Guid>
{
    public DateOnly PriceDate { get; set; }
    public Guid InstrumentId { get; set; }
    public MiInstrument Instrument { get; set; } = null!;
    public MiPriceSource PriceSource { get; set; } = MiPriceSource.IDX;
    public decimal ClosePrice { get; set; } // decimal(24,10)
    public decimal? LowPrice { get; set; } // Freedcamp #64251444
    public decimal? HighPrice { get; set; } // Freedcamp #64251444
    public decimal? BidPrice { get; set; }
    public decimal? AskPrice { get; set; }
    public decimal? DirtyPrice { get; set; }
    public decimal? AccruedInterest { get; set; }
}

public class MiInternalClosePrice : ApprovableEntity<Guid>
{
    public DateOnly PriceDate { get; set; }
    public Guid FundId { get; set; }
    public MiFund Fund { get; set; } = null!;
    public Guid InstrumentId { get; set; }
    public MiInstrument Instrument { get; set; } = null!;
    public decimal ClosePrice { get; set; } // decimal(24,10) — fixes 2-decimal rounding bug #64462127
    public string? Remarks { get; set; }
}

public class MiAumMarket : ApprovableEntity<Guid>
{
    public DateOnly ReportDate { get; set; }
    public string FundManagerCode { get; set; } = string.Empty;
    public string FundManagerName { get; set; } = string.Empty;
    public string? FundCategory { get; set; }
    public decimal TotalAumAmount { get; set; } // decimal(22,4)
    public Guid CurrencyId { get; set; }
    public MiCurrency Currency { get; set; } = null!;
}
