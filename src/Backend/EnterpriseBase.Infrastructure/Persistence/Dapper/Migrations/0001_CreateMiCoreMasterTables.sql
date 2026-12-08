-- =============================================================================
-- Migration 0001: Product MI v2 — Master Data Sub 1 (Core & Organisasi)
-- Full 100% Dapper Schema with Strict Approval Lifecycle & Filtered Unique Indexes
-- ApprovalStatus: 0=Draft, 1=Pending, 2=Approved, 3=Rejected, 4=Void
-- =============================================================================

-- 0. Thread-safe Document Sequence Counter
IF OBJECT_ID('dbo.MI_DocumentSequences', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.MI_DocumentSequences (
        SequenceKey     NVARCHAR(80)  NOT NULL CONSTRAINT PK_MI_DocumentSequences PRIMARY KEY,
        Prefix          NVARCHAR(20)  NOT NULL,
        Period          NVARCHAR(12)  NOT NULL,
        CurrentValue    INT           NOT NULL CONSTRAINT DF_MI_DocSeq_Val DEFAULT (0),
        UpdatedAt       DATETIME2     NOT NULL CONSTRAINT DF_MI_DocSeq_Upd DEFAULT (SYSUTCDATETIME())
    );
END;

-- 1. MI_Currencies (Created before MI_Companies so Company can FK DefaultCurrencyId)
IF OBJECT_ID('dbo.MI_Currencies', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.MI_Currencies (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_MI_Currencies PRIMARY KEY,
        DocumentNumber      NVARCHAR(80)     NOT NULL,
        Code                NVARCHAR(10)     NOT NULL,
        Name                NVARCHAR(120)    NOT NULL,
        Symbol              NVARCHAR(16)     NULL,
        DecimalPrecision    TINYINT          NOT NULL CONSTRAINT DF_MI_Currencies_Prec DEFAULT (2),
        IsBaseCurrency      BIT              NOT NULL CONSTRAINT DF_MI_Currencies_Base DEFAULT (0),

        ApprovalStatus      INT              NOT NULL CONSTRAINT DF_MI_Currencies_Status DEFAULT (0),
        CurrentStepOrder    INT              NOT NULL CONSTRAINT DF_MI_Currencies_Step DEFAULT (0),
        TotalSteps          INT              NOT NULL CONSTRAINT DF_MI_Currencies_Total DEFAULT (0),
        ApprovalInstanceId  UNIQUEIDENTIFIER NULL,
        SubmittedAt         DATETIME2        NULL,
        SubmittedBy         NVARCHAR(180)    NULL,
        FinalizedAt         DATETIME2        NULL,
        FinalizedBy         NVARCHAR(180)    NULL,
        StatusRemarks       NVARCHAR(1000)   NULL,

        CreatedAt           DATETIME2        NOT NULL CONSTRAINT DF_MI_Currencies_CreatedAt DEFAULT (SYSUTCDATETIME()),
        CreatedBy           NVARCHAR(150)    NULL,
        UpdatedAt           DATETIME2        NULL,
        UpdatedBy           NVARCHAR(150)    NULL,
        IsDeleted           BIT              NOT NULL CONSTRAINT DF_MI_Currencies_Del DEFAULT (0),
        DeletedAt           DATETIME2        NULL,
        DeletedBy           NVARCHAR(150)    NULL
    );

    CREATE UNIQUE INDEX UX_MI_Currencies_DocNo ON dbo.MI_Currencies (DocumentNumber);
    CREATE UNIQUE INDEX UX_MI_Currencies_Code_Active
        ON dbo.MI_Currencies (Code)
        WHERE IsDeleted = 0 AND ApprovalStatus IN (0, 1, 2);
    CREATE INDEX IX_MI_Currencies_Status ON dbo.MI_Currencies (ApprovalStatus, IsDeleted);
END;

-- 2. MI_Companies (16 real fields from ProductMI Company.cs + DefaultCurrencyId + IsPrimary)
IF OBJECT_ID('dbo.MI_Companies', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.MI_Companies (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_MI_Companies PRIMARY KEY,
        DocumentNumber      NVARCHAR(80)     NOT NULL,
        Code                NVARCHAR(30)     NOT NULL,
        Name                NVARCHAR(200)    NOT NULL,
        NPWP                NVARCHAR(30)     NULL,
        NoIDPJK             NVARCHAR(60)     NULL,
        ContactPerson       NVARCHAR(150)    NULL,
        EmailCP             NVARCHAR(200)    NULL,
        Phone               NVARCHAR(60)     NULL,
        Fax                 NVARCHAR(60)     NULL,
        Address             NVARCHAR(500)    NULL,
        DirectorOne         NVARCHAR(150)    NULL,
        DirectorTwo         NVARCHAR(150)    NULL,
        DirectorThree       NVARCHAR(150)    NULL,
        MKBDCode            NVARCHAR(60)     NULL,
        SinvestFundCode     NVARCHAR(60)     NULL,
        PPEMinimalMKBD      DECIMAL(18, 4)   NOT NULL CONSTRAINT DF_MI_Companies_PPE DEFAULT (0),
        MIMinimalMKBD       DECIMAL(18, 4)   NOT NULL CONSTRAINT DF_MI_Companies_MI DEFAULT (0),
        DefaultCurrencyId   UNIQUEIDENTIFIER NULL CONSTRAINT FK_MI_Companies_Currency REFERENCES dbo.MI_Currencies(Id),
        IsPrimary           BIT              NOT NULL CONSTRAINT DF_MI_Companies_Primary DEFAULT (0),

        ApprovalStatus      INT              NOT NULL CONSTRAINT DF_MI_Companies_Status DEFAULT (0),
        CurrentStepOrder    INT              NOT NULL CONSTRAINT DF_MI_Companies_Step DEFAULT (0),
        TotalSteps          INT              NOT NULL CONSTRAINT DF_MI_Companies_Total DEFAULT (0),
        ApprovalInstanceId  UNIQUEIDENTIFIER NULL,
        SubmittedAt         DATETIME2        NULL,
        SubmittedBy         NVARCHAR(180)    NULL,
        FinalizedAt         DATETIME2        NULL,
        FinalizedBy         NVARCHAR(180)    NULL,
        StatusRemarks       NVARCHAR(1000)   NULL,

        CreatedAt           DATETIME2        NOT NULL CONSTRAINT DF_MI_Companies_CreatedAt DEFAULT (SYSUTCDATETIME()),
        CreatedBy           NVARCHAR(150)    NULL,
        UpdatedAt           DATETIME2        NULL,
        UpdatedBy           NVARCHAR(150)    NULL,
        IsDeleted           BIT              NOT NULL CONSTRAINT DF_MI_Companies_Del DEFAULT (0),
        DeletedAt           DATETIME2        NULL,
        DeletedBy           NVARCHAR(150)    NULL
    );

    CREATE UNIQUE INDEX UX_MI_Companies_DocNo ON dbo.MI_Companies (DocumentNumber);
    CREATE UNIQUE INDEX UX_MI_Companies_Code_Active
        ON dbo.MI_Companies (Code)
        WHERE IsDeleted = 0 AND ApprovalStatus IN (0, 1, 2);
    CREATE INDEX IX_MI_Companies_Status ON dbo.MI_Companies (ApprovalStatus, IsDeleted);
END;

-- 3. MI_Departments (Unlimited self-referencing hierarchy + Restructure path/depth)
IF OBJECT_ID('dbo.MI_Departments', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.MI_Departments (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_MI_Departments PRIMARY KEY,
        DocumentNumber      NVARCHAR(80)     NOT NULL,
        Code                NVARCHAR(30)     NOT NULL,
        Name                NVARCHAR(160)    NOT NULL,
        IsGroup             BIT              NOT NULL CONSTRAINT DF_MI_Departments_Group DEFAULT (0),
        Level               INT              NOT NULL CONSTRAINT DF_MI_Departments_Level DEFAULT (1),
        ParentId            UNIQUEIDENTIFIER NULL CONSTRAINT FK_MI_Departments_Parent REFERENCES dbo.MI_Departments(Id),
        Depth               INT              NOT NULL CONSTRAINT DF_MI_Departments_Depth DEFAULT (0),
        HierarchyPath       NVARCHAR(500)    NOT NULL CONSTRAINT DF_MI_Departments_Path DEFAULT (''),
        ShowInFinance       BIT              NOT NULL CONSTRAINT DF_MI_Departments_Fin DEFAULT (0),

        ApprovalStatus      INT              NOT NULL CONSTRAINT DF_MI_Departments_Status DEFAULT (0),
        CurrentStepOrder    INT              NOT NULL CONSTRAINT DF_MI_Departments_Step DEFAULT (0),
        TotalSteps          INT              NOT NULL CONSTRAINT DF_MI_Departments_Total DEFAULT (0),
        ApprovalInstanceId  UNIQUEIDENTIFIER NULL,
        SubmittedAt         DATETIME2        NULL,
        SubmittedBy         NVARCHAR(180)    NULL,
        FinalizedAt         DATETIME2        NULL,
        FinalizedBy         NVARCHAR(180)    NULL,
        StatusRemarks       NVARCHAR(1000)   NULL,

        CreatedAt           DATETIME2        NOT NULL CONSTRAINT DF_MI_Departments_CreatedAt DEFAULT (SYSUTCDATETIME()),
        CreatedBy           NVARCHAR(150)    NULL,
        UpdatedAt           DATETIME2        NULL,
        UpdatedBy           NVARCHAR(150)    NULL,
        IsDeleted           BIT              NOT NULL CONSTRAINT DF_MI_Departments_Del DEFAULT (0),
        DeletedAt           DATETIME2        NULL,
        DeletedBy           NVARCHAR(150)    NULL
    );

    CREATE UNIQUE INDEX UX_MI_Departments_DocNo ON dbo.MI_Departments (DocumentNumber);
    CREATE UNIQUE INDEX UX_MI_Departments_Code_Active
        ON dbo.MI_Departments (Code)
        WHERE IsDeleted = 0 AND ApprovalStatus IN (0, 1, 2);
    CREATE INDEX IX_MI_Departments_Parent ON dbo.MI_Departments (ParentId);
    CREATE INDEX IX_MI_Departments_Path ON dbo.MI_Departments (HierarchyPath);
END;

-- 4. MI_MasterValues (Clean generic lookup dictionary + KYC risk score)
IF OBJECT_ID('dbo.MI_MasterValues', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.MI_MasterValues (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_MI_MasterValues PRIMARY KEY,
        DocumentNumber      NVARCHAR(80)     NOT NULL,
        CategoryCode        NVARCHAR(80)     NOT NULL,
        SubType             NVARCHAR(80)     NULL,
        Code                NVARCHAR(80)     NOT NULL,
        ParentCode          NVARCHAR(80)     NULL,
        DescOne             NVARCHAR(250)    NOT NULL,
        DescTwo             NVARCHAR(250)    NULL,
        DescThree           NVARCHAR(250)    NULL,
        Priority            INT              NOT NULL CONSTRAINT DF_MI_MasterValues_Prio DEFAULT (0),
        Score               DECIMAL(10, 4)   NULL,
        IsHighRisk          BIT              NOT NULL CONSTRAINT DF_MI_MasterValues_HR DEFAULT (0),
        FrontCode           NVARCHAR(80)     NULL,
        FrontSync           BIT              NOT NULL CONSTRAINT DF_MI_MasterValues_FS DEFAULT (0),

        ApprovalStatus      INT              NOT NULL CONSTRAINT DF_MI_MasterValues_Status DEFAULT (0),
        CurrentStepOrder    INT              NOT NULL CONSTRAINT DF_MI_MasterValues_Step DEFAULT (0),
        TotalSteps          INT              NOT NULL CONSTRAINT DF_MI_MasterValues_Total DEFAULT (0),
        ApprovalInstanceId  UNIQUEIDENTIFIER NULL,
        SubmittedAt         DATETIME2        NULL,
        SubmittedBy         NVARCHAR(180)    NULL,
        FinalizedAt         DATETIME2        NULL,
        FinalizedBy         NVARCHAR(180)    NULL,
        StatusRemarks       NVARCHAR(1000)   NULL,

        CreatedAt           DATETIME2        NOT NULL CONSTRAINT DF_MI_MasterValues_CreatedAt DEFAULT (SYSUTCDATETIME()),
        CreatedBy           NVARCHAR(150)    NULL,
        UpdatedAt           DATETIME2        NULL,
        UpdatedBy           NVARCHAR(150)    NULL,
        IsDeleted           BIT              NOT NULL CONSTRAINT DF_MI_MasterValues_Del DEFAULT (0),
        DeletedAt           DATETIME2        NULL,
        DeletedBy           NVARCHAR(150)    NULL
    );

    CREATE UNIQUE INDEX UX_MI_MasterValues_DocNo ON dbo.MI_MasterValues (DocumentNumber);
    CREATE UNIQUE INDEX UX_MI_MasterValues_CatCode_Active
        ON dbo.MI_MasterValues (CategoryCode, Code)
        WHERE IsDeleted = 0 AND ApprovalStatus IN (0, 1, 2);
    CREATE INDEX IX_MI_MasterValues_Cat ON dbo.MI_MasterValues (CategoryCode, ApprovalStatus, IsDeleted);
END;

-- 5. MI_CurrencyRates (RateDate + From/To Currency + Rate decimal(18,6) + Source)
IF OBJECT_ID('dbo.MI_CurrencyRates', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.MI_CurrencyRates (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_MI_CurrencyRates PRIMARY KEY,
        DocumentNumber      NVARCHAR(80)     NOT NULL,
        RateDate            DATE             NOT NULL,
        FromCurrencyId      UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_MI_CurrencyRates_From REFERENCES dbo.MI_Currencies(Id),
        ToCurrencyId        UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_MI_CurrencyRates_To REFERENCES dbo.MI_Currencies(Id),
        Rate                DECIMAL(18, 6)   NOT NULL,
        RateSource          NVARCHAR(40)     NOT NULL CONSTRAINT DF_MI_CurrencyRates_Src DEFAULT ('Manual'),

        ApprovalStatus      INT              NOT NULL CONSTRAINT DF_MI_CurrencyRates_Status DEFAULT (0),
        CurrentStepOrder    INT              NOT NULL CONSTRAINT DF_MI_CurrencyRates_Step DEFAULT (0),
        TotalSteps          INT              NOT NULL CONSTRAINT DF_MI_CurrencyRates_Total DEFAULT (0),
        ApprovalInstanceId  UNIQUEIDENTIFIER NULL,
        SubmittedAt         DATETIME2        NULL,
        SubmittedBy         NVARCHAR(180)    NULL,
        FinalizedAt         DATETIME2        NULL,
        FinalizedBy         NVARCHAR(180)    NULL,
        StatusRemarks       NVARCHAR(1000)   NULL,

        CreatedAt           DATETIME2        NOT NULL CONSTRAINT DF_MI_CurrencyRates_CreatedAt DEFAULT (SYSUTCDATETIME()),
        CreatedBy           NVARCHAR(150)    NULL,
        UpdatedAt           DATETIME2        NULL,
        UpdatedBy           NVARCHAR(150)    NULL,
        IsDeleted           BIT              NOT NULL CONSTRAINT DF_MI_CurrencyRates_Del DEFAULT (0),
        DeletedAt           DATETIME2        NULL,
        DeletedBy           NVARCHAR(150)    NULL,

        CONSTRAINT CK_MI_CurrencyRates_DiffCurr CHECK (FromCurrencyId <> ToCurrencyId),
        CONSTRAINT CK_MI_CurrencyRates_PosRate CHECK (Rate > 0)
    );

    CREATE UNIQUE INDEX UX_MI_CurrencyRates_DocNo ON dbo.MI_CurrencyRates (DocumentNumber);
    CREATE UNIQUE INDEX UX_MI_CurrencyRates_DatePair_Active
        ON dbo.MI_CurrencyRates (RateDate, FromCurrencyId, ToCurrencyId)
        WHERE IsDeleted = 0 AND ApprovalStatus IN (0, 1, 2);
    CREATE INDEX IX_MI_CurrencyRates_Date ON dbo.MI_CurrencyRates (RateDate DESC, ApprovalStatus);
END;

-- 6. MI_Markets (Exchange / Market lookup prerequisite for Market Holiday & Security)
IF OBJECT_ID('dbo.MI_Markets', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.MI_Markets (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_MI_Markets PRIMARY KEY,
        DocumentNumber      NVARCHAR(80)     NOT NULL,
        Code                NVARCHAR(30)     NOT NULL,
        Name                NVARCHAR(160)    NOT NULL,
        CountryCode         NVARCHAR(10)     NOT NULL CONSTRAINT DF_MI_Markets_Country DEFAULT ('ID'),

        ApprovalStatus      INT              NOT NULL CONSTRAINT DF_MI_Markets_Status DEFAULT (0),
        CurrentStepOrder    INT              NOT NULL CONSTRAINT DF_MI_Markets_Step DEFAULT (0),
        TotalSteps          INT              NOT NULL CONSTRAINT DF_MI_Markets_Total DEFAULT (0),
        ApprovalInstanceId  UNIQUEIDENTIFIER NULL,
        SubmittedAt         DATETIME2        NULL,
        SubmittedBy         NVARCHAR(180)    NULL,
        FinalizedAt         DATETIME2        NULL,
        FinalizedBy         NVARCHAR(180)    NULL,
        StatusRemarks       NVARCHAR(1000)   NULL,

        CreatedAt           DATETIME2        NOT NULL CONSTRAINT DF_MI_Markets_CreatedAt DEFAULT (SYSUTCDATETIME()),
        CreatedBy           NVARCHAR(150)    NULL,
        UpdatedAt           DATETIME2        NULL,
        UpdatedBy           NVARCHAR(150)    NULL,
        IsDeleted           BIT              NOT NULL CONSTRAINT DF_MI_Markets_Del DEFAULT (0),
        DeletedAt           DATETIME2        NULL,
        DeletedBy           NVARCHAR(150)    NULL
    );

    CREATE UNIQUE INDEX UX_MI_Markets_DocNo ON dbo.MI_Markets (DocumentNumber);
    CREATE UNIQUE INDEX UX_MI_Markets_Code_Active
        ON dbo.MI_Markets (Code)
        WHERE IsDeleted = 0 AND ApprovalStatus IN (0, 1, 2);
END;

-- 7. MI_MarketHolidays
IF OBJECT_ID('dbo.MI_MarketHolidays', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.MI_MarketHolidays (
        Id                  UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_MI_MarketHolidays PRIMARY KEY,
        DocumentNumber      NVARCHAR(80)     NOT NULL,
        HolidayDate         DATE             NOT NULL,
        MarketId            UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_MI_MarketHolidays_Market REFERENCES dbo.MI_Markets(Id),
        Description         NVARCHAR(250)    NOT NULL,
        IsTradingHoliday    BIT              NOT NULL CONSTRAINT DF_MI_MarketHolidays_Trd DEFAULT (1),
        IsSettlementHoliday BIT              NOT NULL CONSTRAINT DF_MI_MarketHolidays_Set DEFAULT (1),

        ApprovalStatus      INT              NOT NULL CONSTRAINT DF_MI_MarketHolidays_Status DEFAULT (0),
        CurrentStepOrder    INT              NOT NULL CONSTRAINT DF_MI_MarketHolidays_Step DEFAULT (0),
        TotalSteps          INT              NOT NULL CONSTRAINT DF_MI_MarketHolidays_Total DEFAULT (0),
        ApprovalInstanceId  UNIQUEIDENTIFIER NULL,
        SubmittedAt         DATETIME2        NULL,
        SubmittedBy         NVARCHAR(180)    NULL,
        FinalizedAt         DATETIME2        NULL,
        FinalizedBy         NVARCHAR(180)    NULL,
        StatusRemarks       NVARCHAR(1000)   NULL,

        CreatedAt           DATETIME2        NOT NULL CONSTRAINT DF_MI_MarketHolidays_CreatedAt DEFAULT (SYSUTCDATETIME()),
        CreatedBy           NVARCHAR(150)    NULL,
        UpdatedAt           DATETIME2        NULL,
        UpdatedBy           NVARCHAR(150)    NULL,
        IsDeleted           BIT              NOT NULL CONSTRAINT DF_MI_MarketHolidays_Del DEFAULT (0),
        DeletedAt           DATETIME2        NULL,
        DeletedBy           NVARCHAR(150)    NULL
    );

    CREATE UNIQUE INDEX UX_MI_MarketHolidays_DocNo ON dbo.MI_MarketHolidays (DocumentNumber);
    CREATE UNIQUE INDEX UX_MI_MarketHolidays_DateMkt_Active
        ON dbo.MI_MarketHolidays (HolidayDate, MarketId)
        WHERE IsDeleted = 0 AND ApprovalStatus IN (0, 1, 2);
    CREATE INDEX IX_MI_MarketHolidays_Date ON dbo.MI_MarketHolidays (HolidayDate DESC, MarketId);
END;

-- 7b. MI_WorkingDayCalendars (Generated Working Day Cache replacing ZDT_WorkingDays)
IF OBJECT_ID('dbo.MI_WorkingDayCalendars', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.MI_WorkingDayCalendars (
        CalendarDate    DATE             NOT NULL,
        MarketId        UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_MI_WorkingDays_Market REFERENCES dbo.MI_Markets(Id),
        IsHoliday       BIT              NOT NULL,
        IsWeekend       BIT              NOT NULL,
        DT1             DATE             NOT NULL,
        DT2             DATE             NOT NULL,
        DT3             DATE             NOT NULL,
        DTM1            DATE             NOT NULL,
        DTM2            DATE             NOT NULL,
        DTM3            DATE             NOT NULL,
        GeneratedAt     DATETIME2        NOT NULL CONSTRAINT DF_MI_WorkingDays_Gen DEFAULT (SYSUTCDATETIME()),
        GeneratedBy     NVARCHAR(150)    NULL,
        CONSTRAINT PK_MI_WorkingDayCalendars PRIMARY KEY (MarketId, CalendarDate)
    );
END;

-- 8. MI_SinvestFeeSetups (S-INVEST & OJK Fee Setup, OJKFeePercent 4 decimals)
IF OBJECT_ID('dbo.MI_SinvestFeeSetups', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.MI_SinvestFeeSetups (
        Id                              UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_MI_SinvestFeeSetups PRIMARY KEY,
        DocumentNumber                  NVARCHAR(80)     NOT NULL,
        EffectiveFrom                   DATE             NOT NULL,
        FundId                          UNIQUEIDENTIFIER NULL, -- NULL = Global Default; non-null = Fund Override (linked in Sub 4)
        FundLabel                       NVARCHAR(160)    NULL, -- Display label until Fund master FK is added in Sub 4
        SinvestMoneyMarketFeePercent    DECIMAL(10, 4)   NOT NULL CONSTRAINT DF_MI_Sinvest_MM DEFAULT (0),
        SinvestBondFeePercent           DECIMAL(10, 4)   NOT NULL CONSTRAINT DF_MI_Sinvest_Bond DEFAULT (0),
        SinvestEquityFeePercent         DECIMAL(10, 4)   NOT NULL CONSTRAINT DF_MI_Sinvest_Eq DEFAULT (0),
        SInvestFeeDays                  INT              NOT NULL CONSTRAINT DF_MI_Sinvest_Days DEFAULT (365),
        OJKFeePercent                   DECIMAL(10, 4)   NOT NULL CONSTRAINT DF_MI_Sinvest_OJK DEFAULT (0),

        ApprovalStatus                  INT              NOT NULL CONSTRAINT DF_MI_Sinvest_Status DEFAULT (0),
        CurrentStepOrder                INT              NOT NULL CONSTRAINT DF_MI_Sinvest_Step DEFAULT (0),
        TotalSteps                      INT              NOT NULL CONSTRAINT DF_MI_Sinvest_Total DEFAULT (0),
        ApprovalInstanceId              UNIQUEIDENTIFIER NULL,
        SubmittedAt                     DATETIME2        NULL,
        SubmittedBy                     NVARCHAR(180)    NULL,
        FinalizedAt                     DATETIME2        NULL,
        FinalizedBy                     NVARCHAR(180)    NULL,
        StatusRemarks                   NVARCHAR(1000)   NULL,

        CreatedAt                       DATETIME2        NOT NULL CONSTRAINT DF_MI_Sinvest_CreatedAt DEFAULT (SYSUTCDATETIME()),
        CreatedBy                       NVARCHAR(150)    NULL,
        UpdatedAt                       DATETIME2        NULL,
        UpdatedBy                       NVARCHAR(150)    NULL,
        IsDeleted                       BIT              NOT NULL CONSTRAINT DF_MI_Sinvest_Del DEFAULT (0),
        DeletedAt                       DATETIME2        NULL,
        DeletedBy                       NVARCHAR(150)    NULL,

        CONSTRAINT CK_MI_Sinvest_Days CHECK (SInvestFeeDays >= 1)
    );

    CREATE UNIQUE INDEX UX_MI_SinvestFeeSetups_DocNo ON dbo.MI_SinvestFeeSetups (DocumentNumber);
    CREATE UNIQUE INDEX UX_MI_SinvestFeeSetups_EffFund_Active
        ON dbo.MI_SinvestFeeSetups (EffectiveFrom, FundId)
        WHERE IsDeleted = 0 AND ApprovalStatus IN (0, 1, 2);
END;
