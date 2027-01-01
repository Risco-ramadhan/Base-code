using EnterpriseBase.Application.Common.CQRS;
using EnterpriseBase.Domain.Entities;

namespace EnterpriseBase.Application.Features.HrisFinance;

// =============================================================================
// 1. Secure Auth-Gated File Storage
// =============================================================================
public sealed record StoredFileDto(
    Guid Id,
    string EntityType,
    Guid? OwnerEmployeeId,
    string OriginalFileName,
    string ContentType,
    long FileSizeBytes,
    string Sha256Hash,
    DateTime CreatedAt);

public sealed record StoredFileDownloadDto(
    string OriginalFileName,
    string ContentType,
    byte[] Content);

public sealed record UploadFileCommand(
    string EntityType,
    Guid? OwnerEmployeeId,
    string OriginalFileName,
    string ContentType,
    byte[] Content) : ICommand<StoredFileDto>;

public sealed record DownloadFileQuery(Guid FileId) : IQuery<StoredFileDownloadDto>;

// =============================================================================
// 2. Reimbursement & Expense Claims (4A)
// =============================================================================
public sealed record GetReimbursementTypesQuery : IQuery<IReadOnlyList<ReimbursementTypeDto>>;
public sealed record SaveReimbursementTypeCommand(
    Guid? Id,
    string Code,
    string Name,
    string LimitPeriod,
    decimal DefaultLimitAmount,
    bool RequiresReceipt,
    int MaxBackdateDays,
    string DisbursementMode,
    Guid? SalaryComponentId,
    bool IsTaxablePph21,
    bool IsActive = true) : ICommand<ReimbursementTypeDto>;

public sealed record GetReimbursementPoliciesQuery(Guid? ReimbursementTypeId = null) : IQuery<IReadOnlyList<ReimbursementPolicyDto>>;
public sealed record SaveReimbursementPolicyCommand(
    Guid? Id,
    Guid ReimbursementTypeId,
    Guid? JobGradeId,
    string? EmploymentType,
    decimal LimitAmount,
    int MinTenureMonths,
    bool IsActive = true) : ICommand<ReimbursementPolicyDto>;

public sealed record GetReimbursementQuotasQuery(Guid? EmployeeId = null) : IQuery<IReadOnlyList<ReimbursementQuotaDto>>;

public sealed record ReimbursementTypeDto(
    Guid Id,
    string Code,
    string Name,
    string LimitPeriod,
    decimal DefaultLimitAmount,
    bool RequiresReceipt,
    int MaxBackdateDays,
    string DisbursementMode,
    Guid? SalaryComponentId,
    bool IsTaxablePph21,
    bool IsActive);

public sealed record ReimbursementPolicyDto(
    Guid Id,
    Guid ReimbursementTypeId,
    string TypeName,
    Guid? JobGradeId,
    string? JobGradeName,
    string? EmploymentType,
    decimal LimitAmount,
    int MinTenureMonths,
    bool IsActive);

public sealed record ReimbursementQuotaDto(
    Guid EmployeeId,
    Guid ReimbursementTypeId,
    string TypeCode,
    string TypeName,
    string LimitPeriod,
    string DisbursementMode,
    bool RequiresReceipt,
    decimal QuotaLimit,
    decimal UsedAmount,
    decimal PendingReserved,
    decimal RemainingAmount);

public sealed record ClaimItemInputDto(
    DateOnly TransactionDate,
    string MerchantName,
    string? ReceiptNumber,
    string Description,
    decimal ClaimedAmount,
    Guid? ReceiptFileId);

public sealed record ClaimItemApprovalDto(Guid ItemId, decimal ApprovedAmount, string? Remarks = null);

public sealed record GetReimbursementClaimsQuery(ApprovalStatus? Status = null, Guid? EmployeeId = null) : IQuery<IReadOnlyList<ReimbursementClaimDto>>;
public sealed record GetReimbursementClaimDetailQuery(Guid ClaimId) : IQuery<ReimbursementClaimDetailDto>;

public sealed record CreateReimbursementClaimCommand(
    Guid? EmployeeId,
    Guid ReimbursementTypeId,
    DateOnly ClaimDate,
    string? Notes,
    IReadOnlyList<ClaimItemInputDto> Items,
    bool SubmitImmediately = true) : ICommand<ReimbursementClaimDetailDto>;

public sealed record SubmitReimbursementClaimCommand(Guid ClaimId) : ICommand<ReimbursementClaimDetailDto>;
public sealed record ActOnReimbursementClaimCommand(
    Guid ClaimId,
    string Decision,
    string? Comments,
    IReadOnlyList<ClaimItemApprovalDto>? ItemApprovals = null) : ICommand<ReimbursementClaimDetailDto>;
public sealed record VoidReimbursementClaimCommand(Guid ClaimId, string Reason) : ICommand<ReimbursementClaimDetailDto>;
public sealed record QueueClaimToPayrollCommand(Guid ClaimId, Guid PayrollRunId) : ICommand<ReimbursementClaimDto>;
public sealed record MarkClaimsPaidCommand(IReadOnlyList<Guid> ClaimIds, string PaidReference) : ICommand<int>;
public sealed record ExportReimbursementBankCsvQuery(IReadOnlyList<Guid>? ClaimIds = null) : IQuery<FinanceCsvExportDto>;

public sealed record ReimbursementClaimDto(
    Guid Id,
    string DocumentNumber,
    Guid EmployeeId,
    string EmployeeNumber,
    string EmployeeName,
    Guid ReimbursementTypeId,
    string TypeCode,
    string TypeName,
    DateOnly ClaimDate,
    decimal TotalClaimedAmount,
    decimal TotalApprovedAmount,
    string DisbursementMode,
    string PaymentStatus,
    Guid? PayrollRunId,
    DateTime? PaidAtUtc,
    string? PaidReference,
    string? Notes,
    ApprovalStatus ApprovalStatus,
    int CurrentStepOrder,
    int TotalSteps,
    Guid? ApprovalInstanceId,
    string? StatusRemarks,
    bool CanCurrentUserApprove);

public sealed record ReimbursementClaimItemDto(
    Guid Id,
    DateOnly TransactionDate,
    string MerchantName,
    string? ReceiptNumber,
    string Description,
    decimal ClaimedAmount,
    decimal ApprovedAmount,
    Guid? ReceiptFileId,
    string? ReviewerRemarks);

public sealed record ReimbursementClaimDetailDto(
    ReimbursementClaimDto Claim,
    IReadOnlyList<ReimbursementClaimItemDto> Items);

public sealed record FinanceCsvExportDto(string FileName, string ContentType, string Content);

// =============================================================================
// 3. Employee Loan & Kasbon Management (4B)
// =============================================================================
public sealed record GetLoanPoliciesQuery : IQuery<IReadOnlyList<LoanPolicyDto>>;
public sealed record SaveLoanPolicyCommand(
    Guid? Id,
    string Code,
    string Name,
    decimal MaxLoanAmount,
    decimal MaxLoanMultiplierOfBasic,
    int MaxTenorMonths,
    int MinTenureMonths,
    string AllowedEmploymentTypes,
    string InterestType,
    decimal AnnualInterestRatePercent,
    decimal MaxDsrPercent,
    Guid? DeductionComponentId,
    bool IsActive = true) : ICommand<LoanPolicyDto>;

public sealed record SimulateLoanQuery(
    Guid? EmployeeId,
    Guid LoanPolicyId,
    decimal PrincipalAmount,
    int TenorMonths,
    string StartDeductionYearMonth) : IQuery<LoanSimulationDto>;

public sealed record LoanPolicyDto(
    Guid Id,
    string Code,
    string Name,
    decimal MaxLoanAmount,
    decimal MaxLoanMultiplierOfBasic,
    int MaxTenorMonths,
    int MinTenureMonths,
    string AllowedEmploymentTypes,
    string InterestType,
    decimal AnnualInterestRatePercent,
    decimal MaxDsrPercent,
    Guid? DeductionComponentId,
    bool IsActive);

public sealed record LoanInstallmentDto(
    Guid Id,
    int InstallmentNumber,
    string DueYearMonth,
    decimal PrincipalComponent,
    decimal InterestComponent,
    decimal TotalAmount,
    decimal BalanceAfter,
    string Status,
    Guid? PaidInPayrollRunId,
    DateTime? PaidAtUtc,
    string? Notes);

public sealed record LoanSimulationDto(
    decimal PrincipalAmount,
    string InterestType,
    decimal AnnualInterestRatePercent,
    int TenorMonths,
    decimal TotalInterestAmount,
    decimal TotalRepayableAmount,
    decimal MonthlyInstallmentAmount,
    decimal FixedWage,
    decimal ExistingMonthlyInstallments,
    decimal DsrPercent,
    decimal MaxDsrPercent,
    bool IsEligible,
    string? IneligibilityReason,
    IReadOnlyList<LoanInstallmentDto> Schedule);

public sealed record GetEmployeeLoansQuery(Guid? EmployeeId = null, string? LoanStatus = null) : IQuery<IReadOnlyList<EmployeeLoanDto>>;
public sealed record GetEmployeeLoanDetailQuery(Guid LoanId) : IQuery<EmployeeLoanDetailDto>;
public sealed record CreateEmployeeLoanCommand(
    Guid? EmployeeId,
    Guid LoanPolicyId,
    decimal PrincipalAmount,
    int TenorMonths,
    string StartDeductionYearMonth,
    string Reason,
    bool SubmitImmediately = true) : ICommand<EmployeeLoanDetailDto>;
public sealed record SubmitEmployeeLoanCommand(Guid LoanId) : ICommand<EmployeeLoanDetailDto>;
public sealed record ActOnEmployeeLoanCommand(Guid LoanId, string Decision, string? Comments) : ICommand<EmployeeLoanDetailDto>;
public sealed record DisburseEmployeeLoanCommand(Guid LoanId) : ICommand<EmployeeLoanDetailDto>;
public sealed record VoidEmployeeLoanCommand(Guid LoanId, string Reason) : ICommand<EmployeeLoanDetailDto>;
public sealed record SkipLoanInstallmentCommand(Guid LoanId, string Reason) : ICommand<EmployeeLoanDetailDto>;
public sealed record EarlySettleLoanCommand(Guid LoanId, string SettlementReference) : ICommand<EmployeeLoanDetailDto>;

public sealed record EmployeeLoanDto(
    Guid Id,
    string DocumentNumber,
    Guid EmployeeId,
    string EmployeeNumber,
    string EmployeeName,
    Guid LoanPolicyId,
    string PolicyCode,
    string PolicyName,
    decimal PrincipalAmount,
    string InterestType,
    decimal AnnualInterestRatePercent,
    int TenorMonths,
    decimal TotalInterestAmount,
    decimal TotalRepayableAmount,
    decimal MonthlyInstallmentAmount,
    string StartDeductionYearMonth,
    string Reason,
    string LoanStatus,
    DateTime? DisbursedAtUtc,
    string? DisbursedBy,
    decimal RemainingBalance,
    Guid? RecurringAdjustmentId,
    ApprovalStatus ApprovalStatus,
    int CurrentStepOrder,
    int TotalSteps,
    Guid? ApprovalInstanceId,
    string? StatusRemarks,
    bool CanCurrentUserApprove);

public sealed record EmployeeLoanDetailDto(
    EmployeeLoanDto Loan,
    IReadOnlyList<LoanInstallmentDto> Installments);
