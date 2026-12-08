-- =============================================================================
-- Migration 0008: Product MI v2 — Master Data Sub 4 (Fund & Selling Agent)
-- 11 Full-Approval Tables + 2 Child Tables (100% Dapper + Filtered Unique Indexes)
-- =============================================================================

-- 1. MI_Funds (Mutual Fund / KPD Product Master — ClientCode = '00')
IF OBJECT_ID(N'dbo.MI_Funds', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MI_Funds (
        Id                          UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        DocumentNumber              NVARCHAR(40)     NOT NULL,
        Code                        NVARCHAR(80)     NOT NULL,
        Name                        NVARCHAR(200)    NOT NULL,
        CurrencyId                  UNIQUEIDENTIFIER NOT NULL,
        FundTypeCode                NVARCHAR(40)     NOT NULL,
        FundCategoryCode            NVARCHAR(40)     NOT NULL,
        FundTypeInternalCode        NVARCHAR(40)     NOT NULL CONSTRAINT DF_MI_Funds_InternalType DEFAULT N'MutualFund',
        BankBranchId                UNIQUEIDENTIFIER NULL,
        CounterpartId               UNIQUEIDENTIFIER NULL,
        EffectiveDate               DATE             NOT NULL,
        IssueDate                   DATE             NOT NULL,
        MaturityDate                DATE             NULL,
        ClosingDate                 DATE             NULL,
        OjkEffectiveLetterDate      DATE             NULL,
        Npwp                        NVARCHAR(40)     NULL,
        OjkLetter                   NVARCHAR(120)    NULL,
        MaxUnits                    DECIMAL(24, 4)   NOT NULL CONSTRAINT DF_MI_Funds_MaxUnits DEFAULT 0,
        InitialNav                  DECIMAL(18, 6)   NOT NULL CONSTRAINT DF_MI_Funds_InitialNav DEFAULT 1000,
        InternalCode                NVARCHAR(60)     NULL,
        AccountingCode              NVARCHAR(60)     NULL,
        BloombergCode               NVARCHAR(80)     NULL,
        Isin                        NVARCHAR(40)     NULL,
        FundSid                     NVARCHAR(80)     NULL,
        SafekeepingAccountNo        NVARCHAR(80)     NULL,
        NkpdName                    NVARCHAR(100)    NULL,
        SinvestCode                 NVARCHAR(60)     NULL,
        MFeeMethod                  NVARCHAR(40)     NOT NULL CONSTRAINT DF_MI_Funds_MFeeMethod DEFAULT N'MarkToMarket',
        SharingFeeCalculation       NVARCHAR(40)     NOT NULL CONSTRAINT DF_MI_Funds_SharingCalc DEFAULT N'ManagementFee',
        DefaultPaymentDate          INT              NOT NULL CONSTRAINT DF_MI_Funds_DefPayDate DEFAULT 7,
        WhtDueDate                  NVARCHAR(40)     NULL,
        ClosePriceMethodIbpa        NVARCHAR(40)     NULL,
        EntryApproveTimeCutoff      NVARCHAR(20)     NULL,
        -- KPD Contract conditional fields (FundTypeInternalCode = 'KPD')
        KpdNoContract               NVARCHAR(120)    NULL,
        KpdDateFromContract         DATE             NULL,
        KpdDateToContract           DATE             NULL,
        KpdNoAdendum                NVARCHAR(120)    NULL,
        KpdDateAdendum              DATE             NULL,
        -- NAV & Unit Rounding
        NavRoundingMode             NVARCHAR(30)     NOT NULL CONSTRAINT DF_MI_Funds_NavRound DEFAULT N'Normal',
        NavDecimalPlaces            TINYINT          NOT NULL CONSTRAINT DF_MI_Funds_NavDec DEFAULT 4,
        UnitRoundingMode            NVARCHAR(30)     NOT NULL CONSTRAINT DF_MI_Funds_UnitRound DEFAULT N'Normal',
        UnitDecimalPlaces           TINYINT          NOT NULL CONSTRAINT DF_MI_Funds_UnitDec DEFAULT 4,
        -- Transaction Fee & Limits
        SubscriptionFeePercent      DECIMAL(18, 6)   NOT NULL CONSTRAINT DF_MI_Funds_SubFee DEFAULT 0,
        RedemptionFeePercent        DECIMAL(18, 6)   NOT NULL CONSTRAINT DF_MI_Funds_RedFee DEFAULT 0,
        SwitchingFeePercent         DECIMAL(18, 6)   NOT NULL CONSTRAINT DF_MI_Funds_SwFee DEFAULT 0,
        RemainingBalanceUnit        DECIMAL(24, 4)   NOT NULL CONSTRAINT DF_MI_Funds_RemUnit DEFAULT 0,
        MaxRedemptPerDay            DECIMAL(18, 6)   NOT NULL CONSTRAINT DF_MI_Funds_MaxRed DEFAULT 0,
        MaxSwitchingPerDay          DECIMAL(18, 6)   NOT NULL CONSTRAINT DF_MI_Funds_MaxSw DEFAULT 0,
        MinSubs                     DECIMAL(22, 4)   NOT NULL CONSTRAINT DF_MI_Funds_MinSubs DEFAULT 0,
        SubsequentAmount            DECIMAL(22, 4)   NOT NULL CONSTRAINT DF_MI_Funds_Subseq DEFAULT 0,
        MinBalRedsAmt               DECIMAL(22, 4)   NOT NULL CONSTRAINT DF_MI_Funds_MinRed DEFAULT 0,
        MinBalSwitchAmt             DECIMAL(22, 4)   NOT NULL CONSTRAINT DF_MI_Funds_MinSwFrom DEFAULT 0,
        MinBalSwitchToAmt           DECIMAL(22, 4)   NOT NULL CONSTRAINT DF_MI_Funds_MinSwTo DEFAULT 0,
        -- Operational Flags
        BitNeedRecon                BIT              NOT NULL CONSTRAINT DF_MI_Funds_NeedRecon DEFAULT 1,
        BitSinvestFee               BIT              NOT NULL CONSTRAINT DF_MI_Funds_SinvestFee DEFAULT 1,
        BitInternalClosePrice       BIT              NOT NULL CONSTRAINT DF_MI_Funds_IntCp DEFAULT 0,
        BitInvestmentHighRisk       BIT              NOT NULL CONSTRAINT DF_MI_Funds_HighRisk DEFAULT 0,
        BitNonWht                   BIT              NOT NULL CONSTRAINT DF_MI_Funds_NonWht DEFAULT 0,
        BitSyariahFund              BIT              NOT NULL CONSTRAINT DF_MI_Funds_Syariah DEFAULT 0,
        BitDormantFund              BIT              NOT NULL CONSTRAINT DF_MI_Funds_Dormant DEFAULT 0,
        BitAllowSwitching           BIT              NOT NULL CONSTRAINT DF_MI_Funds_AllowSw DEFAULT 1,
        BitExposureSwitchOut        BIT              NOT NULL CONSTRAINT DF_MI_Funds_ExpSwOut DEFAULT 0,
        BitPartialRedemption        BIT              NOT NULL CONSTRAINT DF_MI_Funds_PartRed DEFAULT 1,
        Remarks                     NVARCHAR(500)    NULL,
        ApprovalStatus              INT              NOT NULL CONSTRAINT DF_MI_Funds_ApprovalStatus DEFAULT 0,
        CurrentStepOrder            INT              NOT NULL CONSTRAINT DF_MI_Funds_CurrentStep DEFAULT 0,
        TotalSteps                  INT              NOT NULL CONSTRAINT DF_MI_Funds_TotalSteps DEFAULT 0,
        ApprovalInstanceId          UNIQUEIDENTIFIER NULL,
        SubmittedAt                 DATETIME2        NULL,
        SubmittedBy                 NVARCHAR(150)    NULL,
        FinalizedAt                 DATETIME2        NULL,
        FinalizedBy                 NVARCHAR(150)    NULL,
        StatusRemarks               NVARCHAR(1000)   NULL,
        CreatedAt                   DATETIME2        NOT NULL CONSTRAINT DF_MI_Funds_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy                   NVARCHAR(150)    NULL,
        UpdatedAt                   DATETIME2        NULL,
        UpdatedBy                   NVARCHAR(150)    NULL,
        IsDeleted                   BIT              NOT NULL CONSTRAINT DF_MI_Funds_IsDeleted DEFAULT 0,
        DeletedAt                   DATETIME2        NULL,
        DeletedBy                   NVARCHAR(150)    NULL,
        CONSTRAINT FK_MI_Funds_Currency    FOREIGN KEY (CurrencyId)    REFERENCES dbo.MI_Currencies (Id)   ON DELETE NO ACTION,
        CONSTRAINT FK_MI_Funds_BankBranch  FOREIGN KEY (BankBranchId)  REFERENCES dbo.MI_BankBranches (Id) ON DELETE NO ACTION,
        CONSTRAINT FK_MI_Funds_Counterpart FOREIGN KEY (CounterpartId) REFERENCES dbo.MI_Counterparts (Id) ON DELETE NO ACTION
    );
    CREATE UNIQUE INDEX UX_MI_Funds_DocNo ON dbo.MI_Funds (DocumentNumber) WHERE IsDeleted = 0;
    CREATE UNIQUE INDEX UX_MI_Funds_Code_Active ON dbo.MI_Funds (Code) WHERE IsDeleted = 0 AND ApprovalStatus IN (0, 1, 2);
END;

-- 2. MI_Agents (Selling Agent / APERD with Self-Referential Hierarchy)
IF OBJECT_ID(N'dbo.MI_Agents', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MI_Agents (
        Id                    UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        DocumentNumber        NVARCHAR(40)     NOT NULL,
        Code                  NVARCHAR(60)     NOT NULL,
        Name                  NVARCHAR(200)    NOT NULL,
        TypeCode              NVARCHAR(40)     NOT NULL CONSTRAINT DF_MI_Agents_Type DEFAULT N'APERD',
        BusinessType          NVARCHAR(40)     NOT NULL CONSTRAINT DF_MI_Agents_BizType DEFAULT N'Bank',
        MFeeMethod            NVARCHAR(40)     NOT NULL CONSTRAINT DF_MI_Agents_MFee DEFAULT N'MarkToMarket',
        SharingFeeCalculation NVARCHAR(40)     NOT NULL CONSTRAINT DF_MI_Agents_Sharing DEFAULT N'ManagementFee',
        AgentFeePercent       DECIMAL(18, 6)   NOT NULL CONSTRAINT DF_MI_Agents_FeePct DEFAULT 0,
        Email                 NVARCHAR(150)    NULL,
        Phone                 NVARCHAR(60)     NULL,
        Fax                   NVARCHAR(60)     NULL,
        Address               NVARCHAR(500)    NULL,
        NpwpNo                NVARCHAR(40)     NULL,
        BankAccountNo         NVARCHAR(80)     NULL,
        BankInformation       NVARCHAR(200)    NULL,
        BeneficiaryName       NVARCHAR(150)    NULL,
        ParentAgentId         UNIQUEIDENTIFIER NULL,
        ParentEffectiveDate   DATE             NULL,
        HierarchyLevel        INT              NOT NULL CONSTRAINT DF_MI_Agents_Level DEFAULT 1,
        IsGroup               BIT              NOT NULL CONSTRAINT DF_MI_Agents_IsGroup DEFAULT 0,
        Depth                 INT              NOT NULL CONSTRAINT DF_MI_Agents_Depth DEFAULT 0,
        DepartmentId          UNIQUEIDENTIFIER NULL,
        BitIsAgentBank        BIT              NOT NULL CONSTRAINT DF_MI_Agents_IsBank DEFAULT 0,
        BitIsAgentCsr         BIT              NOT NULL CONSTRAINT DF_MI_Agents_IsCsr DEFAULT 0,
        BitAllowedFifo        BIT              NOT NULL CONSTRAINT DF_MI_Agents_Fifo DEFAULT 0,
        EnableTransaction     BIT              NOT NULL CONSTRAINT DF_MI_Agents_EnableTrx DEFAULT 1,
        BitPpn                BIT              NOT NULL CONSTRAINT DF_MI_Agents_Ppn DEFAULT 1,
        BitPph23              BIT              NOT NULL CONSTRAINT DF_MI_Agents_Pph23 DEFAULT 1,
        Pph23Percent          DECIMAL(18, 6)   NOT NULL CONSTRAINT DF_MI_Agents_Pph23Pct DEFAULT 2,
        BitPph21              BIT              NOT NULL CONSTRAINT DF_MI_Agents_Pph21 DEFAULT 0,
        BitNotActive          BIT              NOT NULL CONSTRAINT DF_MI_Agents_NotActive DEFAULT 0,
        JoinDate              DATE             NULL,
        WaperdNo              NVARCHAR(80)     NULL,
        WaperdExpiredDate     DATE             NULL,
        AajiNo                NVARCHAR(80)     NULL,
        AajiExpiredDate       DATE             NULL,
        Description           NVARCHAR(500)    NULL,
        ApprovalStatus        INT              NOT NULL CONSTRAINT DF_MI_Agents_ApprovalStatus DEFAULT 0,
        CurrentStepOrder      INT              NOT NULL CONSTRAINT DF_MI_Agents_CurrentStep DEFAULT 0,
        TotalSteps            INT              NOT NULL CONSTRAINT DF_MI_Agents_TotalSteps DEFAULT 0,
        ApprovalInstanceId    UNIQUEIDENTIFIER NULL,
        SubmittedAt           DATETIME2        NULL,
        SubmittedBy           NVARCHAR(150)    NULL,
        FinalizedAt           DATETIME2        NULL,
        FinalizedBy           NVARCHAR(150)    NULL,
        StatusRemarks         NVARCHAR(1000)   NULL,
        CreatedAt             DATETIME2        NOT NULL CONSTRAINT DF_MI_Agents_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy             NVARCHAR(150)    NULL,
        UpdatedAt             DATETIME2        NULL,
        UpdatedBy             NVARCHAR(150)    NULL,
        IsDeleted             BIT              NOT NULL CONSTRAINT DF_MI_Agents_IsDeleted DEFAULT 0,
        DeletedAt             DATETIME2        NULL,
        DeletedBy             NVARCHAR(150)    NULL,
        CONSTRAINT FK_MI_Agents_Parent FOREIGN KEY (ParentAgentId) REFERENCES dbo.MI_Agents (Id) ON DELETE NO ACTION,
        CONSTRAINT FK_MI_Agents_Dept   FOREIGN KEY (DepartmentId)  REFERENCES dbo.MI_Departments (Id) ON DELETE NO ACTION
    );
    CREATE UNIQUE INDEX UX_MI_Agents_DocNo ON dbo.MI_Agents (DocumentNumber) WHERE IsDeleted = 0;
    CREATE UNIQUE INDEX UX_MI_Agents_Code_Active ON dbo.MI_Agents (Code) WHERE IsDeleted = 0 AND ApprovalStatus IN (0, 1, 2);
END;

-- 3a. MI_FundFees (Effective-date Fund Fee Header)
IF OBJECT_ID(N'dbo.MI_FundFees', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MI_FundFees (
        Id                         UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        DocumentNumber             NVARCHAR(40)     NOT NULL,
        FundId                     UNIQUEIDENTIFIER NOT NULL,
        EffectiveDate              DATE             NOT NULL,
        DateOfPayment              INT              NOT NULL CONSTRAINT DF_MI_FundFees_PayDay DEFAULT 5,
        ManagementFeePercent       DECIMAL(18, 6)   NOT NULL CONSTRAINT DF_MI_FundFees_MgtPct DEFAULT 0,
        CustodiFeePercent          DECIMAL(18, 6)   NOT NULL CONSTRAINT DF_MI_FundFees_CustPct DEFAULT 0,
        AuditFeeAmount             DECIMAL(22, 4)   NOT NULL CONSTRAINT DF_MI_FundFees_Audit DEFAULT 0,
        SwitchingFeePercent        DECIMAL(18, 6)   NOT NULL CONSTRAINT DF_MI_FundFees_SwPct DEFAULT 0,
        MovementFeeAmount          DECIMAL(22, 4)   NOT NULL CONSTRAINT DF_MI_FundFees_Move DEFAULT 0,
        BitActDivDays              BIT              NOT NULL CONSTRAINT DF_MI_FundFees_ActDiv DEFAULT 1,
        ManagementFeeDays          INT              NOT NULL CONSTRAINT DF_MI_FundFees_MgtDays DEFAULT 365,
        CustodiFeeDays             INT              NOT NULL CONSTRAINT DF_MI_FundFees_CustDays DEFAULT 365,
        SinvestFeeDays             INT              NOT NULL CONSTRAINT DF_MI_FundFees_SinvDays DEFAULT 365,
        BitPendingSubscription     BIT              NOT NULL CONSTRAINT DF_MI_FundFees_PendSub DEFAULT 1,
        BitPendingRedemption       BIT              NOT NULL CONSTRAINT DF_MI_FundFees_PendRed DEFAULT 0,
        BitPendingSwitchIn         BIT              NOT NULL CONSTRAINT DF_MI_FundFees_PendSw DEFAULT 0,
        CbestEquityAmount          DECIMAL(22, 4)   NOT NULL CONSTRAINT DF_MI_FundFees_CbestEq DEFAULT 0,
        CbestCorpBondAmount        DECIMAL(22, 4)   NOT NULL CONSTRAINT DF_MI_FundFees_CbestCb DEFAULT 0,
        CbestGovBondAmount         DECIMAL(22, 4)   NOT NULL CONSTRAINT DF_MI_FundFees_CbestGb DEFAULT 0,
        AccruedInterestCalculation NVARCHAR(40)     NULL,
        TaxInterestDeposit         BIT              NOT NULL CONSTRAINT DF_MI_FundFees_TaxDep DEFAULT 0,
        Memo                       NVARCHAR(500)    NULL,
        ApprovalStatus             INT              NOT NULL CONSTRAINT DF_MI_FundFees_ApprovalStatus DEFAULT 0,
        CurrentStepOrder           INT              NOT NULL CONSTRAINT DF_MI_FundFees_CurrentStep DEFAULT 0,
        TotalSteps                 INT              NOT NULL CONSTRAINT DF_MI_FundFees_TotalSteps DEFAULT 0,
        ApprovalInstanceId         UNIQUEIDENTIFIER NULL,
        SubmittedAt                DATETIME2        NULL,
        SubmittedBy                NVARCHAR(150)    NULL,
        FinalizedAt                DATETIME2        NULL,
        FinalizedBy                NVARCHAR(150)    NULL,
        StatusRemarks              NVARCHAR(1000)   NULL,
        CreatedAt                  DATETIME2        NOT NULL CONSTRAINT DF_MI_FundFees_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy                  NVARCHAR(150)    NULL,
        UpdatedAt                  DATETIME2        NULL,
        UpdatedBy                  NVARCHAR(150)    NULL,
        IsDeleted                  BIT              NOT NULL CONSTRAINT DF_MI_FundFees_IsDeleted DEFAULT 0,
        DeletedAt                  DATETIME2        NULL,
        DeletedBy                  NVARCHAR(150)    NULL,
        CONSTRAINT FK_MI_FundFees_Fund FOREIGN KEY (FundId) REFERENCES dbo.MI_Funds (Id) ON DELETE NO ACTION
    );
    CREATE UNIQUE INDEX UX_MI_FundFees_DocNo ON dbo.MI_FundFees (DocumentNumber) WHERE IsDeleted = 0;
    CREATE UNIQUE INDEX UX_MI_FundFees_FundDate_Active ON dbo.MI_FundFees (FundId, EffectiveDate) WHERE IsDeleted = 0 AND ApprovalStatus IN (0, 1, 2);
END;

-- 3b. MI_FundFeeTiers (Child MI Fee Tiering / Amortization under MI_FundFees)
IF OBJECT_ID(N'dbo.MI_FundFeeTiers', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MI_FundFeeTiers (
        Id            UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        FundFeeId     UNIQUEIDENTIFIER NOT NULL,
        FeeType       NVARCHAR(40)     NOT NULL,
        EffectiveDate DATE             NOT NULL,
        DateAmortize  DATE             NULL,
        RangeFrom     DECIMAL(24, 4)   NOT NULL CONSTRAINT DF_MI_FFT_From DEFAULT 0,
        RangeTo       DECIMAL(24, 4)   NULL,
        MiFeePercent  DECIMAL(18, 6)   NOT NULL CONSTRAINT DF_MI_FFT_Pct DEFAULT 0,
        MiFeeAmount   DECIMAL(22, 4)   NOT NULL CONSTRAINT DF_MI_FFT_Amt DEFAULT 0,
        Remarks       NVARCHAR(500)    NULL,
        CreatedAt     DATETIME2        NOT NULL CONSTRAINT DF_MI_FFT_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy     NVARCHAR(150)    NULL,
        IsDeleted     BIT              NOT NULL CONSTRAINT DF_MI_FFT_IsDeleted DEFAULT 0,
        DeletedAt     DATETIME2        NULL,
        DeletedBy     NVARCHAR(150)    NULL,
        CONSTRAINT FK_MI_FFT_FundFee FOREIGN KEY (FundFeeId) REFERENCES dbo.MI_FundFees (Id) ON DELETE NO ACTION
    );
    CREATE INDEX IX_MI_FundFeeTiers_Header ON dbo.MI_FundFeeTiers (FundFeeId, EffectiveDate DESC) WHERE IsDeleted = 0;
END;

-- 3c. MI_FundOtherFeeSetups (Child Custody / Other Fee Tiering under MI_FundFees)
IF OBJECT_ID(N'dbo.MI_FundOtherFeeSetups', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MI_FundOtherFeeSetups (
        Id             UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        FundFeeId      UNIQUEIDENTIFIER NOT NULL,
        CustodiFeeType NVARCHAR(40)     NOT NULL,
        ValueType      NVARCHAR(30)     NOT NULL CONSTRAINT DF_MI_FOF_ValType DEFAULT N'Percent',
        FeeType        NVARCHAR(40)     NOT NULL CONSTRAINT DF_MI_FOF_FeeType DEFAULT N'Flat',
        EffectiveDate  DATE             NOT NULL,
        AumFrom        DECIMAL(24, 4)   NOT NULL CONSTRAINT DF_MI_FOF_From DEFAULT 0,
        AumTo          DECIMAL(24, 4)   NULL,
        FeePercent     DECIMAL(18, 12)  NOT NULL CONSTRAINT DF_MI_FOF_Pct DEFAULT 0,
        FeeAmount      DECIMAL(22, 4)   NOT NULL CONSTRAINT DF_MI_FOF_Amt DEFAULT 0,
        FeeDays        INT              NOT NULL CONSTRAINT DF_MI_FOF_Days DEFAULT 365,
        BitActDivDays  BIT              NOT NULL CONSTRAINT DF_MI_FOF_ActDiv DEFAULT 1,
        Remarks        NVARCHAR(500)    NULL,
        CreatedAt      DATETIME2        NOT NULL CONSTRAINT DF_MI_FOF_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy      NVARCHAR(150)    NULL,
        IsDeleted      BIT              NOT NULL CONSTRAINT DF_MI_FOF_IsDeleted DEFAULT 0,
        DeletedAt      DATETIME2        NULL,
        DeletedBy      NVARCHAR(150)    NULL,
        CONSTRAINT FK_MI_FOF_FundFee FOREIGN KEY (FundFeeId) REFERENCES dbo.MI_FundFees (Id) ON DELETE NO ACTION
    );
    CREATE INDEX IX_MI_FundOtherFeeSetups_Header ON dbo.MI_FundOtherFeeSetups (FundFeeId, EffectiveDate DESC) WHERE IsDeleted = 0;
END;

-- 4. MI_BackLoadSetups (Back-End Load Holding Period Redemption Fees)
IF OBJECT_ID(N'dbo.MI_BackLoadSetups', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MI_BackLoadSetups (
        Id                 UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        DocumentNumber     NVARCHAR(40)     NOT NULL,
        EffectiveDate      DATE             NOT NULL,
        FundId             UNIQUEIDENTIFIER NOT NULL,
        AgentId            UNIQUEIDENTIFIER NULL,
        HoldingPeriodDays  INT              NOT NULL,
        MinimumSubs        DECIMAL(22, 4)   NOT NULL CONSTRAINT DF_MI_BL_MinSubs DEFAULT 0,
        RedempFeePercent   DECIMAL(18, 6)   NOT NULL CONSTRAINT DF_MI_BL_RedPct DEFAULT 0,
        Remarks            NVARCHAR(500)    NULL,
        ApprovalStatus     INT              NOT NULL CONSTRAINT DF_MI_BL_ApprovalStatus DEFAULT 0,
        CurrentStepOrder   INT              NOT NULL CONSTRAINT DF_MI_BL_CurrentStep DEFAULT 0,
        TotalSteps         INT              NOT NULL CONSTRAINT DF_MI_BL_TotalSteps DEFAULT 0,
        ApprovalInstanceId UNIQUEIDENTIFIER NULL,
        SubmittedAt        DATETIME2        NULL,
        SubmittedBy        NVARCHAR(150)    NULL,
        FinalizedAt        DATETIME2        NULL,
        FinalizedBy        NVARCHAR(150)    NULL,
        StatusRemarks      NVARCHAR(1000)   NULL,
        CreatedAt          DATETIME2        NOT NULL CONSTRAINT DF_MI_BL_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy          NVARCHAR(150)    NULL,
        UpdatedAt          DATETIME2        NULL,
        UpdatedBy          NVARCHAR(150)    NULL,
        IsDeleted          BIT              NOT NULL CONSTRAINT DF_MI_BL_IsDeleted DEFAULT 0,
        DeletedAt          DATETIME2        NULL,
        DeletedBy          NVARCHAR(150)    NULL,
        CONSTRAINT FK_MI_BL_Fund  FOREIGN KEY (FundId)  REFERENCES dbo.MI_Funds (Id)  ON DELETE NO ACTION,
        CONSTRAINT FK_MI_BL_Agent FOREIGN KEY (AgentId) REFERENCES dbo.MI_Agents (Id) ON DELETE NO ACTION
    );
    CREATE UNIQUE INDEX UX_MI_BackLoadSetups_DocNo ON dbo.MI_BackLoadSetups (DocumentNumber) WHERE IsDeleted = 0;
    CREATE INDEX IX_MI_BackLoadSetups_FundDate ON dbo.MI_BackLoadSetups (FundId, EffectiveDate DESC) WHERE IsDeleted = 0;
END;

-- 5a. MI_FundIndices (Fund <-> Index Benchmark Assignment)
IF OBJECT_ID(N'dbo.MI_FundIndices', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MI_FundIndices (
        Id                 UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        DocumentNumber     NVARCHAR(40)     NOT NULL,
        FundId             UNIQUEIDENTIFIER NOT NULL,
        IndexId            UNIQUEIDENTIFIER NOT NULL,
        IsPrimary          BIT              NOT NULL CONSTRAINT DF_MI_FI_Primary DEFAULT 0,
        Remarks            NVARCHAR(500)    NULL,
        ApprovalStatus     INT              NOT NULL CONSTRAINT DF_MI_FI_ApprovalStatus DEFAULT 0,
        CurrentStepOrder   INT              NOT NULL CONSTRAINT DF_MI_FI_CurrentStep DEFAULT 0,
        TotalSteps         INT              NOT NULL CONSTRAINT DF_MI_FI_TotalSteps DEFAULT 0,
        ApprovalInstanceId UNIQUEIDENTIFIER NULL,
        SubmittedAt        DATETIME2        NULL,
        SubmittedBy        NVARCHAR(150)    NULL,
        FinalizedAt        DATETIME2        NULL,
        FinalizedBy        NVARCHAR(150)    NULL,
        StatusRemarks      NVARCHAR(1000)   NULL,
        CreatedAt          DATETIME2        NOT NULL CONSTRAINT DF_MI_FI_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy          NVARCHAR(150)    NULL,
        UpdatedAt          DATETIME2        NULL,
        UpdatedBy          NVARCHAR(150)    NULL,
        IsDeleted          BIT              NOT NULL CONSTRAINT DF_MI_FI_IsDeleted DEFAULT 0,
        DeletedAt          DATETIME2        NULL,
        DeletedBy          NVARCHAR(150)    NULL,
        CONSTRAINT FK_MI_FI_Fund  FOREIGN KEY (FundId)  REFERENCES dbo.MI_Funds (Id)   ON DELETE NO ACTION,
        CONSTRAINT FK_MI_FI_Index FOREIGN KEY (IndexId) REFERENCES dbo.MI_Indices (Id) ON DELETE NO ACTION
    );
    CREATE UNIQUE INDEX UX_MI_FundIndices_DocNo ON dbo.MI_FundIndices (DocumentNumber) WHERE IsDeleted = 0;
    CREATE UNIQUE INDEX UX_MI_FundIndices_Key_Active ON dbo.MI_FundIndices (FundId, IndexId) WHERE IsDeleted = 0 AND ApprovalStatus IN (0, 1, 2);
END;

-- 5b. MI_FundIndexSetups (Composite Benchmark Weight, Tax & Additional %)
IF OBJECT_ID(N'dbo.MI_FundIndexSetups', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MI_FundIndexSetups (
        Id                 UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        DocumentNumber     NVARCHAR(40)     NOT NULL,
        EffectiveDate      DATE             NOT NULL,
        FundId             UNIQUEIDENTIFIER NOT NULL,
        IndexId            UNIQUEIDENTIFIER NOT NULL,
        WeightPercent      DECIMAL(18, 6)   NOT NULL CONSTRAINT DF_MI_FIS_Weight DEFAULT 0,
        TaxPercent         DECIMAL(18, 6)   NOT NULL CONSTRAINT DF_MI_FIS_Tax DEFAULT 0,
        AdditionalPercent  DECIMAL(18, 6)   NOT NULL CONSTRAINT DF_MI_FIS_Add DEFAULT 0,
        Remarks            NVARCHAR(500)    NULL,
        ApprovalStatus     INT              NOT NULL CONSTRAINT DF_MI_FIS_ApprovalStatus DEFAULT 0,
        CurrentStepOrder   INT              NOT NULL CONSTRAINT DF_MI_FIS_CurrentStep DEFAULT 0,
        TotalSteps         INT              NOT NULL CONSTRAINT DF_MI_FIS_TotalSteps DEFAULT 0,
        ApprovalInstanceId UNIQUEIDENTIFIER NULL,
        SubmittedAt        DATETIME2        NULL,
        SubmittedBy        NVARCHAR(150)    NULL,
        FinalizedAt        DATETIME2        NULL,
        FinalizedBy        NVARCHAR(150)    NULL,
        StatusRemarks      NVARCHAR(1000)   NULL,
        CreatedAt          DATETIME2        NOT NULL CONSTRAINT DF_MI_FIS_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy          NVARCHAR(150)    NULL,
        UpdatedAt          DATETIME2        NULL,
        UpdatedBy          NVARCHAR(150)    NULL,
        IsDeleted          BIT              NOT NULL CONSTRAINT DF_MI_FIS_IsDeleted DEFAULT 0,
        DeletedAt          DATETIME2        NULL,
        DeletedBy          NVARCHAR(150)    NULL,
        CONSTRAINT FK_MI_FIS_Fund  FOREIGN KEY (FundId)  REFERENCES dbo.MI_Funds (Id)   ON DELETE NO ACTION,
        CONSTRAINT FK_MI_FIS_Index FOREIGN KEY (IndexId) REFERENCES dbo.MI_Indices (Id) ON DELETE NO ACTION
    );
    CREATE UNIQUE INDEX UX_MI_FundIndexSetups_DocNo ON dbo.MI_FundIndexSetups (DocumentNumber) WHERE IsDeleted = 0;
    CREATE UNIQUE INDEX UX_MI_FundIndexSetups_Key_Active ON dbo.MI_FundIndexSetups (EffectiveDate, FundId, IndexId) WHERE IsDeleted = 0 AND ApprovalStatus IN (0, 1, 2);
END;

-- 6. MI_FundCashRefs (Fund Bank / Operating / Subscription-Redemption Accounts)
IF OBJECT_ID(N'dbo.MI_FundCashRefs', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MI_FundCashRefs (
        Id                      UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        DocumentNumber          NVARCHAR(40)     NOT NULL,
        Code                    NVARCHAR(60)     NOT NULL,
        Name                    NVARCHAR(200)    NOT NULL,
        FundId                  UNIQUEIDENTIFIER NOT NULL,
        AccountType             NVARCHAR(40)     NOT NULL CONSTRAINT DF_MI_FCR_AcctType DEFAULT N'Operating',
        CurrencyId              UNIQUEIDENTIFIER NOT NULL,
        BankBranchId            UNIQUEIDENTIFIER NOT NULL,
        BankAccountNo           NVARCHAR(80)     NOT NULL,
        BankAccountName         NVARCHAR(200)    NULL,
        SafeKeepingAccountNo    NVARCHAR(80)     NULL,
        AgentId                 UNIQUEIDENTIFIER NULL,
        FundJournalAccountLabel NVARCHAR(150)    NULL,
        IsPublic                BIT              NOT NULL CONSTRAINT DF_MI_FCR_IsPublic DEFAULT 1,
        IsDefaultInvestment     BIT              NOT NULL CONSTRAINT DF_MI_FCR_DefInv DEFAULT 0,
        DefaultAutoDebit        BIT              NOT NULL CONSTRAINT DF_MI_FCR_AutoDeb DEFAULT 0,
        Remarks                 NVARCHAR(500)    NULL,
        ApprovalStatus          INT              NOT NULL CONSTRAINT DF_MI_FCR_ApprovalStatus DEFAULT 0,
        CurrentStepOrder        INT              NOT NULL CONSTRAINT DF_MI_FCR_CurrentStep DEFAULT 0,
        TotalSteps              INT              NOT NULL CONSTRAINT DF_MI_FCR_TotalSteps DEFAULT 0,
        ApprovalInstanceId      UNIQUEIDENTIFIER NULL,
        SubmittedAt             DATETIME2        NULL,
        SubmittedBy             NVARCHAR(150)    NULL,
        FinalizedAt             DATETIME2        NULL,
        FinalizedBy             NVARCHAR(150)    NULL,
        StatusRemarks           NVARCHAR(1000)   NULL,
        CreatedAt               DATETIME2        NOT NULL CONSTRAINT DF_MI_FCR_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy               NVARCHAR(150)    NULL,
        UpdatedAt               DATETIME2        NULL,
        UpdatedBy               NVARCHAR(150)    NULL,
        IsDeleted               BIT              NOT NULL CONSTRAINT DF_MI_FCR_IsDeleted DEFAULT 0,
        DeletedAt               DATETIME2        NULL,
        DeletedBy               NVARCHAR(150)    NULL,
        CONSTRAINT FK_MI_FCR_Fund       FOREIGN KEY (FundId)       REFERENCES dbo.MI_Funds (Id)        ON DELETE NO ACTION,
        CONSTRAINT FK_MI_FCR_Currency   FOREIGN KEY (CurrencyId)   REFERENCES dbo.MI_Currencies (Id)   ON DELETE NO ACTION,
        CONSTRAINT FK_MI_FCR_BankBranch FOREIGN KEY (BankBranchId) REFERENCES dbo.MI_BankBranches (Id) ON DELETE NO ACTION,
        CONSTRAINT FK_MI_FCR_Agent      FOREIGN KEY (AgentId)      REFERENCES dbo.MI_Agents (Id)       ON DELETE NO ACTION
    );
    CREATE UNIQUE INDEX UX_MI_FundCashRefs_DocNo ON dbo.MI_FundCashRefs (DocumentNumber) WHERE IsDeleted = 0;
    CREATE UNIQUE INDEX UX_MI_FundCashRefs_Code_Active ON dbo.MI_FundCashRefs (FundId, Code) WHERE IsDeleted = 0 AND ApprovalStatus IN (0, 1, 2);
END;

-- 7a. MI_SwitchingFunds (Allowed Fund-to-Fund Switching Matrix)
IF OBJECT_ID(N'dbo.MI_SwitchingFunds', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MI_SwitchingFunds (
        Id                 UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        DocumentNumber     NVARCHAR(40)     NOT NULL,
        FundFromId         UNIQUEIDENTIFIER NOT NULL,
        FundToId           UNIQUEIDENTIFIER NOT NULL,
        SwitchType         NVARCHAR(30)     NOT NULL CONSTRAINT DF_MI_SWF_Type DEFAULT N'APERD',
        Remarks            NVARCHAR(500)    NULL,
        ApprovalStatus     INT              NOT NULL CONSTRAINT DF_MI_SWF_ApprovalStatus DEFAULT 0,
        CurrentStepOrder   INT              NOT NULL CONSTRAINT DF_MI_SWF_CurrentStep DEFAULT 0,
        TotalSteps         INT              NOT NULL CONSTRAINT DF_MI_SWF_TotalSteps DEFAULT 0,
        ApprovalInstanceId UNIQUEIDENTIFIER NULL,
        SubmittedAt        DATETIME2        NULL,
        SubmittedBy        NVARCHAR(150)    NULL,
        FinalizedAt        DATETIME2        NULL,
        FinalizedBy        NVARCHAR(150)    NULL,
        StatusRemarks      NVARCHAR(1000)   NULL,
        CreatedAt          DATETIME2        NOT NULL CONSTRAINT DF_MI_SWF_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy          NVARCHAR(150)    NULL,
        UpdatedAt          DATETIME2        NULL,
        UpdatedBy          NVARCHAR(150)    NULL,
        IsDeleted          BIT              NOT NULL CONSTRAINT DF_MI_SWF_IsDeleted DEFAULT 0,
        DeletedAt          DATETIME2        NULL,
        DeletedBy          NVARCHAR(150)    NULL,
        CONSTRAINT FK_MI_SWF_From FOREIGN KEY (FundFromId) REFERENCES dbo.MI_Funds (Id) ON DELETE NO ACTION,
        CONSTRAINT FK_MI_SWF_To   FOREIGN KEY (FundToId)   REFERENCES dbo.MI_Funds (Id) ON DELETE NO ACTION
    );
    CREATE UNIQUE INDEX UX_MI_SwitchingFunds_DocNo ON dbo.MI_SwitchingFunds (DocumentNumber) WHERE IsDeleted = 0;
    CREATE UNIQUE INDEX UX_MI_SwitchingFunds_Pair_Active ON dbo.MI_SwitchingFunds (FundFromId, FundToId, SwitchType) WHERE IsDeleted = 0 AND ApprovalStatus IN (0, 1, 2);
END;

-- 7b. MI_CutOffDateAperdDscs (APERD / DSC Cut-Off Date Rules)
IF OBJECT_ID(N'dbo.MI_CutOffDateAperdDscs', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MI_CutOffDateAperdDscs (
        Id                 UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        DocumentNumber     NVARCHAR(40)     NOT NULL,
        CutoffDate         DATE             NOT NULL,
        AgentId            UNIQUEIDENTIFIER NOT NULL,
        FundId             UNIQUEIDENTIFIER NOT NULL,
        Remarks            NVARCHAR(500)    NULL,
        ApprovalStatus     INT              NOT NULL CONSTRAINT DF_MI_CUT_ApprovalStatus DEFAULT 0,
        CurrentStepOrder   INT              NOT NULL CONSTRAINT DF_MI_CUT_CurrentStep DEFAULT 0,
        TotalSteps         INT              NOT NULL CONSTRAINT DF_MI_CUT_TotalSteps DEFAULT 0,
        ApprovalInstanceId UNIQUEIDENTIFIER NULL,
        SubmittedAt        DATETIME2        NULL,
        SubmittedBy        NVARCHAR(150)    NULL,
        FinalizedAt        DATETIME2        NULL,
        FinalizedBy        NVARCHAR(150)    NULL,
        StatusRemarks      NVARCHAR(1000)   NULL,
        CreatedAt          DATETIME2        NOT NULL CONSTRAINT DF_MI_CUT_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy          NVARCHAR(150)    NULL,
        UpdatedAt          DATETIME2        NULL,
        UpdatedBy          NVARCHAR(150)    NULL,
        IsDeleted          BIT              NOT NULL CONSTRAINT DF_MI_CUT_IsDeleted DEFAULT 0,
        DeletedAt          DATETIME2        NULL,
        DeletedBy          NVARCHAR(150)    NULL,
        CONSTRAINT FK_MI_CUT_Agent FOREIGN KEY (AgentId) REFERENCES dbo.MI_Agents (Id) ON DELETE NO ACTION,
        CONSTRAINT FK_MI_CUT_Fund  FOREIGN KEY (FundId)  REFERENCES dbo.MI_Funds (Id)  ON DELETE NO ACTION
    );
    CREATE UNIQUE INDEX UX_MI_CutOffDateAperdDscs_DocNo ON dbo.MI_CutOffDateAperdDscs (DocumentNumber) WHERE IsDeleted = 0;
    CREATE UNIQUE INDEX UX_MI_CutOffDateAperdDscs_Key_Active ON dbo.MI_CutOffDateAperdDscs (CutoffDate, AgentId, FundId) WHERE IsDeleted = 0 AND ApprovalStatus IN (0, 1, 2);
END;

-- 8. MI_AgentFeeSetups (Selling Agent Fee & Sharing Commission Schedules)
IF OBJECT_ID(N'dbo.MI_AgentFeeSetups', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MI_AgentFeeSetups (
        Id                 UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        DocumentNumber     NVARCHAR(40)     NOT NULL,
        EffectiveDate      DATE             NOT NULL,
        FundId             UNIQUEIDENTIFIER NOT NULL,
        AgentId            UNIQUEIDENTIFIER NOT NULL,
        TypeTrx            NVARCHAR(40)     NOT NULL,
        FeeType            NVARCHAR(40)     NOT NULL,
        DateAmortize       DATE             NULL,
        RangeFrom          DECIMAL(24, 4)   NOT NULL CONSTRAINT DF_MI_AFS_From DEFAULT 0,
        RangeTo            DECIMAL(24, 4)   NULL,
        MiFeePercent       DECIMAL(18, 6)   NOT NULL CONSTRAINT DF_MI_AFS_Pct DEFAULT 0,
        MiFeeAmount        DECIMAL(22, 4)   NOT NULL CONSTRAINT DF_MI_AFS_Amt DEFAULT 0,
        OjkFee             DECIMAL(18, 6)   NOT NULL CONSTRAINT DF_MI_AFS_Ojk DEFAULT 0,
        PksNumber          NVARCHAR(100)    NULL,
        MinimumDays        INT              NOT NULL CONSTRAINT DF_MI_AFS_MinDays DEFAULT 0,
        Remarks            NVARCHAR(500)    NULL,
        ApprovalStatus     INT              NOT NULL CONSTRAINT DF_MI_AFS_ApprovalStatus DEFAULT 0,
        CurrentStepOrder   INT              NOT NULL CONSTRAINT DF_MI_AFS_CurrentStep DEFAULT 0,
        TotalSteps         INT              NOT NULL CONSTRAINT DF_MI_AFS_TotalSteps DEFAULT 0,
        ApprovalInstanceId UNIQUEIDENTIFIER NULL,
        SubmittedAt        DATETIME2        NULL,
        SubmittedBy        NVARCHAR(150)    NULL,
        FinalizedAt        DATETIME2        NULL,
        FinalizedBy        NVARCHAR(150)    NULL,
        StatusRemarks      NVARCHAR(1000)   NULL,
        CreatedAt          DATETIME2        NOT NULL CONSTRAINT DF_MI_AFS_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy          NVARCHAR(150)    NULL,
        UpdatedAt          DATETIME2        NULL,
        UpdatedBy          NVARCHAR(150)    NULL,
        IsDeleted          BIT              NOT NULL CONSTRAINT DF_MI_AFS_IsDeleted DEFAULT 0,
        DeletedAt          DATETIME2        NULL,
        DeletedBy          NVARCHAR(150)    NULL,
        CONSTRAINT FK_MI_AFS_Fund  FOREIGN KEY (FundId)  REFERENCES dbo.MI_Funds (Id)  ON DELETE NO ACTION,
        CONSTRAINT FK_MI_AFS_Agent FOREIGN KEY (AgentId) REFERENCES dbo.MI_Agents (Id) ON DELETE NO ACTION
    );
    CREATE UNIQUE INDEX UX_MI_AgentFeeSetups_DocNo ON dbo.MI_AgentFeeSetups (DocumentNumber) WHERE IsDeleted = 0;
    CREATE INDEX IX_MI_AgentFeeSetups_Key ON dbo.MI_AgentFeeSetups (AgentId, FundId, EffectiveDate DESC) WHERE IsDeleted = 0;
END;

-- 9. MI_ParentAgentMovements (Agent Parent Transfer History — Auto-Syncs MI_Agents on Approve)
IF OBJECT_ID(N'dbo.MI_ParentAgentMovements', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MI_ParentAgentMovements (
        Id                 UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
        DocumentNumber     NVARCHAR(40)     NOT NULL,
        MovementDate       DATE             NOT NULL,
        AgentId            UNIQUEIDENTIFIER NOT NULL,
        OldParentAgentId   UNIQUEIDENTIFIER NULL,
        NewParentAgentId   UNIQUEIDENTIFIER NOT NULL,
        Memo               NVARCHAR(500)    NULL,
        IsApplied          BIT              NOT NULL CONSTRAINT DF_MI_PAM_Applied DEFAULT 0,
        ApprovalStatus     INT              NOT NULL CONSTRAINT DF_MI_PAM_ApprovalStatus DEFAULT 0,
        CurrentStepOrder   INT              NOT NULL CONSTRAINT DF_MI_PAM_CurrentStep DEFAULT 0,
        TotalSteps         INT              NOT NULL CONSTRAINT DF_MI_PAM_TotalSteps DEFAULT 0,
        ApprovalInstanceId UNIQUEIDENTIFIER NULL,
        SubmittedAt        DATETIME2        NULL,
        SubmittedBy        NVARCHAR(150)    NULL,
        FinalizedAt        DATETIME2        NULL,
        FinalizedBy        NVARCHAR(150)    NULL,
        StatusRemarks      NVARCHAR(1000)   NULL,
        CreatedAt          DATETIME2        NOT NULL CONSTRAINT DF_MI_PAM_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy          NVARCHAR(150)    NULL,
        UpdatedAt          DATETIME2        NULL,
        UpdatedBy          NVARCHAR(150)    NULL,
        IsDeleted          BIT              NOT NULL CONSTRAINT DF_MI_PAM_IsDeleted DEFAULT 0,
        DeletedAt          DATETIME2        NULL,
        DeletedBy          NVARCHAR(150)    NULL,
        CONSTRAINT FK_MI_PAM_Agent     FOREIGN KEY (AgentId)          REFERENCES dbo.MI_Agents (Id) ON DELETE NO ACTION,
        CONSTRAINT FK_MI_PAM_OldParent FOREIGN KEY (OldParentAgentId) REFERENCES dbo.MI_Agents (Id) ON DELETE NO ACTION,
        CONSTRAINT FK_MI_PAM_NewParent FOREIGN KEY (NewParentAgentId) REFERENCES dbo.MI_Agents (Id) ON DELETE NO ACTION
    );
    CREATE UNIQUE INDEX UX_MI_ParentAgentMovements_DocNo ON dbo.MI_ParentAgentMovements (DocumentNumber) WHERE IsDeleted = 0;
    CREATE INDEX IX_MI_ParentAgentMovements_AgentDate ON dbo.MI_ParentAgentMovements (AgentId, MovementDate DESC) WHERE IsDeleted = 0;
END;
