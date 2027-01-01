using EnterpriseBase.Domain.Common;

namespace EnterpriseBase.Domain.Entities;

// =============================================================================
// 1. Secure Auth-Gated File Storage (Reusable for Wave 4.2 Document Vault)
// =============================================================================
public class HrisStoredFile : AuditableEntity<Guid>
{
    public string ClientCode { get; set; } = string.Empty;
    public string EntityType { get; set; } = "ReimbursementReceipt"; // ReimbursementReceipt | EmployeeDocument | LeaveAttachment
    public Guid? OwnerEmployeeId { get; set; }
    public string OriginalFileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = "application/octet-stream";
    public long FileSizeBytes { get; set; }
    public string Sha256Hash { get; set; } = string.Empty;
    public string StorageProvider { get; set; } = "LocalDisk";
    public string StorageKey { get; set; } = string.Empty;
}

// =============================================================================
// 2. Reimbursement & Expense Claims (4A)
// =============================================================================
public class HrisReimbursementType : AuditableEntity<Guid>
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string LimitPeriod { get; set; } = "Annual"; // PerClaim | Monthly | Quarterly | Annual | Unlimited
    public decimal DefaultLimitAmount { get; set; }
    public bool RequiresReceipt { get; set; } = true;
    public int MaxBackdateDays { get; set; } = 30;
    public string DisbursementMode { get; set; } = "ViaPayroll"; // ViaPayroll | SeparateTransfer
    public Guid? SalaryComponentId { get; set; }
    public bool IsTaxablePph21 { get; set; }
    public bool IsActive { get; set; } = true;
}

public class HrisReimbursementPolicy : AuditableEntity<Guid>
{
    public Guid ReimbursementTypeId { get; set; }
    public Guid? JobGradeId { get; set; }
    public string? EmploymentType { get; set; } // PKWTT | PKWT | etc.
    public decimal LimitAmount { get; set; }
    public int MinTenureMonths { get; set; }
    public bool IsActive { get; set; } = true;
}

public class HrisReimbursementClaim : ApprovableEntity<Guid>
{
    public Guid EmployeeId { get; set; }
    public Guid ReimbursementTypeId { get; set; }
    public DateOnly ClaimDate { get; set; }
    public decimal TotalClaimedAmount { get; set; }
    public decimal TotalApprovedAmount { get; set; }
    public string DisbursementMode { get; set; } = "ViaPayroll";
    public string PaymentStatus { get; set; } = "Unpaid"; // Unpaid | QueuedForPayroll | Paid
    public Guid? PayrollRunId { get; set; }
    public DateTime? PaidAtUtc { get; set; }
    public string? PaidReference { get; set; }
    public string? Notes { get; set; }
}

public class HrisReimbursementClaimItem : BaseEntity<Guid>
{
    public Guid ClaimId { get; set; }
    public DateOnly TransactionDate { get; set; }
    public string MerchantName { get; set; } = string.Empty;
    public string? ReceiptNumber { get; set; }
    public string Description { get; set; } = string.Empty;
    public decimal ClaimedAmount { get; set; }
    public decimal ApprovedAmount { get; set; }
    public Guid? ReceiptFileId { get; set; }
    public string? ReviewerRemarks { get; set; }
}

// =============================================================================
// 3. Employee Loan & Kasbon Management (4B)
// =============================================================================
public class HrisLoanPolicy : AuditableEntity<Guid>
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public decimal MaxLoanAmount { get; set; } = 50_000_000m;
    public decimal MaxLoanMultiplierOfBasic { get; set; } = 3m;
    public int MaxTenorMonths { get; set; } = 12;
    public int MinTenureMonths { get; set; }
    public string AllowedEmploymentTypes { get; set; } = "PKWTT,PKWT";
    public string InterestType { get; set; } = "ZeroInterest"; // ZeroInterest | FlatAnnual | EffectiveDeclining
    public decimal AnnualInterestRatePercent { get; set; }
    public decimal MaxDsrPercent { get; set; } = 30m;
    public Guid? DeductionComponentId { get; set; }
    public bool IsActive { get; set; } = true;
}

public class HrisEmployeeLoan : ApprovableEntity<Guid>
{
    public Guid EmployeeId { get; set; }
    public Guid LoanPolicyId { get; set; }
    public decimal PrincipalAmount { get; set; }
    public string InterestType { get; set; } = "ZeroInterest";
    public decimal AnnualInterestRatePercent { get; set; }
    public int TenorMonths { get; set; }
    public decimal TotalInterestAmount { get; set; }
    public decimal TotalRepayableAmount { get; set; }
    public decimal MonthlyInstallmentAmount { get; set; }
    public string StartDeductionYearMonth { get; set; } = string.Empty; // YYYY-MM
    public string Reason { get; set; } = string.Empty;
    public string LoanStatus { get; set; } = "Draft"; // Draft | PendingApproval | Approved | Active | PaidOff | Rejected | Void
    public DateTime? DisbursedAtUtc { get; set; }
    public string? DisbursedBy { get; set; }
    public decimal RemainingBalance { get; set; }
    public Guid? RecurringAdjustmentId { get; set; }
}

public class HrisLoanInstallment : BaseEntity<Guid>
{
    public Guid LoanId { get; set; }
    public int InstallmentNumber { get; set; }
    public string DueYearMonth { get; set; } = string.Empty; // YYYY-MM
    public decimal PrincipalComponent { get; set; }
    public decimal InterestComponent { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal BalanceAfter { get; set; }
    public string Status { get; set; } = "Scheduled"; // Scheduled | PaidViaPayroll | EarlySettled | Skipped | Waived
    public Guid? PaidInPayrollRunId { get; set; }
    public DateTime? PaidAtUtc { get; set; }
    public string? Notes { get; set; }
}
