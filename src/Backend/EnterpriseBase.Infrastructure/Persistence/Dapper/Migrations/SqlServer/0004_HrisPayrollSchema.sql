-- =============================================================================
-- HRIS Phase 3 Flexible Payroll & Indonesia Statutory Compliance (SQL Server)
-- =============================================================================

-- 1. HrisSalaryComponents
IF OBJECT_ID(N'dbo.HrisSalaryComponents', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.HrisSalaryComponents (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_HrisSalaryComponents PRIMARY KEY,
        Code NVARCHAR(60) NOT NULL,
        Name NVARCHAR(150) NOT NULL,
        ComponentType NVARCHAR(40) NOT NULL,
        CalculationType NVARCHAR(40) NOT NULL,
        FormulaExpression NVARCHAR(1000) NULL,
        IsFixedWage BIT NOT NULL CONSTRAINT DF_HrisSalComp_Fixed DEFAULT 0,
        IsTaxablePph21 BIT NOT NULL CONSTRAINT DF_HrisSalComp_Tax DEFAULT 1,
        TaxIncomeCategory NVARCHAR(30) NOT NULL CONSTRAINT DF_HrisSalComp_TaxCat DEFAULT N'Regular',
        IsBpjsBase BIT NOT NULL CONSTRAINT DF_HrisSalComp_Bpjs DEFAULT 0,
        IsProrated BIT NOT NULL CONSTRAINT DF_HrisSalComp_Prorate DEFAULT 1,
        GlAccountDebit NVARCHAR(60) NULL,
        GlAccountCredit NVARCHAR(60) NULL,
        SortOrder INT NOT NULL CONSTRAINT DF_HrisSalComp_Sort DEFAULT 100,
        IsSystemComponent BIT NOT NULL CONSTRAINT DF_HrisSalComp_Sys DEFAULT 0,
        IsActive BIT NOT NULL CONSTRAINT DF_HrisSalComp_Active DEFAULT 1,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_HrisSalComp_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy NVARCHAR(120) NULL,
        UpdatedAt DATETIME2 NULL,
        UpdatedBy NVARCHAR(120) NULL,
        IsDeleted BIT NOT NULL CONSTRAINT DF_HrisSalComp_Deleted DEFAULT 0,
        DeletedAt DATETIME2 NULL,
        DeletedBy NVARCHAR(120) NULL
    );
    CREATE UNIQUE INDEX IX_HrisSalaryComponents_Code ON dbo.HrisSalaryComponents(Code) WHERE IsDeleted = 0;
END;

-- 2. HrisEmployeeCompensations (Effective-Dated SCD Type-2)
IF OBJECT_ID(N'dbo.HrisEmployeeCompensations', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.HrisEmployeeCompensations (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_HrisEmployeeCompensations PRIMARY KEY,
        EmployeeId UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_HrisEmpComp_Emp REFERENCES dbo.HrisEmployees(Id) ON DELETE CASCADE,
        EffectiveFrom DATE NOT NULL,
        EffectiveTo DATE NULL,
        ChangeReason NVARCHAR(60) NOT NULL CONSTRAINT DF_HrisEmpComp_Reason DEFAULT N'Initial',
        TaxCalculationMethod NVARCHAR(30) NOT NULL CONSTRAINT DF_HrisEmpComp_TaxMode DEFAULT N'Gross',
        IsNpwpRegistered BIT NOT NULL CONSTRAINT DF_HrisEmpComp_Npwp DEFAULT 1,
        JkkRiskGroup INT NOT NULL CONSTRAINT DF_HrisEmpComp_Jkk DEFAULT 1,
        ParticipatesBpjsKesehatan BIT NOT NULL CONSTRAINT DF_HrisEmpComp_Kes DEFAULT 1,
        ParticipatesBpjsJht BIT NOT NULL CONSTRAINT DF_HrisEmpComp_Jht DEFAULT 1,
        ParticipatesBpjsJp BIT NOT NULL CONSTRAINT DF_HrisEmpComp_Jp DEFAULT 1,
        Currency NVARCHAR(10) NOT NULL CONSTRAINT DF_HrisEmpComp_Curr DEFAULT N'IDR',
        Notes NVARCHAR(500) NULL,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_HrisEmpComp_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy NVARCHAR(120) NULL,
        UpdatedAt DATETIME2 NULL,
        UpdatedBy NVARCHAR(120) NULL,
        IsDeleted BIT NOT NULL CONSTRAINT DF_HrisEmpComp_Deleted DEFAULT 0,
        DeletedAt DATETIME2 NULL,
        DeletedBy NVARCHAR(120) NULL
    );
    CREATE INDEX IX_HrisEmpComp_Emp_Eff ON dbo.HrisEmployeeCompensations(EmployeeId, EffectiveFrom DESC);
END;

-- 3. HrisEmployeeCompensationLines
IF OBJECT_ID(N'dbo.HrisEmployeeCompensationLines', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.HrisEmployeeCompensationLines (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_HrisEmployeeCompensationLines PRIMARY KEY,
        CompensationId UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_HrisCompLine_Comp REFERENCES dbo.HrisEmployeeCompensations(Id) ON DELETE CASCADE,
        SalaryComponentId UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_HrisCompLine_SalComp REFERENCES dbo.HrisSalaryComponents(Id) ON DELETE NO ACTION,
        Amount DECIMAL(18, 2) NOT NULL CONSTRAINT DF_HrisCompLine_Amt DEFAULT 0,
        CustomFormulaOverride NVARCHAR(1000) NULL
    );
    CREATE UNIQUE INDEX IX_HrisCompLine_Comp_Sal ON dbo.HrisEmployeeCompensationLines(CompensationId, SalaryComponentId);
END;

-- 4. HrisEmployeeRecurringAdjustments
IF OBJECT_ID(N'dbo.HrisEmployeeRecurringAdjustments', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.HrisEmployeeRecurringAdjustments (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_HrisEmployeeRecurringAdjustments PRIMARY KEY,
        EmployeeId UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_HrisRecAdj_Emp REFERENCES dbo.HrisEmployees(Id) ON DELETE CASCADE,
        SalaryComponentId UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_HrisRecAdj_Comp REFERENCES dbo.HrisSalaryComponents(Id) ON DELETE NO ACTION,
        Amount DECIMAL(18, 2) NOT NULL,
        StartYearMonth NVARCHAR(7) NOT NULL,
        EndYearMonth NVARCHAR(7) NULL,
        RemainingInstallments INT NULL,
        Notes NVARCHAR(400) NULL,
        IsActive BIT NOT NULL CONSTRAINT DF_HrisRecAdj_Active DEFAULT 1,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_HrisRecAdj_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy NVARCHAR(120) NULL,
        UpdatedAt DATETIME2 NULL,
        UpdatedBy NVARCHAR(120) NULL,
        IsDeleted BIT NOT NULL CONSTRAINT DF_HrisRecAdj_Deleted DEFAULT 0,
        DeletedAt DATETIME2 NULL,
        DeletedBy NVARCHAR(120) NULL
    );
    CREATE INDEX IX_HrisRecAdj_Emp ON dbo.HrisEmployeeRecurringAdjustments(EmployeeId, StartYearMonth);
END;

-- 5. HrisStatutoryRuleVersions
IF OBJECT_ID(N'dbo.HrisStatutoryRuleVersions', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.HrisStatutoryRuleVersions (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_HrisStatutoryRuleVersions PRIMARY KEY,
        CountryCode NVARCHAR(10) NOT NULL CONSTRAINT DF_HrisStat_Country DEFAULT N'ID',
        RuleCategory NVARCHAR(40) NOT NULL,
        VersionCode NVARCHAR(80) NOT NULL,
        EffectiveFrom DATE NOT NULL,
        EffectiveTo DATE NULL,
        ConfigJson NVARCHAR(MAX) NOT NULL,
        Description NVARCHAR(500) NULL,
        IsActive BIT NOT NULL CONSTRAINT DF_HrisStat_Active DEFAULT 1,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_HrisStat_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy NVARCHAR(120) NULL,
        UpdatedAt DATETIME2 NULL,
        UpdatedBy NVARCHAR(120) NULL,
        IsDeleted BIT NOT NULL CONSTRAINT DF_HrisStat_Deleted DEFAULT 0,
        DeletedAt DATETIME2 NULL,
        DeletedBy NVARCHAR(120) NULL
    );
    CREATE UNIQUE INDEX IX_HrisStat_VerCode ON dbo.HrisStatutoryRuleVersions(VersionCode) WHERE IsDeleted = 0;
    CREATE INDEX IX_HrisStat_Cat_Eff ON dbo.HrisStatutoryRuleVersions(RuleCategory, EffectiveFrom DESC);
END;

-- 6. HrisPayrollPeriods
IF OBJECT_ID(N'dbo.HrisPayrollPeriods', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.HrisPayrollPeriods (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_HrisPayrollPeriods PRIMARY KEY,
        Code NVARCHAR(30) NOT NULL,
        Name NVARCHAR(120) NOT NULL,
        [Year] INT NOT NULL,
        [Month] INT NOT NULL,
        AttendanceStartDate DATE NOT NULL,
        AttendanceEndDate DATE NOT NULL,
        PayDate DATE NOT NULL,
        IsClosed BIT NOT NULL CONSTRAINT DF_HrisPayPer_Closed DEFAULT 0,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_HrisPayPer_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy NVARCHAR(120) NULL,
        UpdatedAt DATETIME2 NULL,
        UpdatedBy NVARCHAR(120) NULL,
        IsDeleted BIT NOT NULL CONSTRAINT DF_HrisPayPer_Deleted DEFAULT 0,
        DeletedAt DATETIME2 NULL,
        DeletedBy NVARCHAR(120) NULL
    );
    CREATE UNIQUE INDEX IX_HrisPayrollPeriods_Code ON dbo.HrisPayrollPeriods(Code) WHERE IsDeleted = 0;
END;

-- 7. HrisPayrollRuns (ApprovableEntity)
IF OBJECT_ID(N'dbo.HrisPayrollRuns', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.HrisPayrollRuns (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_HrisPayrollRuns PRIMARY KEY,
        DocumentNumber NVARCHAR(80) NOT NULL,
        PayrollPeriodId UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_HrisPayRun_Per REFERENCES dbo.HrisPayrollPeriods(Id) ON DELETE NO ACTION,
        LegalEntityId UNIQUEIDENTIFIER NULL,
        RunType NVARCHAR(30) NOT NULL CONSTRAINT DF_HrisPayRun_Type DEFAULT N'Monthly',
        RunStatus NVARCHAR(30) NOT NULL CONSTRAINT DF_HrisPayRun_Status DEFAULT N'Draft',
        EmployeeCount INT NOT NULL CONSTRAINT DF_HrisPayRun_EmpCnt DEFAULT 0,
        TotalGrossEarnings DECIMAL(18, 2) NOT NULL CONSTRAINT DF_HrisPayRun_Gross DEFAULT 0,
        TotalDeductions DECIMAL(18, 2) NOT NULL CONSTRAINT DF_HrisPayRun_Ded DEFAULT 0,
        TotalPph21 DECIMAL(18, 2) NOT NULL CONSTRAINT DF_HrisPayRun_Tax DEFAULT 0,
        TotalEmployerContributions DECIMAL(18, 2) NOT NULL CONSTRAINT DF_HrisPayRun_EmpCont DEFAULT 0,
        TotalNetPay DECIMAL(18, 2) NOT NULL CONSTRAINT DF_HrisPayRun_Net DEFAULT 0,
        CalculatedAtUtc DATETIME2 NULL,
        LockedAtUtc DATETIME2 NULL,
        LockedBy NVARCHAR(120) NULL,
        Notes NVARCHAR(500) NULL,
        ApprovalStatus INT NOT NULL CONSTRAINT DF_HrisPayRun_ApprStatus DEFAULT 0,
        CurrentStepOrder INT NOT NULL CONSTRAINT DF_HrisPayRun_Step DEFAULT 0,
        TotalSteps INT NOT NULL CONSTRAINT DF_HrisPayRun_TotalSteps DEFAULT 0,
        ApprovalInstanceId UNIQUEIDENTIFIER NULL,
        SubmittedAt DATETIME2 NULL,
        SubmittedBy NVARCHAR(150) NULL,
        FinalizedAt DATETIME2 NULL,
        FinalizedBy NVARCHAR(150) NULL,
        StatusRemarks NVARCHAR(1000) NULL,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_HrisPayRun_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy NVARCHAR(120) NULL,
        UpdatedAt DATETIME2 NULL,
        UpdatedBy NVARCHAR(120) NULL,
        IsDeleted BIT NOT NULL CONSTRAINT DF_HrisPayRun_Deleted DEFAULT 0,
        DeletedAt DATETIME2 NULL,
        DeletedBy NVARCHAR(120) NULL
    );
    CREATE UNIQUE INDEX IX_HrisPayrollRuns_DocNo ON dbo.HrisPayrollRuns(DocumentNumber);
END;

-- 8. HrisPayrollRunAdHocInputs
IF OBJECT_ID(N'dbo.HrisPayrollRunAdHocInputs', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.HrisPayrollRunAdHocInputs (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_HrisPayrollRunAdHocInputs PRIMARY KEY,
        PayrollRunId UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_HrisAdHoc_Run REFERENCES dbo.HrisPayrollRuns(Id) ON DELETE CASCADE,
        EmployeeId UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_HrisAdHoc_Emp REFERENCES dbo.HrisEmployees(Id) ON DELETE CASCADE,
        SalaryComponentId UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_HrisAdHoc_Comp REFERENCES dbo.HrisSalaryComponents(Id) ON DELETE NO ACTION,
        Amount DECIMAL(18, 2) NOT NULL,
        Notes NVARCHAR(400) NULL,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_HrisAdHoc_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy NVARCHAR(120) NULL,
        UpdatedAt DATETIME2 NULL,
        UpdatedBy NVARCHAR(120) NULL,
        IsDeleted BIT NOT NULL CONSTRAINT DF_HrisAdHoc_Deleted DEFAULT 0,
        DeletedAt DATETIME2 NULL,
        DeletedBy NVARCHAR(120) NULL
    );
    CREATE INDEX IX_HrisAdHoc_Run ON dbo.HrisPayrollRunAdHocInputs(PayrollRunId);
END;

-- 9. HrisPayrollRunItems (Immutable Snapshot per Employee)
IF OBJECT_ID(N'dbo.HrisPayrollRunItems', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.HrisPayrollRunItems (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_HrisPayrollRunItems PRIMARY KEY,
        PayrollRunId UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_HrisPayItem_Run REFERENCES dbo.HrisPayrollRuns(Id) ON DELETE CASCADE,
        EmployeeId UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_HrisPayItem_Emp REFERENCES dbo.HrisEmployees(Id) ON DELETE NO ACTION,
        EmployeeNumber NVARCHAR(60) NOT NULL,
        EmployeeName NVARCHAR(180) NOT NULL,
        LegalEntityName NVARCHAR(180) NULL,
        OrgUnitName NVARCHAR(180) NULL,
        CostCenterCode NVARCHAR(60) NULL,
        JobPositionTitle NVARCHAR(150) NULL,
        PtkpStatus NVARCHAR(20) NOT NULL,
        TaxId NVARCHAR(60) NULL,
        BankName NVARCHAR(100) NULL,
        BankAccountNumber NVARCHAR(80) NULL,
        BankAccountHolder NVARCHAR(180) NULL,
        TaxCalculationMethod NVARCHAR(30) NOT NULL,
        TerCategory NVARCHAR(20) NOT NULL,
        TerRatePercent DECIMAL(8, 4) NOT NULL CONSTRAINT DF_HrisPayItem_TerRate DEFAULT 0,
        ProrateFactor DECIMAL(8, 4) NOT NULL CONSTRAINT DF_HrisPayItem_Prorate DEFAULT 1,
        AttendanceDays INT NOT NULL CONSTRAINT DF_HrisPayItem_AttDays DEFAULT 0,
        AbsentDays INT NOT NULL CONSTRAINT DF_HrisPayItem_AbsDays DEFAULT 0,
        UnpaidLeaveDays DECIMAL(8, 2) NOT NULL CONSTRAINT DF_HrisPayItem_Unpaid DEFAULT 0,
        LateMinutes INT NOT NULL CONSTRAINT DF_HrisPayItem_Late DEFAULT 0,
        OvertimeIndexUnits DECIMAL(10, 2) NOT NULL CONSTRAINT DF_HrisPayItem_OtIdx DEFAULT 0,
        OvertimeMealCount INT NOT NULL CONSTRAINT DF_HrisPayItem_OtMeal DEFAULT 0,
        RetroDeltaCount INT NOT NULL CONSTRAINT DF_HrisPayItem_RetroCnt DEFAULT 0,
        BasicSalary DECIMAL(18, 2) NOT NULL CONSTRAINT DF_HrisPayItem_Basic DEFAULT 0,
        FixedAllowances DECIMAL(18, 2) NOT NULL CONSTRAINT DF_HrisPayItem_FixAlw DEFAULT 0,
        VariableEarnings DECIMAL(18, 2) NOT NULL CONSTRAINT DF_HrisPayItem_VarEarn DEFAULT 0,
        OvertimePay DECIMAL(18, 2) NOT NULL CONSTRAINT DF_HrisPayItem_OtPay DEFAULT 0,
        RetroPay DECIMAL(18, 2) NOT NULL CONSTRAINT DF_HrisPayItem_RetroPay DEFAULT 0,
        TaxAllowanceGrossUp DECIMAL(18, 2) NOT NULL CONSTRAINT DF_HrisPayItem_GrossUp DEFAULT 0,
        GrossEarnings DECIMAL(18, 2) NOT NULL CONSTRAINT DF_HrisPayItem_Gross DEFAULT 0,
        BpjsKesEmployee DECIMAL(18, 2) NOT NULL CONSTRAINT DF_HrisPayItem_KesEmp DEFAULT 0,
        BpjsJhtEmployee DECIMAL(18, 2) NOT NULL CONSTRAINT DF_HrisPayItem_JhtEmp DEFAULT 0,
        BpjsJpEmployee DECIMAL(18, 2) NOT NULL CONSTRAINT DF_HrisPayItem_JpEmp DEFAULT 0,
        Pph21Amount DECIMAL(18, 2) NOT NULL CONSTRAINT DF_HrisPayItem_Pph DEFAULT 0,
        OtherDeductions DECIMAL(18, 2) NOT NULL CONSTRAINT DF_HrisPayItem_OtherDed DEFAULT 0,
        TotalDeductions DECIMAL(18, 2) NOT NULL CONSTRAINT DF_HrisPayItem_TotDed DEFAULT 0,
        BpjsKesEmployer DECIMAL(18, 2) NOT NULL CONSTRAINT DF_HrisPayItem_KesEr DEFAULT 0,
        BpjsJkkEmployer DECIMAL(18, 2) NOT NULL CONSTRAINT DF_HrisPayItem_JkkEr DEFAULT 0,
        BpjsJkmEmployer DECIMAL(18, 2) NOT NULL CONSTRAINT DF_HrisPayItem_JkmEr DEFAULT 0,
        BpjsJhtEmployer DECIMAL(18, 2) NOT NULL CONSTRAINT DF_HrisPayItem_JhtEr DEFAULT 0,
        BpjsJpEmployer DECIMAL(18, 2) NOT NULL CONSTRAINT DF_HrisPayItem_JpEr DEFAULT 0,
        TotalEmployerContributions DECIMAL(18, 2) NOT NULL CONSTRAINT DF_HrisPayItem_TotEr DEFAULT 0,
        NetPay DECIMAL(18, 2) NOT NULL CONSTRAINT DF_HrisPayItem_Net DEFAULT 0,
        YtdGrossBefore DECIMAL(18, 2) NOT NULL CONSTRAINT DF_HrisPayItem_YtdGross DEFAULT 0,
        YtdPph21Before DECIMAL(18, 2) NOT NULL CONSTRAINT DF_HrisPayItem_YtdTax DEFAULT 0,
        CalculationTraceJson NVARCHAR(MAX) NULL
    );
    CREATE UNIQUE INDEX IX_HrisPayItem_Run_Emp ON dbo.HrisPayrollRunItems(PayrollRunId, EmployeeId);
END;

-- 10. HrisPayrollRunItemLines
IF OBJECT_ID(N'dbo.HrisPayrollRunItemLines', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.HrisPayrollRunItemLines (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_HrisPayrollRunItemLines PRIMARY KEY,
        PayrollRunItemId UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_HrisPayLine_Item REFERENCES dbo.HrisPayrollRunItems(Id) ON DELETE CASCADE,
        SalaryComponentId UNIQUEIDENTIFIER NULL,
        ComponentCode NVARCHAR(60) NOT NULL,
        ComponentName NVARCHAR(150) NOT NULL,
        ComponentType NVARCHAR(40) NOT NULL,
        Amount DECIMAL(18, 2) NOT NULL,
        IsTaxablePph21 BIT NOT NULL CONSTRAINT DF_HrisPayLine_Tax DEFAULT 0,
        GlAccountDebit NVARCHAR(60) NULL,
        GlAccountCredit NVARCHAR(60) NULL,
        FormulaNote NVARCHAR(400) NULL
    );
    CREATE INDEX IX_HrisPayLine_Item ON dbo.HrisPayrollRunItemLines(PayrollRunItemId);
END;

-- 11. HrisBankExportTemplates
IF OBJECT_ID(N'dbo.HrisBankExportTemplates', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.HrisBankExportTemplates (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_HrisBankExportTemplates PRIMARY KEY,
        Code NVARCHAR(60) NOT NULL,
        BankName NVARCHAR(120) NOT NULL,
        Delimiter NVARCHAR(5) NOT NULL CONSTRAINT DF_HrisBankTpl_Delim DEFAULT N',',
        IncludeHeader BIT NOT NULL CONSTRAINT DF_HrisBankTpl_Hdr DEFAULT 1,
        ColumnsConfigJson NVARCHAR(MAX) NOT NULL,
        IsDefault BIT NOT NULL CONSTRAINT DF_HrisBankTpl_Def DEFAULT 0,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_HrisBankTpl_CreatedAt DEFAULT SYSUTCDATETIME(),
        CreatedBy NVARCHAR(120) NULL,
        UpdatedAt DATETIME2 NULL,
        UpdatedBy NVARCHAR(120) NULL,
        IsDeleted BIT NOT NULL CONSTRAINT DF_HrisBankTpl_Deleted DEFAULT 0,
        DeletedAt DATETIME2 NULL,
        DeletedBy NVARCHAR(120) NULL
    );
    CREATE UNIQUE INDEX IX_HrisBankTpl_Code ON dbo.HrisBankExportTemplates(Code) WHERE IsDeleted = 0;
END;

-- 12. HrisPayrollGlJournalLines
IF OBJECT_ID(N'dbo.HrisPayrollGlJournalLines', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.HrisPayrollGlJournalLines (
        Id UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_HrisPayrollGlJournalLines PRIMARY KEY,
        PayrollRunId UNIQUEIDENTIFIER NOT NULL CONSTRAINT FK_HrisGl_Run REFERENCES dbo.HrisPayrollRuns(Id) ON DELETE CASCADE,
        LegalEntityId UNIQUEIDENTIFIER NULL,
        CostCenterCode NVARCHAR(60) NULL,
        AccountCode NVARCHAR(60) NOT NULL,
        AccountName NVARCHAR(150) NOT NULL,
        EntryType NVARCHAR(10) NOT NULL,
        Amount DECIMAL(18, 2) NOT NULL,
        Description NVARCHAR(400) NULL
    );
    CREATE INDEX IX_HrisGl_Run ON dbo.HrisPayrollGlJournalLines(PayrollRunId);
END;
