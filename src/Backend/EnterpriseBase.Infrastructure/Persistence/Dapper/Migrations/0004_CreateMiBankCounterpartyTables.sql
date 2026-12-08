-- =============================================================================
-- Migration 0004: Product MI v2 — Master Data Sub 2 (Bank & Counterparty)
-- 8 Main Tables + 2 Child Tables (100% Dapper + Full Approval Workflow)
-- =============================================================================

-- 1. MI_Holdings (Parent Corporate / Conglomerate Group)
IF OBJECT_ID(N'dbo.MI_Holdings', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MI_Holdings (
        Id                 UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        DocumentNumber     NVARCHAR(40)     NOT NULL,
        Code               NVARCHAR(50)     NOT NULL,
        Name               NVARCHAR(200)    NOT NULL,
        Description        NVARCHAR(500)    NULL,
        ApprovalStatus     INT              NOT NULL CONSTRAINT DF_MI_Holdings_ApprovalStatus DEFAULT 0,
        CurrentStepOrder   INT              NOT NULL CONSTRAINT DF_MI_Holdings_CurrentStep DEFAULT 0,
        TotalSteps         INT              NOT NULL CONSTRAINT DF_MI_Holdings_TotalSteps DEFAULT 0,
        ApprovalInstanceId UNIQUEIDENTIFIER NULL,
        SubmittedAt        DATETIME2        NULL,
        SubmittedBy        NVARCHAR(150)    NULL,
        FinalizedAt        DATETIME2        NULL,
        FinalizedBy        NVARCHAR(150)    NULL,
        StatusRemarks      NVARCHAR(1000)   NULL,
        CreatedAt          DATETIME2        NOT NULL CONSTRAINT DF_MI_Holdings_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy          NVARCHAR(150)    NULL,
        UpdatedAt          DATETIME2        NULL,
        UpdatedBy          NVARCHAR(150)    NULL,
        IsDeleted          BIT              NOT NULL CONSTRAINT DF_MI_Holdings_IsDeleted DEFAULT 0,
        DeletedAt          DATETIME2        NULL,
        DeletedBy          NVARCHAR(150)    NULL
    );

    CREATE UNIQUE INDEX UX_MI_Holdings_DocNo
        ON dbo.MI_Holdings (DocumentNumber) WHERE IsDeleted = 0;
    CREATE UNIQUE INDEX UX_MI_Holdings_Code_Active
        ON dbo.MI_Holdings (Code) WHERE IsDeleted = 0 AND ApprovalStatus IN (0, 1, 2);
END;

-- 2. MI_Issuers (Securities / Bank Issuer linked to Holding)
IF OBJECT_ID(N'dbo.MI_Issuers', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MI_Issuers (
        Id                 UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        DocumentNumber     NVARCHAR(40)     NOT NULL,
        Code               NVARCHAR(50)     NOT NULL,
        Name               NVARCHAR(200)    NOT NULL,
        HoldingId          UNIQUEIDENTIFIER NULL,
        Description        NVARCHAR(500)    NULL,
        ApprovalStatus     INT              NOT NULL CONSTRAINT DF_MI_Issuers_ApprovalStatus DEFAULT 0,
        CurrentStepOrder   INT              NOT NULL CONSTRAINT DF_MI_Issuers_CurrentStep DEFAULT 0,
        TotalSteps         INT              NOT NULL CONSTRAINT DF_MI_Issuers_TotalSteps DEFAULT 0,
        ApprovalInstanceId UNIQUEIDENTIFIER NULL,
        SubmittedAt        DATETIME2        NULL,
        SubmittedBy        NVARCHAR(150)    NULL,
        FinalizedAt        DATETIME2        NULL,
        FinalizedBy        NVARCHAR(150)    NULL,
        StatusRemarks      NVARCHAR(1000)   NULL,
        CreatedAt          DATETIME2        NOT NULL CONSTRAINT DF_MI_Issuers_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy          NVARCHAR(150)    NULL,
        UpdatedAt          DATETIME2        NULL,
        UpdatedBy          NVARCHAR(150)    NULL,
        IsDeleted          BIT              NOT NULL CONSTRAINT DF_MI_Issuers_IsDeleted DEFAULT 0,
        DeletedAt          DATETIME2        NULL,
        DeletedBy          NVARCHAR(150)    NULL,
        CONSTRAINT FK_MI_Issuers_Holding FOREIGN KEY (HoldingId) REFERENCES dbo.MI_Holdings (Id) ON DELETE NO ACTION
    );

    CREATE UNIQUE INDEX UX_MI_Issuers_DocNo
        ON dbo.MI_Issuers (DocumentNumber) WHERE IsDeleted = 0;
    CREATE UNIQUE INDEX UX_MI_Issuers_Code_Active
        ON dbo.MI_Issuers (Code) WHERE IsDeleted = 0 AND ApprovalStatus IN (0, 1, 2);
    CREATE INDEX IX_MI_Issuers_HoldingId ON dbo.MI_Issuers (HoldingId) WHERE IsDeleted = 0;
END;

-- 3. MI_Banks (ClientCode = '00' Master Bank Profile)
IF OBJECT_ID(N'dbo.MI_Banks', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MI_Banks (
        Id                         UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        DocumentNumber             NVARCHAR(40)     NOT NULL,
        Code                       NVARCHAR(50)     NOT NULL,
        Name                       NVARCHAR(200)    NOT NULL,
        BICode                     NVARCHAR(50)     NULL,
        ClearingCode               NVARCHAR(50)     NULL,
        RTGSCode                   NVARCHAR(50)     NULL,
        SinvestCode                NVARCHAR(50)     NULL,
        PTPCodeIDR                 NVARCHAR(50)     NULL,
        PTPCodeUSD                 NVARCHAR(50)     NULL,
        NKPDCode                   NVARCHAR(50)     NULL,
        CountryCode                NVARCHAR(10)     NOT NULL CONSTRAINT DF_MI_Banks_CountryCode DEFAULT N'ID',
        IssuerId                   UNIQUEIDENTIFIER NULL,
        IsSyariah                  BIT              NOT NULL CONSTRAINT DF_MI_Banks_IsSyariah DEFAULT 0,
        FeeLLG                     DECIMAL(18, 4)   NOT NULL CONSTRAINT DF_MI_Banks_FeeLLG DEFAULT 0,
        FeeRTGS                    DECIMAL(18, 4)   NOT NULL CONSTRAINT DF_MI_Banks_FeeRTGS DEFAULT 0,
        MinForRTGS                 DECIMAL(18, 4)   NOT NULL CONSTRAINT DF_MI_Banks_MinForRTGS DEFAULT 0,
        StampDuty                  DECIMAL(18, 4)   NOT NULL CONSTRAINT DF_MI_Banks_StampDuty DEFAULT 0,
        JournalRoundingMode        NVARCHAR(30)     NOT NULL CONSTRAINT DF_MI_Banks_Rounding DEFAULT N'Normal',
        JournalDecimalPlaces       TINYINT          NOT NULL CONSTRAINT DF_MI_Banks_Decimal DEFAULT 2,
        InterestDaysType           NVARCHAR(30)     NOT NULL CONSTRAINT DF_MI_Banks_IntDays DEFAULT N'Actual365',
        InterestPaymentType        NVARCHAR(30)     NOT NULL CONSTRAINT DF_MI_Banks_IntPay DEFAULT N'Maturity',
        PaymentInterestSpecificDay TINYINT          NULL,
        PaymentModeOnMaturity      NVARCHAR(30)     NOT NULL CONSTRAINT DF_MI_Banks_PayMat DEFAULT N'Normal',
        ApprovalStatus             INT              NOT NULL CONSTRAINT DF_MI_Banks_ApprovalStatus DEFAULT 0,
        CurrentStepOrder           INT              NOT NULL CONSTRAINT DF_MI_Banks_CurrentStep DEFAULT 0,
        TotalSteps                 INT              NOT NULL CONSTRAINT DF_MI_Banks_TotalSteps DEFAULT 0,
        ApprovalInstanceId         UNIQUEIDENTIFIER NULL,
        SubmittedAt                DATETIME2        NULL,
        SubmittedBy                NVARCHAR(150)    NULL,
        FinalizedAt                DATETIME2        NULL,
        FinalizedBy                NVARCHAR(150)    NULL,
        StatusRemarks              NVARCHAR(1000)   NULL,
        CreatedAt                  DATETIME2        NOT NULL CONSTRAINT DF_MI_Banks_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy                  NVARCHAR(150)    NULL,
        UpdatedAt                  DATETIME2        NULL,
        UpdatedBy                  NVARCHAR(150)    NULL,
        IsDeleted                  BIT              NOT NULL CONSTRAINT DF_MI_Banks_IsDeleted DEFAULT 0,
        DeletedAt                  DATETIME2        NULL,
        DeletedBy                  NVARCHAR(150)    NULL,
        CONSTRAINT FK_MI_Banks_Issuer FOREIGN KEY (IssuerId) REFERENCES dbo.MI_Issuers (Id) ON DELETE NO ACTION
    );

    CREATE UNIQUE INDEX UX_MI_Banks_DocNo
        ON dbo.MI_Banks (DocumentNumber) WHERE IsDeleted = 0;
    CREATE UNIQUE INDEX UX_MI_Banks_Code_Active
        ON dbo.MI_Banks (Code) WHERE IsDeleted = 0 AND ApprovalStatus IN (0, 1, 2);
END;

-- 4. MI_BankBranches (BankAccount & Custodian consolidated per ClientCode = '00')
IF OBJECT_ID(N'dbo.MI_BankBranches', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MI_BankBranches (
        Id                 UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        DocumentNumber     NVARCHAR(40)     NOT NULL,
        Code               NVARCHAR(50)     NOT NULL,
        Name               NVARCHAR(200)    NOT NULL,
        BankId             UNIQUEIDENTIFIER NOT NULL,
        BranchType         NVARCHAR(30)     NOT NULL CONSTRAINT DF_MI_BankBranches_Type DEFAULT N'BankAccount',
        BankAccountNo      NVARCHAR(80)     NULL,
        BankAccountName    NVARCHAR(200)    NULL,
        PTPCode            NVARCHAR(50)     NULL,
        CityName           NVARCHAR(120)    NULL,
        Address            NVARCHAR(500)    NULL,
        ContactPerson      NVARCHAR(150)    NULL,
        InterestDaysType   NVARCHAR(30)     NULL,
        IsEnabled          BIT              NOT NULL CONSTRAINT DF_MI_BankBranches_Enabled DEFAULT 1,
        IsDefault          BIT              NOT NULL CONSTRAINT DF_MI_BankBranches_Default DEFAULT 0,
        Remarks            NVARCHAR(500)    NULL,
        ApprovalStatus     INT              NOT NULL CONSTRAINT DF_MI_BankBranches_ApprovalStatus DEFAULT 0,
        CurrentStepOrder   INT              NOT NULL CONSTRAINT DF_MI_BankBranches_CurrentStep DEFAULT 0,
        TotalSteps         INT              NOT NULL CONSTRAINT DF_MI_BankBranches_TotalSteps DEFAULT 0,
        ApprovalInstanceId UNIQUEIDENTIFIER NULL,
        SubmittedAt        DATETIME2        NULL,
        SubmittedBy        NVARCHAR(150)    NULL,
        FinalizedAt        DATETIME2        NULL,
        FinalizedBy        NVARCHAR(150)    NULL,
        StatusRemarks      NVARCHAR(1000)   NULL,
        CreatedAt          DATETIME2        NOT NULL CONSTRAINT DF_MI_BankBranches_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy          NVARCHAR(150)    NULL,
        UpdatedAt          DATETIME2        NULL,
        UpdatedBy          NVARCHAR(150)    NULL,
        IsDeleted          BIT              NOT NULL CONSTRAINT DF_MI_BankBranches_IsDeleted DEFAULT 0,
        DeletedAt          DATETIME2        NULL,
        DeletedBy          NVARCHAR(150)    NULL,
        CONSTRAINT FK_MI_BankBranches_Bank FOREIGN KEY (BankId) REFERENCES dbo.MI_Banks (Id) ON DELETE NO ACTION
    );

    CREATE UNIQUE INDEX UX_MI_BankBranches_DocNo
        ON dbo.MI_BankBranches (DocumentNumber) WHERE IsDeleted = 0;
    CREATE UNIQUE INDEX UX_MI_BankBranches_Code_Active
        ON dbo.MI_BankBranches (Code) WHERE IsDeleted = 0 AND ApprovalStatus IN (0, 1, 2);
    CREATE INDEX IX_MI_BankBranches_BankId ON dbo.MI_BankBranches (BankId) WHERE IsDeleted = 0;
END;

-- 4b. MI_BankBranchContacts (Replaces legacy Attn1..3 / Phone1..3 / Fax1..3 / Email1..3)
IF OBJECT_ID(N'dbo.MI_BankBranchContacts', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MI_BankBranchContacts (
        Id           UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        BankBranchId UNIQUEIDENTIFIER NOT NULL,
        SortOrder    INT              NOT NULL CONSTRAINT DF_MI_BBContacts_Sort DEFAULT 1,
        ContactName  NVARCHAR(150)    NOT NULL,
        Attn         NVARCHAR(150)    NULL,
        Phone        NVARCHAR(60)     NULL,
        Fax          NVARCHAR(60)     NULL,
        Email        NVARCHAR(180)    NULL,
        IsPrimary    BIT              NOT NULL CONSTRAINT DF_MI_BBContacts_Primary DEFAULT 0,
        CreatedAt    DATETIME2        NOT NULL CONSTRAINT DF_MI_BBContacts_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy    NVARCHAR(150)    NULL,
        CONSTRAINT FK_MI_BBContacts_Branch FOREIGN KEY (BankBranchId) REFERENCES dbo.MI_BankBranches (Id) ON DELETE NO ACTION
    );

    CREATE INDEX IX_MI_BankBranchContacts_BranchId ON dbo.MI_BankBranchContacts (BankBranchId, SortOrder);
END;

-- 5. MI_BankInterestSetups (Effective-Date Flat/Tiering Interest Setup per BankBranch or All)
IF OBJECT_ID(N'dbo.MI_BankInterestSetups', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MI_BankInterestSetups (
        Id                 UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        DocumentNumber     NVARCHAR(40)     NOT NULL,
        EffectiveDate      DATE             NOT NULL,
        BankBranchId       UNIQUEIDENTIFIER NULL,
        FeeType            NVARCHAR(30)     NOT NULL CONSTRAINT DF_MI_BankInt_FeeType DEFAULT N'Flat',
        MinimumBalance     DECIMAL(18, 4)   NOT NULL CONSTRAINT DF_MI_BankInt_MinBal DEFAULT 0,
        InterestPercent    DECIMAL(18, 6)   NOT NULL CONSTRAINT DF_MI_BankInt_Pct DEFAULT 0,
        InterestDays       INT              NOT NULL CONSTRAINT DF_MI_BankInt_Days DEFAULT 365,
        RangeFrom          DECIMAL(18, 4)   NULL,
        RangeTo            DECIMAL(18, 4)   NULL,
        Remarks            NVARCHAR(500)    NULL,
        ApprovalStatus     INT              NOT NULL CONSTRAINT DF_MI_BankInt_ApprovalStatus DEFAULT 0,
        CurrentStepOrder   INT              NOT NULL CONSTRAINT DF_MI_BankInt_CurrentStep DEFAULT 0,
        TotalSteps         INT              NOT NULL CONSTRAINT DF_MI_BankInt_TotalSteps DEFAULT 0,
        ApprovalInstanceId UNIQUEIDENTIFIER NULL,
        SubmittedAt        DATETIME2        NULL,
        SubmittedBy        NVARCHAR(150)    NULL,
        FinalizedAt        DATETIME2        NULL,
        FinalizedBy        NVARCHAR(150)    NULL,
        StatusRemarks      NVARCHAR(1000)   NULL,
        CreatedAt          DATETIME2        NOT NULL CONSTRAINT DF_MI_BankInt_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy          NVARCHAR(150)    NULL,
        UpdatedAt          DATETIME2        NULL,
        UpdatedBy          NVARCHAR(150)    NULL,
        IsDeleted          BIT              NOT NULL CONSTRAINT DF_MI_BankInt_IsDeleted DEFAULT 0,
        DeletedAt          DATETIME2        NULL,
        DeletedBy          NVARCHAR(150)    NULL,
        CONSTRAINT FK_MI_BankInt_Branch FOREIGN KEY (BankBranchId) REFERENCES dbo.MI_BankBranches (Id) ON DELETE NO ACTION
    );

    CREATE UNIQUE INDEX UX_MI_BankInterestSetups_DocNo
        ON dbo.MI_BankInterestSetups (DocumentNumber) WHERE IsDeleted = 0;
    CREATE INDEX IX_MI_BankInterestSetups_EffBranch
        ON dbo.MI_BankInterestSetups (EffectiveDate DESC, BankBranchId) WHERE IsDeleted = 0;
END;

-- 6. MI_Counterparts (Brokers, Dealers, Money Market & Fixed Income Counterparties)
IF OBJECT_ID(N'dbo.MI_Counterparts', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MI_Counterparts (
        Id                    UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        DocumentNumber        NVARCHAR(40)     NOT NULL,
        Code                  NVARCHAR(50)     NOT NULL,
        Name                  NVARCHAR(200)    NOT NULL,
        BloombergCode         NVARCHAR(80)     NULL,
        SinvestCode           NVARCHAR(50)     NULL,
        CounterpartType       NVARCHAR(40)     NOT NULL CONSTRAINT DF_MI_Counterparts_Type DEFAULT N'Broker',
        MarketId              UNIQUEIDENTIFIER NULL,
        CountryCode           NVARCHAR(10)     NOT NULL CONSTRAINT DF_MI_Counterparts_Country DEFAULT N'ID',
        CurrencyId            UNIQUEIDENTIFIER NULL,
        SafekeepingAccountNo  NVARCHAR(80)     NULL,
        PlaceOfSettlement     NVARCHAR(120)    NULL,
        AlternateCode         NVARCHAR(50)     NULL,
        AlternateName         NVARCHAR(200)    NULL,
        IsBank                BIT              NOT NULL CONSTRAINT DF_MI_Counterparts_IsBank DEFAULT 0,
        LimitTrxForStampDuty  DECIMAL(18, 4)   NOT NULL CONSTRAINT DF_MI_Counterparts_LimitStamp DEFAULT 0,
        FeeStampDuty          DECIMAL(18, 4)   NOT NULL CONSTRAINT DF_MI_Counterparts_FeeStamp DEFAULT 0,
        RoundingMode          NVARCHAR(30)     NOT NULL CONSTRAINT DF_MI_Counterparts_Rounding DEFAULT N'Normal',
        DecimalPlaces         TINYINT          NOT NULL CONSTRAINT DF_MI_Counterparts_Decimal DEFAULT 2,
        ContactPerson         NVARCHAR(150)    NULL,
        Email                 NVARCHAR(180)    NULL,
        Phone                 NVARCHAR(60)     NULL,
        Fax                   NVARCHAR(60)     NULL,
        Address               NVARCHAR(500)    NULL,
        Description           NVARCHAR(500)    NULL,
        ApprovalStatus        INT              NOT NULL CONSTRAINT DF_MI_Counterparts_ApprovalStatus DEFAULT 0,
        CurrentStepOrder      INT              NOT NULL CONSTRAINT DF_MI_Counterparts_CurrentStep DEFAULT 0,
        TotalSteps            INT              NOT NULL CONSTRAINT DF_MI_Counterparts_TotalSteps DEFAULT 0,
        ApprovalInstanceId    UNIQUEIDENTIFIER NULL,
        SubmittedAt           DATETIME2        NULL,
        SubmittedBy           NVARCHAR(150)    NULL,
        FinalizedAt           DATETIME2        NULL,
        FinalizedBy           NVARCHAR(150)    NULL,
        StatusRemarks         NVARCHAR(1000)   NULL,
        CreatedAt             DATETIME2        NOT NULL CONSTRAINT DF_MI_Counterparts_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy             NVARCHAR(150)    NULL,
        UpdatedAt             DATETIME2        NULL,
        UpdatedBy             NVARCHAR(150)    NULL,
        IsDeleted             BIT              NOT NULL CONSTRAINT DF_MI_Counterparts_IsDeleted DEFAULT 0,
        DeletedAt             DATETIME2        NULL,
        DeletedBy             NVARCHAR(150)    NULL,
        CONSTRAINT FK_MI_Counterparts_Market   FOREIGN KEY (MarketId)   REFERENCES dbo.MI_Markets (Id)    ON DELETE NO ACTION,
        CONSTRAINT FK_MI_Counterparts_Currency FOREIGN KEY (CurrencyId) REFERENCES dbo.MI_Currencies (Id) ON DELETE NO ACTION
    );

    CREATE UNIQUE INDEX UX_MI_Counterparts_DocNo
        ON dbo.MI_Counterparts (DocumentNumber) WHERE IsDeleted = 0;
    CREATE UNIQUE INDEX UX_MI_Counterparts_Code_Active
        ON dbo.MI_Counterparts (Code) WHERE IsDeleted = 0 AND ApprovalStatus IN (0, 1, 2);
END;

-- 6b. MI_CounterpartFeeSetups (Child Fee / APERD Tier Schedule per Counterpart)
IF OBJECT_ID(N'dbo.MI_CounterpartFeeSetups', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MI_CounterpartFeeSetups (
        Id             UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        CounterpartId  UNIQUEIDENTIFIER NOT NULL,
        EffectiveDate  DATE             NOT NULL,
        FeeType        NVARCHAR(40)     NOT NULL CONSTRAINT DF_MI_CtpFees_Type DEFAULT N'Flat',
        RangeFrom      DECIMAL(18, 4)   NOT NULL CONSTRAINT DF_MI_CtpFees_From DEFAULT 0,
        RangeTo        DECIMAL(18, 4)   NULL,
        PortionPercent DECIMAL(18, 6)   NOT NULL CONSTRAINT DF_MI_CtpFees_Pct DEFAULT 0,
        PortionAmount  DECIMAL(18, 4)   NOT NULL CONSTRAINT DF_MI_CtpFees_Amt DEFAULT 0,
        Remarks        NVARCHAR(500)    NULL,
        CreatedAt      DATETIME2        NOT NULL CONSTRAINT DF_MI_CtpFees_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy      NVARCHAR(150)    NULL,
        UpdatedAt      DATETIME2        NULL,
        UpdatedBy      NVARCHAR(150)    NULL,
        IsDeleted      BIT              NOT NULL CONSTRAINT DF_MI_CtpFees_IsDeleted DEFAULT 0,
        DeletedAt      DATETIME2        NULL,
        DeletedBy      NVARCHAR(150)    NULL,
        CONSTRAINT FK_MI_CtpFees_Counterpart FOREIGN KEY (CounterpartId) REFERENCES dbo.MI_Counterparts (Id) ON DELETE NO ACTION
    );

    CREATE INDEX IX_MI_CounterpartFeeSetups_CounterpartId
        ON dbo.MI_CounterpartFeeSetups (CounterpartId, EffectiveDate DESC) WHERE IsDeleted = 0;
END;

-- 7. MI_CounterpartCommissions (12-Decimal Brokerage Fee & Component Rounding Matrix)
IF OBJECT_ID(N'dbo.MI_CounterpartCommissions', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MI_CounterpartCommissions (
        Id                    UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        DocumentNumber        NVARCHAR(40)     NOT NULL,
        EffectiveDate         DATE             NOT NULL,
        Code                  NVARCHAR(60)     NOT NULL,
        CounterpartId         UNIQUEIDENTIFIER NOT NULL,
        FundId                UNIQUEIDENTIFIER NULL,
        FundLabel             NVARCHAR(150)    NULL,
        CurrencyId            UNIQUEIDENTIFIER NOT NULL,
        BoardType             NVARCHAR(30)     NOT NULL CONSTRAINT DF_MI_CtpComm_Board DEFAULT N'RG',
        IncludeTax            BIT              NOT NULL CONSTRAINT DF_MI_CtpComm_IncTax DEFAULT 1,
        BrokerFeePercent      DECIMAL(18, 12)  NOT NULL CONSTRAINT DF_MI_CtpComm_Broker DEFAULT 0,
        CommissionPercent     DECIMAL(18, 12)  NOT NULL CONSTRAINT DF_MI_CtpComm_Comm DEFAULT 0,
        LevyPercent           DECIMAL(18, 12)  NOT NULL CONSTRAINT DF_MI_CtpComm_Levy DEFAULT 0,
        KPEIPercent           DECIMAL(18, 12)  NOT NULL CONSTRAINT DF_MI_CtpComm_KPEI DEFAULT 0,
        VATPercent            DECIMAL(18, 12)  NOT NULL CONSTRAINT DF_MI_CtpComm_VAT DEFAULT 0,
        WHTPercent            DECIMAL(18, 12)  NOT NULL CONSTRAINT DF_MI_CtpComm_WHT DEFAULT 0,
        IncomeTaxSellPercent  DECIMAL(18, 12)  NOT NULL CONSTRAINT DF_MI_CtpComm_TaxSell DEFAULT 0,
        OtcType               NVARCHAR(20)     NOT NULL CONSTRAINT DF_MI_CtpComm_OtcType DEFAULT N'Percent',
        OTCPercent            DECIMAL(18, 12)  NOT NULL CONSTRAINT DF_MI_CtpComm_OtcPct DEFAULT 0,
        OTCAmount             DECIMAL(18, 4)   NOT NULL CONSTRAINT DF_MI_CtpComm_OtcAmt DEFAULT 0,
        ComponentRoundingJson NVARCHAR(MAX)    NULL,
        Remarks               NVARCHAR(500)    NULL,
        ApprovalStatus        INT              NOT NULL CONSTRAINT DF_MI_CtpComm_ApprovalStatus DEFAULT 0,
        CurrentStepOrder      INT              NOT NULL CONSTRAINT DF_MI_CtpComm_CurrentStep DEFAULT 0,
        TotalSteps            INT              NOT NULL CONSTRAINT DF_MI_CtpComm_TotalSteps DEFAULT 0,
        ApprovalInstanceId    UNIQUEIDENTIFIER NULL,
        SubmittedAt           DATETIME2        NULL,
        SubmittedBy           NVARCHAR(150)    NULL,
        FinalizedAt           DATETIME2        NULL,
        FinalizedBy           NVARCHAR(150)    NULL,
        StatusRemarks         NVARCHAR(1000)   NULL,
        CreatedAt             DATETIME2        NOT NULL CONSTRAINT DF_MI_CtpComm_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy             NVARCHAR(150)    NULL,
        UpdatedAt             DATETIME2        NULL,
        UpdatedBy             NVARCHAR(150)    NULL,
        IsDeleted             BIT              NOT NULL CONSTRAINT DF_MI_CtpComm_IsDeleted DEFAULT 0,
        DeletedAt             DATETIME2        NULL,
        DeletedBy             NVARCHAR(150)    NULL,
        CONSTRAINT FK_MI_CtpComm_Counterpart FOREIGN KEY (CounterpartId) REFERENCES dbo.MI_Counterparts (Id) ON DELETE NO ACTION,
        CONSTRAINT FK_MI_CtpComm_Currency    FOREIGN KEY (CurrencyId)    REFERENCES dbo.MI_Currencies (Id)   ON DELETE NO ACTION
    );

    CREATE UNIQUE INDEX UX_MI_CounterpartCommissions_DocNo
        ON dbo.MI_CounterpartCommissions (DocumentNumber) WHERE IsDeleted = 0;
    CREATE UNIQUE INDEX UX_MI_CounterpartCommissions_Code_Active
        ON dbo.MI_CounterpartCommissions (Code) WHERE IsDeleted = 0 AND ApprovalStatus IN (0, 1, 2);
    CREATE INDEX IX_MI_CounterpartCommissions_Lookup
        ON dbo.MI_CounterpartCommissions (CounterpartId, EffectiveDate DESC, BoardType) WHERE IsDeleted = 0;
END;

-- 8. MI_Consignees (Billing, Beneficiary & Tax Counterparties)
IF OBJECT_ID(N'dbo.MI_Consignees', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MI_Consignees (
        Id                 UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        DocumentNumber     NVARCHAR(40)     NOT NULL,
        Code               NVARCHAR(50)     NOT NULL,
        Name               NVARCHAR(200)    NOT NULL,
        AccountNo          NVARCHAR(80)     NULL,
        BankInformation    NVARCHAR(250)    NULL,
        BeneficiaryName    NVARCHAR(200)    NULL,
        TaxId              NVARCHAR(40)     NULL,
        CurrencyId         UNIQUEIDENTIFIER NULL,
        TaxTypeCode        NVARCHAR(40)     NULL,
        IsPPN              BIT              NOT NULL CONSTRAINT DF_MI_Consignees_IsPPN DEFAULT 0,
        TaxPercentage      DECIMAL(18, 4)   NOT NULL CONSTRAINT DF_MI_Consignees_TaxPct DEFAULT 0,
        IncomeType         NVARCHAR(100)    NULL,
        PersonName         NVARCHAR(150)    NULL,
        Position           NVARCHAR(120)    NULL,
        Phone              NVARCHAR(60)     NULL,
        Fax                NVARCHAR(60)     NULL,
        Email              NVARCHAR(180)    NULL,
        Address            NVARCHAR(500)    NULL,
        Description        NVARCHAR(500)    NULL,
        ApprovalStatus     INT              NOT NULL CONSTRAINT DF_MI_Consignees_ApprovalStatus DEFAULT 0,
        CurrentStepOrder   INT              NOT NULL CONSTRAINT DF_MI_Consignees_CurrentStep DEFAULT 0,
        TotalSteps         INT              NOT NULL CONSTRAINT DF_MI_Consignees_TotalSteps DEFAULT 0,
        ApprovalInstanceId UNIQUEIDENTIFIER NULL,
        SubmittedAt        DATETIME2        NULL,
        SubmittedBy        NVARCHAR(150)    NULL,
        FinalizedAt        DATETIME2        NULL,
        FinalizedBy        NVARCHAR(150)    NULL,
        StatusRemarks      NVARCHAR(1000)   NULL,
        CreatedAt          DATETIME2        NOT NULL CONSTRAINT DF_MI_Consignees_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy          NVARCHAR(150)    NULL,
        UpdatedAt          DATETIME2        NULL,
        UpdatedBy          NVARCHAR(150)    NULL,
        IsDeleted          BIT              NOT NULL CONSTRAINT DF_MI_Consignees_IsDeleted DEFAULT 0,
        DeletedAt          DATETIME2        NULL,
        DeletedBy          NVARCHAR(150)    NULL,
        CONSTRAINT FK_MI_Consignees_Currency FOREIGN KEY (CurrencyId) REFERENCES dbo.MI_Currencies (Id) ON DELETE NO ACTION
    );

    CREATE UNIQUE INDEX UX_MI_Consignees_DocNo
        ON dbo.MI_Consignees (DocumentNumber) WHERE IsDeleted = 0;
    CREATE UNIQUE INDEX UX_MI_Consignees_Code_Active
        ON dbo.MI_Consignees (Code) WHERE IsDeleted = 0 AND ApprovalStatus IN (0, 1, 2);
END;
