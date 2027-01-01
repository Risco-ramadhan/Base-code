-- =============================================================================
-- HRIS Phase 4 Wave 4.1: Secure File Storage, Reimbursement & Loans (SQLite)
-- =============================================================================

CREATE TABLE IF NOT EXISTS HrisStoredFiles (
    Id TEXT NOT NULL PRIMARY KEY,
    ClientCode TEXT NOT NULL,
    EntityType TEXT NOT NULL,
    OwnerEmployeeId TEXT NULL,
    OriginalFileName TEXT NOT NULL,
    ContentType TEXT NOT NULL,
    FileSizeBytes INTEGER NOT NULL,
    Sha256Hash TEXT NOT NULL,
    StorageProvider TEXT NOT NULL DEFAULT 'LocalDisk',
    StorageKey TEXT NOT NULL,
    CreatedAt TEXT NOT NULL,
    CreatedBy TEXT NULL,
    UpdatedAt TEXT NULL,
    UpdatedBy TEXT NULL,
    IsDeleted INTEGER NOT NULL DEFAULT 0,
    DeletedAt TEXT NULL,
    DeletedBy TEXT NULL
);
CREATE INDEX IF NOT EXISTS IX_HrisStoredFiles_Owner ON HrisStoredFiles(OwnerEmployeeId, EntityType);

CREATE TABLE IF NOT EXISTS HrisReimbursementTypes (
    Id TEXT NOT NULL PRIMARY KEY,
    Code TEXT NOT NULL,
    Name TEXT NOT NULL,
    LimitPeriod TEXT NOT NULL DEFAULT 'Annual',
    DefaultLimitAmount NUMERIC NOT NULL DEFAULT 0,
    RequiresReceipt INTEGER NOT NULL DEFAULT 1,
    MaxBackdateDays INTEGER NOT NULL DEFAULT 30,
    DisbursementMode TEXT NOT NULL DEFAULT 'ViaPayroll',
    SalaryComponentId TEXT NULL,
    IsTaxablePph21 INTEGER NOT NULL DEFAULT 0,
    IsActive INTEGER NOT NULL DEFAULT 1,
    CreatedAt TEXT NOT NULL,
    CreatedBy TEXT NULL,
    UpdatedAt TEXT NULL,
    UpdatedBy TEXT NULL,
    IsDeleted INTEGER NOT NULL DEFAULT 0,
    DeletedAt TEXT NULL,
    DeletedBy TEXT NULL
);
CREATE UNIQUE INDEX IF NOT EXISTS IX_HrisReimbursementTypes_Code ON HrisReimbursementTypes(Code) WHERE IsDeleted = 0;

CREATE TABLE IF NOT EXISTS HrisReimbursementPolicies (
    Id TEXT NOT NULL PRIMARY KEY,
    ReimbursementTypeId TEXT NOT NULL REFERENCES HrisReimbursementTypes(Id) ON DELETE CASCADE,
    JobGradeId TEXT NULL,
    EmploymentType TEXT NULL,
    LimitAmount NUMERIC NOT NULL,
    MinTenureMonths INTEGER NOT NULL DEFAULT 0,
    IsActive INTEGER NOT NULL DEFAULT 1,
    CreatedAt TEXT NOT NULL,
    CreatedBy TEXT NULL,
    UpdatedAt TEXT NULL,
    UpdatedBy TEXT NULL,
    IsDeleted INTEGER NOT NULL DEFAULT 0,
    DeletedAt TEXT NULL,
    DeletedBy TEXT NULL
);
CREATE INDEX IF NOT EXISTS IX_HrisRmbPol_Type ON HrisReimbursementPolicies(ReimbursementTypeId);

CREATE TABLE IF NOT EXISTS HrisReimbursementClaims (
    Id TEXT NOT NULL PRIMARY KEY,
    DocumentNumber TEXT NOT NULL,
    EmployeeId TEXT NOT NULL REFERENCES HrisEmployees(Id) ON DELETE CASCADE,
    ReimbursementTypeId TEXT NOT NULL REFERENCES HrisReimbursementTypes(Id),
    ClaimDate TEXT NOT NULL,
    TotalClaimedAmount NUMERIC NOT NULL,
    TotalApprovedAmount NUMERIC NOT NULL DEFAULT 0,
    DisbursementMode TEXT NOT NULL,
    PaymentStatus TEXT NOT NULL DEFAULT 'Unpaid',
    PayrollRunId TEXT NULL,
    PaidAtUtc TEXT NULL,
    PaidReference TEXT NULL,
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
CREATE UNIQUE INDEX IF NOT EXISTS IX_HrisRmbClm_DocNo ON HrisReimbursementClaims(DocumentNumber);
CREATE INDEX IF NOT EXISTS IX_HrisRmbClm_Emp_Date ON HrisReimbursementClaims(EmployeeId, ClaimDate DESC);

CREATE TABLE IF NOT EXISTS HrisReimbursementClaimItems (
    Id TEXT NOT NULL PRIMARY KEY,
    ClaimId TEXT NOT NULL REFERENCES HrisReimbursementClaims(Id) ON DELETE CASCADE,
    TransactionDate TEXT NOT NULL,
    MerchantName TEXT NOT NULL,
    ReceiptNumber TEXT NULL,
    Description TEXT NOT NULL,
    ClaimedAmount NUMERIC NOT NULL,
    ApprovedAmount NUMERIC NOT NULL DEFAULT 0,
    ReceiptFileId TEXT NULL,
    ReviewerRemarks TEXT NULL
);
CREATE INDEX IF NOT EXISTS IX_HrisRmbItm_Claim ON HrisReimbursementClaimItems(ClaimId);

CREATE TABLE IF NOT EXISTS HrisLoanPolicies (
    Id TEXT NOT NULL PRIMARY KEY,
    Code TEXT NOT NULL,
    Name TEXT NOT NULL,
    MaxLoanAmount NUMERIC NOT NULL,
    MaxLoanMultiplierOfBasic NUMERIC NOT NULL DEFAULT 3,
    MaxTenorMonths INTEGER NOT NULL DEFAULT 12,
    MinTenureMonths INTEGER NOT NULL DEFAULT 0,
    AllowedEmploymentTypes TEXT NOT NULL DEFAULT 'PKWTT,PKWT',
    InterestType TEXT NOT NULL DEFAULT 'ZeroInterest',
    AnnualInterestRatePercent NUMERIC NOT NULL DEFAULT 0,
    MaxDsrPercent NUMERIC NOT NULL DEFAULT 30,
    DeductionComponentId TEXT NULL,
    IsActive INTEGER NOT NULL DEFAULT 1,
    CreatedAt TEXT NOT NULL,
    CreatedBy TEXT NULL,
    UpdatedAt TEXT NULL,
    UpdatedBy TEXT NULL,
    IsDeleted INTEGER NOT NULL DEFAULT 0,
    DeletedAt TEXT NULL,
    DeletedBy TEXT NULL
);
CREATE UNIQUE INDEX IF NOT EXISTS IX_HrisLoanPolicies_Code ON HrisLoanPolicies(Code) WHERE IsDeleted = 0;

CREATE TABLE IF NOT EXISTS HrisEmployeeLoans (
    Id TEXT NOT NULL PRIMARY KEY,
    DocumentNumber TEXT NOT NULL,
    EmployeeId TEXT NOT NULL REFERENCES HrisEmployees(Id) ON DELETE CASCADE,
    LoanPolicyId TEXT NOT NULL REFERENCES HrisLoanPolicies(Id),
    PrincipalAmount NUMERIC NOT NULL,
    InterestType TEXT NOT NULL,
    AnnualInterestRatePercent NUMERIC NOT NULL DEFAULT 0,
    TenorMonths INTEGER NOT NULL,
    TotalInterestAmount NUMERIC NOT NULL,
    TotalRepayableAmount NUMERIC NOT NULL,
    MonthlyInstallmentAmount NUMERIC NOT NULL,
    StartDeductionYearMonth TEXT NOT NULL,
    Reason TEXT NOT NULL,
    LoanStatus TEXT NOT NULL DEFAULT 'Draft',
    DisbursedAtUtc TEXT NULL,
    DisbursedBy TEXT NULL,
    RemainingBalance NUMERIC NOT NULL,
    RecurringAdjustmentId TEXT NULL,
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
CREATE UNIQUE INDEX IF NOT EXISTS IX_HrisEmployeeLoans_DocNo ON HrisEmployeeLoans(DocumentNumber);
CREATE INDEX IF NOT EXISTS IX_HrisEmployeeLoans_Emp ON HrisEmployeeLoans(EmployeeId, LoanStatus);

CREATE TABLE IF NOT EXISTS HrisLoanInstallments (
    Id TEXT NOT NULL PRIMARY KEY,
    LoanId TEXT NOT NULL REFERENCES HrisEmployeeLoans(Id) ON DELETE CASCADE,
    InstallmentNumber INTEGER NOT NULL,
    DueYearMonth TEXT NOT NULL,
    PrincipalComponent NUMERIC NOT NULL,
    InterestComponent NUMERIC NOT NULL,
    TotalAmount NUMERIC NOT NULL,
    BalanceAfter NUMERIC NOT NULL,
    Status TEXT NOT NULL DEFAULT 'Scheduled',
    PaidInPayrollRunId TEXT NULL,
    PaidAtUtc TEXT NULL,
    Notes TEXT NULL
);
CREATE UNIQUE INDEX IF NOT EXISTS IX_HrisLoanInst_Loan_No ON HrisLoanInstallments(LoanId, InstallmentNumber);
