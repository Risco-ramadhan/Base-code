using EnterpriseBase.Application.Common.CQRS;
using EnterpriseBase.Application.Common.Models;
using EnterpriseBase.Domain.Entities;

namespace EnterpriseBase.Application.Features.Hris;

// =========================================================================
// 1. PAYROLL SETUP (COMPENSATION, BANKS, BPJS RATES, PERIODS)
// =========================================================================
public sealed record GetPayrollSetupQuery(Guid? CompanyId = null) : IQuery<PayrollSetupDto>;

public sealed record UpsertEmployeeCompensationCommand(
    Guid EmployeeId,
    decimal BasicSalary,
    decimal PositionAllowance,
    decimal TransportAllowance,
    decimal MealAllowance,
    DateTime EffectiveDate) : ICommand<EmployeeCompensationDto>;

public sealed record CreatePayrollPeriodCommand(
    Guid CompanyId,
    int Year,
    int Month,
    DateTime PayDate) : ICommand<PayrollPeriodDto>;

public sealed record EmployeeCompensationDto(
    Guid Id,
    Guid EmployeeId,
    string EmployeeNo,
    string EmployeeName,
    Guid CompanyId,
    string CompanyName,
    string TaxStatus,
    decimal BasicSalary,
    decimal PositionAllowance,
    decimal TransportAllowance,
    decimal MealAllowance,
    decimal TotalFixedCompensation,
    string? BankName,
    string? BankAccountNo,
    DateTime EffectiveDate);

public sealed record BpjsConfigDto(
    Guid Id,
    Guid CompanyId,
    string CompanyName,
    decimal KesehatanEmployerRate,
    decimal KesehatanEmployeeRate,
    decimal KesehatanWageCap,
    decimal JkkEmployerRate,
    decimal JkmEmployerRate,
    decimal JhtEmployerRate,
    decimal JhtEmployeeRate,
    decimal JpEmployerRate,
    decimal JpEmployeeRate,
    decimal JpWageCap);

public sealed record PayrollPeriodDto(
    Guid Id,
    Guid CompanyId,
    string CompanyName,
    string PeriodCode,
    string PeriodName,
    int Year,
    int Month,
    DateTime StartDate,
    DateTime EndDate,
    DateTime PayDate,
    bool IsClosed);

public sealed record ExpenseCategoryDto(Guid Id, string Code, string Name, bool IsReimbursable, decimal? MaxLimitPerClaim);

public sealed record PayrollSetupDto(
    IReadOnlyList<EmployeeCompensationDto> Compensations,
    IReadOnlyList<BpjsConfigDto> BpjsConfigs,
    IReadOnlyList<PayrollPeriodDto> Periods,
    IReadOnlyList<ExpenseCategoryDto> ExpenseCategories);

// =========================================================================
// 2. APPROVABLE PAYROLL RUNS & ITEMIZED PAYSLIPS (HR_PAYROLL_RUNS)
// =========================================================================
public sealed record GetPayrollRunsQuery(
    Guid? CompanyId = null,
    ApprovalStatus? Status = null,
    int Page = 1,
    int PageSize = 15) : IQuery<PayrollRunListResultDto>;

public sealed record GetPayrollRunDetailQuery(Guid PayrollRunId) : IQuery<PayrollRunDetailDto>;

public sealed record GeneratePayrollRunCommand(
    Guid CompanyId,
    Guid PayrollPeriodId,
    string? Notes,
    bool SubmitImmediately = false) : ICommand<PayrollRunDetailDto>;

public sealed record DeletePayrollRunCommand(Guid Id) : ICommand<bool>;
public sealed record SubmitPayrollRunCommand(Guid Id, string? Notes) : ICommand<PayrollRunDetailDto>;
public sealed record ApprovePayrollRunCommand(Guid Id, string? Comments) : ICommand<PayrollRunDetailDto>;
public sealed record RejectPayrollRunCommand(Guid Id, string Comments) : ICommand<PayrollRunDetailDto>;
public sealed record VoidPayrollRunCommand(Guid Id, string Reason) : ICommand<PayrollRunDetailDto>;

public sealed record PayrollDetailLineDto(
    string ComponentCode,
    string ComponentName,
    string ComponentType,
    bool IsTaxable,
    decimal Amount,
    string? CalculationNote);

public sealed record PayrollSlipDto(
    Guid Id,
    Guid EmployeeId,
    string EmployeeNo,
    string EmployeeName,
    string PayslipNo,
    string TaxStatus,
    string TerCategory,
    decimal TerRatePercent,
    decimal BasicSalary,
    decimal TotalAllowances,
    decimal OvertimePay,
    decimal Reimbursements,
    decimal TaxableGross,
    decimal BpjsKesehatanEmployee,
    decimal BpjsJhtEmployee,
    decimal BpjsJpEmployee,
    decimal BpjsEmployerTotal,
    decimal Pph21Tax,
    decimal LoanDeduction,
    decimal TotalEarnings,
    decimal TotalDeductions,
    decimal NetTakeHomePay,
    string? BankName,
    string? BankAccountNo,
    IReadOnlyList<PayrollDetailLineDto> Details);

public sealed record PayrollRunSummaryDto(
    Guid Id,
    string DocumentNumber,
    Guid CompanyId,
    string CompanyName,
    Guid PayrollPeriodId,
    string PeriodCode,
    string PeriodName,
    DateTime PayDate,
    int EmployeeCount,
    decimal TotalGrossSalary,
    decimal TotalOvertimePay,
    decimal TotalReimbursements,
    decimal TotalBpjsEmployee,
    decimal TotalBpjsEmployer,
    decimal TotalPph21Tax,
    decimal TotalLoanDeductions,
    decimal TotalNetTakeHomePay,
    bool IsFinalizedToLedgers,
    ApprovalStatus ApprovalStatus,
    int CurrentStepOrder,
    int TotalSteps,
    Guid? ApprovalInstanceId,
    string? StatusRemarks,
    bool CanCurrentUserApprove);

public sealed record PayrollRunDetailDto(
    PayrollRunSummaryDto Summary,
    IReadOnlyList<PayrollSlipDto> Slips);

public sealed record PayrollRunListResultDto(
    PagedResponse<PayrollRunSummaryDto> PageData,
    WorkflowStatusCountsDto Counts,
    bool MenuRequiresApproval,
    int MenuApprovalStepsCount);

// =========================================================================
// 3. APPROVABLE EMPLOYEE LOANS (HR_LOANS)
// =========================================================================
public sealed record GetEmployeeLoansQuery(
    Guid? CompanyId = null,
    ApprovalStatus? Status = null,
    string? Search = null,
    int Page = 1,
    int PageSize = 15) : IQuery<EmployeeLoanListResultDto>;

public sealed record CreateEmployeeLoanCommand(
    Guid EmployeeId,
    string LoanType,
    decimal PrincipalAmount,
    int TenorMonths,
    DateTime StartDeductionDate,
    string Reason,
    bool SubmitImmediately = false) : ICommand<EmployeeLoanItemDto>;

public sealed record DeleteEmployeeLoanCommand(Guid Id) : ICommand<bool>;
public sealed record SubmitEmployeeLoanCommand(Guid Id, string? Notes) : ICommand<EmployeeLoanItemDto>;
public sealed record ApproveEmployeeLoanCommand(Guid Id, string? Comments) : ICommand<EmployeeLoanItemDto>;
public sealed record RejectEmployeeLoanCommand(Guid Id, string Comments) : ICommand<EmployeeLoanItemDto>;
public sealed record VoidEmployeeLoanCommand(Guid Id, string Reason) : ICommand<EmployeeLoanItemDto>;

public sealed record EmployeeLoanItemDto(
    Guid Id,
    string DocumentNumber,
    Guid EmployeeId,
    string EmployeeNo,
    string EmployeeName,
    string CompanyName,
    string LoanType,
    decimal PrincipalAmount,
    int TenorMonths,
    decimal MonthlyInstallment,
    decimal RemainingBalance,
    DateTime StartDeductionDate,
    string Reason,
    ApprovalStatus ApprovalStatus,
    int CurrentStepOrder,
    int TotalSteps,
    Guid? ApprovalInstanceId,
    string? StatusRemarks,
    bool CanCurrentUserApprove);

public sealed record EmployeeLoanListResultDto(
    PagedResponse<EmployeeLoanItemDto> PageData,
    WorkflowStatusCountsDto Counts,
    bool MenuRequiresApproval,
    int MenuApprovalStepsCount);

// =========================================================================
// 4. APPROVABLE TRAVEL & EXPENSE CLAIMS (HR_EXPENSES)
// =========================================================================
public sealed record GetExpenseClaimsQuery(
    Guid? CompanyId = null,
    ApprovalStatus? Status = null,
    string? Search = null,
    int Page = 1,
    int PageSize = 15) : IQuery<ExpenseClaimListResultDto>;

public sealed record CreateExpenseClaimCommand(
    Guid EmployeeId,
    Guid ExpenseCategoryId,
    DateTime ExpenseDate,
    string Title,
    string? Destination,
    decimal Amount,
    string? ReceiptUrl,
    string? Notes,
    bool SubmitImmediately = false) : ICommand<ExpenseClaimItemDto>;

public sealed record DeleteExpenseClaimCommand(Guid Id) : ICommand<bool>;
public sealed record SubmitExpenseClaimCommand(Guid Id, string? Notes) : ICommand<ExpenseClaimItemDto>;
public sealed record ApproveExpenseClaimCommand(Guid Id, string? Comments) : ICommand<ExpenseClaimItemDto>;
public sealed record RejectExpenseClaimCommand(Guid Id, string Comments) : ICommand<ExpenseClaimItemDto>;
public sealed record VoidExpenseClaimCommand(Guid Id, string Reason) : ICommand<ExpenseClaimItemDto>;

public sealed record ExpenseClaimItemDto(
    Guid Id,
    string DocumentNumber,
    Guid EmployeeId,
    string EmployeeNo,
    string EmployeeName,
    string CompanyName,
    Guid ExpenseCategoryId,
    string ExpenseCategoryName,
    DateTime ExpenseDate,
    string Title,
    string? Destination,
    decimal Amount,
    string Currency,
    string? Notes,
    bool IsPaidInPayroll,
    ApprovalStatus ApprovalStatus,
    int CurrentStepOrder,
    int TotalSteps,
    Guid? ApprovalInstanceId,
    string? StatusRemarks,
    bool CanCurrentUserApprove);

public sealed record ExpenseClaimListResultDto(
    PagedResponse<ExpenseClaimItemDto> PageData,
    WorkflowStatusCountsDto Counts,
    bool MenuRequiresApproval,
    int MenuApprovalStepsCount);
