-- =============================================================================
-- HRIS Phase 4 Wave 4.1: Secure File Storage, Reimbursement & Loans (SQL Server)
-- =============================================================================

-- 1. HrisStoredFiles
IF OBJECT_ID(N'dbo.HrisStoredFiles', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.HrisStoredFiles (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_HrisStoredFiles PRIMARY KEY,
        ClientCode NVARCHAR(60) NOT NULL,
        EntityType NVARCHAR(60) NOT NULL,
        OwnerEmployeeId UNIQUEIDENTIFIER NULL,
        OriginalFileName NVARCHAR(260) NOT NULL,
        ContentType NVARCHAR(120) NOT NULL,
        FileSizeBytes BIGINT NOT NULL,
        Sha256Hash NVARCHAR(128) NOT NULL,
        StorageProvider NVARCHAR(40) NOT NULL CONSTRAINT DF_HrisFiles_Prov DEFAULT N'LocalDisk',
        StorageKey NVARCHAR(500) NOT NULL,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_HrisFiles_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy NVARCHAR(120) NULL,
        UpdatedAt DATETIME2 NULL,
        UpdatedBy NVARCHAR(120) NULL,
        IsDeleted BIT NOT NULL CONSTRAINT DF_HrisFiles_Deleted DEFAULT 0,
        DeletedAt DATETIME2 NULL,
        DeletedBy NVARCHAR(120) NULL
    );
    CREATE INDEX IX_HrisStoredFiles_Owner ON dbo.HrisStoredFiles(OwnerEmployeeId, EntityType);
END;

-- 2. HrisReimbursementTypes
IF OBJECT_ID(N'dbo.HrisReimbursementTypes', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.HrisReimbursementTypes (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_HrisReimbursementTypes PRIMARY KEY,
        Code NVARCHAR(60) NOT NULL,
        Name NVARCHAR(150) NOT NULL,
        LimitPeriod NVARCHAR(30) NOT NULL CONSTRAINT DF_HrisRmbType_Period DEFAULT N'Annual',
        DefaultLimitAmount DECIMAL(18, 2) NOT NULL CONSTRAINT DF_HrisRmbType_Limit DEFAULT 0,
        RequiresReceipt BIT NOT NULL CONSTRAINT DF_HrisRmbType_Receipt DEFAULT 1,
        MaxBackdateDays INT NOT NULL CONSTRAINT DF_HrisRmbType_Backdate DEFAULT 30,
        DisbursementMode NVARCHAR(30) NOT NULL CONSTRAINT DF_HrisRmbType_Disb DEFAULT N'ViaPayroll',
        SalaryComponentId UNIQUEIDENTIFIER NULL,
        IsTaxablePph21 BIT NOT NULL CONSTRAINT DF_HrisRmbType_Tax DEFAULT 0,
        IsActive BIT NOT NULL CONSTRAINT DF_HrisRmbType_Active DEFAULT 1,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_HrisRmbType_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy NVARCHAR(120) NULL,
        UpdatedAt DATETIME2 NULL,
        UpdatedBy NVARCHAR(120) NULL,
        IsDeleted BIT NOT NULL CONSTRAINT DF_HrisRmbType_Deleted DEFAULT 0,
        DeletedAt DATETIME2 NULL,
        DeletedBy NVARCHAR(120) NULL
    );
    CREATE UNIQUE INDEX IX_HrisReimbursementTypes_Code ON dbo.HrisReimbursementTypes(Code) WHERE IsDeleted = 0;
END;

-- 3. HrisReimbursementPolicies
IF OBJECT_ID(N'dbo.HrisReimbursementPolicies', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.HrisReimbursementPolicies (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_HrisReimbursementPolicies PRIMARY KEY,
        ReimbursementTypeId UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_HrisRmbPol_Type REFERENCES dbo.HrisReimbursementTypes(Id) ON DELETE CASCADE,
        JobGradeId UNIQUEIDENTIFIER NULL,
        EmploymentType NVARCHAR(40) NULL,
        LimitAmount DECIMAL(18, 2) NOT NULL,
        MinTenureMonths INT NOT NULL CONSTRAINT DF_HrisRmbPol_Tenure DEFAULT 0,
        IsActive BIT NOT NULL CONSTRAINT DF_HrisRmbPol_Active DEFAULT 1,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_HrisRmbPol_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy NVARCHAR(120) NULL,
        UpdatedAt DATETIME2 NULL,
        UpdatedBy NVARCHAR(120) NULL,
        IsDeleted BIT NOT NULL CONSTRAINT DF_HrisRmbPol_Deleted DEFAULT 0,
        DeletedAt DATETIME2 NULL,
        DeletedBy NVARCHAR(120) NULL
    );
    CREATE INDEX IX_HrisRmbPol_Type ON dbo.HrisReimbursementPolicies(ReimbursementTypeId);
END;

-- 4. HrisReimbursementClaims (ApprovableEntity)
IF OBJECT_ID(N'dbo.HrisReimbursementClaims', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.HrisReimbursementClaims (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_HrisReimbursementClaims PRIMARY KEY,
        DocumentNumber NVARCHAR(80) NOT NULL,
        EmployeeId UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_HrisRmbClm_Emp REFERENCES dbo.HrisEmployees(Id) ON DELETE CASCADE,
        ReimbursementTypeId UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_HrisRmbClm_Type REFERENCES dbo.HrisReimbursementTypes(Id) ON DELETE NO ACTION,
        ClaimDate DATE NOT NULL,
        TotalClaimedAmount DECIMAL(18, 2) NOT NULL,
        TotalApprovedAmount DECIMAL(18, 2) NOT NULL CONSTRAINT DF_HrisRmbClm_ApprAmt DEFAULT 0,
        DisbursementMode NVARCHAR(30) NOT NULL,
        PaymentStatus NVARCHAR(30) NOT NULL CONSTRAINT DF_HrisRmbClm_PayStatus DEFAULT N'Unpaid',
        PayrollRunId UNIQUEIDENTIFIER NULL,
        PaidAtUtc DATETIME2 NULL,
        PaidReference NVARCHAR(150) NULL,
        Notes NVARCHAR(500) NULL,
        ApprovalStatus INT NOT NULL CONSTRAINT DF_HrisRmbClm_ApprStatus DEFAULT 0,
        CurrentStepOrder INT NOT NULL CONSTRAINT DF_HrisRmbClm_Step DEFAULT 0,
        TotalSteps INT NOT NULL CONSTRAINT DF_HrisRmbClm_TotalSteps DEFAULT 0,
        ApprovalInstanceId UNIQUEIDENTIFIER NULL,
        SubmittedAt DATETIME2 NULL,
        SubmittedBy NVARCHAR(150) NULL,
        FinalizedAt DATETIME2 NULL,
        FinalizedBy NVARCHAR(150) NULL,
        StatusRemarks NVARCHAR(1000) NULL,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_HrisRmbClm_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy NVARCHAR(120) NULL,
        UpdatedAt DATETIME2 NULL,
        UpdatedBy NVARCHAR(120) NULL,
        IsDeleted BIT NOT NULL CONSTRAINT DF_HrisRmbClm_Deleted DEFAULT 0,
        DeletedAt DATETIME2 NULL,
        DeletedBy NVARCHAR(120) NULL
    );
    CREATE UNIQUE INDEX IX_HrisRmbClm_DocNo ON dbo.HrisReimbursementClaims(DocumentNumber);
    CREATE INDEX IX_HrisRmbClm_Emp_Date ON dbo.HrisReimbursementClaims(EmployeeId, ClaimDate DESC);
END;

-- 5. HrisReimbursementClaimItems
IF OBJECT_ID(N'dbo.HrisReimbursementClaimItems', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.HrisReimbursementClaimItems (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_HrisReimbursementClaimItems PRIMARY KEY,
        ClaimId UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_HrisRmbItm_Claim REFERENCES dbo.HrisReimbursementClaims(Id) ON DELETE CASCADE,
        TransactionDate DATE NOT NULL,
        MerchantName NVARCHAR(180) NOT NULL,
        ReceiptNumber NVARCHAR(120) NULL,
        Description NVARCHAR(400) NOT NULL,
        ClaimedAmount DECIMAL(18, 2) NOT NULL,
        ApprovedAmount DECIMAL(18, 2) NOT NULL CONSTRAINT DF_HrisRmbItm_Appr DEFAULT 0,
        ReceiptFileId UNIQUEIDENTIFIER NULL,
        ReviewerRemarks NVARCHAR(400) NULL
    );
    CREATE INDEX IX_HrisRmbItm_Claim ON dbo.HrisReimbursementClaimItems(ClaimId);
END;

-- 6. HrisLoanPolicies
IF OBJECT_ID(N'dbo.HrisLoanPolicies', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.HrisLoanPolicies (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_HrisLoanPolicies PRIMARY KEY,
        Code NVARCHAR(60) NOT NULL,
        Name NVARCHAR(150) NOT NULL,
        MaxLoanAmount DECIMAL(18, 2) NOT NULL,
        MaxLoanMultiplierOfBasic DECIMAL(8, 2) NOT NULL CONSTRAINT DF_HrisLoanPol_Mult DEFAULT 3,
        MaxTenorMonths INT NOT NULL CONSTRAINT DF_HrisLoanPol_Tenor DEFAULT 12,
        MinTenureMonths INT NOT NULL CONSTRAINT DF_HrisLoanPol_MinTen DEFAULT 0,
        AllowedEmploymentTypes NVARCHAR(120) NOT NULL CONSTRAINT DF_HrisLoanPol_Types DEFAULT N'PKWTT,PKWT',
        InterestType NVARCHAR(30) NOT NULL CONSTRAINT DF_HrisLoanPol_IntType DEFAULT N'ZeroInterest',
        AnnualInterestRatePercent DECIMAL(8, 4) NOT NULL CONSTRAINT DF_HrisLoanPol_Rate DEFAULT 0,
        MaxDsrPercent DECIMAL(6, 2) NOT NULL CONSTRAINT DF_HrisLoanPol_Dsr DEFAULT 30,
        DeductionComponentId UNIQUEIDENTIFIER NULL,
        IsActive BIT NOT NULL CONSTRAINT DF_HrisLoanPol_Active DEFAULT 1,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_HrisLoanPol_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy NVARCHAR(120) NULL,
        UpdatedAt DATETIME2 NULL,
        UpdatedBy NVARCHAR(120) NULL,
        IsDeleted BIT NOT NULL CONSTRAINT DF_HrisLoanPol_Deleted DEFAULT 0,
        DeletedAt DATETIME2 NULL,
        DeletedBy NVARCHAR(120) NULL
    );
    CREATE UNIQUE INDEX IX_HrisLoanPolicies_Code ON dbo.HrisLoanPolicies(Code) WHERE IsDeleted = 0;
END;

-- 7. HrisEmployeeLoans (ApprovableEntity)
IF OBJECT_ID(N'dbo.HrisEmployeeLoans', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.HrisEmployeeLoans (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_HrisEmployeeLoans PRIMARY KEY,
        DocumentNumber NVARCHAR(80) NOT NULL,
        EmployeeId UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_HrisLoan_Emp REFERENCES dbo.HrisEmployees(Id) ON DELETE CASCADE,
        LoanPolicyId UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_HrisLoan_Pol REFERENCES dbo.HrisLoanPolicies(Id) ON DELETE NO ACTION,
        PrincipalAmount DECIMAL(18, 2) NOT NULL,
        InterestType NVARCHAR(30) NOT NULL,
        AnnualInterestRatePercent DECIMAL(8, 4) NOT NULL CONSTRAINT DF_HrisLoan_Rate DEFAULT 0,
        TenorMonths INT NOT NULL,
        TotalInterestAmount DECIMAL(18, 2) NOT NULL,
        TotalRepayableAmount DECIMAL(18, 2) NOT NULL,
        MonthlyInstallmentAmount DECIMAL(18, 2) NOT NULL,
        StartDeductionYearMonth NVARCHAR(7) NOT NULL,
        Reason NVARCHAR(500) NOT NULL,
        LoanStatus NVARCHAR(30) NOT NULL CONSTRAINT DF_HrisLoan_Status DEFAULT N'Draft',
        DisbursedAtUtc DATETIME2 NULL,
        DisbursedBy NVARCHAR(120) NULL,
        RemainingBalance DECIMAL(18, 2) NOT NULL,
        RecurringAdjustmentId UNIQUEIDENTIFIER NULL,
        ApprovalStatus INT NOT NULL CONSTRAINT DF_HrisLoan_ApprStatus DEFAULT 0,
        CurrentStepOrder INT NOT NULL CONSTRAINT DF_HrisLoan_Step DEFAULT 0,
        TotalSteps INT NOT NULL CONSTRAINT DF_HrisLoan_TotalSteps DEFAULT 0,
        ApprovalInstanceId UNIQUEIDENTIFIER NULL,
        SubmittedAt DATETIME2 NULL,
        SubmittedBy NVARCHAR(150) NULL,
        FinalizedAt DATETIME2 NULL,
        FinalizedBy NVARCHAR(150) NULL,
        StatusRemarks NVARCHAR(1000) NULL,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_HrisLoan_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy NVARCHAR(120) NULL,
        UpdatedAt DATETIME2 NULL,
        UpdatedBy NVARCHAR(120) NULL,
        IsDeleted BIT NOT NULL CONSTRAINT DF_HrisLoan_Deleted DEFAULT 0,
        DeletedAt DATETIME2 NULL,
        DeletedBy NVARCHAR(120) NULL
    );
    CREATE UNIQUE INDEX IX_HrisEmployeeLoans_DocNo ON dbo.HrisEmployeeLoans(DocumentNumber);
    CREATE INDEX IX_HrisEmployeeLoans_Emp ON dbo.HrisEmployeeLoans(EmployeeId, LoanStatus);
END;

-- 8. HrisLoanInstallments
IF OBJECT_ID(N'dbo.HrisLoanInstallments', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.HrisLoanInstallments (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_HrisLoanInstallments PRIMARY KEY,
        LoanId UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_HrisLoanInst_Loan REFERENCES dbo.HrisEmployeeLoans(Id) ON DELETE CASCADE,
        InstallmentNumber INT NOT NULL,
        DueYearMonth NVARCHAR(7) NOT NULL,
        PrincipalComponent DECIMAL(18, 2) NOT NULL,
        InterestComponent DECIMAL(18, 2) NOT NULL,
        TotalAmount DECIMAL(18, 2) NOT NULL,
        BalanceAfter DECIMAL(18, 2) NOT NULL,
        Status NVARCHAR(30) NOT NULL CONSTRAINT DF_HrisLoanInst_Status DEFAULT N'Scheduled',
        PaidInPayrollRunId UNIQUEIDENTIFIER NULL,
        PaidAtUtc DATETIME2 NULL,
        Notes NVARCHAR(300) NULL
    );
    CREATE UNIQUE INDEX IX_HrisLoanInst_Loan_No ON dbo.HrisLoanInstallments(LoanId, InstallmentNumber);
END;
