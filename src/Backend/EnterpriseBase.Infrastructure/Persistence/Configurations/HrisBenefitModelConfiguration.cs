using EnterpriseBase.Domain.Entities.Hris;
using Microsoft.EntityFrameworkCore;

namespace EnterpriseBase.Infrastructure.Persistence.Configurations;

internal static class HrisBenefitModelConfiguration
{
    public static void ApplyHrisBenefitConfigurations(this ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<HrisBenefitPlan>(b =>
        {
            b.ToTable("MST_BenefitPlan");
            b.HasKey(x => x.Id);
            b.Property(x => x.Code).HasMaxLength(40).IsRequired();
            b.Property(x => x.Name).HasMaxLength(180).IsRequired();
            b.Property(x => x.BenefitType).HasMaxLength(60).IsRequired();
            b.Property(x => x.Provider).HasMaxLength(150).IsRequired();
            b.Property(x => x.Description).HasMaxLength(1000);
            b.HasIndex(x => x.Code).IsUnique();
            b.HasQueryFilter(x => !x.IsDeleted);
        });

        modelBuilder.Entity<HrisBenefitCoverage>(b =>
        {
            b.ToTable("MST_BenefitCoverage");
            b.HasKey(x => x.Id);
            b.Property(x => x.Code).HasMaxLength(40).IsRequired();
            b.Property(x => x.Name).HasMaxLength(160).IsRequired();
            b.Property(x => x.AnnualLimitAmount).HasPrecision(18, 2);
            b.Property(x => x.MonthlyEmployerCost).HasPrecision(18, 2);
            b.Property(x => x.MonthlyEmployeeShare).HasPrecision(18, 2);
            b.Property(x => x.Description).HasMaxLength(600);
            b.HasIndex(x => new { x.BenefitPlanId, x.Code }).IsUnique();
            b.HasOne(x => x.BenefitPlan).WithMany(p => p.Coverages).HasForeignKey(x => x.BenefitPlanId).OnDelete(DeleteBehavior.Cascade);
            b.HasQueryFilter(x => !x.IsDeleted);
        });

        modelBuilder.Entity<HrisBenefitEnrollment>(b =>
        {
            b.ToTable("TRX_BenefitEnrollment");
            b.HasKey(x => x.Id);
            b.Property(x => x.DocumentNumber).HasMaxLength(60).IsRequired();
            b.Property(x => x.MonthlyEmployerCost).HasPrecision(18, 2);
            b.Property(x => x.MonthlyEmployeeShare).HasPrecision(18, 2);
            b.Property(x => x.PolicyNumber).HasMaxLength(80);
            b.Property(x => x.Notes).HasMaxLength(1000);
            b.Property(x => x.SubmittedBy).HasMaxLength(180);
            b.Property(x => x.FinalizedBy).HasMaxLength(180);
            b.Property(x => x.StatusRemarks).HasMaxLength(1000);
            b.HasIndex(x => x.DocumentNumber).IsUnique();
            b.HasIndex(x => new { x.CompanyId, x.EmployeeId, x.ApprovalStatus });
            b.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.Employee).WithMany().HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.BenefitCoverage).WithMany().HasForeignKey(x => x.BenefitCoverageId).OnDelete(DeleteBehavior.Restrict);
            b.HasQueryFilter(x => !x.IsDeleted);
        });
    }
}
