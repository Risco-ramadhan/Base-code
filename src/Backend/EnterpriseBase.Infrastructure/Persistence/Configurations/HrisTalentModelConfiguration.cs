using EnterpriseBase.Domain.Entities.Hris;
using Microsoft.EntityFrameworkCore;

namespace EnterpriseBase.Infrastructure.Persistence.Configurations;

internal static class HrisTalentModelConfiguration
{
    public static void ApplyHrisTalentConfigurations(this ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<HrisRecruitmentStage>(b =>
        {
            b.ToTable("MST_RecruitmentStage");
            b.HasKey(x => x.Id);
            b.Property(x => x.Code).HasMaxLength(40).IsRequired();
            b.Property(x => x.Name).HasMaxLength(100).IsRequired();
            b.Property(x => x.Color).HasMaxLength(30).IsRequired();
            b.HasIndex(x => x.Code).IsUnique();
            b.HasQueryFilter(x => !x.IsDeleted);
        });

        modelBuilder.Entity<HrisJobVacancy>(b =>
        {
            b.ToTable("TRX_JobVacancy");
            b.HasKey(x => x.Id);
            b.Property(x => x.DocumentNumber).HasMaxLength(60).IsRequired();
            b.Property(x => x.Title).HasMaxLength(200).IsRequired();
            b.Property(x => x.EmploymentType).HasMaxLength(40).IsRequired();
            b.Property(x => x.VacancyStatus).HasMaxLength(30).IsRequired();
            b.Property(x => x.SalaryRangeMin).HasPrecision(18, 2);
            b.Property(x => x.SalaryRangeMax).HasPrecision(18, 2);
            b.Property(x => x.Description).HasMaxLength(2000);
            b.Property(x => x.SubmittedBy).HasMaxLength(180);
            b.Property(x => x.FinalizedBy).HasMaxLength(180);
            b.Property(x => x.StatusRemarks).HasMaxLength(1000);
            b.HasIndex(x => x.DocumentNumber).IsUnique();
            b.HasIndex(x => new { x.CompanyId, x.ApprovalStatus });
            b.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.Department).WithMany().HasForeignKey(x => x.DepartmentId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.Position).WithMany().HasForeignKey(x => x.PositionId).OnDelete(DeleteBehavior.Restrict);
            b.HasQueryFilter(x => !x.IsDeleted);
        });

        modelBuilder.Entity<HrisApplicant>(b =>
        {
            b.ToTable("TRX_Applicant");
            b.HasKey(x => x.Id);
            b.Property(x => x.ApplicantNo).HasMaxLength(60).IsRequired();
            b.Property(x => x.FullName).HasMaxLength(200).IsRequired();
            b.Property(x => x.Email).HasMaxLength(200).IsRequired();
            b.Property(x => x.PhoneNumber).HasMaxLength(50);
            b.Property(x => x.Source).HasMaxLength(60).IsRequired();
            b.Property(x => x.ExpectedSalary).HasPrecision(18, 2);
            b.Property(x => x.OfferedSalary).HasPrecision(18, 2);
            b.Property(x => x.Notes).HasMaxLength(1000);
            b.HasIndex(x => x.ApplicantNo).IsUnique();
            b.HasOne(x => x.JobVacancy).WithMany(v => v.Applicants).HasForeignKey(x => x.JobVacancyId).OnDelete(DeleteBehavior.Cascade);
            b.HasOne(x => x.CurrentStage).WithMany().HasForeignKey(x => x.CurrentStageId).OnDelete(DeleteBehavior.Restrict);
            b.HasQueryFilter(x => !x.IsDeleted);
        });

        modelBuilder.Entity<HrisAppraisalCycle>(b =>
        {
            b.ToTable("MST_AppraisalCycle");
            b.HasKey(x => x.Id);
            b.Property(x => x.Code).HasMaxLength(40).IsRequired();
            b.Property(x => x.Name).HasMaxLength(180).IsRequired();
            b.HasIndex(x => new { x.CompanyId, x.Code }).IsUnique();
            b.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
            b.HasQueryFilter(x => !x.IsDeleted);
        });

        modelBuilder.Entity<HrisKpiTemplate>(b =>
        {
            b.ToTable("MST_KpiTemplate");
            b.HasKey(x => x.Id);
            b.Property(x => x.Code).HasMaxLength(40).IsRequired();
            b.Property(x => x.Name).HasMaxLength(200).IsRequired();
            b.Property(x => x.Category).HasMaxLength(60).IsRequired();
            b.Property(x => x.DefaultWeightPercent).HasPrecision(5, 2);
            b.Property(x => x.MeasurementUnit).HasMaxLength(40).IsRequired();
            b.Property(x => x.Description).HasMaxLength(600);
            b.HasIndex(x => x.Code).IsUnique();
            b.HasQueryFilter(x => !x.IsDeleted);
        });

        modelBuilder.Entity<HrisPerformanceAppraisal>(b =>
        {
            b.ToTable("TRX_PerformanceAppraisal");
            b.HasKey(x => x.Id);
            b.Property(x => x.DocumentNumber).HasMaxLength(60).IsRequired();
            b.Property(x => x.ReviewerName).HasMaxLength(180).IsRequired();
            b.Property(x => x.TotalScore).HasPrecision(6, 2);
            b.Property(x => x.FinalRating).HasMaxLength(60).IsRequired();
            b.Property(x => x.EmployeeSelfComment).HasMaxLength(1000);
            b.Property(x => x.ManagerSummary).HasMaxLength(1000);
            b.Property(x => x.SubmittedBy).HasMaxLength(180);
            b.Property(x => x.FinalizedBy).HasMaxLength(180);
            b.Property(x => x.StatusRemarks).HasMaxLength(1000);
            b.HasIndex(x => x.DocumentNumber).IsUnique();
            b.HasIndex(x => new { x.CompanyId, x.AppraisalCycleId, x.EmployeeId });
            b.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.AppraisalCycle).WithMany().HasForeignKey(x => x.AppraisalCycleId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.Employee).WithMany().HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
            b.HasQueryFilter(x => !x.IsDeleted);
        });

        modelBuilder.Entity<HrisPerformanceKpiResult>(b =>
        {
            b.ToTable("TRX_PerformanceKpiResult");
            b.HasKey(x => x.Id);
            b.Property(x => x.KpiName).HasMaxLength(200).IsRequired();
            b.Property(x => x.Category).HasMaxLength(60).IsRequired();
            b.Property(x => x.WeightPercent).HasPrecision(5, 2);
            b.Property(x => x.TargetValue).HasMaxLength(150).IsRequired();
            b.Property(x => x.ActualValue).HasMaxLength(150).IsRequired();
            b.Property(x => x.Score).HasPrecision(6, 2);
            b.Property(x => x.WeightedScore).HasPrecision(6, 2);
            b.Property(x => x.Notes).HasMaxLength(500);
            b.HasOne(x => x.Appraisal).WithMany(a => a.KpiResults).HasForeignKey(x => x.AppraisalId).OnDelete(DeleteBehavior.Cascade);
            b.HasOne(x => x.KpiTemplate).WithMany().HasForeignKey(x => x.KpiTemplateId).OnDelete(DeleteBehavior.Restrict);
            b.HasQueryFilter(x => !x.IsDeleted);
        });

        modelBuilder.Entity<HrisTrainingCourse>(b =>
        {
            b.ToTable("MST_TrainingCourse");
            b.HasKey(x => x.Id);
            b.Property(x => x.Code).HasMaxLength(40).IsRequired();
            b.Property(x => x.Title).HasMaxLength(200).IsRequired();
            b.Property(x => x.Category).HasMaxLength(60).IsRequired();
            b.Property(x => x.Provider).HasMaxLength(150).IsRequired();
            b.Property(x => x.DurationHours).HasPrecision(6, 2);
            b.Property(x => x.CostPerParticipant).HasPrecision(18, 2);
            b.Property(x => x.Description).HasMaxLength(1000);
            b.HasIndex(x => x.Code).IsUnique();
            b.HasQueryFilter(x => !x.IsDeleted);
        });

        modelBuilder.Entity<HrisTrainingSession>(b =>
        {
            b.ToTable("TRX_TrainingSession");
            b.HasKey(x => x.Id);
            b.Property(x => x.SessionCode).HasMaxLength(60).IsRequired();
            b.Property(x => x.TrainerName).HasMaxLength(180).IsRequired();
            b.Property(x => x.LocationOrUrl).HasMaxLength(250).IsRequired();
            b.Property(x => x.Status).HasMaxLength(30).IsRequired();
            b.HasIndex(x => x.SessionCode).IsUnique();
            b.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.Course).WithMany().HasForeignKey(x => x.CourseId).OnDelete(DeleteBehavior.Restrict);
            b.HasQueryFilter(x => !x.IsDeleted);
        });

        modelBuilder.Entity<HrisTrainingEnrollment>(b =>
        {
            b.ToTable("TRX_TrainingEnrollment");
            b.HasKey(x => x.Id);
            b.Property(x => x.DocumentNumber).HasMaxLength(60).IsRequired();
            b.Property(x => x.EstimatedCost).HasPrecision(18, 2);
            b.Property(x => x.AttendanceStatus).HasMaxLength(30).IsRequired();
            b.Property(x => x.AssessmentScore).HasPrecision(6, 2);
            b.Property(x => x.CertificateNo).HasMaxLength(100);
            b.Property(x => x.Notes).HasMaxLength(1000);
            b.Property(x => x.SubmittedBy).HasMaxLength(180);
            b.Property(x => x.FinalizedBy).HasMaxLength(180);
            b.Property(x => x.StatusRemarks).HasMaxLength(1000);
            b.HasIndex(x => x.DocumentNumber).IsUnique();
            b.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.TrainingSession).WithMany(s => s.Enrollments).HasForeignKey(x => x.TrainingSessionId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.Employee).WithMany().HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
            b.HasQueryFilter(x => !x.IsDeleted);
        });

        modelBuilder.Entity<HrisDocumentType>(b =>
        {
            b.ToTable("MST_DocumentType");
            b.HasKey(x => x.Id);
            b.Property(x => x.Code).HasMaxLength(40).IsRequired();
            b.Property(x => x.Name).HasMaxLength(150).IsRequired();
            b.Property(x => x.Category).HasMaxLength(60).IsRequired();
            b.HasIndex(x => x.Code).IsUnique();
            b.HasQueryFilter(x => !x.IsDeleted);
        });

        modelBuilder.Entity<HrisEmployeeDocument>(b =>
        {
            b.ToTable("TRX_EmployeeDocument");
            b.HasKey(x => x.Id);
            b.Property(x => x.DocumentNo).HasMaxLength(100).IsRequired();
            b.Property(x => x.Title).HasMaxLength(200).IsRequired();
            b.Property(x => x.FileName).HasMaxLength(250).IsRequired();
            b.Property(x => x.FileUrl).HasMaxLength(500);
            b.Property(x => x.Notes).HasMaxLength(1000);
            b.HasIndex(x => new { x.CompanyId, x.EmployeeId, x.DocumentTypeId });
            b.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.Employee).WithMany().HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.DocumentType).WithMany().HasForeignKey(x => x.DocumentTypeId).OnDelete(DeleteBehavior.Restrict);
            b.HasQueryFilter(x => !x.IsDeleted);
        });
    }
}
