using EnterpriseBase.Domain.Common;

namespace EnterpriseBase.Domain.Entities.Hris;

// =========================================================================
// 7. PAYROLL MASTER & COMPENSATION (INDONESIA BPJS & PPh 21 TER READY)
// =========================================================================
public class HrisBank : AuditableEntity<Guid>
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? SwiftCode { get; set; }
    public bool IsActive { get; set; } = true;
}

public class HrisEmployeeBankAccount : AuditableEntity<Guid>
{
    public Guid EmployeeId { get; set; }
    public HrisEmployee Employee { get; set; } = null!;

    public Guid BankId { get; set; }
    public HrisBank Bank { get; set; } = null!;

    public string AccountNumber { get; set; } = string.Empty;
    public string AccountHolderName { get; set; } = string.Empty;
    public string? BranchName { get; set; }
    public bool IsPayrollPrimary { get; set; } = true;
}

public class HrisSalaryComponent : AuditableEntity<Guid>
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string ComponentType { get; set; } = "Earning"; // Earning | Deduction | EmployerContribution | Reimbursement
    public bool IsTaxable { get; set; } = true;
    public bool IsBpjsBase { get; set; } = true;
    public bool IsFixedRecurring { get; set; } = true;
    public bool IsActive { get; set; } = true;
}

public class HrisEmployeeCompensation : AuditableEntity<Guid>
{
    public Guid EmployeeId { get; set; }
    public HrisEmployee Employee { get; set; } = null!;

    public Guid CompanyId { get; set; }
    public HrisCompany Company { get; set; } = null!;

    public decimal BasicSalary { get; set; }
    public decimal PositionAllowance { get; set; }
    public decimal TransportAllowance { get; set; }
    public decimal MealAllowance { get; set; }
    public string Currency { get; set; } = "IDR";
    public DateTime EffectiveDate { get; set; }
    public DateTime? EndDate { get; set; }
    public bool IsActive { get; set; } = true;
}

public class HrisBpjsConfig : AuditableEntity<Guid>
{
    public Guid CompanyId { get; set; }
    public HrisCompany Company { get; set; } = null!;

    public decimal KesehatanEmployerRate { get; set; } = 0.04m;    // 4%
    public decimal KesehatanEmployeeRate { get; set; } = 0.01m;    // 1%
    public decimal KesehatanWageCap { get; set; } = 12_000_000m;

    public decimal JkkEmployerRate { get; set; } = 0.0024m;        // 0.24% (very low risk office)
    public decimal JkmEmployerRate { get; set; } = 0.0030m;        // 0.30%
    public decimal JhtEmployerRate { get; set; } = 0.037m;         // 3.7%
    public decimal JhtEmployeeRate { get; set; } = 0.02m;          // 2.0%

    public decimal JpEmployerRate { get; set; } = 0.02m;           // 2.0%
    public decimal JpEmployeeRate { get; set; } = 0.01m;           // 1.0%
    public decimal JpWageCap { get; set; } = 10_547_400m;

    public bool IsActive { get; set; } = true;
}

public class HrisPayrollPeriod : AuditableEntity<Guid>
{
    public Guid CompanyId { get; set; }
    public HrisCompany Company { get; set; } = null!;

    public string PeriodCode { get; set; } = string.Empty; // e.g. 2026-11
    public string PeriodName { get; set; } = string.Empty; // e.g. November 2026
    public int Year { get; set; }
    public int Month { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public DateTime PayDate { get; set; }
    public bool IsClosed { get; set; }
}

// =========================================================================
// 7B. APPROVABLE PAYROLL RUN & ITEMIZED PAYSLIPS (MenuCode: HR_PAYROLL_RUNS)
// =========================================================================
public class HrisPayrollRun : ApprovableEntity<Guid>
{
    public Guid CompanyId { get; set; }
    public HrisCompany Company { get; set; } = null!;

    public Guid PayrollPeriodId { get; set; }
    public HrisPayrollPeriod PayrollPeriod { get; set; } = null!;

    public int EmployeeCount { get; set; }
    public decimal TotalGrossSalary { get; set; }
    public decimal TotalAllowances { get; set; }
    public decimal TotalOvertimePay { get; set; }
    public decimal TotalReimbursements { get; set; }
    public decimal TotalBpjsEmployee { get; set; }
    public decimal TotalBpjsEmployer { get; set; }
    public decimal TotalPph21Tax { get; set; }
    public decimal TotalLoanDeductions { get; set; }
    public decimal TotalNetTakeHomePay { get; set; }
    public string? Notes { get; set; }
    public bool IsFinalizedToLedgers { get; set; }

    public ICollection<HrisPayrollSlip> Slips { get; set; } = [];
}

public class HrisPayrollSlip : AuditableEntity<Guid>
{
    public Guid PayrollRunId { get; set; }
    public HrisPayrollRun PayrollRun { get; set; } = null!;

    public Guid EmployeeId { get; set; }
    public HrisEmployee Employee { get; set; } = null!;

    public string PayslipNo { get; set; } = string.Empty;
    public string TaxStatus { get; set; } = "TK/0";
    public string TerCategory { get; set; } = "A"; // A | B | C (PP 58/2023)
    public decimal TerRatePercent { get; set; }

    public decimal BasicSalary { get; set; }
    public decimal TotalAllowances { get; set; }
    public decimal OvertimePay { get; set; }
    public decimal Reimbursements { get; set; }
    public decimal TaxableGross { get; set; }

    public decimal BpjsKesehatanEmployee { get; set; }
    public decimal BpjsJhtEmployee { get; set; }
    public decimal BpjsJpEmployee { get; set; }
    public decimal BpjsEmployerTotal { get; set; }
    public decimal Pph21Tax { get; set; }
    public decimal LoanDeduction { get; set; }

    public decimal TotalEarnings { get; set; }
    public decimal TotalDeductions { get; set; }
    public decimal NetTakeHomePay { get; set; }

    public string? BankName { get; set; }
    public string? BankAccountNo { get; set; }

    public ICollection<HrisPayrollDetail> Details { get; set; } = [];
}

public class HrisPayrollDetail : BaseEntity<Guid>
{
    public Guid PayrollSlipId { get; set; }
    public HrisPayrollSlip PayrollSlip { get; set; } = null!;

    public string ComponentCode { get; set; } = string.Empty;
    public string ComponentName { get; set; } = string.Empty;
    public string ComponentType { get; set; } = "Earning"; // Earning | Deduction | EmployerContribution | Reimbursement
    public bool IsTaxable { get; set; }
    public decimal Amount { get; set; }
    public string? CalculationNote { get; set; }
}

// =========================================================================
// 7C. APPROVABLE EMPLOYEE LOANS (MenuCode: HR_LOANS)
// =========================================================================
public class HrisEmployeeLoan : ApprovableEntity<Guid>
{
    public Guid EmployeeId { get; set; }
    public HrisEmployee Employee { get; set; } = null!;

    public Guid CompanyId { get; set; }
    public HrisCompany Company { get; set; } = null!;

    public string LoanType { get; set; } = "CashAdvance"; // CashAdvance | MedicalLoan | EducationLoan | HousingLoan
    public decimal PrincipalAmount { get; set; }
    public int TenorMonths { get; set; } = 6;
    public decimal MonthlyInstallment { get; set; }
    public decimal RemainingBalance { get; set; }
    public DateTime StartDeductionDate { get; set; }
    public string Reason { get; set; } = string.Empty;
}

public class HrisLoanInstallment : BaseEntity<Guid>
{
    public Guid EmployeeLoanId { get; set; }
    public HrisEmployeeLoan EmployeeLoan { get; set; } = null!;

    public Guid PayrollRunId { get; set; }
    public int InstallmentNo { get; set; }
    public decimal AmountPaid { get; set; }
    public decimal BalanceAfter { get; set; }
    public DateTime PaidAt { get; set; } = DateTime.UtcNow;
}

// =========================================================================
// 16. TRAVEL & EXPENSE CLAIMS (MenuCode: HR_EXPENSES)
// =========================================================================
public class HrisExpenseCategory : AuditableEntity<Guid>
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public bool IsReimbursable { get; set; } = true;
    public decimal? MaxLimitPerClaim { get; set; }
    public bool IsActive { get; set; } = true;
}

public class HrisExpenseClaim : ApprovableEntity<Guid>
{
    public Guid EmployeeId { get; set; }
    public HrisEmployee Employee { get; set; } = null!;

    public Guid CompanyId { get; set; }
    public HrisCompany Company { get; set; } = null!;

    public Guid ExpenseCategoryId { get; set; }
    public HrisExpenseCategory ExpenseCategory { get; set; } = null!;

    public DateTime ExpenseDate { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Destination { get; set; }
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "IDR";
    public string? ReceiptUrl { get; set; }
    public string? Notes { get; set; }
    public bool IsPaidInPayroll { get; set; }
    public Guid? PaidInPayrollRunId { get; set; }
}
