using EnterpriseBase.Domain.Common;

namespace EnterpriseBase.Domain.Entities.Hris;

// =========================================================================
// 9. RECRUITMENT & APPLICANT TRACKING (ATS) (MenuCode: HR_RECRUITMENT)
// =========================================================================
public class HrisRecruitmentStage : AuditableEntity<Guid>
{
    public string Code { get; set; } = string.Empty; // APPLIED, SCREENING, INTERVIEW, OFFERING, HIRED, REJECTED
    public string Name { get; set; } = string.Empty;
    public int SortOrder { get; set; }
    public string Color { get; set; } = "primary";
    public bool IsFinalHired { get; set; }
    public bool IsFinalRejected { get; set; }
}

public class HrisJobVacancy : ApprovableEntity<Guid>
{
    public Guid CompanyId { get; set; }
    public HrisCompany Company { get; set; } = null!;

    public Guid DepartmentId { get; set; }
    public HrisDepartment Department { get; set; } = null!;

    public Guid PositionId { get; set; }
    public HrisPosition Position { get; set; } = null!;

    public string Title { get; set; } = string.Empty;
    public int HeadcountNeeded { get; set; } = 1;
    public int HiredCount { get; set; }
    public decimal? SalaryRangeMin { get; set; }
    public decimal? SalaryRangeMax { get; set; }
    public string EmploymentType { get; set; } = "Permanent"; // Permanent, Contract, Intern
    public DateTime TargetHireDate { get; set; }
    public string? Description { get; set; }
    public string VacancyStatus { get; set; } = "Draft"; // Draft, Open, Filled, Closed

    public ICollection<HrisApplicant> Applicants { get; set; } = [];
}

public class HrisApplicant : AuditableEntity<Guid>
{
    public Guid JobVacancyId { get; set; }
    public HrisJobVacancy JobVacancy { get; set; } = null!;

    public Guid CurrentStageId { get; set; }
    public HrisRecruitmentStage CurrentStage { get; set; } = null!;

    public string ApplicantNo { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    public string Source { get; set; } = "LinkedIn"; // LinkedIn, JobStreet, Referral, CareerPortal
    public decimal? ExpectedSalary { get; set; }
    public decimal? OfferedSalary { get; set; }
    public int? RatingScore { get; set; } // 1..5
    public string? Notes { get; set; }
    public DateTime AppliedAt { get; set; } = DateTime.UtcNow;
    public Guid? ConvertedEmployeeId { get; set; }
}

// =========================================================================
// 10. PERFORMANCE MANAGEMENT & KPI APPRAISALS (MenuCode: HR_PERFORMANCE)
// =========================================================================
public class HrisAppraisalCycle : AuditableEntity<Guid>
{
    public Guid CompanyId { get; set; }
    public HrisCompany Company { get; set; } = null!;

    public string Code { get; set; } = string.Empty; // e.g. 2026-H2
    public string Name { get; set; } = string.Empty; // e.g. FY 2026 Second Half Review
    public int Year { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public bool IsActive { get; set; } = true;
}

public class HrisKpiTemplate : AuditableEntity<Guid>
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Category { get; set; } = "Operational"; // Financial, Customer, Operational, Learning
    public decimal DefaultWeightPercent { get; set; } = 25m;
    public string MeasurementUnit { get; set; } = "%"; // %, IDR, Hours, Score, Count
    public string? Description { get; set; }
}

public class HrisPerformanceAppraisal : ApprovableEntity<Guid>
{
    public Guid CompanyId { get; set; }
    public HrisCompany Company { get; set; } = null!;

    public Guid AppraisalCycleId { get; set; }
    public HrisAppraisalCycle AppraisalCycle { get; set; } = null!;

    public Guid EmployeeId { get; set; }
    public HrisEmployee Employee { get; set; } = null!;

    public string ReviewerName { get; set; } = string.Empty;
    public decimal TotalScore { get; set; } // Weighted 0..100
    public string FinalRating { get; set; } = "Pending"; // A - Exceptional, B - Exceeds, C - Meets, D - Needs Improvement
    public string? EmployeeSelfComment { get; set; }
    public string? ManagerSummary { get; set; }

    public ICollection<HrisPerformanceKpiResult> KpiResults { get; set; } = [];
}

public class HrisPerformanceKpiResult : AuditableEntity<Guid>
{
    public Guid AppraisalId { get; set; }
    public HrisPerformanceAppraisal Appraisal { get; set; } = null!;

    public Guid? KpiTemplateId { get; set; }
    public HrisKpiTemplate? KpiTemplate { get; set; }

    public string KpiName { get; set; } = string.Empty;
    public string Category { get; set; } = "Operational";
    public decimal WeightPercent { get; set; }
    public string TargetValue { get; set; } = string.Empty;
    public string ActualValue { get; set; } = string.Empty;
    public decimal Score { get; set; } // 0..100
    public decimal WeightedScore { get; set; } // Score * WeightPercent / 100
    public string? Notes { get; set; }
}

// =========================================================================
// 11. TRAINING & DEVELOPMENT (LMS) (MenuCode: HR_TRAINING)
// =========================================================================
public class HrisTrainingCourse : AuditableEntity<Guid>
{
    public string Code { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Category { get; set; } = "Technical"; // Technical, Leadership, Compliance, SoftSkills
    public string Provider { get; set; } = "Internal Academy";
    public decimal DurationHours { get; set; } = 8m;
    public decimal CostPerParticipant { get; set; }
    public bool IsMandatory { get; set; }
    public string? Description { get; set; }
}

public class HrisTrainingSession : AuditableEntity<Guid>
{
    public Guid CompanyId { get; set; }
    public HrisCompany Company { get; set; } = null!;

    public Guid CourseId { get; set; }
    public HrisTrainingCourse Course { get; set; } = null!;

    public string SessionCode { get; set; } = string.Empty;
    public string TrainerName { get; set; } = string.Empty;
    public string LocationOrUrl { get; set; } = string.Empty;
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public int MaxParticipants { get; set; } = 20;
    public string Status { get; set; } = "Scheduled"; // Scheduled, InProgress, Completed, Cancelled

    public ICollection<HrisTrainingEnrollment> Enrollments { get; set; } = [];
}

public class HrisTrainingEnrollment : ApprovableEntity<Guid>
{
    public Guid CompanyId { get; set; }
    public HrisCompany Company { get; set; } = null!;

    public Guid TrainingSessionId { get; set; }
    public HrisTrainingSession TrainingSession { get; set; } = null!;

    public Guid EmployeeId { get; set; }
    public HrisEmployee Employee { get; set; } = null!;

    public decimal EstimatedCost { get; set; }
    public string AttendanceStatus { get; set; } = "Pending"; // Pending, Enrolled, Completed, NoShow
    public decimal? AssessmentScore { get; set; }
    public string? CertificateNo { get; set; }
    public string? Notes { get; set; }
}

// =========================================================================
// 15. EMPLOYEE DOCUMENT MANAGEMENT (DIGITAL VAULT) (MenuCode: HR_DOCUMENTS)
// =========================================================================
public class HrisDocumentType : AuditableEntity<Guid>
{
    public string Code { get; set; } = string.Empty; // PKWT, KTP, NPWP, DEGREE, CERT, SP
    public string Name { get; set; } = string.Empty;
    public string Category { get; set; } = "Compliance"; // Legal, Identity, Education, Certification, Disciplinary
    public bool RequiresExpiry { get; set; }
}

public class HrisEmployeeDocument : AuditableEntity<Guid>
{
    public Guid CompanyId { get; set; }
    public HrisCompany Company { get; set; } = null!;

    public Guid EmployeeId { get; set; }
    public HrisEmployee Employee { get; set; } = null!;

    public Guid DocumentTypeId { get; set; }
    public HrisDocumentType DocumentType { get; set; } = null!;

    public string DocumentNo { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public string? FileUrl { get; set; }
    public DateTime IssueDate { get; set; }
    public DateTime? ExpiryDate { get; set; }
    public bool IsVerified { get; set; }
    public string? Notes { get; set; }
}
