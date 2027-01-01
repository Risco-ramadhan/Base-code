using EnterpriseBase.Application.Common.CQRS;
using EnterpriseBase.Domain.Entities;

namespace EnterpriseBase.Application.Features.HrisPayroll;

// =============================================================================
// 1. Salary Components & Safe Formula Preview
// =============================================================================
public sealed record GetSalaryComponentsQuery(bool IncludeInactive = true) : IQuery<IReadOnlyList<SalaryComponentDto>>;

public sealed record SaveSalaryComponentCommand(
    Guid? Id,
    string Code,
    string Name,
    string ComponentType,
    string CalculationType,
    string? FormulaExpression,
    bool IsFixedWage,
    bool IsTaxablePph21,
    string TaxIncomeCategory,
    bool IsBpjsBase,
    bool IsProrated,
    string? GlAccountDebit,
    string? GlAccountCredit,
    int SortOrder,
    bool IsActive = true) : ICommand<SalaryComponentDto>;

public sealed record DeleteSalaryComponentCommand(Guid Id) : ICommand<bool>;

public sealed record PreviewFormulaQuery(
    string FormulaExpression,
    Dictionary<string, decimal>? Variables = null) : IQuery<FormulaPreviewResultDto>;

public sealed record FormulaPreviewResultDto(
    bool IsValid,
    decimal Result,
    string? ErrorMessage,
    IReadOnlyList<string> AvailableVariables);

public sealed record SalaryComponentDto(
    Guid Id,
    string Code,
    string Name,
    string ComponentType,
    string CalculationType,
    string? FormulaExpression,
    bool IsFixedWage,
    bool IsTaxablePph21,
    string TaxIncomeCategory,
    bool IsBpjsBase,
    bool IsProrated,
    string? GlAccountDebit,
    string? GlAccountCredit,
    int SortOrder,
    bool IsSystemComponent,
    bool IsActive);

// =============================================================================
// 2. Statutory Rule Versions & Interactive PPh 21 / BPJS Simulator
// =============================================================================
public sealed record GetStatutoryRulesQuery(string? RuleCategory = null) : IQuery<IReadOnlyList<StatutoryRuleVersionDto>>;

public sealed record SaveStatutoryRuleCommand(
    Guid? Id,
    string CountryCode,
    string RuleCategory,
    string VersionCode,
    DateOnly EffectiveFrom,
    DateOnly? EffectiveTo,
    string ConfigJson,
    string? Description,
    bool IsActive = true) : ICommand<StatutoryRuleVersionDto>;

public sealed record SimulatePph21Query(
    decimal FixedWage,
    decimal VariableTaxableEarnings,
    string PtkpStatus,
    string TaxCalculationMethod, // Gross | GrossUp | Net
    int JkkRiskGroup = 1,
    bool IsFinalTaxPeriod = false,
    int MonthsWorkedInYear = 12,
    decimal YtdGrossBefore = 0m,
    decimal YtdJhtJpEmployeeBefore = 0m,
    decimal YtdPph21PaidBefore = 0m,
    DateOnly? AsOfDate = null) : IQuery<Pph21SimulationResultDto>;

public sealed record Pph21SimulationResultDto(
    string TerCategory,
    decimal TerRatePercent,
    decimal BpjsKesEmployee,
    decimal BpjsJhtEmployee,
    decimal BpjsJpEmployee,
    decimal BpjsKesEmployer,
    decimal BpjsJkkEmployer,
    decimal BpjsJkmEmployer,
    decimal BpjsJhtEmployer,
    decimal BpjsJpEmployer,
    decimal TaxAllowanceGrossUp,
    decimal TaxableGross,
    decimal Pph21Amount,
    decimal EstimatedNetPay,
    string CalculationSummary);

public sealed record StatutoryRuleVersionDto(
    Guid Id,
    string CountryCode,
    string RuleCategory,
    string VersionCode,
    DateOnly EffectiveFrom,
    DateOnly? EffectiveTo,
    string ConfigJson,
    string? Description,
    bool IsActive);

// =============================================================================
// 3. Employee Compensation (SCD Type-2) & Recurring Adjustments
// =============================================================================
public sealed record GetEmployeeCompensationsQuery(string? Search = null) : IQuery<IReadOnlyList<EmployeeCompensationSummaryDto>>;
public sealed record GetEmployeeCompensationHistoryQuery(Guid EmployeeId) : IQuery<IReadOnlyList<EmployeeCompensationDetailDto>>;

public sealed record CompensationLineInputDto(Guid SalaryComponentId, decimal Amount, string? CustomFormulaOverride = null);

public sealed record SaveEmployeeCompensationCommand(
    Guid EmployeeId,
    DateOnly EffectiveFrom,
    string ChangeReason,
    string TaxCalculationMethod,
    bool IsNpwpRegistered,
    int JkkRiskGroup,
    bool ParticipatesBpjsKesehatan,
    bool ParticipatesBpjsJht,
    bool ParticipatesBpjsJp,
    string Currency,
    string? Notes,
    IReadOnlyList<CompensationLineInputDto> Lines) : ICommand<EmployeeCompensationDetailDto>;

public sealed record EmployeeCompensationSummaryDto(
    Guid EmployeeId,
    string EmployeeNumber,
    string EmployeeName,
    string? OrgUnitName,
    string? JobPositionTitle,
    string? PtkpStatus,
    Guid? CurrentCompensationId,
    DateOnly? EffectiveFrom,
    string TaxCalculationMethod,
    int JkkRiskGroup,
    decimal BasicSalary,
    decimal FixedAllowances,
    decimal TotalFixedWage,
    bool ParticipatesBpjsKesehatan,
    bool ParticipatesBpjsJht,
    bool ParticipatesBpjsJp);

public sealed record EmployeeCompensationLineDto(
    Guid SalaryComponentId,
    string ComponentCode,
    string ComponentName,
    string ComponentType,
    bool IsFixedWage,
    decimal Amount,
    string? CustomFormulaOverride);

public sealed record EmployeeCompensationDetailDto(
    Guid Id,
    Guid EmployeeId,
    DateOnly EffectiveFrom,
    DateOnly? EffectiveTo,
    string ChangeReason,
    string TaxCalculationMethod,
    bool IsNpwpRegistered,
    int JkkRiskGroup,
    bool ParticipatesBpjsKesehatan,
    bool ParticipatesBpjsJht,
    bool ParticipatesBpjsJp,
    string Currency,
    string? Notes,
    bool IsCurrent,
    IReadOnlyList<EmployeeCompensationLineDto> Lines);

public sealed record GetRecurringAdjustmentsQuery(Guid? EmployeeId = null) : IQuery<IReadOnlyList<RecurringAdjustmentDto>>;
public sealed record CreateRecurringAdjustmentCommand(
    Guid EmployeeId,
    Guid SalaryComponentId,
    decimal Amount,
    string StartYearMonth,
    string? EndYearMonth,
    int? RemainingInstallments,
    string? Notes) : ICommand<RecurringAdjustmentDto>;
public sealed record DeleteRecurringAdjustmentCommand(Guid Id) : ICommand<bool>;

public sealed record RecurringAdjustmentDto(
    Guid Id,
    Guid EmployeeId,
    string EmployeeNumber,
    string EmployeeName,
    Guid SalaryComponentId,
    string ComponentCode,
    string ComponentName,
    string ComponentType,
    decimal Amount,
    string StartYearMonth,
    string? EndYearMonth,
    int? RemainingInstallments,
    string? Notes,
    bool IsActive);

// =============================================================================
// 4. Payroll Periods, Runs, Ad-Hoc Inputs, Payslips, GL & Exports
// =============================================================================
public sealed record GetPayrollPeriodsQuery : IQuery<IReadOnlyList<PayrollPeriodDto>>;
public sealed record SavePayrollPeriodCommand(
    Guid? Id,
    string Code,
    string Name,
    int Year,
    int Month,
    DateOnly AttendanceStartDate,
    DateOnly AttendanceEndDate,
    DateOnly PayDate,
    bool IsClosed = false) : ICommand<PayrollPeriodDto>;

public sealed record PayrollPeriodDto(
    Guid Id,
    string Code,
    string Name,
    int Year,
    int Month,
    DateOnly AttendanceStartDate,
    DateOnly AttendanceEndDate,
    DateOnly PayDate,
    bool IsClosed);

public sealed record GetPayrollRunsQuery : IQuery<IReadOnlyList<PayrollRunDto>>;
public sealed record GetPayrollRunDetailQuery(Guid Id) : IQuery<PayrollRunDetailDto>;
public sealed record CreatePayrollRunCommand(
    Guid PayrollPeriodId,
    Guid? LegalEntityId,
    string RunType, // Monthly | THR | SeverancePkwt | OffCycle
    string? Notes) : ICommand<PayrollRunDto>;

public sealed record CalculatePayrollRunCommand(Guid RunId) : ICommand<PayrollRunDetailDto>;
public sealed record AddAdHocInputCommand(Guid PayrollRunId, Guid EmployeeId, Guid SalaryComponentId, decimal Amount, string? Notes) : ICommand<AdHocInputDto>;
public sealed record DeleteAdHocInputCommand(Guid InputId) : ICommand<bool>;
public sealed record SubmitPayrollRunCommand(Guid RunId) : ICommand<PayrollRunDto>;
public sealed record ActOnPayrollRunCommand(Guid RunId, string Decision, string? Comments) : ICommand<PayrollRunDto>;
public sealed record LockPayrollRunCommand(Guid RunId) : ICommand<PayrollRunDto>;
public sealed record VoidPayrollRunCommand(Guid RunId, string Reason) : ICommand<PayrollRunDto>;

public sealed record PayrollRunDto(
    Guid Id,
    string DocumentNumber,
    Guid PayrollPeriodId,
    string PeriodCode,
    string PeriodName,
    DateOnly PayDate,
    Guid? LegalEntityId,
    string? LegalEntityName,
    string RunType,
    string RunStatus,
    int EmployeeCount,
    decimal TotalGrossEarnings,
    decimal TotalDeductions,
    decimal TotalPph21,
    decimal TotalEmployerContributions,
    decimal TotalNetPay,
    DateTime? CalculatedAtUtc,
    DateTime? LockedAtUtc,
    string? LockedBy,
    string? Notes,
    ApprovalStatus ApprovalStatus,
    int CurrentStepOrder,
    int TotalSteps,
    Guid? ApprovalInstanceId,
    string? StatusRemarks,
    bool CanCurrentUserApprove);

public sealed record AdHocInputDto(
    Guid Id,
    Guid PayrollRunId,
    Guid EmployeeId,
    string EmployeeNumber,
    string EmployeeName,
    Guid SalaryComponentId,
    string ComponentCode,
    string ComponentName,
    string ComponentType,
    decimal Amount,
    string? Notes);

public sealed record PayrollRunItemLineDto(
    Guid Id,
    string ComponentCode,
    string ComponentName,
    string ComponentType,
    decimal Amount,
    bool IsTaxablePph21,
    string? GlAccountDebit,
    string? GlAccountCredit,
    string? FormulaNote);

public sealed record PayrollRunItemDto(
    Guid Id,
    Guid PayrollRunId,
    Guid EmployeeId,
    string EmployeeNumber,
    string EmployeeName,
    string? LegalEntityName,
    string? OrgUnitName,
    string? CostCenterCode,
    string? JobPositionTitle,
    string PtkpStatus,
    string? TaxId,
    string? BankName,
    string? BankAccountNumber,
    string? BankAccountHolder,
    string TaxCalculationMethod,
    string TerCategory,
    decimal TerRatePercent,
    decimal ProrateFactor,
    int AttendanceDays,
    int AbsentDays,
    decimal UnpaidLeaveDays,
    int LateMinutes,
    decimal OvertimeIndexUnits,
    int OvertimeMealCount,
    int RetroDeltaCount,
    decimal BasicSalary,
    decimal FixedAllowances,
    decimal VariableEarnings,
    decimal OvertimePay,
    decimal RetroPay,
    decimal TaxAllowanceGrossUp,
    decimal GrossEarnings,
    decimal BpjsKesEmployee,
    decimal BpjsJhtEmployee,
    decimal BpjsJpEmployee,
    decimal Pph21Amount,
    decimal OtherDeductions,
    decimal TotalDeductions,
    decimal BpjsKesEmployer,
    decimal BpjsJkkEmployer,
    decimal BpjsJkmEmployer,
    decimal BpjsJhtEmployer,
    decimal BpjsJpEmployer,
    decimal TotalEmployerContributions,
    decimal NetPay,
    decimal YtdGrossBefore,
    decimal YtdPph21Before,
    string? CalculationTraceJson,
    IReadOnlyList<PayrollRunItemLineDto> Lines);

public sealed record PayrollGlJournalLineDto(
    Guid Id,
    Guid? LegalEntityId,
    string? CostCenterCode,
    string AccountCode,
    string AccountName,
    string EntryType,
    decimal Amount,
    string? Description);

public sealed record PayrollRunDetailDto(
    PayrollRunDto Run,
    IReadOnlyList<PayrollRunItemDto> Items,
    IReadOnlyList<AdHocInputDto> AdHocInputs,
    IReadOnlyList<PayrollGlJournalLineDto> GlLines,
    decimal GlTotalDebit,
    decimal GlTotalCredit,
    bool IsGlBalanced,
    int UnlockedAttendanceCount = 0,
    int UnappliedRetroDeltaCount = 0,
    decimal? PreviousRunNetPay = null,
    decimal? NetPayVariancePercent = null);

// ESS Payslips
public sealed record GetMyPayslipsQuery : IQuery<IReadOnlyList<MyPayslipSummaryDto>>;
public sealed record GetPayslipDetailQuery(Guid RunId, Guid ItemId) : IQuery<PayrollRunItemDto>;
public sealed record GetPayslipHtmlQuery(Guid RunId, Guid ItemId) : IQuery<string>;

public sealed record MyPayslipSummaryDto(
    Guid RunId,
    Guid ItemId,
    string PeriodCode,
    string PeriodName,
    string RunType,
    DateOnly PayDate,
    decimal GrossEarnings,
    decimal TotalDeductions,
    decimal Pph21Amount,
    decimal NetPay);

// Bank & Coretax & GL Exports
public sealed record GetBankExportTemplatesQuery : IQuery<IReadOnlyList<BankExportTemplateDto>>;
public sealed record ExportBankCsvQuery(Guid RunId, string? TemplateCode = null) : IQuery<CsvExportFileDto>;
public sealed record ExportCoretaxCsvQuery(Guid RunId) : IQuery<CsvExportFileDto>;
public sealed record ExportGlCsvQuery(Guid RunId) : IQuery<CsvExportFileDto>;

public sealed record BankExportTemplateDto(
    Guid Id,
    string Code,
    string BankName,
    string Delimiter,
    bool IncludeHeader,
    string ColumnsConfigJson,
    bool IsDefault);

public sealed record CsvExportFileDto(string FileName, string ContentType, string Content);
