using EnterpriseBase.Application.Common.CQRS;
using EnterpriseBase.Domain.Entities;

namespace EnterpriseBase.Application.Features.Hris;

// =========================================================================
// 1. EMPLOYEE BENEFITS ENROLLMENT (ERD BLOCK 8)
// =========================================================================
public sealed record GetBenefitsOverviewQuery(
    Guid? CompanyId = null,
    ApprovalStatus? Status = null) : IQuery<BenefitsOverviewDto>;

public sealed record CreateBenefitPlanCommand(
    string Code,
    string Name,
    string BenefitType,
    string Provider,
    string? Description) : ICommand<BenefitPlanDto>;

public sealed record CreateBenefitEnrollmentCommand(
    Guid EmployeeId,
    Guid BenefitCoverageId,
    DateTime EffectiveFrom,
    DateTime? EffectiveTo,
    int DependentCount,
    string? PolicyNumber,
    string? Notes,
    bool SubmitImmediately = false) : ICommand<BenefitEnrollmentItemDto>;

public sealed record DeleteBenefitEnrollmentCommand(Guid Id) : ICommand<bool>;
public sealed record SubmitBenefitEnrollmentCommand(Guid Id, string? Notes) : ICommand<BenefitEnrollmentItemDto>;
public sealed record ApproveBenefitEnrollmentCommand(Guid Id, string? Comments) : ICommand<BenefitEnrollmentItemDto>;
public sealed record RejectBenefitEnrollmentCommand(Guid Id, string Comments) : ICommand<BenefitEnrollmentItemDto>;
public sealed record VoidBenefitEnrollmentCommand(Guid Id, string Reason) : ICommand<BenefitEnrollmentItemDto>;

public sealed record BenefitCoverageDto(
    Guid Id,
    Guid BenefitPlanId,
    string PlanCode,
    string PlanName,
    string BenefitType,
    string Provider,
    string Code,
    string Name,
    decimal AnnualLimitAmount,
    decimal MonthlyEmployerCost,
    decimal MonthlyEmployeeShare);

public sealed record BenefitPlanDto(
    Guid Id,
    string Code,
    string Name,
    string BenefitType,
    string Provider,
    string? Description,
    bool IsActive,
    IReadOnlyList<BenefitCoverageDto> Coverages);

public sealed record BenefitEnrollmentItemDto(
    Guid Id,
    string DocumentNumber,
    Guid CompanyId,
    string CompanyName,
    Guid EmployeeId,
    string EmployeeNo,
    string EmployeeName,
    Guid BenefitCoverageId,
    string PlanName,
    string BenefitType,
    string Provider,
    string CoverageName,
    decimal AnnualLimitAmount,
    DateTime EffectiveFrom,
    DateTime? EffectiveTo,
    int DependentCount,
    decimal MonthlyEmployerCost,
    decimal MonthlyEmployeeShare,
    string? PolicyNumber,
    string? Notes,
    ApprovalStatus ApprovalStatus,
    int CurrentStepOrder,
    int TotalSteps,
    Guid? ApprovalInstanceId,
    string? StatusRemarks,
    bool CanCurrentUserApprove);

public sealed record BenefitsOverviewDto(
    IReadOnlyList<BenefitPlanDto> Plans,
    IReadOnlyList<BenefitCoverageDto> Coverages,
    IReadOnlyList<BenefitEnrollmentItemDto> Enrollments,
    WorkflowStatusCountsDto EnrollmentCounts,
    decimal TotalMonthlyEmployerCost,
    decimal TotalMonthlyEmployeeShare,
    bool MenuRequiresApproval,
    int MenuApprovalStepsCount);

// =========================================================================
// 2. EXECUTIVE HRIS ANALYTICS DASHBOARD
// =========================================================================
public sealed record GetHrisAnalyticsQuery(Guid? CompanyId = null) : IQuery<HrisAnalyticsDto>;

public sealed record CompanyHeadcountMetricDto(
    Guid CompanyId,
    string CompanyCode,
    string CompanyName,
    int ActiveEmployees,
    decimal MonthlyFixedPayroll);

public sealed record BreakdownBucketDto(string Label, int Count, decimal Percentage);

public sealed record HrisAnalyticsDto(
    int TotalCompanies,
    int TotalActiveEmployees,
    decimal TotalMonthlyFixedPayroll,
    decimal LatestPayrollNetThp,
    decimal LatestPayrollPph21,
    decimal LatestPayrollBpjsTotal,
    decimal ActiveLoanPortfolio,
    decimal PendingExpenseClaimsAmount,
    decimal MonthlyBenefitsEmployerCost,
    int ActiveBenefitEnrollments,
    int TotalAttendanceRecords,
    int LateAttendanceCount,
    decimal TotalOvertimeHours,
    int PendingLeaveRequests,
    int OpenJobVacancies,
    int ActiveCandidatesInPipeline,
    decimal AverageAppraisalScore,
    int CompletedTrainingsCount,
    int ActiveTrainingEnrollments,
    int ExpiringSoonDocumentsCount,
    int ExpiredDocumentsCount,
    int TotalPendingApprovals,
    IReadOnlyList<CompanyHeadcountMetricDto> CompanyMetrics,
    IReadOnlyList<BreakdownBucketDto> DepartmentBreakdown,
    IReadOnlyList<BreakdownBucketDto> RecruitmentFunnel,
    IReadOnlyList<BreakdownBucketDto> RatingDistribution);

// =========================================================================
// 3. PAYROLL BANK TRANSFER CSV EXPORT
// =========================================================================
public sealed record ExportPayrollBankCsvQuery(Guid PayrollRunId) : IQuery<PayrollCsvExportDto>;

public sealed record PayrollCsvExportDto(
    string FileName,
    string ContentType,
    string CsvContent,
    int RowCount,
    decimal TotalTransferAmount);
