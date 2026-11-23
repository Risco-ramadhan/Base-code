using EnterpriseBase.Application.Common.CQRS;
using EnterpriseBase.Application.Common.Models;
using EnterpriseBase.Domain.Entities;

namespace EnterpriseBase.Application.Features.Hris;

// =========================================================================
// 1. RECRUITMENT & APPLICANT TRACKING (ATS)
// =========================================================================
public sealed record GetRecruitmentOverviewQuery(
    Guid? CompanyId = null,
    ApprovalStatus? Status = null,
    string? Search = null) : IQuery<RecruitmentOverviewDto>;

public sealed record CreateJobVacancyCommand(
    Guid CompanyId,
    Guid DepartmentId,
    Guid PositionId,
    string Title,
    int HeadcountNeeded,
    decimal? SalaryRangeMin,
    decimal? SalaryRangeMax,
    string EmploymentType,
    DateTime TargetHireDate,
    string? Description,
    bool SubmitImmediately = false) : ICommand<JobVacancyItemDto>;

public sealed record DeleteJobVacancyCommand(Guid Id) : ICommand<bool>;
public sealed record SubmitJobVacancyCommand(Guid Id, string? Notes) : ICommand<JobVacancyItemDto>;
public sealed record ApproveJobVacancyCommand(Guid Id, string? Comments) : ICommand<JobVacancyItemDto>;
public sealed record RejectJobVacancyCommand(Guid Id, string Comments) : ICommand<JobVacancyItemDto>;
public sealed record VoidJobVacancyCommand(Guid Id, string Reason) : ICommand<JobVacancyItemDto>;

public sealed record CreateApplicantCommand(
    Guid JobVacancyId,
    string FullName,
    string Email,
    string? PhoneNumber,
    string Source,
    decimal? ExpectedSalary,
    string? Notes) : ICommand<ApplicantItemDto>;

public sealed record MoveApplicantStageCommand(
    Guid ApplicantId,
    Guid TargetStageId,
    int? RatingScore,
    decimal? OfferedSalary,
    string? Notes) : ICommand<ApplicantItemDto>;

public sealed record ConvertApplicantToEmployeeCommand(
    Guid ApplicantId,
    string EmployeeNo,
    DateTime JoinDate,
    decimal InitialBasicSalary) : ICommand<ApplicantItemDto>;

public sealed record RecruitmentStageDto(
    Guid Id,
    string Code,
    string Name,
    int SortOrder,
    string Color,
    bool IsFinalHired,
    bool IsFinalRejected);

public sealed record JobVacancyItemDto(
    Guid Id,
    string DocumentNumber,
    Guid CompanyId,
    string CompanyName,
    Guid DepartmentId,
    string DepartmentName,
    Guid PositionId,
    string PositionName,
    string Title,
    int HeadcountNeeded,
    int HiredCount,
    int ApplicantCount,
    decimal? SalaryRangeMin,
    decimal? SalaryRangeMax,
    string EmploymentType,
    DateTime TargetHireDate,
    string? Description,
    string VacancyStatus,
    ApprovalStatus ApprovalStatus,
    int CurrentStepOrder,
    int TotalSteps,
    Guid? ApprovalInstanceId,
    string? StatusRemarks,
    bool CanCurrentUserApprove);

public sealed record ApplicantItemDto(
    Guid Id,
    Guid JobVacancyId,
    string VacancyTitle,
    string CompanyName,
    Guid CurrentStageId,
    string StageCode,
    string StageName,
    string StageColor,
    bool IsFinalHired,
    string ApplicantNo,
    string FullName,
    string Email,
    string? PhoneNumber,
    string Source,
    decimal? ExpectedSalary,
    decimal? OfferedSalary,
    int? RatingScore,
    string? Notes,
    DateTime AppliedAt,
    Guid? ConvertedEmployeeId);

public sealed record RecruitmentOverviewDto(
    IReadOnlyList<RecruitmentStageDto> Stages,
    IReadOnlyList<JobVacancyItemDto> Vacancies,
    IReadOnlyList<ApplicantItemDto> Applicants,
    WorkflowStatusCountsDto VacancyCounts,
    bool MenuRequiresApproval,
    int MenuApprovalStepsCount);

// =========================================================================
// 2. PERFORMANCE MANAGEMENT & KPI APPRAISALS
// =========================================================================
public sealed record GetPerformanceOverviewQuery(
    Guid? CompanyId = null,
    Guid? CycleId = null,
    ApprovalStatus? Status = null) : IQuery<PerformanceOverviewDto>;

public sealed record CreateAppraisalCycleCommand(
    Guid CompanyId,
    string Code,
    string Name,
    int Year,
    DateTime StartDate,
    DateTime EndDate) : ICommand<AppraisalCycleDto>;

public sealed record KpiGoalInput(
    Guid? KpiTemplateId,
    string KpiName,
    string Category,
    decimal WeightPercent,
    string TargetValue,
    string ActualValue,
    decimal Score,
    string? Notes);

public sealed record CreatePerformanceAppraisalCommand(
    Guid AppraisalCycleId,
    Guid EmployeeId,
    string ReviewerName,
    string? EmployeeSelfComment,
    string? ManagerSummary,
    IReadOnlyList<KpiGoalInput> KpiGoals,
    bool SubmitImmediately = false) : ICommand<PerformanceAppraisalItemDto>;

public sealed record DeletePerformanceAppraisalCommand(Guid Id) : ICommand<bool>;
public sealed record SubmitPerformanceAppraisalCommand(Guid Id, string? Notes) : ICommand<PerformanceAppraisalItemDto>;
public sealed record ApprovePerformanceAppraisalCommand(Guid Id, string? Comments) : ICommand<PerformanceAppraisalItemDto>;
public sealed record RejectPerformanceAppraisalCommand(Guid Id, string Comments) : ICommand<PerformanceAppraisalItemDto>;
public sealed record VoidPerformanceAppraisalCommand(Guid Id, string Reason) : ICommand<PerformanceAppraisalItemDto>;

public sealed record AppraisalCycleDto(
    Guid Id,
    Guid CompanyId,
    string CompanyName,
    string Code,
    string Name,
    int Year,
    DateTime StartDate,
    DateTime EndDate,
    bool IsActive);

public sealed record KpiTemplateDto(
    Guid Id,
    string Code,
    string Name,
    string Category,
    decimal DefaultWeightPercent,
    string MeasurementUnit,
    string? Description);

public sealed record PerformanceKpiResultDto(
    Guid Id,
    string KpiName,
    string Category,
    decimal WeightPercent,
    string TargetValue,
    string ActualValue,
    decimal Score,
    decimal WeightedScore,
    string? Notes);

public sealed record PerformanceAppraisalItemDto(
    Guid Id,
    string DocumentNumber,
    Guid CompanyId,
    string CompanyName,
    Guid AppraisalCycleId,
    string CycleCode,
    string CycleName,
    Guid EmployeeId,
    string EmployeeNo,
    string EmployeeName,
    string ReviewerName,
    decimal TotalScore,
    string FinalRating,
    string? EmployeeSelfComment,
    string? ManagerSummary,
    IReadOnlyList<PerformanceKpiResultDto> KpiResults,
    ApprovalStatus ApprovalStatus,
    int CurrentStepOrder,
    int TotalSteps,
    Guid? ApprovalInstanceId,
    string? StatusRemarks,
    bool CanCurrentUserApprove);

public sealed record PerformanceOverviewDto(
    IReadOnlyList<AppraisalCycleDto> Cycles,
    IReadOnlyList<KpiTemplateDto> KpiTemplates,
    IReadOnlyList<PerformanceAppraisalItemDto> Appraisals,
    WorkflowStatusCountsDto AppraisalCounts,
    bool MenuRequiresApproval,
    int MenuApprovalStepsCount);

// =========================================================================
// 3. TRAINING & DEVELOPMENT (LMS)
// =========================================================================
public sealed record GetTrainingOverviewQuery(
    Guid? CompanyId = null,
    ApprovalStatus? Status = null) : IQuery<TrainingOverviewDto>;

public sealed record CreateTrainingCourseCommand(
    string Code,
    string Title,
    string Category,
    string Provider,
    decimal DurationHours,
    decimal CostPerParticipant,
    bool IsMandatory,
    string? Description) : ICommand<TrainingCourseDto>;

public sealed record CreateTrainingSessionCommand(
    Guid CompanyId,
    Guid CourseId,
    string TrainerName,
    string LocationOrUrl,
    DateTime StartDate,
    DateTime EndDate,
    int MaxParticipants) : ICommand<TrainingSessionDto>;

public sealed record CreateTrainingEnrollmentCommand(
    Guid TrainingSessionId,
    Guid EmployeeId,
    string? Notes,
    bool SubmitImmediately = false) : ICommand<TrainingEnrollmentItemDto>;

public sealed record CompleteTrainingEnrollmentCommand(
    Guid EnrollmentId,
    decimal AssessmentScore,
    string? CertificateNo) : ICommand<TrainingEnrollmentItemDto>;

public sealed record DeleteTrainingEnrollmentCommand(Guid Id) : ICommand<bool>;
public sealed record SubmitTrainingEnrollmentCommand(Guid Id, string? Notes) : ICommand<TrainingEnrollmentItemDto>;
public sealed record ApproveTrainingEnrollmentCommand(Guid Id, string? Comments) : ICommand<TrainingEnrollmentItemDto>;
public sealed record RejectTrainingEnrollmentCommand(Guid Id, string Comments) : ICommand<TrainingEnrollmentItemDto>;
public sealed record VoidTrainingEnrollmentCommand(Guid Id, string Reason) : ICommand<TrainingEnrollmentItemDto>;

public sealed record TrainingCourseDto(
    Guid Id,
    string Code,
    string Title,
    string Category,
    string Provider,
    decimal DurationHours,
    decimal CostPerParticipant,
    bool IsMandatory,
    string? Description);

public sealed record TrainingSessionDto(
    Guid Id,
    Guid CompanyId,
    string CompanyName,
    Guid CourseId,
    string CourseCode,
    string CourseTitle,
    string SessionCode,
    string TrainerName,
    string LocationOrUrl,
    DateTime StartDate,
    DateTime EndDate,
    int MaxParticipants,
    int EnrolledCount,
    decimal CostPerParticipant,
    string Status);

public sealed record TrainingEnrollmentItemDto(
    Guid Id,
    string DocumentNumber,
    Guid CompanyId,
    string CompanyName,
    Guid TrainingSessionId,
    string SessionCode,
    string CourseTitle,
    DateTime SessionStartDate,
    Guid EmployeeId,
    string EmployeeNo,
    string EmployeeName,
    decimal EstimatedCost,
    string AttendanceStatus,
    decimal? AssessmentScore,
    string? CertificateNo,
    string? Notes,
    ApprovalStatus ApprovalStatus,
    int CurrentStepOrder,
    int TotalSteps,
    Guid? ApprovalInstanceId,
    string? StatusRemarks,
    bool CanCurrentUserApprove);

public sealed record TrainingOverviewDto(
    IReadOnlyList<TrainingCourseDto> Courses,
    IReadOnlyList<TrainingSessionDto> Sessions,
    IReadOnlyList<TrainingEnrollmentItemDto> Enrollments,
    WorkflowStatusCountsDto EnrollmentCounts,
    bool MenuRequiresApproval,
    int MenuApprovalStepsCount);

// =========================================================================
// 4. EMPLOYEE DOCUMENT VAULT
// =========================================================================
public sealed record GetDocumentsOverviewQuery(
    Guid? CompanyId = null,
    Guid? EmployeeId = null,
    Guid? DocumentTypeId = null,
    bool OnlyExpiringSoon = false,
    string? Search = null) : IQuery<DocumentsOverviewDto>;

public sealed record CreateEmployeeDocumentCommand(
    Guid EmployeeId,
    Guid DocumentTypeId,
    string DocumentNo,
    string Title,
    string FileName,
    string? FileUrl,
    DateTime IssueDate,
    DateTime? ExpiryDate,
    string? Notes) : ICommand<EmployeeDocumentItemDto>;

public sealed record VerifyEmployeeDocumentCommand(Guid Id, bool IsVerified) : ICommand<EmployeeDocumentItemDto>;
public sealed record DeleteEmployeeDocumentCommand(Guid Id) : ICommand<bool>;

public sealed record DocumentTypeDto(
    Guid Id,
    string Code,
    string Name,
    string Category,
    bool RequiresExpiry);

public sealed record EmployeeDocumentItemDto(
    Guid Id,
    Guid CompanyId,
    string CompanyName,
    Guid EmployeeId,
    string EmployeeNo,
    string EmployeeName,
    Guid DocumentTypeId,
    string DocumentTypeCode,
    string DocumentTypeName,
    string Category,
    string DocumentNo,
    string Title,
    string FileName,
    string? FileUrl,
    DateTime IssueDate,
    DateTime? ExpiryDate,
    int? DaysUntilExpiry,
    string ExpiryStatus, // Valid, ExpiringSoon, Expired, NoExpiry
    bool IsVerified,
    string? Notes);

public sealed record DocumentsOverviewDto(
    IReadOnlyList<DocumentTypeDto> DocumentTypes,
    IReadOnlyList<EmployeeDocumentItemDto> Documents,
    int TotalCount,
    int VerifiedCount,
    int ExpiringSoonCount,
    int ExpiredCount);
