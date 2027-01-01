-- =============================================================================
-- HRIS Phase 3 Flexible Payroll & Indonesia Statutory Compliance (SQLite)
-- =============================================================================

-- 1. HrisSalaryComponents
CREATE TABLE IF NOT EXISTS HrisSalaryComponents (
    Id TEXT NOT NULL PRIMARY KEY,
    Code TEXT NOT NULL,
    Name TEXT NOT NULL,
    ComponentType TEXT NOT NULL,
    CalculationType TEXT NOT NULL,
    FormulaExpression TEXT NULL,
    IsFixedWage INTEGER NOT NULL DEFAULT 0,
    IsTaxablePph21 INTEGER NOT NULL DEFAULT 1,
    TaxIncomeCategory TEXT NOT NULL DEFAULT 'Regular',
    IsBpjsBase INTEGER NOT NULL DEFAULT 0,
    IsProrated INTEGER NOT NULL DEFAULT 1,
    GlAccountDebit TEXT NULL,
    GlAccountCredit TEXT NULL,
    SortOrder INTEGER NOT NULL DEFAULT 100,
    IsSystemComponent INTEGER NOT NULL DEFAULT 0,
    IsActive INTEGER NOT NULL DEFAULT 1,
    CreatedAt TEXT NOT NULL,
    CreatedBy TEXT NULL,
    UpdatedAt TEXT NULL,
    UpdatedBy TEXT NULL,
    IsDeleted INTEGER NOT NULL DEFAULT 0,
    DeletedAt TEXT NULL,
    DeletedBy TEXT NULL
);
CREATE UNIQUE INDEX IF NOT EXISTS IX_HrisSalaryComponents_Code ON HrisSalaryComponents(Code) WHERE IsDeleted = 0;

-- 2. HrisEmployeeCompensations
CREATE TABLE IF NOT EXISTS HrisEmployeeCompensations (
    Id TEXT NOT NULL PRIMARY KEY,
    EmployeeId TEXT NOT NULL REFERENCES HrisEmployees(Id) ON DELETE CASCADE,
    EffectiveFrom TEXT NOT NULL,
    EffectiveTo TEXT NULL,
    ChangeReason TEXT NOT NULL DEFAULT 'Initial',
    TaxCalculationMethod TEXT NOT NULL DEFAULT 'Gross',
    IsNpwpRegistered INTEGER NOT NULL DEFAULT 1,
    JkkRiskGroup INTEGER NOT NULL DEFAULT 1,
    ParticipatesBpjsKesehatan INTEGER NOT NULL DEFAULT 1,
    ParticipatesBpjsJht INTEGER NOT NULL DEFAULT 1,
    ParticipatesBpjsJp INTEGER NOT NULL DEFAULT 1,
    Currency TEXT NOT NULL DEFAULT 'IDR',
    Notes TEXT NULL,
    CreatedAt TEXT NOT NULL,
    CreatedBy TEXT NULL,
    UpdatedAt TEXT NULL,
    UpdatedBy TEXT NULL,
    IsDeleted INTEGER NOT NULL DEFAULT 0,
    DeletedAt TEXT NULL,
    DeletedBy TEXT NULL
);
CREATE INDEX IF NOT EXISTS IX_HrisEmpComp_Emp_Eff ON HrisEmployeeCompensations(EmployeeId, EffectiveFrom DESC);

-- 3. HrisEmployeeCompensationLines
CREATE TABLE IF NOT EXISTS HrisEmployeeCompensationLines (
    Id TEXT NOT NULL PRIMARY KEY,
    CompensationId TEXT NOT NULL REFERENCES HrisEmployeeCompensations(Id) ON DELETE CASCADE,
    SalaryComponentId TEXT NOT NULL REFERENCES HrisSalaryComponents(Id),
    Amount NUMERIC NOT NULL DEFAULT 0,
    CustomFormulaOverride TEXT NULL
);
CREATE UNIQUE INDEX IF NOT EXISTS IX_HrisCompLine_Comp_Sal ON HrisEmployeeCompensationLines(CompensationId, SalaryComponentId);

-- 4. HrisEmployeeRecurringAdjustments
CREATE TABLE IF NOT EXISTS HrisEmployeeRecurringAdjustments (
    Id TEXT NOT NULL PRIMARY KEY,
    EmployeeId TEXT NOT NULL REFERENCES HrisEmployees(Id) ON DELETE CASCADE,
    SalaryComponentId TEXT NOT NULL REFERENCES HrisSalaryComponents(Id),
    Amount NUMERIC NOT NULL,
    StartYearMonth TEXT NOT NULL,
    EndYearMonth TEXT NULL,
    RemainingInstallments INTEGER NULL,
    Notes TEXT NULL,
    IsActive INTEGER NOT NULL DEFAULT 1,
    CreatedAt TEXT NOT NULL,
    CreatedBy TEXT NULL,
    UpdatedAt TEXT NULL,
    UpdatedBy TEXT NULL,
    IsDeleted INTEGER NOT NULL DEFAULT 0,
    DeletedAt TEXT NULL,
    DeletedBy TEXT NULL
);
CREATE INDEX IF NOT EXISTS IX_HrisRecAdj_Emp ON HrisEmployeeRecurringAdjustments(EmployeeId, StartYearMonth);

-- 5. HrisStatutoryRuleVersions
CREATE TABLE IF NOT EXISTS HrisStatutoryRuleVersions (
    Id TEXT NOT NULL PRIMARY KEY,
    CountryCode TEXT NOT NULL DEFAULT 'ID',
    RuleCategory TEXT NOT NULL,
    VersionCode TEXT NOT NULL,
    EffectiveFrom TEXT NOT NULL,
    EffectiveTo TEXT NULL,
    ConfigJson TEXT NOT NULL,
    Description TEXT NULL,
    IsActive INTEGER NOT NULL DEFAULT 1,
    CreatedAt TEXT NOT NULL,
    CreatedBy TEXT NULL,
    UpdatedAt TEXT NULL,
    UpdatedBy TEXT NULL,
    IsDeleted INTEGER NOT NULL DEFAULT 0,
    DeletedAt TEXT NULL,
    DeletedBy TEXT NULL
);
CREATE UNIQUE INDEX IF NOT EXISTS IX_HrisStat_VerCode ON HrisStatutoryRuleVersions(VersionCode) WHERE IsDeleted = 0;
CREATE INDEX IF NOT EXISTS IX_HrisStat_Cat_Eff ON HrisStatutoryRuleVersions(RuleCategory, EffectiveFrom DESC);

-- 6. HrisPayrollPeriods
CREATE TABLE IF NOT EXISTS HrisPayrollPeriods (
    Id TEXT NOT NULL PRIMARY KEY,
    Code TEXT NOT NULL,
    Name TEXT NOT NULL,
    Year INTEGER NOT NULL,
    Month INTEGER NOT NULL,
    AttendanceStartDate TEXT NOT NULL,
    AttendanceEndDate TEXT NOT NULL,
    PayDate TEXT NOT NULL,
    IsClosed INTEGER NOT NULL DEFAULT 0,
    CreatedAt TEXT NOT NULL,
    CreatedBy TEXT NULL,
    UpdatedAt TEXT NULL,
    UpdatedBy TEXT NULL,
    IsDeleted INTEGER NOT NULL DEFAULT 0,
    DeletedAt TEXT NULL,
    DeletedBy TEXT NULL
);
CREATE UNIQUE INDEX IF NOT EXISTS IX_HrisPayrollPeriods_Code ON HrisPayrollPeriods(Code) WHERE IsDeleted = 0;

-- 7. HrisPayrollRuns
CREATE TABLE IF NOT EXISTS HrisPayrollRuns (
    Id TEXT NOT NULL PRIMARY KEY,
    DocumentNumber TEXT NOT NULL,
    PayrollPeriodId TEXT NOT NULL REFERENCES HrisPayrollPeriods(Id),
    LegalEntityId TEXT NULL,
    RunType TEXT NOT NULL DEFAULT 'Monthly',
    RunStatus TEXT NOT NULL DEFAULT 'Draft',
    EmployeeCount INTEGER NOT NULL DEFAULT 0,
    TotalGrossEarnings NUMERIC NOT NULL DEFAULT 0,
    TotalDeductions NUMERIC NOT NULL DEFAULT 0,
    TotalPph21 NUMERIC NOT NULL DEFAULT 0,
    TotalEmployerContributions NUMERIC NOT NULL DEFAULT 0,
    TotalNetPay NUMERIC NOT NULL DEFAULT 0,
    CalculatedAtUtc TEXT NULL,
    LockedAtUtc TEXT NULL,
    LockedBy TEXT NULL,
    Notes TEXT NULL,
    ApprovalStatus INTEGER NOT NULL DEFAULT 0,
    CurrentStepOrder INTEGER NOT NULL DEFAULT 0,
    TotalSteps INTEGER NOT NULL DEFAULT 0,
    ApprovalInstanceId TEXT NULL,
    SubmittedAt TEXT NULL,
    SubmittedBy TEXT NULL,
    FinalizedAt TEXT NULL,
    FinalizedBy TEXT NULL,
    StatusRemarks TEXT NULL,
    CreatedAt TEXT NOT NULL,
    CreatedBy TEXT NULL,
    UpdatedAt TEXT NULL,
    UpdatedBy TEXT NULL,
    IsDeleted INTEGER NOT NULL DEFAULT 0,
    DeletedAt TEXT NULL,
    DeletedBy TEXT NULL
);
CREATE UNIQUE INDEX IF NOT EXISTS IX_HrisPayrollRuns_DocNo ON HrisPayrollRuns(DocumentNumber);

-- 8. HrisPayrollRunAdHocInputs
CREATE TABLE IF NOT EXISTS HrisPayrollRunAdHocInputs (
    Id TEXT NOT NULL PRIMARY KEY,
    PayrollRunId TEXT NOT NULL REFERENCES HrisPayrollRuns(Id) ON DELETE CASCADE,
    EmployeeId TEXT NOT NULL REFERENCES HrisEmployees(Id) ON DELETE CASCADE,
    SalaryComponentId TEXT NOT NULL REFERENCES HrisSalaryComponents(Id),
    Amount NUMERIC NOT NULL,
    Notes TEXT NULL,
    CreatedAt TEXT NOT NULL,
    CreatedBy TEXT NULL,
    UpdatedAt TEXT NULL,
    UpdatedBy TEXT NULL,
    IsDeleted INTEGER NOT NULL DEFAULT 0,
    DeletedAt TEXT NULL,
    DeletedBy TEXT NULL
);
CREATE INDEX IF NOT EXISTS IX_HrisAdHoc_Run ON HrisPayrollRunAdHocInputs(PayrollRunId);

-- 9. HrisPayrollRunItems
CREATE TABLE IF NOT EXISTS HrisPayrollRunItems (
    Id TEXT NOT NULL PRIMARY KEY,
    PayrollRunId TEXT NOT NULL REFERENCES HrisPayrollRuns(Id) ON DELETE CASCADE,
    EmployeeId TEXT NOT NULL REFERENCES HrisEmployees(Id),
    EmployeeNumber TEXT NOT NULL,
    EmployeeName TEXT NOT NULL,
    LegalEntityName TEXT NULL,
    OrgUnitName TEXT NULL,
    CostCenterCode TEXT NULL,
    JobPositionTitle TEXT NULL,
    PtkpStatus TEXT NOT NULL,
    TaxId TEXT NULL,
    BankName TEXT NULL,
    BankAccountNumber TEXT NULL,
    BankAccountHolder TEXT NULL,
    TaxCalculationMethod TEXT NOT NULL,
    TerCategory TEXT NOT NULL,
    TerRatePercent NUMERIC NOT NULL DEFAULT 0,
    ProrateFactor NUMERIC NOT NULL DEFAULT 1,
    AttendanceDays INTEGER NOT NULL DEFAULT 0,
    AbsentDays INTEGER NOT NULL DEFAULT 0,
    UnpaidLeaveDays NUMERIC NOT NULL DEFAULT 0,
    LateMinutes INTEGER NOT NULL DEFAULT 0,
    OvertimeIndexUnits NUMERIC NOT NULL DEFAULT 0,
    OvertimeMealCount INTEGER NOT NULL DEFAULT 0,
    RetroDeltaCount INTEGER NOT NULL DEFAULT 0,
    BasicSalary NUMERIC NOT NULL DEFAULT 0,
    FixedAllowances NUMERIC NOT NULL DEFAULT 0,
    VariableEarnings NUMERIC NOT NULL DEFAULT 0,
    OvertimePay NUMERIC NOT NULL DEFAULT 0,
    RetroPay NUMERIC NOT NULL DEFAULT 0,
    TaxAllowanceGrossUp NUMERIC NOT NULL DEFAULT 0,
    GrossEarnings NUMERIC NOT NULL DEFAULT 0,
    BpjsKesEmployee NUMERIC NOT NULL DEFAULT 0,
    BpjsJhtEmployee NUMERIC NOT NULL DEFAULT 0,
    BpjsJpEmployee NUMERIC NOT NULL DEFAULT 0,
    Pph21Amount NUMERIC NOT NULL DEFAULT 0,
    OtherDeductions NUMERIC NOT NULL DEFAULT 0,
    TotalDeductions NUMERIC NOT NULL DEFAULT 0,
    BpjsKesEmployer NUMERIC NOT NULL DEFAULT 0,
    BpjsJkkEmployer NUMERIC NOT NULL DEFAULT 0,
    BpjsJkmEmployer NUMERIC NOT NULL DEFAULT 0,
    BpjsJhtEmployer NUMERIC NOT NULL DEFAULT 0,
    BpjsJpEmployer NUMERIC NOT NULL DEFAULT 0,
    TotalEmployerContributions NUMERIC NOT NULL DEFAULT 0,
    NetPay NUMERIC NOT NULL DEFAULT 0,
    YtdGrossBefore NUMERIC NOT NULL DEFAULT 0,
    YtdPph21Before NUMERIC NOT NULL DEFAULT 0,
    CalculationTraceJson TEXT NULL
);
CREATE UNIQUE INDEX IF NOT EXISTS IX_HrisPayItem_Run_Emp ON HrisPayrollRunItems(PayrollRunId, EmployeeId);

-- 10. HrisPayrollRunItemLines
CREATE TABLE IF NOT EXISTS HrisPayrollRunItemLines (
    Id TEXT NOT NULL PRIMARY KEY,
    PayrollRunItemId TEXT NOT NULL REFERENCES HrisPayrollRunItems(Id) ON DELETE CASCADE,
    SalaryComponentId TEXT NULL,
    ComponentCode TEXT NOT NULL,
    ComponentName TEXT NOT NULL,
    ComponentType TEXT NOT NULL,
    Amount NUMERIC NOT NULL,
    IsTaxablePph21 INTEGER NOT NULL DEFAULT 0,
    GlAccountDebit TEXT NULL,
    GlAccountCredit TEXT NULL,
    FormulaNote TEXT NULL
);
CREATE INDEX IF NOT EXISTS IX_HrisPayLine_Item ON HrisPayrollRunItemLines(PayrollRunItemId);

-- 11. HrisBankExportTemplates
CREATE TABLE IF NOT EXISTS HrisBankExportTemplates (
    Id TEXT NOT NULL PRIMARY KEY,
    Code TEXT NOT NULL,
    BankName TEXT NOT NULL,
    Delimiter TEXT NOT NULL DEFAULT ',',
    IncludeHeader INTEGER NOT NULL DEFAULT 1,
    ColumnsConfigJson TEXT NOT NULL,
    IsDefault INTEGER NOT NULL DEFAULT 0,
    CreatedAt TEXT NOT NULL,
    CreatedBy TEXT NULL,
    UpdatedAt TEXT NULL,
    UpdatedBy TEXT NULL,
    IsDeleted INTEGER NOT NULL DEFAULT 0,
    DeletedAt TEXT NULL,
    DeletedBy TEXT NULL
);
CREATE UNIQUE INDEX IF NOT EXISTS IX_HrisBankTpl_Code ON HrisBankExportTemplates(Code) WHERE IsDeleted = 0;

-- 12. HrisPayrollGlJournalLines
CREATE TABLE IF NOT EXISTS HrisPayrollGlJournalLines (
    Id TEXT NOT NULL PRIMARY KEY,
    PayrollRunId TEXT NOT NULL REFERENCES HrisPayrollRuns(Id) ON DELETE CASCADE,
    LegalEntityId TEXT NULL,
    CostCenterCode TEXT NULL,
    AccountCode TEXT NOT NULL,
    AccountName TEXT NOT NULL,
    EntryType TEXT NOT NULL,
    Amount NUMERIC NOT NULL,
    Description TEXT NULL
);
CREATE INDEX IF NOT EXISTS IX_HrisGl_Run ON HrisPayrollGlJournalLines(PayrollRunId);
