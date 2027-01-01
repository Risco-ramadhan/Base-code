using EnterpriseBase.Domain.Common;

namespace EnterpriseBase.Domain.Entities;

// =============================================================================
// 1. Salary Components, Effective-Dated Compensation & Recurring Adjustments
// =============================================================================
public class HrisSalaryComponent : AuditableEntity<Guid>
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string ComponentType { get; set; } = "Earning"; // Earning | Deduction | EmployerContribution | BenefitInKind
    public string CalculationType { get; set; } = "FixedAmount"; // FixedAmount | PercentageOfBase | Formula | SystemAuto
    public string? FormulaExpression { get; set; }
    public bool IsFixedWage { get; set; }
    public bool IsTaxablePph21 { get; set; } = true;
    public string TaxIncomeCategory { get; set; } = "Regular"; // Regular | Irregular
    public bool IsBpjsBase { get; set; }
    public bool IsProrated { get; set; } = true;
    public string? GlAccountDebit { get; set; }
    public string? GlAccountCredit { get; set; }
    public int SortOrder { get; set; } = 100;
    public bool IsSystemComponent { get; set; }
    public bool IsActive { get; set; } = true;
}

public class HrisEmployeeCompensation : AuditableEntity<Guid>
{
    public Guid EmployeeId { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public string ChangeReason { get; set; } = "Initial"; // Initial | AnnualReview | Promotion | Adjustment
    public string TaxCalculationMethod { get; set; } = "Gross"; // Gross | GrossUp | Net
    public bool IsNpwpRegistered { get; set; } = true;
    public int JkkRiskGroup { get; set; } = 1; // 1..5
    public bool ParticipatesBpjsKesehatan { get; set; } = true;
    public bool ParticipatesBpjsJht { get; set; } = true;
    public bool ParticipatesBpjsJp { get; set; } = true;
    public string Currency { get; set; } = "IDR";
    public string? Notes { get; set; }
}

public class HrisEmployeeCompensationLine : BaseEntity<Guid>
{
    public Guid CompensationId { get; set; }
    public Guid SalaryComponentId { get; set; }
    public decimal Amount { get; set; }
    public string? CustomFormulaOverride { get; set; }
}

public class HrisEmployeeRecurringAdjustment : AuditableEntity<Guid>
{
    public Guid EmployeeId { get; set; }
    public Guid SalaryComponentId { get; set; }
    public decimal Amount { get; set; }
    public string StartYearMonth { get; set; } = string.Empty; // yyyy-MM
    public string? EndYearMonth { get; set; } // yyyy-MM
    public int? RemainingInstallments { get; set; }
    public string? Notes { get; set; }
    public bool IsActive { get; set; } = true;
}

// =============================================================================
// 2. Effective-Dated Statutory Rules (PPh 21 TER, Pasal 17, PTKP, BPJS)
// =============================================================================
public class HrisStatutoryRuleVersion : AuditableEntity<Guid>
{
    public string CountryCode { get; set; } = "ID";
    public string RuleCategory { get; set; } = "PPH21_TER"; // PPH21_TER | PPH21_PASAL17 | BPJS_RATES | PTKP_TABLE
    public string VersionCode { get; set; } = string.Empty;
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public string ConfigJson { get; set; } = "{}";
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
}

// =============================================================================
// 3. Payroll Periods, Runs, Ad-Hoc Inputs & Immutable Payslip Snapshots
// =============================================================================
public class HrisPayrollPeriod : AuditableEntity<Guid>
{
    public string Code { get; set; } = string.Empty; // 2027-01
    public string Name { get; set; } = string.Empty;
    public int Year { get; set; }
    public int Month { get; set; }
    public DateOnly AttendanceStartDate { get; set; }
    public DateOnly AttendanceEndDate { get; set; }
    public DateOnly PayDate { get; set; }
    public bool IsClosed { get; set; }
}

public class HrisPayrollRun : ApprovableEntity<Guid>
{
    public Guid PayrollPeriodId { get; set; }
    public Guid? LegalEntityId { get; set; }
    public string RunType { get; set; } = "Monthly"; // Monthly | THR | SeverancePkwt | OffCycle
    public string RunStatus { get; set; } = "Draft"; // Draft | Calculated | PendingApproval | Approved | Locked | Void
    public int EmployeeCount { get; set; }
    public decimal TotalGrossEarnings { get; set; }
    public decimal TotalDeductions { get; set; }
    public decimal TotalPph21 { get; set; }
    public decimal TotalEmployerContributions { get; set; }
    public decimal TotalNetPay { get; set; }
    public DateTime? CalculatedAtUtc { get; set; }
    public DateTime? LockedAtUtc { get; set; }
    public string? LockedBy { get; set; }
    public string? Notes { get; set; }
}

public class HrisPayrollRunAdHocInput : AuditableEntity<Guid>
{
    public Guid PayrollRunId { get; set; }
    public Guid EmployeeId { get; set; }
    public Guid SalaryComponentId { get; set; }
    public decimal Amount { get; set; }
    public string? Notes { get; set; }
}

public class HrisPayrollRunItem : BaseEntity<Guid>
{
    public Guid PayrollRunId { get; set; }
    public Guid EmployeeId { get; set; }
    public string EmployeeNumber { get; set; } = string.Empty;
    public string EmployeeName { get; set; } = string.Empty;
    public string? LegalEntityName { get; set; }
    public string? OrgUnitName { get; set; }
    public string? CostCenterCode { get; set; }
    public string? JobPositionTitle { get; set; }
    public string PtkpStatus { get; set; } = "TK/0";
    public string? TaxId { get; set; }
    public string? BankName { get; set; }
    public string? BankAccountNumber { get; set; }
    public string? BankAccountHolder { get; set; }
    public string TaxCalculationMethod { get; set; } = "Gross";
    public string TerCategory { get; set; } = "A"; // A | B | C | Pasal17
    public decimal TerRatePercent { get; set; }
    public decimal ProrateFactor { get; set; } = 1m;
    public int AttendanceDays { get; set; }
    public int AbsentDays { get; set; }
    public decimal UnpaidLeaveDays { get; set; }
    public int LateMinutes { get; set; }
    public decimal OvertimeIndexUnits { get; set; }
    public int OvertimeMealCount { get; set; }
    public int RetroDeltaCount { get; set; }
    public decimal BasicSalary { get; set; }
    public decimal FixedAllowances { get; set; }
    public decimal VariableEarnings { get; set; }
    public decimal OvertimePay { get; set; }
    public decimal RetroPay { get; set; }
    public decimal TaxAllowanceGrossUp { get; set; }
    public decimal TaxableGross { get; set; }
    public decimal GrossEarnings { get; set; }
    public decimal BpjsKesEmployee { get; set; }
    public decimal BpjsJhtEmployee { get; set; }
    public decimal BpjsJpEmployee { get; set; }
    public decimal Pph21Amount { get; set; }
    public decimal OtherDeductions { get; set; }
    public decimal TotalDeductions { get; set; }
    public decimal BpjsKesEmployer { get; set; }
    public decimal BpjsJkkEmployer { get; set; }
    public decimal BpjsJkmEmployer { get; set; }
    public decimal BpjsJhtEmployer { get; set; }
    public decimal BpjsJpEmployer { get; set; }
    public decimal TotalEmployerContributions { get; set; }
    public decimal NetPay { get; set; }
    public decimal YtdGrossBefore { get; set; }
    public decimal YtdPph21Before { get; set; }
    public string? CalculationTraceJson { get; set; }
}

public class HrisPayrollRunItemLine : BaseEntity<Guid>
{
    public Guid PayrollRunItemId { get; set; }
    public Guid? SalaryComponentId { get; set; }
    public string ComponentCode { get; set; } = string.Empty;
    public string ComponentName { get; set; } = string.Empty;
    public string ComponentType { get; set; } = "Earning";
    public decimal Amount { get; set; }
    public bool IsTaxablePph21 { get; set; }
    public string? GlAccountDebit { get; set; }
    public string? GlAccountCredit { get; set; }
    public string? FormulaNote { get; set; }
}

// =============================================================================
// 4. Bank Disbursement Templates & GL Journal Snapshot Lines
// =============================================================================
public class HrisBankExportTemplate : AuditableEntity<Guid>
{
    public string Code { get; set; } = string.Empty;
    public string BankName { get; set; } = string.Empty;
    public string Delimiter { get; set; } = ",";
    public bool IncludeHeader { get; set; } = true;
    public string ColumnsConfigJson { get; set; } = "[]";
    public bool IsDefault { get; set; }
}

public class HrisPayrollGlJournalLine : BaseEntity<Guid>
{
    public Guid PayrollRunId { get; set; }
    public Guid? LegalEntityId { get; set; }
    public string? CostCenterCode { get; set; }
    public string AccountCode { get; set; } = string.Empty;
    public string AccountName { get; set; } = string.Empty;
    public string EntryType { get; set; } = "Debit"; // Debit | Credit
    public decimal Amount { get; set; }
    public string? Description { get; set; }
}
