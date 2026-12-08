-- =============================================================================
-- Product MI v2 — Master Data Sub 5: Investor/KYC, Additional Org & AML/Risk
-- Migration 0010: Create 13 Full-Approval Workflow Tables + 7 Child/Log Tables
-- 100% Raw SQL via DbUp (All FKs use ON DELETE NO ACTION)
-- =============================================================================

-- 1. MI_Offices (Office & Branch Hierarchy)
IF OBJECT_ID(N'dbo.MI_Offices', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MI_Offices (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_MI_Offices PRIMARY KEY,
        DocumentNumber NVARCHAR(40) NOT NULL,
        Code NVARCHAR(40) NOT NULL,
        Name NVARCHAR(200) NOT NULL,
        Address NVARCHAR(500) NULL,
        CityCode NVARCHAR(60) NULL,
        CountryCode NVARCHAR(20) NOT NULL CONSTRAINT DF_MI_Offices_Country DEFAULT N'ID',
        ZipCode NVARCHAR(20) NULL,
        Phone NVARCHAR(60) NULL,
        FaxNo NVARCHAR(60) NULL,
        Email NVARCHAR(150) NULL,
        ManagerName NVARCHAR(150) NULL,
        CashRefPaymentLabel NVARCHAR(150) NULL,
        PaymentInstruction NVARCHAR(500) NULL,
        IsGroup BIT NOT NULL CONSTRAINT DF_MI_Offices_IsGroup DEFAULT 0,
        ParentOfficeId UNIQUEIDENTIFIER NULL CONSTRAINT FK_MI_Offices_Parent REFERENCES dbo.MI_Offices(Id) ON DELETE NO ACTION,
        Depth INT NOT NULL CONSTRAINT DF_MI_Offices_Depth DEFAULT 0,
        Remarks NVARCHAR(500) NULL,
        ApprovalStatus INT NOT NULL CONSTRAINT DF_MI_Offices_Status DEFAULT 0,
        CurrentStepOrder INT NOT NULL CONSTRAINT DF_MI_Offices_Step DEFAULT 0,
        TotalSteps INT NOT NULL CONSTRAINT DF_MI_Offices_TotalSteps DEFAULT 0,
        ApprovalInstanceId UNIQUEIDENTIFIER NULL,
        SubmittedAt DATETIME2 NULL,
        SubmittedBy NVARCHAR(120) NULL,
        FinalizedAt DATETIME2 NULL,
        FinalizedBy NVARCHAR(120) NULL,
        StatusRemarks NVARCHAR(1000) NULL,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_MI_Offices_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy NVARCHAR(120) NULL,
        UpdatedAt DATETIME2 NULL,
        UpdatedBy NVARCHAR(120) NULL,
        IsDeleted BIT NOT NULL CONSTRAINT DF_MI_Offices_IsDeleted DEFAULT 0,
        DeletedAt DATETIME2 NULL,
        DeletedBy NVARCHAR(120) NULL
    );
    CREATE UNIQUE INDEX UX_MI_Offices_Code_Active ON dbo.MI_Offices(Code) WHERE IsDeleted = 0 AND ApprovalStatus IN (0, 1, 2);
END;

-- 2. MI_Employees (Employee, SK & OJK License)
IF OBJECT_ID(N'dbo.MI_Employees', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MI_Employees (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_MI_Employees PRIMARY KEY,
        DocumentNumber NVARCHAR(40) NOT NULL,
        Code NVARCHAR(40) NOT NULL,
        Name NVARCHAR(200) NOT NULL,
        Nik NVARCHAR(40) NULL,
        Npwp NVARCHAR(40) NULL,
        GenderCode NVARCHAR(20) NULL,
        BirthDate DATE NULL,
        MaritalStatusCode NVARCHAR(30) NULL,
        ChildrenCount INT NOT NULL CONSTRAINT DF_MI_Employees_Children DEFAULT 0,
        AddressKtp NVARCHAR(500) NULL,
        AddressDomicile NVARCHAR(500) NULL,
        BpjsTkNo NVARCHAR(60) NULL,
        BpjsKesNo NVARCHAR(60) NULL,
        BankAccountNo NVARCHAR(60) NULL,
        PositionCode NVARCHAR(60) NULL,
        OtherPosition NVARCHAR(150) NULL,
        ChiefCode NVARCHAR(40) NULL,
        DepartmentId UNIQUEIDENTIFIER NULL CONSTRAINT FK_MI_Employees_Dept REFERENCES dbo.MI_Departments(Id) ON DELETE NO ACTION,
        OfficeId UNIQUEIDENTIFIER NULL CONSTRAINT FK_MI_Employees_Office REFERENCES dbo.MI_Offices(Id) ON DELETE NO ACTION,
        SubRedempCode NVARCHAR(40) NULL,
        DateOfWork DATE NULL,
        SkNumber NVARCHAR(100) NULL,
        SkDate DATE NULL,
        SkExpiredDate DATE NULL,
        SkFormatCode NVARCHAR(40) NULL,
        LicenseName NVARCHAR(150) NULL,
        LicenseExpiredDate DATE NULL,
        LicenseStatusCode NVARCHAR(30) NULL,
        BitReportToOjk BIT NOT NULL CONSTRAINT DF_MI_Employees_Ojk DEFAULT 0,
        Remarks NVARCHAR(500) NULL,
        ApprovalStatus INT NOT NULL CONSTRAINT DF_MI_Employees_Status DEFAULT 0,
        CurrentStepOrder INT NOT NULL CONSTRAINT DF_MI_Employees_Step DEFAULT 0,
        TotalSteps INT NOT NULL CONSTRAINT DF_MI_Employees_TotalSteps DEFAULT 0,
        ApprovalInstanceId UNIQUEIDENTIFIER NULL,
        SubmittedAt DATETIME2 NULL,
        SubmittedBy NVARCHAR(120) NULL,
        FinalizedAt DATETIME2 NULL,
        FinalizedBy NVARCHAR(120) NULL,
        StatusRemarks NVARCHAR(1000) NULL,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_MI_Employees_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy NVARCHAR(120) NULL,
        UpdatedAt DATETIME2 NULL,
        UpdatedBy NVARCHAR(120) NULL,
        IsDeleted BIT NOT NULL CONSTRAINT DF_MI_Employees_IsDeleted DEFAULT 0,
        DeletedAt DATETIME2 NULL,
        DeletedBy NVARCHAR(120) NULL
    );
    CREATE UNIQUE INDEX UX_MI_Employees_Code_Active ON dbo.MI_Employees(Code) WHERE IsDeleted = 0 AND ApprovalStatus IN (0, 1, 2);
END;

-- 3. MI_Signatures (Authorized Signatories with Unique Default Slots 1..4)
IF OBJECT_ID(N'dbo.MI_Signatures', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MI_Signatures (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_MI_Signatures PRIMARY KEY,
        DocumentNumber NVARCHAR(40) NOT NULL,
        Name NVARCHAR(200) NOT NULL,
        Position NVARCHAR(200) NOT NULL,
        BitIsDefault1 BIT NOT NULL CONSTRAINT DF_MI_Signatures_Def1 DEFAULT 0,
        BitIsDefault2 BIT NOT NULL CONSTRAINT DF_MI_Signatures_Def2 DEFAULT 0,
        BitIsDefault3 BIT NOT NULL CONSTRAINT DF_MI_Signatures_Def3 DEFAULT 0,
        BitIsDefault4 BIT NOT NULL CONSTRAINT DF_MI_Signatures_Def4 DEFAULT 0,
        Remarks NVARCHAR(500) NULL,
        ApprovalStatus INT NOT NULL CONSTRAINT DF_MI_Signatures_Status DEFAULT 0,
        CurrentStepOrder INT NOT NULL CONSTRAINT DF_MI_Signatures_Step DEFAULT 0,
        TotalSteps INT NOT NULL CONSTRAINT DF_MI_Signatures_TotalSteps DEFAULT 0,
        ApprovalInstanceId UNIQUEIDENTIFIER NULL,
        SubmittedAt DATETIME2 NULL,
        SubmittedBy NVARCHAR(120) NULL,
        FinalizedAt DATETIME2 NULL,
        FinalizedBy NVARCHAR(120) NULL,
        StatusRemarks NVARCHAR(1000) NULL,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_MI_Signatures_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy NVARCHAR(120) NULL,
        UpdatedAt DATETIME2 NULL,
        UpdatedBy NVARCHAR(120) NULL,
        IsDeleted BIT NOT NULL CONSTRAINT DF_MI_Signatures_IsDeleted DEFAULT 0,
        DeletedAt DATETIME2 NULL,
        DeletedBy NVARCHAR(120) NULL
    );
END;

-- 4. MI_RiskProfileScores (Investor Risk Appetite Ranges)
IF OBJECT_ID(N'dbo.MI_RiskProfileScores', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MI_RiskProfileScores (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_MI_RiskProfileScores PRIMARY KEY,
        DocumentNumber NVARCHAR(40) NOT NULL,
        InvestorType INT NOT NULL, -- 1 = Individual, 2 = Institution
        FromValue DECIMAL(18, 2) NOT NULL,
        ToValue DECIMAL(18, 2) NOT NULL,
        RiskProfileCode NVARCHAR(40) NOT NULL,
        RiskProfileLabel NVARCHAR(150) NOT NULL,
        Remarks NVARCHAR(500) NULL,
        ApprovalStatus INT NOT NULL CONSTRAINT DF_MI_RiskProfileScores_Status DEFAULT 0,
        CurrentStepOrder INT NOT NULL CONSTRAINT DF_MI_RiskProfileScores_Step DEFAULT 0,
        TotalSteps INT NOT NULL CONSTRAINT DF_MI_RiskProfileScores_TotalSteps DEFAULT 0,
        ApprovalInstanceId UNIQUEIDENTIFIER NULL,
        SubmittedAt DATETIME2 NULL,
        SubmittedBy NVARCHAR(120) NULL,
        FinalizedAt DATETIME2 NULL,
        FinalizedBy NVARCHAR(120) NULL,
        StatusRemarks NVARCHAR(1000) NULL,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_MI_RiskProfileScores_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy NVARCHAR(120) NULL,
        UpdatedAt DATETIME2 NULL,
        UpdatedBy NVARCHAR(120) NULL,
        IsDeleted BIT NOT NULL CONSTRAINT DF_MI_RiskProfileScores_IsDeleted DEFAULT 0,
        DeletedAt DATETIME2 NULL,
        DeletedBy NVARCHAR(120) NULL
    );
END;

-- 5. MI_KycRiskProfileScores (AML / CDD Risk Score Bands)
IF OBJECT_ID(N'dbo.MI_KycRiskProfileScores', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MI_KycRiskProfileScores (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_MI_KycRiskProfileScores PRIMARY KEY,
        DocumentNumber NVARCHAR(40) NOT NULL,
        FromValue DECIMAL(18, 2) NOT NULL,
        ToValue DECIMAL(18, 2) NOT NULL,
        KycRiskLevelCode NVARCHAR(40) NOT NULL,
        KycRiskLevelLabel NVARCHAR(150) NOT NULL,
        Remarks NVARCHAR(500) NULL,
        ApprovalStatus INT NOT NULL CONSTRAINT DF_MI_KycRiskProfileScores_Status DEFAULT 0,
        CurrentStepOrder INT NOT NULL CONSTRAINT DF_MI_KycRiskProfileScores_Step DEFAULT 0,
        TotalSteps INT NOT NULL CONSTRAINT DF_MI_KycRiskProfileScores_TotalSteps DEFAULT 0,
        ApprovalInstanceId UNIQUEIDENTIFIER NULL,
        SubmittedAt DATETIME2 NULL,
        SubmittedBy NVARCHAR(120) NULL,
        FinalizedAt DATETIME2 NULL,
        FinalizedBy NVARCHAR(120) NULL,
        StatusRemarks NVARCHAR(1000) NULL,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_MI_KycRiskProfileScores_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy NVARCHAR(120) NULL,
        UpdatedAt DATETIME2 NULL,
        UpdatedBy NVARCHAR(120) NULL,
        IsDeleted BIT NOT NULL CONSTRAINT DF_MI_KycRiskProfileScores_IsDeleted DEFAULT 0,
        DeletedAt DATETIME2 NULL,
        DeletedBy NVARCHAR(120) NULL
    );
END;

-- 6. MI_FundRiskProfiles (Fund Risk Profile Mapping)
IF OBJECT_ID(N'dbo.MI_FundRiskProfiles', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MI_FundRiskProfiles (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_MI_FundRiskProfiles PRIMARY KEY,
        DocumentNumber NVARCHAR(40) NOT NULL,
        FundId UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_MI_FundRiskProfiles_Fund REFERENCES dbo.MI_Funds(Id) ON DELETE NO ACTION,
        RiskProfileCode NVARCHAR(40) NOT NULL,
        RiskProfileLabel NVARCHAR(150) NOT NULL,
        Remarks NVARCHAR(500) NULL,
        ApprovalStatus INT NOT NULL CONSTRAINT DF_MI_FundRiskProfiles_Status DEFAULT 0,
        CurrentStepOrder INT NOT NULL CONSTRAINT DF_MI_FundRiskProfiles_Step DEFAULT 0,
        TotalSteps INT NOT NULL CONSTRAINT DF_MI_FundRiskProfiles_TotalSteps DEFAULT 0,
        ApprovalInstanceId UNIQUEIDENTIFIER NULL,
        SubmittedAt DATETIME2 NULL,
        SubmittedBy NVARCHAR(120) NULL,
        FinalizedAt DATETIME2 NULL,
        FinalizedBy NVARCHAR(120) NULL,
        StatusRemarks NVARCHAR(1000) NULL,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_MI_FundRiskProfiles_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy NVARCHAR(120) NULL,
        UpdatedAt DATETIME2 NULL,
        UpdatedBy NVARCHAR(120) NULL,
        IsDeleted BIT NOT NULL CONSTRAINT DF_MI_FundRiskProfiles_IsDeleted DEFAULT 0,
        DeletedAt DATETIME2 NULL,
        DeletedBy NVARCHAR(120) NULL
    );
    CREATE UNIQUE INDEX UX_MI_FundRiskProfiles_Fund_Active ON dbo.MI_FundRiskProfiles(FundId) WHERE IsDeleted = 0 AND ApprovalStatus IN (0, 1, 2);
END;

-- 7. MI_RiskQuestionnaires + Child MI_RiskQuestionnaireAnswers
IF OBJECT_ID(N'dbo.MI_RiskQuestionnaires', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MI_RiskQuestionnaires (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_MI_RiskQuestionnaires PRIMARY KEY,
        DocumentNumber NVARCHAR(40) NOT NULL,
        InvestorType INT NOT NULL, -- 1 = Individual, 2 = Institution
        PriorityNo INT NOT NULL CONSTRAINT DF_MI_RiskQ_Priority DEFAULT 1,
        QuestionIdText NVARCHAR(500) NOT NULL,
        QuestionEnText NVARCHAR(500) NULL,
        Description NVARCHAR(500) NULL,
        IsEnabled BIT NOT NULL CONSTRAINT DF_MI_RiskQ_Enabled DEFAULT 1,
        Remarks NVARCHAR(500) NULL,
        ApprovalStatus INT NOT NULL CONSTRAINT DF_MI_RiskQ_Status DEFAULT 0,
        CurrentStepOrder INT NOT NULL CONSTRAINT DF_MI_RiskQ_Step DEFAULT 0,
        TotalSteps INT NOT NULL CONSTRAINT DF_MI_RiskQ_TotalSteps DEFAULT 0,
        ApprovalInstanceId UNIQUEIDENTIFIER NULL,
        SubmittedAt DATETIME2 NULL,
        SubmittedBy NVARCHAR(120) NULL,
        FinalizedAt DATETIME2 NULL,
        FinalizedBy NVARCHAR(120) NULL,
        StatusRemarks NVARCHAR(1000) NULL,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_MI_RiskQ_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy NVARCHAR(120) NULL,
        UpdatedAt DATETIME2 NULL,
        UpdatedBy NVARCHAR(120) NULL,
        IsDeleted BIT NOT NULL CONSTRAINT DF_MI_RiskQ_IsDeleted DEFAULT 0,
        DeletedAt DATETIME2 NULL,
        DeletedBy NVARCHAR(120) NULL
    );
END;

IF OBJECT_ID(N'dbo.MI_RiskQuestionnaireAnswers', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MI_RiskQuestionnaireAnswers (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_MI_RiskQuestionnaireAnswers PRIMARY KEY,
        QuestionnaireId UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_MI_RiskQAns_Q REFERENCES dbo.MI_RiskQuestionnaires(Id) ON DELETE NO ACTION,
        PrefixAnswer NVARCHAR(10) NOT NULL,
        AnswerIdText NVARCHAR(500) NOT NULL,
        AnswerEnText NVARCHAR(500) NULL,
        Score INT NOT NULL CONSTRAINT DF_MI_RiskQAns_Score DEFAULT 0,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_MI_RiskQAns_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy NVARCHAR(120) NULL
    );
    CREATE INDEX IX_MI_RiskQAns_Q ON dbo.MI_RiskQuestionnaireAnswers(QuestionnaireId);
END;

-- 8. MI_FundClientMasters (Direct Investor KYC Master) + 4 Child Tables
IF OBJECT_ID(N'dbo.MI_FundClientMasters', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MI_FundClientMasters (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_MI_FundClientMasters PRIMARY KEY,
        DocumentNumber NVARCHAR(40) NOT NULL,
        ClientCode NVARCHAR(50) NOT NULL,
        OldClientCode NVARCHAR(50) NULL,
        Name NVARCHAR(250) NOT NULL,
        InvestorType INT NOT NULL, -- 1 = Individual, 2 = Institution
        ClientCategoryCode NVARCHAR(40) NULL,
        InternalCategoryCode NVARCHAR(40) NULL,
        Sid NVARCHAR(60) NULL,
        Npwp NVARCHAR(40) NULL,
        NpwpRegistrationDate DATE NULL,
        CountryCode NVARCHAR(20) NOT NULL CONSTRAINT DF_MI_FCM_Country DEFAULT N'ID',
        NationalityCode NVARCHAR(20) NOT NULL CONSTRAINT DF_MI_FCM_Nat DEFAULT N'ID',
        ProvinceCode NVARCHAR(60) NULL,
        CityCode NVARCHAR(60) NULL,
        Email NVARCHAR(150) NULL,
        MobilePhone NVARCHAR(60) NULL,
        HomePhone NVARCHAR(60) NULL,
        OfficePhone NVARCHAR(60) NULL,
        Fax NVARCHAR(60) NULL,
        -- Individual KYC Fields
        FirstName NVARCHAR(100) NULL,
        MiddleName NVARCHAR(100) NULL,
        LastName NVARCHAR(100) NULL,
        BirthPlace NVARCHAR(100) NULL,
        BirthDate DATE NULL,
        GenderCode NVARCHAR(20) NULL,
        MaritalStatusCode NVARCHAR(30) NULL,
        ReligionCode NVARCHAR(30) NULL,
        EducationCode NVARCHAR(40) NULL,
        OccupationCode NVARCHAR(60) NULL,
        OtherOccupation NVARCHAR(150) NULL,
        IncomeRangeCode NVARCHAR(40) NULL,
        SourceOfFundCode NVARCHAR(40) NULL,
        InvestmentObjectiveCode NVARCHAR(40) NULL,
        IdentityTypeCode NVARCHAR(30) NULL,
        IdentityNumber NVARCHAR(60) NULL,
        IdentityExpiredDate DATE NULL,
        IdentityAddress NVARCHAR(500) NULL,
        DomicileAddress NVARCHAR(500) NULL,
        SpouseName NVARCHAR(150) NULL,
        MotherMaidenName NVARCHAR(150) NULL,
        -- Institution KYC Fields
        CompanyName NVARCHAR(250) NULL,
        CompanyTypeCode NVARCHAR(60) NULL,
        CharacteristicCode NVARCHAR(60) NULL,
        LineOfBusinessCode NVARCHAR(60) NULL,
        DomicileTypeCode NVARCHAR(40) NULL,
        NibNumber NVARCHAR(60) NULL,
        SiupNo NVARCHAR(80) NULL,
        SiupExpiredDate DATE NULL,
        SkdNo NVARCHAR(80) NULL,
        SkdExpiredDate DATE NULL,
        ArticlesOfAssocNo NVARCHAR(100) NULL,
        EstablishedDate DATE NULL,
        EstablishedPlace NVARCHAR(100) NULL,
        Asset1Year DECIMAL(22, 2) NULL,
        Profit1Year DECIMAL(22, 2) NULL,
        CompanyAddress NVARCHAR(500) NULL,
        -- Compliance, PEP, FATCA & Risk
        IsPep BIT NOT NULL CONSTRAINT DF_MI_FCM_IsPep DEFAULT 0,
        PepRelationCode NVARCHAR(40) NULL,
        PepName NVARCHAR(150) NULL,
        IsFaceToFace BIT NOT NULL CONSTRAINT DF_MI_FCM_F2F DEFAULT 1,
        ReferralCode NVARCHAR(60) NULL,
        FatcaStatusCode NVARCHAR(40) NULL,
        FatcaCrsCode NVARCHAR(40) NULL,
        TinNumber NVARCHAR(60) NULL,
        TinIssuanceCountry NVARCHAR(20) NULL,
        GiinNumber NVARCHAR(60) NULL,
        SubstantialUsOwnerName NVARCHAR(150) NULL,
        SubstantialUsOwnerAddress NVARCHAR(300) NULL,
        SubstantialUsOwnerTin NVARCHAR(60) NULL,
        TotalQuestionnaireScore INT NOT NULL CONSTRAINT DF_MI_FCM_QScore DEFAULT 0,
        InvestorRiskProfileCode NVARCHAR(40) NULL,
        AmlRiskScore DECIMAL(10, 2) NOT NULL CONSTRAINT DF_MI_FCM_AmlScore DEFAULT 0,
        KycRiskProfileCode NVARCHAR(40) NULL,
        HasAmlAlert BIT NOT NULL CONSTRAINT DF_MI_FCM_Alert DEFAULT 0,
        KycAmendmentDate DATE NULL,
        Remarks NVARCHAR(500) NULL,
        ApprovalStatus INT NOT NULL CONSTRAINT DF_MI_FCM_Status DEFAULT 0,
        CurrentStepOrder INT NOT NULL CONSTRAINT DF_MI_FCM_Step DEFAULT 0,
        TotalSteps INT NOT NULL CONSTRAINT DF_MI_FCM_TotalSteps DEFAULT 0,
        ApprovalInstanceId UNIQUEIDENTIFIER NULL,
        SubmittedAt DATETIME2 NULL,
        SubmittedBy NVARCHAR(120) NULL,
        FinalizedAt DATETIME2 NULL,
        FinalizedBy NVARCHAR(120) NULL,
        StatusRemarks NVARCHAR(1000) NULL,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_MI_FCM_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy NVARCHAR(120) NULL,
        UpdatedAt DATETIME2 NULL,
        UpdatedBy NVARCHAR(120) NULL,
        IsDeleted BIT NOT NULL CONSTRAINT DF_MI_FCM_IsDeleted DEFAULT 0,
        DeletedAt DATETIME2 NULL,
        DeletedBy NVARCHAR(120) NULL
    );
    CREATE UNIQUE INDEX UX_MI_FCM_ClientCode_Active ON dbo.MI_FundClientMasters(ClientCode) WHERE IsDeleted = 0 AND ApprovalStatus IN (0, 1, 2);
END;

IF OBJECT_ID(N'dbo.MI_FundClientAccounts', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MI_FundClientAccounts (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_MI_FundClientAccounts PRIMARY KEY,
        FundClientMasterId UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_MI_FCA_Master REFERENCES dbo.MI_FundClientMasters(Id) ON DELETE NO ACTION,
        AccountCode NVARCHAR(50) NOT NULL,
        IfuaCode NVARCHAR(60) NULL,
        AgentId UNIQUEIDENTIFIER NULL CONSTRAINT FK_MI_FCA_Agent REFERENCES dbo.MI_Agents(Id) ON DELETE NO ACTION,
        OpeningDateSinvest DATE NULL,
        BitIsSuspend BIT NOT NULL CONSTRAINT DF_MI_FCA_Suspend DEFAULT 0,
        CantSubscription BIT NOT NULL CONSTRAINT DF_MI_FCA_CantSubs DEFAULT 0,
        CantRedemption BIT NOT NULL CONSTRAINT DF_MI_FCA_CantRed DEFAULT 0,
        CantSwitching BIT NOT NULL CONSTRAINT DF_MI_FCA_CantSw DEFAULT 0,
        DormantDate DATE NULL,
        StatusApuppt NVARCHAR(40) NULL,
        Remarks NVARCHAR(300) NULL,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_MI_FCA_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy NVARCHAR(120) NULL
    );
    CREATE INDEX IX_MI_FCA_Master ON dbo.MI_FundClientAccounts(FundClientMasterId);
END;

IF OBJECT_ID(N'dbo.MI_FundClientBanks', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MI_FundClientBanks (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_MI_FundClientBanks PRIMARY KEY,
        FundClientMasterId UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_MI_FCB_Master REFERENCES dbo.MI_FundClientMasters(Id) ON DELETE NO ACTION,
        BankBranchId UNIQUEIDENTIFIER NULL CONSTRAINT FK_MI_FCB_Branch REFERENCES dbo.MI_BankBranches(Id) ON DELETE NO ACTION,
        BankBranchName NVARCHAR(150) NULL,
        CurrencyId UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_MI_FCB_Currency REFERENCES dbo.MI_Currencies(Id) ON DELETE NO ACTION,
        AccountNo NVARCHAR(60) NOT NULL,
        AccountName NVARCHAR(200) NOT NULL,
        AccountType NVARCHAR(40) NULL,
        BitIsDefault BIT NOT NULL CONSTRAINT DF_MI_FCB_Default DEFAULT 0,
        IsActive BIT NOT NULL CONSTRAINT DF_MI_FCB_Active DEFAULT 1,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_MI_FCB_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy NVARCHAR(120) NULL
    );
    CREATE INDEX IX_MI_FCB_Master ON dbo.MI_FundClientBanks(FundClientMasterId);
END;

IF OBJECT_ID(N'dbo.MI_FundClientParties', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MI_FundClientParties (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_MI_FundClientParties PRIMARY KEY,
        FundClientMasterId UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_MI_FCP_Master REFERENCES dbo.MI_FundClientMasters(Id) ON DELETE NO ACTION,
        PartyRole NVARCHAR(40) NOT NULL, -- Shareholder, BOD, AuthorizedOfficer, BeneficialOwner, Heir
        FullName NVARCHAR(200) NOT NULL,
        JobPosition NVARCHAR(120) NULL,
        IdentityTypeCode NVARCHAR(30) NULL,
        IdentityNumber NVARCHAR(60) NULL,
        IdentityExpiredDate DATE NULL,
        NpwpNo NVARCHAR(40) NULL,
        NationalityCode NVARCHAR(20) NULL,
        OwnershipPercent DECIMAL(8, 4) NULL,
        RelationshipCode NVARCHAR(40) NULL,
        Email NVARCHAR(150) NULL,
        Phone NVARCHAR(60) NULL,
        Address NVARCHAR(300) NULL,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_MI_FCP_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy NVARCHAR(120) NULL
    );
    CREATE INDEX IX_MI_FCP_Master ON dbo.MI_FundClientParties(FundClientMasterId);
END;

IF OBJECT_ID(N'dbo.MI_FundClientRiskAnswers', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MI_FundClientRiskAnswers (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_MI_FundClientRiskAnswers PRIMARY KEY,
        FundClientMasterId UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_MI_FCRA_Master REFERENCES dbo.MI_FundClientMasters(Id) ON DELETE NO ACTION,
        QuestionnaireId UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_MI_FCRA_Q REFERENCES dbo.MI_RiskQuestionnaires(Id) ON DELETE NO ACTION,
        AnswerId UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_MI_FCRA_A REFERENCES dbo.MI_RiskQuestionnaireAnswers(Id) ON DELETE NO ACTION,
        ScoreSnapshot INT NOT NULL CONSTRAINT DF_MI_FCRA_Score DEFAULT 0,
        AnsweredAt DATETIME2 NOT NULL CONSTRAINT DF_MI_FCRA_AnsweredAt DEFAULT SYSUTCDATETIME(),
        AnsweredBy NVARCHAR(120) NULL
    );
    CREATE UNIQUE INDEX UX_MI_FCRA_Master_Q ON dbo.MI_FundClientRiskAnswers(FundClientMasterId, QuestionnaireId);
END;

-- 9. MI_FundClientAperds (APERD / Distributor Investor KYC) + 2 Child Tables
IF OBJECT_ID(N'dbo.MI_FundClientAperds', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MI_FundClientAperds (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_MI_FundClientAperds PRIMARY KEY,
        DocumentNumber NVARCHAR(40) NOT NULL,
        ClientCode NVARCHAR(50) NOT NULL,
        Name NVARCHAR(250) NOT NULL,
        InvestorType INT NOT NULL, -- 1 = Individual, 2 = Institution
        AgentId UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_MI_FCAP_Agent REFERENCES dbo.MI_Agents(Id) ON DELETE NO ACTION,
        SaCode NVARCHAR(60) NULL,
        Sid NVARCHAR(60) NULL,
        IfuaCode NVARCHAR(60) NULL,
        Npwp NVARCHAR(40) NULL,
        IdentityNumber NVARCHAR(60) NULL,
        Email NVARCHAR(150) NULL,
        MobilePhone NVARCHAR(60) NULL,
        NationalityCode NVARCHAR(20) NOT NULL CONSTRAINT DF_MI_FCAP_Nat DEFAULT N'ID',
        ProvinceCode NVARCHAR(60) NULL,
        CityCode NVARCHAR(60) NULL,
        Address NVARCHAR(500) NULL,
        OccupationCode NVARCHAR(60) NULL,
        CompanyName NVARCHAR(250) NULL,
        InvestorRiskProfileCode NVARCHAR(40) NULL,
        KycRiskProfileCode NVARCHAR(40) NULL,
        IsPep BIT NOT NULL CONSTRAINT DF_MI_FCAP_Pep DEFAULT 0,
        FatcaStatusCode NVARCHAR(40) NULL,
        TinNumber NVARCHAR(60) NULL,
        BitIsSuspend BIT NOT NULL CONSTRAINT DF_MI_FCAP_Suspend DEFAULT 0,
        CantSubscription BIT NOT NULL CONSTRAINT DF_MI_FCAP_CantSubs DEFAULT 0,
        CantRedemption BIT NOT NULL CONSTRAINT DF_MI_FCAP_CantRed DEFAULT 0,
        CantSwitching BIT NOT NULL CONSTRAINT DF_MI_FCAP_CantSw DEFAULT 0,
        HasAmlAlert BIT NOT NULL CONSTRAINT DF_MI_FCAP_Alert DEFAULT 0,
        Remarks NVARCHAR(500) NULL,
        ApprovalStatus INT NOT NULL CONSTRAINT DF_MI_FCAP_Status DEFAULT 0,
        CurrentStepOrder INT NOT NULL CONSTRAINT DF_MI_FCAP_Step DEFAULT 0,
        TotalSteps INT NOT NULL CONSTRAINT DF_MI_FCAP_TotalSteps DEFAULT 0,
        ApprovalInstanceId UNIQUEIDENTIFIER NULL,
        SubmittedAt DATETIME2 NULL,
        SubmittedBy NVARCHAR(120) NULL,
        FinalizedAt DATETIME2 NULL,
        FinalizedBy NVARCHAR(120) NULL,
        StatusRemarks NVARCHAR(1000) NULL,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_MI_FCAP_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy NVARCHAR(120) NULL,
        UpdatedAt DATETIME2 NULL,
        UpdatedBy NVARCHAR(120) NULL,
        IsDeleted BIT NOT NULL CONSTRAINT DF_MI_FCAP_IsDeleted DEFAULT 0,
        DeletedAt DATETIME2 NULL,
        DeletedBy NVARCHAR(120) NULL
    );
    CREATE UNIQUE INDEX UX_MI_FCAP_ClientCode_Active ON dbo.MI_FundClientAperds(ClientCode) WHERE IsDeleted = 0 AND ApprovalStatus IN (0, 1, 2);
END;

IF OBJECT_ID(N'dbo.MI_FundClientAperdOfficers', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MI_FundClientAperdOfficers (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_MI_FundClientAperdOfficers PRIMARY KEY,
        FundClientAperdId UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_MI_FCAPO_Aperd REFERENCES dbo.MI_FundClientAperds(Id) ON DELETE NO ACTION,
        FullName NVARCHAR(200) NOT NULL,
        JobPosition NVARCHAR(120) NULL,
        IdentityNumber NVARCHAR(60) NULL,
        Email NVARCHAR(150) NULL,
        Phone NVARCHAR(60) NULL,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_MI_FCAPO_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy NVARCHAR(120) NULL
    );
END;

IF OBJECT_ID(N'dbo.MI_FundClientAperdBanks', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MI_FundClientAperdBanks (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_MI_FundClientAperdBanks PRIMARY KEY,
        FundClientAperdId UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_MI_FCAPB_Aperd REFERENCES dbo.MI_FundClientAperds(Id) ON DELETE NO ACTION,
        BankBranchId UNIQUEIDENTIFIER NULL CONSTRAINT FK_MI_FCAPB_Branch REFERENCES dbo.MI_BankBranches(Id) ON DELETE NO ACTION,
        BankBranchName NVARCHAR(150) NULL,
        CurrencyId UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_MI_FCAPB_Currency REFERENCES dbo.MI_Currencies(Id) ON DELETE NO ACTION,
        AccountNo NVARCHAR(60) NOT NULL,
        AccountName NVARCHAR(200) NOT NULL,
        BitIsDefault BIT NOT NULL CONSTRAINT DF_MI_FCAPB_Default DEFAULT 0,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_MI_FCAPB_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy NVARCHAR(120) NULL
    );
END;

-- 10. MI_FundClientDocuments (KYC Document Repository)
IF OBJECT_ID(N'dbo.MI_FundClientDocuments', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MI_FundClientDocuments (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_MI_FundClientDocuments PRIMARY KEY,
        DocumentNumber NVARCHAR(40) NOT NULL,
        FundClientMasterId UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_MI_FCD_Master REFERENCES dbo.MI_FundClientMasters(Id) ON DELETE NO ACTION,
        DocumentTypeCode NVARCHAR(40) NOT NULL,
        DocumentTitle NVARCHAR(200) NOT NULL,
        FileName NVARCHAR(260) NULL,
        StoragePath NVARCHAR(500) NULL,
        ContentType NVARCHAR(120) NULL,
        FileSizeBytes BIGINT NOT NULL CONSTRAINT DF_MI_FCD_Size DEFAULT 0,
        ExpiredDate DATE NULL,
        Remarks NVARCHAR(500) NULL,
        ApprovalStatus INT NOT NULL CONSTRAINT DF_MI_FCD_Status DEFAULT 0,
        CurrentStepOrder INT NOT NULL CONSTRAINT DF_MI_FCD_Step DEFAULT 0,
        TotalSteps INT NOT NULL CONSTRAINT DF_MI_FCD_TotalSteps DEFAULT 0,
        ApprovalInstanceId UNIQUEIDENTIFIER NULL,
        SubmittedAt DATETIME2 NULL,
        SubmittedBy NVARCHAR(120) NULL,
        FinalizedAt DATETIME2 NULL,
        FinalizedBy NVARCHAR(120) NULL,
        StatusRemarks NVARCHAR(1000) NULL,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_MI_FCD_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy NVARCHAR(120) NULL,
        UpdatedAt DATETIME2 NULL,
        UpdatedBy NVARCHAR(120) NULL,
        IsDeleted BIT NOT NULL CONSTRAINT DF_MI_FCD_IsDeleted DEFAULT 0,
        DeletedAt DATETIME2 NULL,
        DeletedBy NVARCHAR(120) NULL
    );
END;

-- 11. MI_BlackListNames (AML / APU-PPT Watchlist)
IF OBJECT_ID(N'dbo.MI_BlackListNames', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MI_BlackListNames (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_MI_BlackListNames PRIMARY KEY,
        DocumentNumber NVARCHAR(40) NOT NULL,
        RefDocNo NVARCHAR(100) NULL,
        WatchlistTypeCode NVARCHAR(40) NOT NULL, -- PPATK, DTTOT, OFAC, KPK, DOWJONES, SIPENDAR, JUDI_ONLINE, PEP
        Name NVARCHAR(250) NOT NULL,
        NameAlias NVARCHAR(300) NULL,
        IdentityTypeCode NVARCHAR(30) NULL,
        IdentityNumber NVARCHAR(80) NULL,
        PassportNumber NVARCHAR(80) NULL,
        NpwpNo NVARCHAR(40) NULL,
        BirthPlace NVARCHAR(100) NULL,
        BirthDate DATE NULL,
        NationalityCode NVARCHAR(30) NULL,
        GenderCode NVARCHAR(20) NULL,
        Occupation NVARCHAR(150) NULL,
        Address NVARCHAR(500) NULL,
        BankName NVARCHAR(120) NULL,
        BankAccountNo NVARCHAR(80) NULL,
        SourceData NVARCHAR(150) NULL,
        ListedDate DATE NULL,
        ExpiredDate DATE NULL,
        Description NVARCHAR(1000) NULL,
        ApprovalStatus INT NOT NULL CONSTRAINT DF_MI_BLK_Status DEFAULT 0,
        CurrentStepOrder INT NOT NULL CONSTRAINT DF_MI_BLK_Step DEFAULT 0,
        TotalSteps INT NOT NULL CONSTRAINT DF_MI_BLK_TotalSteps DEFAULT 0,
        ApprovalInstanceId UNIQUEIDENTIFIER NULL,
        SubmittedAt DATETIME2 NULL,
        SubmittedBy NVARCHAR(120) NULL,
        FinalizedAt DATETIME2 NULL,
        FinalizedBy NVARCHAR(120) NULL,
        StatusRemarks NVARCHAR(1000) NULL,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_MI_BLK_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy NVARCHAR(120) NULL,
        UpdatedAt DATETIME2 NULL,
        UpdatedBy NVARCHAR(120) NULL,
        IsDeleted BIT NOT NULL CONSTRAINT DF_MI_BLK_IsDeleted DEFAULT 0,
        DeletedAt DATETIME2 NULL,
        DeletedBy NVARCHAR(120) NULL
    );
    CREATE INDEX IX_MI_BLK_Type_Name ON dbo.MI_BlackListNames(WatchlistTypeCode, Name) WHERE IsDeleted = 0;
END;

-- 12. MI_HighRiskValues (AML / CDD High-Risk Parameter Weights)
IF OBJECT_ID(N'dbo.MI_HighRiskValues', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MI_HighRiskValues (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_MI_HighRiskValues PRIMARY KEY,
        DocumentNumber NVARCHAR(40) NOT NULL,
        ParameterCategory NVARCHAR(60) NOT NULL, -- Occupation, HRBusiness, SDICountry, Province, FundType, CompanyType, CompanyCharacteristic
        Code NVARCHAR(60) NOT NULL,
        Label NVARCHAR(200) NOT NULL,
        IsHighRisk BIT NOT NULL CONSTRAINT DF_MI_HRV_HighRisk DEFAULT 0,
        KycScore DECIMAL(10, 2) NOT NULL CONSTRAINT DF_MI_HRV_Score DEFAULT 1,
        RiskCddLevel NVARCHAR(30) NOT NULL CONSTRAINT DF_MI_HRV_Cdd DEFAULT N'STANDARD', -- SIMPLIFIED, STANDARD, ENHANCED
        Remarks NVARCHAR(500) NULL,
        ApprovalStatus INT NOT NULL CONSTRAINT DF_MI_HRV_Status DEFAULT 0,
        CurrentStepOrder INT NOT NULL CONSTRAINT DF_MI_HRV_Step DEFAULT 0,
        TotalSteps INT NOT NULL CONSTRAINT DF_MI_HRV_TotalSteps DEFAULT 0,
        ApprovalInstanceId UNIQUEIDENTIFIER NULL,
        SubmittedAt DATETIME2 NULL,
        SubmittedBy NVARCHAR(120) NULL,
        FinalizedAt DATETIME2 NULL,
        FinalizedBy NVARCHAR(120) NULL,
        StatusRemarks NVARCHAR(1000) NULL,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_MI_HRV_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy NVARCHAR(120) NULL,
        UpdatedAt DATETIME2 NULL,
        UpdatedBy NVARCHAR(120) NULL,
        IsDeleted BIT NOT NULL CONSTRAINT DF_MI_HRV_IsDeleted DEFAULT 0,
        DeletedAt DATETIME2 NULL,
        DeletedBy NVARCHAR(120) NULL
    );
    CREATE UNIQUE INDEX UX_MI_HRV_Cat_Code_Active ON dbo.MI_HighRiskValues(ParameterCategory, Code) WHERE IsDeleted = 0 AND ApprovalStatus IN (0, 1, 2);
END;

-- 13. MI_HighRiskAlertPics (Compliance PIC Assignment per Fund)
IF OBJECT_ID(N'dbo.MI_HighRiskAlertPics', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MI_HighRiskAlertPics (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_MI_HighRiskAlertPics PRIMARY KEY,
        DocumentNumber NVARCHAR(40) NOT NULL,
        FundId UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_MI_HRAP_Fund REFERENCES dbo.MI_Funds(Id) ON DELETE NO ACTION,
        UserId UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_MI_HRAP_User REFERENCES dbo.AppUsers(Id) ON DELETE NO ACTION,
        AlertCategory NVARCHAR(60) NOT NULL CONSTRAINT DF_MI_HRAP_Cat DEFAULT N'AML_HIGH_RISK',
        Remarks NVARCHAR(500) NULL,
        ApprovalStatus INT NOT NULL CONSTRAINT DF_MI_HRAP_Status DEFAULT 0,
        CurrentStepOrder INT NOT NULL CONSTRAINT DF_MI_HRAP_Step DEFAULT 0,
        TotalSteps INT NOT NULL CONSTRAINT DF_MI_HRAP_TotalSteps DEFAULT 0,
        ApprovalInstanceId UNIQUEIDENTIFIER NULL,
        SubmittedAt DATETIME2 NULL,
        SubmittedBy NVARCHAR(120) NULL,
        FinalizedAt DATETIME2 NULL,
        FinalizedBy NVARCHAR(120) NULL,
        StatusRemarks NVARCHAR(1000) NULL,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_MI_HRAP_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy NVARCHAR(120) NULL,
        UpdatedAt DATETIME2 NULL,
        UpdatedBy NVARCHAR(120) NULL,
        IsDeleted BIT NOT NULL CONSTRAINT DF_MI_HRAP_IsDeleted DEFAULT 0,
        DeletedAt DATETIME2 NULL,
        DeletedBy NVARCHAR(120) NULL
    );
    CREATE UNIQUE INDEX UX_MI_HRAP_Fund_User_Active ON dbo.MI_HighRiskAlertPics(FundId, UserId, AlertCategory) WHERE IsDeleted = 0 AND ApprovalStatus IN (0, 1, 2);
END;

-- 14. MI_AmlScreeningLogs (Audit Log of Fuzzy Screening & AML Risk Rating Runs)
IF OBJECT_ID(N'dbo.MI_AmlScreeningLogs', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MI_AmlScreeningLogs (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_MI_AmlScreeningLogs PRIMARY KEY,
        BatchCode NVARCHAR(50) NOT NULL,
        TargetScope NVARCHAR(20) NOT NULL, -- ALL, DIRECT, APERD
        FundClientMasterId UNIQUEIDENTIFIER NULL CONSTRAINT FK_MI_ASL_Direct REFERENCES dbo.MI_FundClientMasters(Id) ON DELETE NO ACTION,
        FundClientAperdId UNIQUEIDENTIFIER NULL CONSTRAINT FK_MI_ASL_Aperd REFERENCES dbo.MI_FundClientAperds(Id) ON DELETE NO ACTION,
        ClientCode NVARCHAR(50) NOT NULL,
        ClientName NVARCHAR(250) NOT NULL,
        MatchedWatchlistId UNIQUEIDENTIFIER NULL CONSTRAINT FK_MI_ASL_BL REFERENCES dbo.MI_BlackListNames(Id) ON DELETE NO ACTION,
        MatchedWatchlistName NVARCHAR(250) NULL,
        MatchedWatchlistType NVARCHAR(40) NULL,
        SimilarityPercent DECIMAL(6, 2) NOT NULL CONSTRAINT DF_MI_ASL_Sim DEFAULT 0,
        ThresholdUsed DECIMAL(6, 2) NOT NULL CONSTRAINT DF_MI_ASL_Thr DEFAULT 70,
        HighRiskReasons NVARCHAR(1000) NULL,
        CalculatedAmlScore DECIMAL(10, 2) NOT NULL CONSTRAINT DF_MI_ASL_Score DEFAULT 0,
        CalculatedRiskLevel NVARCHAR(40) NULL,
        ScreenedAt DATETIME2 NOT NULL CONSTRAINT DF_MI_ASL_At DEFAULT SYSUTCDATETIME(),
        ScreenedBy NVARCHAR(120) NULL
    );
    CREATE INDEX IX_MI_ASL_Batch ON dbo.MI_AmlScreeningLogs(BatchCode, ScreenedAt DESC);
END;
