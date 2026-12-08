-- =============================================================================
-- Migration 0006: Product MI v2 — Master Data Sub 3 (Instruments & Market Data)
-- 18 Full-Approval Tables + 3 Child Tables (100% Dapper + Filtered Unique Indexes)
-- =============================================================================

-- 1a. MI_Sectors
IF OBJECT_ID(N'dbo.MI_Sectors', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MI_Sectors (
        Id                 UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        DocumentNumber     NVARCHAR(40)     NOT NULL,
        Code               NVARCHAR(50)     NOT NULL,
        Name               NVARCHAR(200)    NOT NULL,
        Description        NVARCHAR(500)    NULL,
        ApprovalStatus     INT              NOT NULL CONSTRAINT DF_MI_Sectors_ApprovalStatus DEFAULT 0,
        CurrentStepOrder   INT              NOT NULL CONSTRAINT DF_MI_Sectors_CurrentStep DEFAULT 0,
        TotalSteps         INT              NOT NULL CONSTRAINT DF_MI_Sectors_TotalSteps DEFAULT 0,
        ApprovalInstanceId UNIQUEIDENTIFIER NULL,
        SubmittedAt        DATETIME2        NULL,
        SubmittedBy        NVARCHAR(150)    NULL,
        FinalizedAt        DATETIME2        NULL,
        FinalizedBy        NVARCHAR(150)    NULL,
        StatusRemarks      NVARCHAR(1000)   NULL,
        CreatedAt          DATETIME2        NOT NULL CONSTRAINT DF_MI_Sectors_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy          NVARCHAR(150)    NULL,
        UpdatedAt          DATETIME2        NULL,
        UpdatedBy          NVARCHAR(150)    NULL,
        IsDeleted          BIT              NOT NULL CONSTRAINT DF_MI_Sectors_IsDeleted DEFAULT 0,
        DeletedAt          DATETIME2        NULL,
        DeletedBy          NVARCHAR(150)    NULL
    );
    CREATE UNIQUE INDEX UX_MI_Sectors_DocNo ON dbo.MI_Sectors (DocumentNumber) WHERE IsDeleted = 0;
    CREATE UNIQUE INDEX UX_MI_Sectors_Code_Active ON dbo.MI_Sectors (Code) WHERE IsDeleted = 0 AND ApprovalStatus IN (0, 1, 2);
END;

-- 1b. MI_SubSectors
IF OBJECT_ID(N'dbo.MI_SubSectors', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MI_SubSectors (
        Id                 UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        DocumentNumber     NVARCHAR(40)     NOT NULL,
        SectorId           UNIQUEIDENTIFIER NOT NULL,
        Code               NVARCHAR(50)     NOT NULL,
        Name               NVARCHAR(200)    NOT NULL,
        Description        NVARCHAR(500)    NULL,
        ApprovalStatus     INT              NOT NULL CONSTRAINT DF_MI_SubSectors_ApprovalStatus DEFAULT 0,
        CurrentStepOrder   INT              NOT NULL CONSTRAINT DF_MI_SubSectors_CurrentStep DEFAULT 0,
        TotalSteps         INT              NOT NULL CONSTRAINT DF_MI_SubSectors_TotalSteps DEFAULT 0,
        ApprovalInstanceId UNIQUEIDENTIFIER NULL,
        SubmittedAt        DATETIME2        NULL,
        SubmittedBy        NVARCHAR(150)    NULL,
        FinalizedAt        DATETIME2        NULL,
        FinalizedBy        NVARCHAR(150)    NULL,
        StatusRemarks      NVARCHAR(1000)   NULL,
        CreatedAt          DATETIME2        NOT NULL CONSTRAINT DF_MI_SubSectors_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy          NVARCHAR(150)    NULL,
        UpdatedAt          DATETIME2        NULL,
        UpdatedBy          NVARCHAR(150)    NULL,
        IsDeleted          BIT              NOT NULL CONSTRAINT DF_MI_SubSectors_IsDeleted DEFAULT 0,
        DeletedAt          DATETIME2        NULL,
        DeletedBy          NVARCHAR(150)    NULL,
        CONSTRAINT FK_MI_SubSectors_Sector FOREIGN KEY (SectorId) REFERENCES dbo.MI_Sectors (Id) ON DELETE NO ACTION
    );
    CREATE UNIQUE INDEX UX_MI_SubSectors_DocNo ON dbo.MI_SubSectors (DocumentNumber) WHERE IsDeleted = 0;
    CREATE UNIQUE INDEX UX_MI_SubSectors_Code_Active ON dbo.MI_SubSectors (Code) WHERE IsDeleted = 0 AND ApprovalStatus IN (0, 1, 2);
END;

-- 1c. MI_Industries
IF OBJECT_ID(N'dbo.MI_Industries', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MI_Industries (
        Id                 UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        DocumentNumber     NVARCHAR(40)     NOT NULL,
        SubSectorId        UNIQUEIDENTIFIER NOT NULL,
        Code               NVARCHAR(50)     NOT NULL,
        Name               NVARCHAR(200)    NOT NULL,
        Description        NVARCHAR(500)    NULL,
        ApprovalStatus     INT              NOT NULL CONSTRAINT DF_MI_Industries_ApprovalStatus DEFAULT 0,
        CurrentStepOrder   INT              NOT NULL CONSTRAINT DF_MI_Industries_CurrentStep DEFAULT 0,
        TotalSteps         INT              NOT NULL CONSTRAINT DF_MI_Industries_TotalSteps DEFAULT 0,
        ApprovalInstanceId UNIQUEIDENTIFIER NULL,
        SubmittedAt        DATETIME2        NULL,
        SubmittedBy        NVARCHAR(150)    NULL,
        FinalizedAt        DATETIME2        NULL,
        FinalizedBy        NVARCHAR(150)    NULL,
        StatusRemarks      NVARCHAR(1000)   NULL,
        CreatedAt          DATETIME2        NOT NULL CONSTRAINT DF_MI_Industries_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy          NVARCHAR(150)    NULL,
        UpdatedAt          DATETIME2        NULL,
        UpdatedBy          NVARCHAR(150)    NULL,
        IsDeleted          BIT              NOT NULL CONSTRAINT DF_MI_Industries_IsDeleted DEFAULT 0,
        DeletedAt          DATETIME2        NULL,
        DeletedBy          NVARCHAR(150)    NULL,
        CONSTRAINT FK_MI_Industries_SubSector FOREIGN KEY (SubSectorId) REFERENCES dbo.MI_SubSectors (Id) ON DELETE NO ACTION
    );
    CREATE UNIQUE INDEX UX_MI_Industries_DocNo ON dbo.MI_Industries (DocumentNumber) WHERE IsDeleted = 0;
    CREATE UNIQUE INDEX UX_MI_Industries_Code_Active ON dbo.MI_Industries (Code) WHERE IsDeleted = 0 AND ApprovalStatus IN (0, 1, 2);
END;

-- 1d. MI_SubIndustries
IF OBJECT_ID(N'dbo.MI_SubIndustries', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MI_SubIndustries (
        Id                 UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        DocumentNumber     NVARCHAR(40)     NOT NULL,
        IndustryId         UNIQUEIDENTIFIER NOT NULL,
        Code               NVARCHAR(50)     NOT NULL,
        Name               NVARCHAR(200)    NOT NULL,
        Description        NVARCHAR(500)    NULL,
        ApprovalStatus     INT              NOT NULL CONSTRAINT DF_MI_SubIndustries_ApprovalStatus DEFAULT 0,
        CurrentStepOrder   INT              NOT NULL CONSTRAINT DF_MI_SubIndustries_CurrentStep DEFAULT 0,
        TotalSteps         INT              NOT NULL CONSTRAINT DF_MI_SubIndustries_TotalSteps DEFAULT 0,
        ApprovalInstanceId UNIQUEIDENTIFIER NULL,
        SubmittedAt        DATETIME2        NULL,
        SubmittedBy        NVARCHAR(150)    NULL,
        FinalizedAt        DATETIME2        NULL,
        FinalizedBy        NVARCHAR(150)    NULL,
        StatusRemarks      NVARCHAR(1000)   NULL,
        CreatedAt          DATETIME2        NOT NULL CONSTRAINT DF_MI_SubIndustries_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy          NVARCHAR(150)    NULL,
        UpdatedAt          DATETIME2        NULL,
        UpdatedBy          NVARCHAR(150)    NULL,
        IsDeleted          BIT              NOT NULL CONSTRAINT DF_MI_SubIndustries_IsDeleted DEFAULT 0,
        DeletedAt          DATETIME2        NULL,
        DeletedBy          NVARCHAR(150)    NULL,
        CONSTRAINT FK_MI_SubIndustries_Industry FOREIGN KEY (IndustryId) REFERENCES dbo.MI_Industries (Id) ON DELETE NO ACTION
    );
    CREATE UNIQUE INDEX UX_MI_SubIndustries_DocNo ON dbo.MI_SubIndustries (DocumentNumber) WHERE IsDeleted = 0;
    CREATE UNIQUE INDEX UX_MI_SubIndustries_Code_Active ON dbo.MI_SubIndustries (Code) WHERE IsDeleted = 0 AND ApprovalStatus IN (0, 1, 2);
END;

-- 2a. MI_InstrumentTypes (GroupType: 1=Equity, 2=Bond, 3=TimeDeposit, 4=MutualFund)
IF OBJECT_ID(N'dbo.MI_InstrumentTypes', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MI_InstrumentTypes (
        Id                 UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        DocumentNumber     NVARCHAR(40)     NOT NULL,
        Code               NVARCHAR(50)     NOT NULL,
        Name               NVARCHAR(200)    NOT NULL,
        TypeCode           NVARCHAR(40)     NOT NULL,
        GroupType          INT              NOT NULL,
        BondType           NVARCHAR(40)     NULL,
        Description        NVARCHAR(500)    NULL,
        ApprovalStatus     INT              NOT NULL CONSTRAINT DF_MI_InstTypes_ApprovalStatus DEFAULT 0,
        CurrentStepOrder   INT              NOT NULL CONSTRAINT DF_MI_InstTypes_CurrentStep DEFAULT 0,
        TotalSteps         INT              NOT NULL CONSTRAINT DF_MI_InstTypes_TotalSteps DEFAULT 0,
        ApprovalInstanceId UNIQUEIDENTIFIER NULL,
        SubmittedAt        DATETIME2        NULL,
        SubmittedBy        NVARCHAR(150)    NULL,
        FinalizedAt        DATETIME2        NULL,
        FinalizedBy        NVARCHAR(150)    NULL,
        StatusRemarks      NVARCHAR(1000)   NULL,
        CreatedAt          DATETIME2        NOT NULL CONSTRAINT DF_MI_InstTypes_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy          NVARCHAR(150)    NULL,
        UpdatedAt          DATETIME2        NULL,
        UpdatedBy          NVARCHAR(150)    NULL,
        IsDeleted          BIT              NOT NULL CONSTRAINT DF_MI_InstTypes_IsDeleted DEFAULT 0,
        DeletedAt          DATETIME2        NULL,
        DeletedBy          NVARCHAR(150)    NULL
    );
    CREATE UNIQUE INDEX UX_MI_InstrumentTypes_DocNo ON dbo.MI_InstrumentTypes (DocumentNumber) WHERE IsDeleted = 0;
    CREATE UNIQUE INDEX UX_MI_InstrumentTypes_Code_Active ON dbo.MI_InstrumentTypes (Code) WHERE IsDeleted = 0 AND ApprovalStatus IN (0, 1, 2);
END;

-- 2b. MI_Boards
IF OBJECT_ID(N'dbo.MI_Boards', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MI_Boards (
        Id                 UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        DocumentNumber     NVARCHAR(40)     NOT NULL,
        Code               NVARCHAR(40)     NOT NULL,
        Name               NVARCHAR(150)    NOT NULL,
        BoardType          NVARCHAR(40)     NOT NULL,
        Description        NVARCHAR(500)    NULL,
        ApprovalStatus     INT              NOT NULL CONSTRAINT DF_MI_Boards_ApprovalStatus DEFAULT 0,
        CurrentStepOrder   INT              NOT NULL CONSTRAINT DF_MI_Boards_CurrentStep DEFAULT 0,
        TotalSteps         INT              NOT NULL CONSTRAINT DF_MI_Boards_TotalSteps DEFAULT 0,
        ApprovalInstanceId UNIQUEIDENTIFIER NULL,
        SubmittedAt        DATETIME2        NULL,
        SubmittedBy        NVARCHAR(150)    NULL,
        FinalizedAt        DATETIME2        NULL,
        FinalizedBy        NVARCHAR(150)    NULL,
        StatusRemarks      NVARCHAR(1000)   NULL,
        CreatedAt          DATETIME2        NOT NULL CONSTRAINT DF_MI_Boards_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy          NVARCHAR(150)    NULL,
        UpdatedAt          DATETIME2        NULL,
        UpdatedBy          NVARCHAR(150)    NULL,
        IsDeleted          BIT              NOT NULL CONSTRAINT DF_MI_Boards_IsDeleted DEFAULT 0,
        DeletedAt          DATETIME2        NULL,
        DeletedBy          NVARCHAR(150)    NULL
    );
    CREATE UNIQUE INDEX UX_MI_Boards_DocNo ON dbo.MI_Boards (DocumentNumber) WHERE IsDeleted = 0;
    CREATE UNIQUE INDEX UX_MI_Boards_Code_Active ON dbo.MI_Boards (Code) WHERE IsDeleted = 0 AND ApprovalStatus IN (0, 1, 2);
END;

-- 3a. MI_Instruments (Dynamic Multi-Asset Security Master — ClientCode = '00')
IF OBJECT_ID(N'dbo.MI_Instruments', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MI_Instruments (
        Id                    UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        DocumentNumber        NVARCHAR(40)     NOT NULL,
        Code                  NVARCHAR(60)     NOT NULL,
        Name                  NVARCHAR(250)    NOT NULL,
        ShortName             NVARCHAR(100)    NULL,
        InstrumentTypeId      UNIQUEIDENTIFIER NOT NULL,
        ISIN                  NVARCHAR(40)     NULL,
        MarketId              UNIQUEIDENTIFIER NULL,
        CurrencyId            UNIQUEIDENTIFIER NOT NULL,
        BloombergCode         NVARCHAR(80)     NULL,
        BloombergISIN         NVARCHAR(60)     NULL,
        BloombergSecId        NVARCHAR(80)     NULL,
        BloombergUniqueId     NVARCHAR(80)     NULL,
        IsAffiliated          BIT              NOT NULL CONSTRAINT DF_MI_Inst_Affiliated DEFAULT 0,
        CompanyTypeCode       NVARCHAR(40)     NULL,
        -- Equity & Bond shared
        IssuerId              UNIQUEIDENTIFIER NULL,
        HoldingId             UNIQUEIDENTIFIER NULL,
        SubSectorId           UNIQUEIDENTIFIER NULL,
        IssueDate             DATE             NULL,
        CountryCode           NVARCHAR(10)     NULL,
        Sedol                 NVARCHAR(40)     NULL,
        LotInShare            DECIMAL(18, 4)   NOT NULL CONSTRAINT DF_MI_Inst_Lot DEFAULT 100,
        -- Bond & Time Deposit shared
        MaturityDate          DATE             NULL,
        FirstCouponDate       DATE             NULL,
        InterestDaysType      NVARCHAR(40)     NULL,
        InterestType          NVARCHAR(40)     NULL,
        InterestPaymentType   NVARCHAR(40)     NULL,
        InterestPercent       DECIMAL(18, 6)   NOT NULL CONSTRAINT DF_MI_Inst_IntPct DEFAULT 0,
        TaxExpensePercent     DECIMAL(18, 6)   NOT NULL CONSTRAINT DF_MI_Inst_TaxPct DEFAULT 0,
        BondRating            NVARCHAR(30)     NULL,
        SukukType             NVARCHAR(40)     NULL,
        IsBondDefault         BIT              NOT NULL CONSTRAINT DF_MI_Inst_BondDef DEFAULT 0,
        -- Time Deposit specific
        BankId                UNIQUEIDENTIFIER NULL,
        BankBranchId          UNIQUEIDENTIFIER NULL,
        DepositCategory       NVARCHAR(40)     NULL,
        DepositoType          NVARCHAR(40)     NULL,
        -- Mutual Fund specific
        ReksadanaType         NVARCHAR(40)     NULL,
        RegulatorHaircut      DECIMAL(18, 4)   NOT NULL CONSTRAINT DF_MI_Inst_Haircut DEFAULT 0,
        BankAccountNo         NVARCHAR(80)     NULL,
        DefaultPaymentDate    TINYINT          NULL,
        CounterpartId         UNIQUEIDENTIFIER NULL,
        Remarks               NVARCHAR(500)    NULL,
        ApprovalStatus        INT              NOT NULL CONSTRAINT DF_MI_Inst_ApprovalStatus DEFAULT 0,
        CurrentStepOrder      INT              NOT NULL CONSTRAINT DF_MI_Inst_CurrentStep DEFAULT 0,
        TotalSteps            INT              NOT NULL CONSTRAINT DF_MI_Inst_TotalSteps DEFAULT 0,
        ApprovalInstanceId    UNIQUEIDENTIFIER NULL,
        SubmittedAt           DATETIME2        NULL,
        SubmittedBy           NVARCHAR(150)    NULL,
        FinalizedAt           DATETIME2        NULL,
        FinalizedBy           NVARCHAR(150)    NULL,
        StatusRemarks         NVARCHAR(1000)   NULL,
        CreatedAt             DATETIME2        NOT NULL CONSTRAINT DF_MI_Inst_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy             NVARCHAR(150)    NULL,
        UpdatedAt             DATETIME2        NULL,
        UpdatedBy             NVARCHAR(150)    NULL,
        IsDeleted             BIT              NOT NULL CONSTRAINT DF_MI_Inst_IsDeleted DEFAULT 0,
        DeletedAt             DATETIME2        NULL,
        DeletedBy             NVARCHAR(150)    NULL,
        CONSTRAINT FK_MI_Inst_Type        FOREIGN KEY (InstrumentTypeId) REFERENCES dbo.MI_InstrumentTypes (Id) ON DELETE NO ACTION,
        CONSTRAINT FK_MI_Inst_Market      FOREIGN KEY (MarketId)         REFERENCES dbo.MI_Markets (Id)         ON DELETE NO ACTION,
        CONSTRAINT FK_MI_Inst_Currency    FOREIGN KEY (CurrencyId)       REFERENCES dbo.MI_Currencies (Id)      ON DELETE NO ACTION,
        CONSTRAINT FK_MI_Inst_Issuer      FOREIGN KEY (IssuerId)         REFERENCES dbo.MI_Issuers (Id)         ON DELETE NO ACTION,
        CONSTRAINT FK_MI_Inst_Holding     FOREIGN KEY (HoldingId)        REFERENCES dbo.MI_Holdings (Id)        ON DELETE NO ACTION,
        CONSTRAINT FK_MI_Inst_SubSector   FOREIGN KEY (SubSectorId)      REFERENCES dbo.MI_SubSectors (Id)      ON DELETE NO ACTION,
        CONSTRAINT FK_MI_Inst_Bank        FOREIGN KEY (BankId)           REFERENCES dbo.MI_Banks (Id)           ON DELETE NO ACTION,
        CONSTRAINT FK_MI_Inst_BankBranch  FOREIGN KEY (BankBranchId)     REFERENCES dbo.MI_BankBranches (Id)    ON DELETE NO ACTION,
        CONSTRAINT FK_MI_Inst_Counterpart FOREIGN KEY (CounterpartId)    REFERENCES dbo.MI_Counterparts (Id)    ON DELETE NO ACTION
    );
    CREATE UNIQUE INDEX UX_MI_Instruments_DocNo ON dbo.MI_Instruments (DocumentNumber) WHERE IsDeleted = 0;
    CREATE UNIQUE INDEX UX_MI_Instruments_Code_Active ON dbo.MI_Instruments (Code) WHERE IsDeleted = 0 AND ApprovalStatus IN (0, 1, 2);
    CREATE INDEX IX_MI_Instruments_Type ON dbo.MI_Instruments (InstrumentTypeId) WHERE IsDeleted = 0;
END;

-- 3b. MI_InstrumentFeeSetups (Child Management Fee Override per Instrument & Fund)
IF OBJECT_ID(N'dbo.MI_InstrumentFeeSetups', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MI_InstrumentFeeSetups (
        Id            UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        InstrumentId  UNIQUEIDENTIFIER NOT NULL,
        EffectiveDate DATE             NOT NULL,
        FundId        UNIQUEIDENTIFIER NULL,
        FundLabel     NVARCHAR(150)    NOT NULL CONSTRAINT DF_MI_InstFee_FundLabel DEFAULT N'All Funds',
        FeeType       NVARCHAR(40)     NOT NULL CONSTRAINT DF_MI_InstFee_Type DEFAULT N'ManagementFee',
        FeePercent    DECIMAL(18, 6)   NOT NULL CONSTRAINT DF_MI_InstFee_Pct DEFAULT 0,
        Remarks       NVARCHAR(500)    NULL,
        CreatedAt     DATETIME2        NOT NULL CONSTRAINT DF_MI_InstFee_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy     NVARCHAR(150)    NULL,
        IsDeleted     BIT              NOT NULL CONSTRAINT DF_MI_InstFee_IsDeleted DEFAULT 0,
        DeletedAt     DATETIME2        NULL,
        DeletedBy     NVARCHAR(150)    NULL,
        CONSTRAINT FK_MI_InstFee_Instrument FOREIGN KEY (InstrumentId) REFERENCES dbo.MI_Instruments (Id) ON DELETE NO ACTION
    );
    CREATE INDEX IX_MI_InstrumentFeeSetups_Inst ON dbo.MI_InstrumentFeeSetups (InstrumentId, EffectiveDate DESC) WHERE IsDeleted = 0;
END;

-- 4a. MI_Universes (Instrument Universe Header)
IF OBJECT_ID(N'dbo.MI_Universes', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MI_Universes (
        Id                 UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        DocumentNumber     NVARCHAR(40)     NOT NULL,
        Code               NVARCHAR(50)     NOT NULL,
        Name               NVARCHAR(200)    NOT NULL,
        Description        NVARCHAR(500)    NULL,
        ApprovalStatus     INT              NOT NULL CONSTRAINT DF_MI_Universes_ApprovalStatus DEFAULT 0,
        CurrentStepOrder   INT              NOT NULL CONSTRAINT DF_MI_Universes_CurrentStep DEFAULT 0,
        TotalSteps         INT              NOT NULL CONSTRAINT DF_MI_Universes_TotalSteps DEFAULT 0,
        ApprovalInstanceId UNIQUEIDENTIFIER NULL,
        SubmittedAt        DATETIME2        NULL,
        SubmittedBy        NVARCHAR(150)    NULL,
        FinalizedAt        DATETIME2        NULL,
        FinalizedBy        NVARCHAR(150)    NULL,
        StatusRemarks      NVARCHAR(1000)   NULL,
        CreatedAt          DATETIME2        NOT NULL CONSTRAINT DF_MI_Universes_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy          NVARCHAR(150)    NULL,
        UpdatedAt          DATETIME2        NULL,
        UpdatedBy          NVARCHAR(150)    NULL,
        IsDeleted          BIT              NOT NULL CONSTRAINT DF_MI_Universes_IsDeleted DEFAULT 0,
        DeletedAt          DATETIME2        NULL,
        DeletedBy          NVARCHAR(150)    NULL
    );
    CREATE UNIQUE INDEX UX_MI_Universes_DocNo ON dbo.MI_Universes (DocumentNumber) WHERE IsDeleted = 0;
    CREATE UNIQUE INDEX UX_MI_Universes_Code_Active ON dbo.MI_Universes (Code) WHERE IsDeleted = 0 AND ApprovalStatus IN (0, 1, 2);
END;

-- 4b. MI_UniverseItems (Child Approved Instrument / Bank Limit entries inside a Universe)
IF OBJECT_ID(N'dbo.MI_UniverseItems', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MI_UniverseItems (
        Id               UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        UniverseId       UNIQUEIDENTIFIER NOT NULL,
        InstrumentTypeId UNIQUEIDENTIFIER NULL,
        InstrumentId     UNIQUEIDENTIFIER NULL,
        BankId           UNIQUEIDENTIFIER NULL,
        IssuerId         UNIQUEIDENTIFIER NULL,
        ValueDate        DATE             NOT NULL,
        BankLimit        DECIMAL(18, 4)   NOT NULL CONSTRAINT DF_MI_UnivItem_BankLimit DEFAULT 0,
        Remarks          NVARCHAR(500)    NULL,
        CreatedAt        DATETIME2        NOT NULL CONSTRAINT DF_MI_UnivItem_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy        NVARCHAR(150)    NULL,
        IsDeleted        BIT              NOT NULL CONSTRAINT DF_MI_UnivItem_IsDeleted DEFAULT 0,
        DeletedAt        DATETIME2        NULL,
        DeletedBy        NVARCHAR(150)    NULL,
        CONSTRAINT FK_MI_UnivItem_Universe FOREIGN KEY (UniverseId)       REFERENCES dbo.MI_Universes (Id)       ON DELETE NO ACTION,
        CONSTRAINT FK_MI_UnivItem_Type     FOREIGN KEY (InstrumentTypeId) REFERENCES dbo.MI_InstrumentTypes (Id) ON DELETE NO ACTION,
        CONSTRAINT FK_MI_UnivItem_Inst     FOREIGN KEY (InstrumentId)     REFERENCES dbo.MI_Instruments (Id)     ON DELETE NO ACTION,
        CONSTRAINT FK_MI_UnivItem_Bank     FOREIGN KEY (BankId)           REFERENCES dbo.MI_Banks (Id)           ON DELETE NO ACTION,
        CONSTRAINT FK_MI_UnivItem_Issuer   FOREIGN KEY (IssuerId)         REFERENCES dbo.MI_Issuers (Id)         ON DELETE NO ACTION
    );
    CREATE INDEX IX_MI_UniverseItems_Univ ON dbo.MI_UniverseItems (UniverseId, ValueDate DESC) WHERE IsDeleted = 0;
END;

-- 5. MI_InstrumentSyariahs (Daftar Efek Syariah / DES)
IF OBJECT_ID(N'dbo.MI_InstrumentSyariahs', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MI_InstrumentSyariahs (
        Id                 UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        DocumentNumber     NVARCHAR(40)     NOT NULL,
        EffectiveDate      DATE             NOT NULL,
        InstrumentId       UNIQUEIDENTIFIER NOT NULL,
        SourceReference    NVARCHAR(120)    NULL,
        Remarks            NVARCHAR(500)    NULL,
        ApprovalStatus     INT              NOT NULL CONSTRAINT DF_MI_InstSyr_ApprovalStatus DEFAULT 0,
        CurrentStepOrder   INT              NOT NULL CONSTRAINT DF_MI_InstSyr_CurrentStep DEFAULT 0,
        TotalSteps         INT              NOT NULL CONSTRAINT DF_MI_InstSyr_TotalSteps DEFAULT 0,
        ApprovalInstanceId UNIQUEIDENTIFIER NULL,
        SubmittedAt        DATETIME2        NULL,
        SubmittedBy        NVARCHAR(150)    NULL,
        FinalizedAt        DATETIME2        NULL,
        FinalizedBy        NVARCHAR(150)    NULL,
        StatusRemarks      NVARCHAR(1000)   NULL,
        CreatedAt          DATETIME2        NOT NULL CONSTRAINT DF_MI_InstSyr_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy          NVARCHAR(150)    NULL,
        UpdatedAt          DATETIME2        NULL,
        UpdatedBy          NVARCHAR(150)    NULL,
        IsDeleted          BIT              NOT NULL CONSTRAINT DF_MI_InstSyr_IsDeleted DEFAULT 0,
        DeletedAt          DATETIME2        NULL,
        DeletedBy          NVARCHAR(150)    NULL,
        CONSTRAINT FK_MI_InstSyr_Inst FOREIGN KEY (InstrumentId) REFERENCES dbo.MI_Instruments (Id) ON DELETE NO ACTION
    );
    CREATE UNIQUE INDEX UX_MI_InstrumentSyariahs_DocNo ON dbo.MI_InstrumentSyariahs (DocumentNumber) WHERE IsDeleted = 0;
    CREATE UNIQUE INDEX UX_MI_InstrumentSyariahs_DateInst_Active
        ON dbo.MI_InstrumentSyariahs (EffectiveDate, InstrumentId) WHERE IsDeleted = 0 AND ApprovalStatus IN (0, 1, 2);
END;

-- 6. MI_BondRatings (Historical Bond Ratings per Agency)
IF OBJECT_ID(N'dbo.MI_BondRatings', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MI_BondRatings (
        Id                 UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        DocumentNumber     NVARCHAR(40)     NOT NULL,
        EffectiveDate      DATE             NOT NULL,
        InstrumentId       UNIQUEIDENTIFIER NOT NULL,
        SourceFrom         NVARCHAR(60)     NOT NULL,
        Rating             NVARCHAR(30)     NOT NULL,
        Outlook            NVARCHAR(40)     NULL,
        Remarks            NVARCHAR(500)    NULL,
        ApprovalStatus     INT              NOT NULL CONSTRAINT DF_MI_BondRat_ApprovalStatus DEFAULT 0,
        CurrentStepOrder   INT              NOT NULL CONSTRAINT DF_MI_BondRat_CurrentStep DEFAULT 0,
        TotalSteps         INT              NOT NULL CONSTRAINT DF_MI_BondRat_TotalSteps DEFAULT 0,
        ApprovalInstanceId UNIQUEIDENTIFIER NULL,
        SubmittedAt        DATETIME2        NULL,
        SubmittedBy        NVARCHAR(150)    NULL,
        FinalizedAt        DATETIME2        NULL,
        FinalizedBy        NVARCHAR(150)    NULL,
        StatusRemarks      NVARCHAR(1000)   NULL,
        CreatedAt          DATETIME2        NOT NULL CONSTRAINT DF_MI_BondRat_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy          NVARCHAR(150)    NULL,
        UpdatedAt          DATETIME2        NULL,
        UpdatedBy          NVARCHAR(150)    NULL,
        IsDeleted          BIT              NOT NULL CONSTRAINT DF_MI_BondRat_IsDeleted DEFAULT 0,
        DeletedAt          DATETIME2        NULL,
        DeletedBy          NVARCHAR(150)    NULL,
        CONSTRAINT FK_MI_BondRat_Inst FOREIGN KEY (InstrumentId) REFERENCES dbo.MI_Instruments (Id) ON DELETE NO ACTION
    );
    CREATE UNIQUE INDEX UX_MI_BondRatings_DocNo ON dbo.MI_BondRatings (DocumentNumber) WHERE IsDeleted = 0;
    CREATE INDEX IX_MI_BondRatings_DateInst ON dbo.MI_BondRatings (EffectiveDate DESC, InstrumentId) WHERE IsDeleted = 0;
END;

-- 7a. MI_Indices (Master Index: IHSG, LQ45, INDOBEX, BI-7DRR)
IF OBJECT_ID(N'dbo.MI_Indices', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MI_Indices (
        Id                 UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        DocumentNumber     NVARCHAR(40)     NOT NULL,
        Code               NVARCHAR(50)     NOT NULL,
        Name               NVARCHAR(200)    NOT NULL,
        Provider           NVARCHAR(80)     NULL,
        Description        NVARCHAR(500)    NULL,
        ApprovalStatus     INT              NOT NULL CONSTRAINT DF_MI_Indices_ApprovalStatus DEFAULT 0,
        CurrentStepOrder   INT              NOT NULL CONSTRAINT DF_MI_Indices_CurrentStep DEFAULT 0,
        TotalSteps         INT              NOT NULL CONSTRAINT DF_MI_Indices_TotalSteps DEFAULT 0,
        ApprovalInstanceId UNIQUEIDENTIFIER NULL,
        SubmittedAt        DATETIME2        NULL,
        SubmittedBy        NVARCHAR(150)    NULL,
        FinalizedAt        DATETIME2        NULL,
        FinalizedBy        NVARCHAR(150)    NULL,
        StatusRemarks      NVARCHAR(1000)   NULL,
        CreatedAt          DATETIME2        NOT NULL CONSTRAINT DF_MI_Indices_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy          NVARCHAR(150)    NULL,
        UpdatedAt          DATETIME2        NULL,
        UpdatedBy          NVARCHAR(150)    NULL,
        IsDeleted          BIT              NOT NULL CONSTRAINT DF_MI_Indices_IsDeleted DEFAULT 0,
        DeletedAt          DATETIME2        NULL,
        DeletedBy          NVARCHAR(150)    NULL
    );
    CREATE UNIQUE INDEX UX_MI_Indices_DocNo ON dbo.MI_Indices (DocumentNumber) WHERE IsDeleted = 0;
    CREATE UNIQUE INDEX UX_MI_Indices_Code_Active ON dbo.MI_Indices (Code) WHERE IsDeleted = 0 AND ApprovalStatus IN (0, 1, 2);
END;

-- 7b. MI_InstrumentIndices (Index Constituents & Weights per Date)
IF OBJECT_ID(N'dbo.MI_InstrumentIndices', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MI_InstrumentIndices (
        Id                 UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        DocumentNumber     NVARCHAR(40)     NOT NULL,
        EffectiveDate      DATE             NOT NULL,
        IndexId            UNIQUEIDENTIFIER NOT NULL,
        InstrumentId       UNIQUEIDENTIFIER NOT NULL,
        SharesForIndex     DECIMAL(22, 4)   NOT NULL CONSTRAINT DF_MI_InstIdx_Shares DEFAULT 0,
        LastPrice          DECIMAL(18, 6)   NOT NULL CONSTRAINT DF_MI_InstIdx_Price DEFAULT 0,
        MarketCap          DECIMAL(22, 4)   NOT NULL CONSTRAINT DF_MI_InstIdx_Mcap DEFAULT 0,
        WeightPercent      DECIMAL(18, 6)   NOT NULL CONSTRAINT DF_MI_InstIdx_Weight DEFAULT 0,
        Remarks            NVARCHAR(500)    NULL,
        ApprovalStatus     INT              NOT NULL CONSTRAINT DF_MI_InstIdx_ApprovalStatus DEFAULT 0,
        CurrentStepOrder   INT              NOT NULL CONSTRAINT DF_MI_InstIdx_CurrentStep DEFAULT 0,
        TotalSteps         INT              NOT NULL CONSTRAINT DF_MI_InstIdx_TotalSteps DEFAULT 0,
        ApprovalInstanceId UNIQUEIDENTIFIER NULL,
        SubmittedAt        DATETIME2        NULL,
        SubmittedBy        NVARCHAR(150)    NULL,
        FinalizedAt        DATETIME2        NULL,
        FinalizedBy        NVARCHAR(150)    NULL,
        StatusRemarks      NVARCHAR(1000)   NULL,
        CreatedAt          DATETIME2        NOT NULL CONSTRAINT DF_MI_InstIdx_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy          NVARCHAR(150)    NULL,
        UpdatedAt          DATETIME2        NULL,
        UpdatedBy          NVARCHAR(150)    NULL,
        IsDeleted          BIT              NOT NULL CONSTRAINT DF_MI_InstIdx_IsDeleted DEFAULT 0,
        DeletedAt          DATETIME2        NULL,
        DeletedBy          NVARCHAR(150)    NULL,
        CONSTRAINT FK_MI_InstIdx_Index FOREIGN KEY (IndexId)      REFERENCES dbo.MI_Indices (Id)     ON DELETE NO ACTION,
        CONSTRAINT FK_MI_InstIdx_Inst  FOREIGN KEY (InstrumentId) REFERENCES dbo.MI_Instruments (Id) ON DELETE NO ACTION
    );
    CREATE UNIQUE INDEX UX_MI_InstrumentIndices_DocNo ON dbo.MI_InstrumentIndices (DocumentNumber) WHERE IsDeleted = 0;
    CREATE UNIQUE INDEX UX_MI_InstrumentIndices_Key_Active
        ON dbo.MI_InstrumentIndices (EffectiveDate, IndexId, InstrumentId) WHERE IsDeleted = 0 AND ApprovalStatus IN (0, 1, 2);
END;

-- 8. MI_BenchmarkIndices (Daily Benchmark Index Closing Level)
IF OBJECT_ID(N'dbo.MI_BenchmarkIndices', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MI_BenchmarkIndices (
        Id                 UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        DocumentNumber     NVARCHAR(40)     NOT NULL,
        PriceDate          DATE             NOT NULL,
        IndexId            UNIQUEIDENTIFIER NOT NULL,
        CloseInd           DECIMAL(18, 6)   NOT NULL,
        Remarks            NVARCHAR(500)    NULL,
        ApprovalStatus     INT              NOT NULL CONSTRAINT DF_MI_BenchIdx_ApprovalStatus DEFAULT 0,
        CurrentStepOrder   INT              NOT NULL CONSTRAINT DF_MI_BenchIdx_CurrentStep DEFAULT 0,
        TotalSteps         INT              NOT NULL CONSTRAINT DF_MI_BenchIdx_TotalSteps DEFAULT 0,
        ApprovalInstanceId UNIQUEIDENTIFIER NULL,
        SubmittedAt        DATETIME2        NULL,
        SubmittedBy        NVARCHAR(150)    NULL,
        FinalizedAt        DATETIME2        NULL,
        FinalizedBy        NVARCHAR(150)    NULL,
        StatusRemarks      NVARCHAR(1000)   NULL,
        CreatedAt          DATETIME2        NOT NULL CONSTRAINT DF_MI_BenchIdx_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy          NVARCHAR(150)    NULL,
        UpdatedAt          DATETIME2        NULL,
        UpdatedBy          NVARCHAR(150)    NULL,
        IsDeleted          BIT              NOT NULL CONSTRAINT DF_MI_BenchIdx_IsDeleted DEFAULT 0,
        DeletedAt          DATETIME2        NULL,
        DeletedBy          NVARCHAR(150)    NULL,
        CONSTRAINT FK_MI_BenchIdx_Index FOREIGN KEY (IndexId) REFERENCES dbo.MI_Indices (Id) ON DELETE NO ACTION
    );
    CREATE UNIQUE INDEX UX_MI_BenchmarkIndices_DocNo ON dbo.MI_BenchmarkIndices (DocumentNumber) WHERE IsDeleted = 0;
    CREATE UNIQUE INDEX UX_MI_BenchmarkIndices_DateIdx_Active
        ON dbo.MI_BenchmarkIndices (PriceDate, IndexId) WHERE IsDeleted = 0 AND ApprovalStatus IN (0, 1, 2);
END;

-- 9a. MI_ClosePrices (Daily Market Close Price — IDX, IBPA, Bloomberg, Mutual Fund NAV)
IF OBJECT_ID(N'dbo.MI_ClosePrices', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MI_ClosePrices (
        Id                 UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        DocumentNumber     NVARCHAR(40)     NOT NULL,
        PriceDate          DATE             NOT NULL,
        InstrumentId       UNIQUEIDENTIFIER NOT NULL,
        ClosePriceValue    DECIMAL(18, 6)   NOT NULL,
        LowPriceValue      DECIMAL(18, 6)   NOT NULL CONSTRAINT DF_MI_CP_Low DEFAULT 0,
        HighPriceValue     DECIMAL(18, 6)   NOT NULL CONSTRAINT DF_MI_CP_High DEFAULT 0,
        MidPrice           DECIMAL(18, 6)   NOT NULL CONSTRAINT DF_MI_CP_Mid DEFAULT 0,
        IbpaPriceValue     DECIMAL(18, 6)   NOT NULL CONSTRAINT DF_MI_CP_Ibpa DEFAULT 0,
        TotalNavReksadana  DECIMAL(22, 4)   NOT NULL CONSTRAINT DF_MI_CP_Nav DEFAULT 0,
        PriceSource        NVARCHAR(40)     NOT NULL CONSTRAINT DF_MI_CP_Source DEFAULT N'Manual',
        Remarks            NVARCHAR(500)    NULL,
        ApprovalStatus     INT              NOT NULL CONSTRAINT DF_MI_CP_ApprovalStatus DEFAULT 0,
        CurrentStepOrder   INT              NOT NULL CONSTRAINT DF_MI_CP_CurrentStep DEFAULT 0,
        TotalSteps         INT              NOT NULL CONSTRAINT DF_MI_CP_TotalSteps DEFAULT 0,
        ApprovalInstanceId UNIQUEIDENTIFIER NULL,
        SubmittedAt        DATETIME2        NULL,
        SubmittedBy        NVARCHAR(150)    NULL,
        FinalizedAt        DATETIME2        NULL,
        FinalizedBy        NVARCHAR(150)    NULL,
        StatusRemarks      NVARCHAR(1000)   NULL,
        CreatedAt          DATETIME2        NOT NULL CONSTRAINT DF_MI_CP_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy          NVARCHAR(150)    NULL,
        UpdatedAt          DATETIME2        NULL,
        UpdatedBy          NVARCHAR(150)    NULL,
        IsDeleted          BIT              NOT NULL CONSTRAINT DF_MI_CP_IsDeleted DEFAULT 0,
        DeletedAt          DATETIME2        NULL,
        DeletedBy          NVARCHAR(150)    NULL,
        CONSTRAINT FK_MI_CP_Instrument FOREIGN KEY (InstrumentId) REFERENCES dbo.MI_Instruments (Id) ON DELETE NO ACTION
    );
    CREATE UNIQUE INDEX UX_MI_ClosePrices_DocNo ON dbo.MI_ClosePrices (DocumentNumber) WHERE IsDeleted = 0;
    CREATE UNIQUE INDEX UX_MI_ClosePrices_DateInst_Active
        ON dbo.MI_ClosePrices (PriceDate, InstrumentId) WHERE IsDeleted = 0 AND ApprovalStatus IN (0, 1, 2);
END;

-- 9b. MI_InternalClosePrices (Per-Fund Internal Close Price Override)
IF OBJECT_ID(N'dbo.MI_InternalClosePrices', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MI_InternalClosePrices (
        Id                 UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        DocumentNumber     NVARCHAR(40)     NOT NULL,
        PriceDate          DATE             NOT NULL,
        FundId             UNIQUEIDENTIFIER NULL,
        FundLabel          NVARCHAR(150)    NOT NULL CONSTRAINT DF_MI_ICP_FundLabel DEFAULT N'Global Default',
        InstrumentId       UNIQUEIDENTIFIER NOT NULL,
        ClosePriceValue    DECIMAL(18, 6)   NOT NULL,
        Remarks            NVARCHAR(500)    NULL,
        ApprovalStatus     INT              NOT NULL CONSTRAINT DF_MI_ICP_ApprovalStatus DEFAULT 0,
        CurrentStepOrder   INT              NOT NULL CONSTRAINT DF_MI_ICP_CurrentStep DEFAULT 0,
        TotalSteps         INT              NOT NULL CONSTRAINT DF_MI_ICP_TotalSteps DEFAULT 0,
        ApprovalInstanceId UNIQUEIDENTIFIER NULL,
        SubmittedAt        DATETIME2        NULL,
        SubmittedBy        NVARCHAR(150)    NULL,
        FinalizedAt        DATETIME2        NULL,
        FinalizedBy        NVARCHAR(150)    NULL,
        StatusRemarks      NVARCHAR(1000)   NULL,
        CreatedAt          DATETIME2        NOT NULL CONSTRAINT DF_MI_ICP_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy          NVARCHAR(150)    NULL,
        UpdatedAt          DATETIME2        NULL,
        UpdatedBy          NVARCHAR(150)    NULL,
        IsDeleted          BIT              NOT NULL CONSTRAINT DF_MI_ICP_IsDeleted DEFAULT 0,
        DeletedAt          DATETIME2        NULL,
        DeletedBy          NVARCHAR(150)    NULL,
        CONSTRAINT FK_MI_ICP_Instrument FOREIGN KEY (InstrumentId) REFERENCES dbo.MI_Instruments (Id) ON DELETE NO ACTION
    );
    CREATE UNIQUE INDEX UX_MI_InternalClosePrices_DocNo ON dbo.MI_InternalClosePrices (DocumentNumber) WHERE IsDeleted = 0;
    CREATE INDEX IX_MI_InternalClosePrices_DateInst ON dbo.MI_InternalClosePrices (PriceDate DESC, InstrumentId) WHERE IsDeleted = 0;
END;

-- 9c. MI_RangePrices (Price Movement Tolerance Thresholds)
IF OBJECT_ID(N'dbo.MI_RangePrices', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MI_RangePrices (
        Id                 UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        DocumentNumber     NVARCHAR(40)     NOT NULL,
        MinPrice           DECIMAL(18, 6)   NOT NULL CONSTRAINT DF_MI_RP_Min DEFAULT 0,
        MaxPrice           DECIMAL(18, 6)   NOT NULL CONSTRAINT DF_MI_RP_Max DEFAULT 0,
        MinPricePercent    DECIMAL(18, 6)   NOT NULL CONSTRAINT DF_MI_RP_MinPct DEFAULT 0,
        MaxPricePercent    DECIMAL(18, 6)   NOT NULL CONSTRAINT DF_MI_RP_MaxPct DEFAULT 0,
        Remarks            NVARCHAR(500)    NULL,
        ApprovalStatus     INT              NOT NULL CONSTRAINT DF_MI_RP_ApprovalStatus DEFAULT 0,
        CurrentStepOrder   INT              NOT NULL CONSTRAINT DF_MI_RP_CurrentStep DEFAULT 0,
        TotalSteps         INT              NOT NULL CONSTRAINT DF_MI_RP_TotalSteps DEFAULT 0,
        ApprovalInstanceId UNIQUEIDENTIFIER NULL,
        SubmittedAt        DATETIME2        NULL,
        SubmittedBy        NVARCHAR(150)    NULL,
        FinalizedAt        DATETIME2        NULL,
        FinalizedBy        NVARCHAR(150)    NULL,
        StatusRemarks      NVARCHAR(1000)   NULL,
        CreatedAt          DATETIME2        NOT NULL CONSTRAINT DF_MI_RP_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy          NVARCHAR(150)    NULL,
        UpdatedAt          DATETIME2        NULL,
        UpdatedBy          NVARCHAR(150)    NULL,
        IsDeleted          BIT              NOT NULL CONSTRAINT DF_MI_RP_IsDeleted DEFAULT 0,
        DeletedAt          DATETIME2        NULL,
        DeletedBy          NVARCHAR(150)    NULL
    );
    CREATE UNIQUE INDEX UX_MI_RangePrices_DocNo ON dbo.MI_RangePrices (DocumentNumber) WHERE IsDeleted = 0;
END;

-- 9d. MI_BondPrices (MI Bond Price Header + Details)
IF OBJECT_ID(N'dbo.MI_BondPrices', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MI_BondPrices (
        Id                 UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        DocumentNumber     NVARCHAR(40)     NOT NULL,
        PriceDate          DATE             NOT NULL,
        LogMessage         NVARCHAR(500)    NULL,
        TotalChangeAmount  DECIMAL(22, 4)   NOT NULL CONSTRAINT DF_MI_BP_TotalChg DEFAULT 0,
        Remarks            NVARCHAR(500)    NULL,
        ApprovalStatus     INT              NOT NULL CONSTRAINT DF_MI_BP_ApprovalStatus DEFAULT 0,
        CurrentStepOrder   INT              NOT NULL CONSTRAINT DF_MI_BP_CurrentStep DEFAULT 0,
        TotalSteps         INT              NOT NULL CONSTRAINT DF_MI_BP_TotalSteps DEFAULT 0,
        ApprovalInstanceId UNIQUEIDENTIFIER NULL,
        SubmittedAt        DATETIME2        NULL,
        SubmittedBy        NVARCHAR(150)    NULL,
        FinalizedAt        DATETIME2        NULL,
        FinalizedBy        NVARCHAR(150)    NULL,
        StatusRemarks      NVARCHAR(1000)   NULL,
        CreatedAt          DATETIME2        NOT NULL CONSTRAINT DF_MI_BP_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy          NVARCHAR(150)    NULL,
        UpdatedAt          DATETIME2        NULL,
        UpdatedBy          NVARCHAR(150)    NULL,
        IsDeleted          BIT              NOT NULL CONSTRAINT DF_MI_BP_IsDeleted DEFAULT 0,
        DeletedAt          DATETIME2        NULL,
        DeletedBy          NVARCHAR(150)    NULL
    );
    CREATE UNIQUE INDEX UX_MI_BondPrices_DocNo ON dbo.MI_BondPrices (DocumentNumber) WHERE IsDeleted = 0;
    CREATE INDEX IX_MI_BondPrices_Date ON dbo.MI_BondPrices (PriceDate DESC) WHERE IsDeleted = 0;
END;

IF OBJECT_ID(N'dbo.MI_BondPriceDetails', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MI_BondPriceDetails (
        Id             UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        BondPriceId    UNIQUEIDENTIFIER NOT NULL,
        FundId         UNIQUEIDENTIFIER NULL,
        FundLabel      NVARCHAR(150)    NOT NULL CONSTRAINT DF_MI_BPD_FundLabel DEFAULT N'Global Bond Pool',
        InstrumentId   UNIQUEIDENTIFIER NOT NULL,
        Holding        DECIMAL(22, 4)   NOT NULL CONSTRAINT DF_MI_BPD_Holding DEFAULT 0,
        LastPrice      DECIMAL(18, 6)   NOT NULL CONSTRAINT DF_MI_BPD_Last DEFAULT 0,
        TodayPrice     DECIMAL(18, 6)   NOT NULL CONSTRAINT DF_MI_BPD_Today DEFAULT 0,
        ChangePrice    DECIMAL(18, 6)   NOT NULL CONSTRAINT DF_MI_BPD_Chg DEFAULT 0,
        ChangeAmount   DECIMAL(22, 4)   NOT NULL CONSTRAINT DF_MI_BPD_ChgAmt DEFAULT 0,
        IsOutOfRange   BIT              NOT NULL CONSTRAINT DF_MI_BPD_Oor DEFAULT 0,
        CONSTRAINT FK_MI_BPD_Header FOREIGN KEY (BondPriceId)  REFERENCES dbo.MI_BondPrices (Id)  ON DELETE NO ACTION,
        CONSTRAINT FK_MI_BPD_Inst   FOREIGN KEY (InstrumentId) REFERENCES dbo.MI_Instruments (Id) ON DELETE NO ACTION
    );
    CREATE INDEX IX_MI_BondPriceDetails_Header ON dbo.MI_BondPriceDetails (BondPriceId);
END;

-- 10. MI_MarketAums (Daily Market / Industry AUM)
IF OBJECT_ID(N'dbo.MI_MarketAums', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MI_MarketAums (
        Id                 UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        DocumentNumber     NVARCHAR(40)     NOT NULL,
        AumDate            DATE             NOT NULL,
        Amount             DECIMAL(24, 4)   NOT NULL,
        Source             NVARCHAR(60)     NOT NULL CONSTRAINT DF_MI_AUM_Source DEFAULT N'Manual',
        Remarks            NVARCHAR(500)    NULL,
        ApprovalStatus     INT              NOT NULL CONSTRAINT DF_MI_AUM_ApprovalStatus DEFAULT 0,
        CurrentStepOrder   INT              NOT NULL CONSTRAINT DF_MI_AUM_CurrentStep DEFAULT 0,
        TotalSteps         INT              NOT NULL CONSTRAINT DF_MI_AUM_TotalSteps DEFAULT 0,
        ApprovalInstanceId UNIQUEIDENTIFIER NULL,
        SubmittedAt        DATETIME2        NULL,
        SubmittedBy        NVARCHAR(150)    NULL,
        FinalizedAt        DATETIME2        NULL,
        FinalizedBy        NVARCHAR(150)    NULL,
        StatusRemarks      NVARCHAR(1000)   NULL,
        CreatedAt          DATETIME2        NOT NULL CONSTRAINT DF_MI_AUM_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy          NVARCHAR(150)    NULL,
        UpdatedAt          DATETIME2        NULL,
        UpdatedBy          NVARCHAR(150)    NULL,
        IsDeleted          BIT              NOT NULL CONSTRAINT DF_MI_AUM_IsDeleted DEFAULT 0,
        DeletedAt          DATETIME2        NULL,
        DeletedBy          NVARCHAR(150)    NULL
    );
    CREATE UNIQUE INDEX UX_MI_MarketAums_DocNo ON dbo.MI_MarketAums (DocumentNumber) WHERE IsDeleted = 0;
    CREATE UNIQUE INDEX UX_MI_MarketAums_Date_Active
        ON dbo.MI_MarketAums (AumDate) WHERE IsDeleted = 0 AND ApprovalStatus IN (0, 1, 2);
END;
