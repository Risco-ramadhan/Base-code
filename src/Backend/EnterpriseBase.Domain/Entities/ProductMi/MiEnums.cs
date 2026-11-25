namespace EnterpriseBase.Domain.Entities.ProductMi;

public enum MiRateType
{
    Mid = 0,
    BI = 1,
    Tax = 2,
    Custodian = 3
}

public enum MiInterestDaysBasis
{
    Actual360 = 0,
    Actual365 = 1,
    ActualActual = 2,
    Thirty360 = 3
}

public enum MiInterestPaymentType
{
    Maturity = 0,
    Monthly = 1,
    Quarterly = 2,
    SemiAnnual = 3,
    SpecificDate = 4
}

public enum MiCounterpartType
{
    Broker = 0,
    Custodian = 1,
    SellingAgent = 2,
    IssuerCounterpart = 3
}

public enum MiBoardType
{
    RG = 0,
    NG = 1,
    TN = 2
}

public enum MiInstrumentGroup
{
    Equity = 0,
    Bond = 1,
    TimeDeposit = 2,
    MutualFund = 3
}

public enum MiInstrumentSubType
{
    Stock = 0,
    Rights = 1,
    CorpBond = 2,
    GovBond = 3,
    SRBI = 4,
    Sukuk = 5,
    Deposit = 6,
    RDPT = 7,
    OffshoreEquity = 8,
    MutualFundUnit = 9
}

public enum MiPriceSource
{
    IDX = 0,
    PHEI = 1,
    Bloomberg = 2,
    Sinvest = 3,
    Manual = 4,
    CloseNavAuto = 5
}

public enum MiFundType
{
    Equity = 0,
    FixedIncome = 1,
    MoneyMarket = 2,
    Balanced = 3,
    Protected = 4,
    Syariah = 5,
    ETF = 6,
    KPD = 7
}

public enum MiCashAccountPurpose
{
    Subscription = 0,
    Redemption = 1,
    Investment = 2,
    Operational = 3
}

public enum MiAgentType
{
    DirectSales = 0,
    APERD = 1,
    InstitutionalDesk = 2
}

public enum MiSharingFeeType
{
    Subscription = 0,
    Redemption = 1,
    ManagementFee = 2
}

public enum MiInvestorType
{
    Individual = 0,
    Institution = 1
}

public enum MiSalesChannel
{
    Direct = 0,
    APERD = 1
}

public enum MiIfuaStatus
{
    Pending = 0,
    Active = 1,
    Suspended = 2
}

public enum MiWatchlistSource
{
    DTTOT = 0,
    OFAC_SDN = 1,
    OFAC_ALT = 2,
    Judol = 3,
    Internal = 4
}

// =========================================================================
// Fase 2 — Unit Registry Core & APERD Enums
// =========================================================================

public enum MiUnitTransactionType
{
    Subscription = 0,
    Redemption = 1,
    SwitchingOut = 2,
    SwitchingIn = 3,
    UnitTransfer = 4
}

public enum MiUnitTransactionChannel
{
    Direct = 0,
    APERD = 1,
    RegularInstruction = 2
}

public enum MiUnitInputMode
{
    Amount = 0,
    Unit = 1,
    AllUnit = 2
}

public enum MiFeeType
{
    Percent = 0,
    Amount = 1
}

public enum MiFeeCalculationType
{
    Include = 0,
    Exclude = 1
}

public enum MiAperdStagingStatus
{
    Staged = 0,
    Validated = 1,
    Promoted = 2,
    Failed = 3
}

public enum MiDistributionPolicyType
{
    Cash = 0,
    ReinvestUnit = 1,
    ThresholdCash = 2
}

public enum MiPostingStatus
{
    Draft = 0,
    Posted = 1,
    Revised = 2,
    Voided = 3
}

public enum MiUnitReconcileSource
{
    IFUA = 0,
    SA_APERD = 1
}

public enum MiReconcileMatchStatus
{
    Matched = 0,
    Variance = 1,
    Adjusted = 2
}
