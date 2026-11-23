using EnterpriseBase.Domain.Entities;
using EnterpriseBase.Domain.Entities.Hris;
using EnterpriseBase.Infrastructure.Persistence.Configurations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EnterpriseBase.Infrastructure.Persistence;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<AppUser> Users => Set<AppUser>();
    public DbSet<AppRole> Roles => Set<AppRole>();
    public DbSet<AppPermission> Permissions => Set<AppPermission>();
    public DbSet<AppMenu> Menus => Set<AppMenu>();
    public DbSet<UserRole> UserRoles => Set<UserRole>();
    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();
    public DbSet<RoleMenu> RoleMenus => Set<RoleMenu>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    // Approval Workflow Engine & Sample Approvable Entity
    public DbSet<MenuApprovalStep> MenuApprovalSteps => Set<MenuApprovalStep>();
    public DbSet<ApprovalInstance> ApprovalInstances => Set<ApprovalInstance>();
    public DbSet<ApprovalInstanceStep> ApprovalInstanceSteps => Set<ApprovalInstanceStep>();
    public DbSet<ApprovalActionLog> ApprovalActionLogs => Set<ApprovalActionLog>();
    public DbSet<PurchaseRequest> PurchaseRequests => Set<PurchaseRequest>();

    // HRIS Phase 1 — References, Multi-Company Org, Job/Position, Employee 360 & Movements
    public DbSet<HrisCountry> HrisCountries => Set<HrisCountry>();
    public DbSet<HrisProvince> HrisProvinces => Set<HrisProvince>();
    public DbSet<HrisCity> HrisCities => Set<HrisCity>();
    public DbSet<HrisCurrency> HrisCurrencies => Set<HrisCurrency>();
    public DbSet<HrisLanguage> HrisLanguages => Set<HrisLanguage>();
    public DbSet<HrisTimezone> HrisTimezones => Set<HrisTimezone>();
    public DbSet<HrisReligion> HrisReligions => Set<HrisReligion>();
    public DbSet<HrisAddressType> HrisAddressTypes => Set<HrisAddressType>();
    public DbSet<HrisMaritalStatus> HrisMaritalStatuses => Set<HrisMaritalStatus>();
    public DbSet<HrisEmploymentType> HrisEmploymentTypes => Set<HrisEmploymentType>();
    public DbSet<HrisEmploymentStatus> HrisEmploymentStatuses => Set<HrisEmploymentStatus>();
    public DbSet<HrisResignReason> HrisResignReasons => Set<HrisResignReason>();

    public DbSet<HrisCompany> HrisCompanies => Set<HrisCompany>();
    public DbSet<HrisLegalEntity> HrisLegalEntities => Set<HrisLegalEntity>();
    public DbSet<HrisBusinessUnit> HrisBusinessUnits => Set<HrisBusinessUnit>();
    public DbSet<HrisDivision> HrisDivisions => Set<HrisDivision>();
    public DbSet<HrisDepartment> HrisDepartments => Set<HrisDepartment>();
    public DbSet<HrisSection> HrisSections => Set<HrisSection>();
    public DbSet<HrisProfitCenter> HrisProfitCenters => Set<HrisProfitCenter>();
    public DbSet<HrisCostCenter> HrisCostCenters => Set<HrisCostCenter>();
    public DbSet<HrisProject> HrisProjects => Set<HrisProject>();
    public DbSet<HrisWorkLocation> HrisWorkLocations => Set<HrisWorkLocation>();

    public DbSet<HrisJobFamily> HrisJobFamilies => Set<HrisJobFamily>();
    public DbSet<HrisJobCategory> HrisJobCategories => Set<HrisJobCategory>();
    public DbSet<HrisJobFunction> HrisJobFunctions => Set<HrisJobFunction>();
    public DbSet<HrisJob> HrisJobs => Set<HrisJob>();
    public DbSet<HrisGrade> HrisGrades => Set<HrisGrade>();
    public DbSet<HrisGradeStep> HrisGradeSteps => Set<HrisGradeStep>();
    public DbSet<HrisPosition> HrisPositions => Set<HrisPosition>();
    public DbSet<HrisPositionHierarchy> HrisPositionHierarchies => Set<HrisPositionHierarchy>();

    public DbSet<HrisEmployee> HrisEmployees => Set<HrisEmployee>();
    public DbSet<HrisPersonalDetail> HrisPersonalDetails => Set<HrisPersonalDetail>();
    public DbSet<HrisEmployeeContact> HrisEmployeeContacts => Set<HrisEmployeeContact>();
    public DbSet<HrisEmployeeAddress> HrisEmployeeAddresses => Set<HrisEmployeeAddress>();
    public DbSet<HrisEmployeeDependent> HrisEmployeeDependents => Set<HrisEmployeeDependent>();
    public DbSet<HrisEmployeeEducation> HrisEmployeeEducations => Set<HrisEmployeeEducation>();
    public DbSet<HrisEmployeeExperience> HrisEmployeeExperiences => Set<HrisEmployeeExperience>();
    public DbSet<HrisEmployment> HrisEmployments => Set<HrisEmployment>();
    public DbSet<HrisEmployeeMovement> HrisEmployeeMovements => Set<HrisEmployeeMovement>();

    // HRIS Phase 2 — Time, Attendance, Overtime & Leave Management
    public DbSet<HrisShift> HrisShifts => Set<HrisShift>();
    public DbSet<HrisWorkPattern> HrisWorkPatterns => Set<HrisWorkPattern>();
    public DbSet<HrisHolidayCalendar> HrisHolidayCalendars => Set<HrisHolidayCalendar>();
    public DbSet<HrisHoliday> HrisHolidays => Set<HrisHoliday>();
    public DbSet<HrisAttendanceDevice> HrisAttendanceDevices => Set<HrisAttendanceDevice>();
    public DbSet<HrisEmployeeSchedule> HrisEmployeeSchedules => Set<HrisEmployeeSchedule>();
    public DbSet<HrisAttendanceLog> HrisAttendanceLogs => Set<HrisAttendanceLog>();
    public DbSet<HrisDailyAttendance> HrisDailyAttendances => Set<HrisDailyAttendance>();
    public DbSet<HrisOvertimeRequest> HrisOvertimeRequests => Set<HrisOvertimeRequest>();
    public DbSet<HrisAttendanceCorrection> HrisAttendanceCorrections => Set<HrisAttendanceCorrection>();
    public DbSet<HrisLeaveType> HrisLeaveTypes => Set<HrisLeaveType>();
    public DbSet<HrisLeavePolicy> HrisLeavePolicies => Set<HrisLeavePolicy>();
    public DbSet<HrisLeaveBalance> HrisLeaveBalances => Set<HrisLeaveBalance>();
    public DbSet<HrisLeaveLedger> HrisLeaveLedgers => Set<HrisLeaveLedger>();
    public DbSet<HrisLeaveRequest> HrisLeaveRequests => Set<HrisLeaveRequest>();

    // HRIS Phase 3 — Payroll Indonesia (PPh 21 TER, BPJS), Loans & Travel/Expenses
    public DbSet<HrisBank> HrisBanks => Set<HrisBank>();
    public DbSet<HrisEmployeeBankAccount> HrisEmployeeBankAccounts => Set<HrisEmployeeBankAccount>();
    public DbSet<HrisSalaryComponent> HrisSalaryComponents => Set<HrisSalaryComponent>();
    public DbSet<HrisEmployeeCompensation> HrisEmployeeCompensations => Set<HrisEmployeeCompensation>();
    public DbSet<HrisBpjsConfig> HrisBpjsConfigs => Set<HrisBpjsConfig>();
    public DbSet<HrisPayrollPeriod> HrisPayrollPeriods => Set<HrisPayrollPeriod>();
    public DbSet<HrisPayrollRun> HrisPayrollRuns => Set<HrisPayrollRun>();
    public DbSet<HrisPayrollSlip> HrisPayrollSlips => Set<HrisPayrollSlip>();
    public DbSet<HrisPayrollDetail> HrisPayrollDetails => Set<HrisPayrollDetail>();
    public DbSet<HrisEmployeeLoan> HrisEmployeeLoans => Set<HrisEmployeeLoan>();
    public DbSet<HrisLoanInstallment> HrisLoanInstallments => Set<HrisLoanInstallment>();
    public DbSet<HrisExpenseCategory> HrisExpenseCategories => Set<HrisExpenseCategory>();
    public DbSet<HrisExpenseClaim> HrisExpenseClaims => Set<HrisExpenseClaim>();

    // HRIS Phase 4 — Recruitment (ATS), Performance & KPI, Training (LMS) & Document Vault
    public DbSet<HrisRecruitmentStage> HrisRecruitmentStages => Set<HrisRecruitmentStage>();
    public DbSet<HrisJobVacancy> HrisJobVacancies => Set<HrisJobVacancy>();
    public DbSet<HrisApplicant> HrisApplicants => Set<HrisApplicant>();
    public DbSet<HrisAppraisalCycle> HrisAppraisalCycles => Set<HrisAppraisalCycle>();
    public DbSet<HrisKpiTemplate> HrisKpiTemplates => Set<HrisKpiTemplate>();
    public DbSet<HrisPerformanceAppraisal> HrisPerformanceAppraisals => Set<HrisPerformanceAppraisal>();
    public DbSet<HrisPerformanceKpiResult> HrisPerformanceKpiResults => Set<HrisPerformanceKpiResult>();
    public DbSet<HrisTrainingCourse> HrisTrainingCourses => Set<HrisTrainingCourse>();
    public DbSet<HrisTrainingSession> HrisTrainingSessions => Set<HrisTrainingSession>();
    public DbSet<HrisTrainingEnrollment> HrisTrainingEnrollments => Set<HrisTrainingEnrollment>();
    public DbSet<HrisDocumentType> HrisDocumentTypes => Set<HrisDocumentType>();
    public DbSet<HrisEmployeeDocument> HrisEmployeeDocuments => Set<HrisEmployeeDocument>();

    // HRIS Phase 5 — Employee Benefits
    public DbSet<HrisBenefitPlan> HrisBenefitPlans => Set<HrisBenefitPlan>();
    public DbSet<HrisBenefitCoverage> HrisBenefitCoverages => Set<HrisBenefitCoverage>();
    public DbSet<HrisBenefitEnrollment> HrisBenefitEnrollments => Set<HrisBenefitEnrollment>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.ApplyConfiguration(new AppUserConfiguration());
        modelBuilder.ApplyConfiguration(new AppRoleConfiguration());
        modelBuilder.ApplyConfiguration(new AppPermissionConfiguration());
        modelBuilder.ApplyConfiguration(new AppMenuConfiguration());
        modelBuilder.ApplyConfiguration(new UserRoleConfiguration());
        modelBuilder.ApplyConfiguration(new RolePermissionConfiguration());
        modelBuilder.ApplyConfiguration(new RoleMenuConfiguration());
        modelBuilder.ApplyConfiguration(new AuditLogConfiguration());

        modelBuilder.ApplyConfiguration(new MenuApprovalStepConfiguration());
        modelBuilder.ApplyConfiguration(new ApprovalInstanceConfiguration());
        modelBuilder.ApplyConfiguration(new ApprovalInstanceStepConfiguration());
        modelBuilder.ApplyConfiguration(new ApprovalActionLogConfiguration());
        modelBuilder.ApplyConfiguration(new PurchaseRequestConfiguration());

        modelBuilder.ApplyHrisConfigurations();
        modelBuilder.ApplyHrisTimeLeaveConfigurations();
        modelBuilder.ApplyHrisPayrollConfigurations();
        modelBuilder.ApplyHrisTalentConfigurations();
        modelBuilder.ApplyHrisBenefitConfigurations();
    }
}

internal sealed class AppUserConfiguration : IEntityTypeConfiguration<AppUser>
{
    public void Configure(EntityTypeBuilder<AppUser> builder)
    {
        builder.ToTable("AppUsers");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Username).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Email).HasMaxLength(200).IsRequired();
        builder.Property(x => x.PasswordHash).HasMaxLength(500).IsRequired();
        builder.Property(x => x.FullName).HasMaxLength(200).IsRequired();
        builder.Property(x => x.JobTitle).HasMaxLength(150);
        builder.Property(x => x.PhoneNumber).HasMaxLength(50);
        builder.Property(x => x.AvatarUrl).HasMaxLength(500);
        builder.Property(x => x.RefreshToken).HasMaxLength(500);
        builder.HasIndex(x => x.Username).IsUnique();
        builder.HasIndex(x => x.Email).IsUnique();
        builder.HasQueryFilter(x => !x.IsDeleted);
    }
}

internal sealed class AppRoleConfiguration : IEntityTypeConfiguration<AppRole>
{
    public void Configure(EntityTypeBuilder<AppRole> builder)
    {
        builder.ToTable("AppRoles");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Code).HasMaxLength(80).IsRequired();
        builder.Property(x => x.Name).HasMaxLength(120).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(400);
        builder.Property(x => x.AccentColor).HasMaxLength(40);
        builder.HasIndex(x => x.Code).IsUnique();
        builder.HasQueryFilter(x => !x.IsDeleted);
    }
}

internal sealed class AppPermissionConfiguration : IEntityTypeConfiguration<AppPermission>
{
    public void Configure(EntityTypeBuilder<AppPermission> builder)
    {
        builder.ToTable("AppPermissions");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Code).HasMaxLength(150).IsRequired();
        builder.Property(x => x.Group).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Name).HasMaxLength(150).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(400);
        builder.Property(x => x.RequiredModule).HasMaxLength(100);
        builder.HasIndex(x => x.Code).IsUnique();
    }
}

internal sealed class AppMenuConfiguration : IEntityTypeConfiguration<AppMenu>
{
    public void Configure(EntityTypeBuilder<AppMenu> builder)
    {
        builder.ToTable("AppMenus");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Code).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Title).HasMaxLength(150).IsRequired();
        builder.Property(x => x.SectionTitle).HasMaxLength(100);
        builder.Property(x => x.Icon).HasMaxLength(100);
        builder.Property(x => x.RoutePath).HasMaxLength(250);
        builder.Property(x => x.PermissionCode).HasMaxLength(150);
        builder.Property(x => x.RequiredModule).HasMaxLength(100);
        builder.Property(x => x.BadgeText).HasMaxLength(50);
        builder.Property(x => x.BadgeColor).HasMaxLength(40);
        builder.HasIndex(x => x.Code).IsUnique();
        builder.HasOne(x => x.Parent)
            .WithMany(x => x.Children)
            .HasForeignKey(x => x.ParentId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasQueryFilter(x => !x.IsDeleted);
    }
}

internal sealed class UserRoleConfiguration : IEntityTypeConfiguration<UserRole>
{
    public void Configure(EntityTypeBuilder<UserRole> builder)
    {
        builder.ToTable("AppUserRoles");
        builder.HasKey(x => new { x.UserId, x.RoleId });
        builder.HasOne(x => x.User).WithMany(x => x.UserRoles).HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.Role).WithMany(x => x.UserRoles).HasForeignKey(x => x.RoleId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class RolePermissionConfiguration : IEntityTypeConfiguration<RolePermission>
{
    public void Configure(EntityTypeBuilder<RolePermission> builder)
    {
        builder.ToTable("AppRolePermissions");
        builder.HasKey(x => new { x.RoleId, x.PermissionId });
        builder.HasOne(x => x.Role).WithMany(x => x.RolePermissions).HasForeignKey(x => x.RoleId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.Permission).WithMany(x => x.RolePermissions).HasForeignKey(x => x.PermissionId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class RoleMenuConfiguration : IEntityTypeConfiguration<RoleMenu>
{
    public void Configure(EntityTypeBuilder<RoleMenu> builder)
    {
        builder.ToTable("AppRoleMenus");
        builder.HasKey(x => new { x.RoleId, x.MenuId });
        builder.HasOne(x => x.Role).WithMany(x => x.RoleMenus).HasForeignKey(x => x.RoleId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.Menu).WithMany(x => x.RoleMenus).HasForeignKey(x => x.MenuId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> builder)
    {
        builder.ToTable("AuditLogs");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.ClientCode).HasMaxLength(80).IsRequired();
        builder.Property(x => x.UserName).HasMaxLength(150);
        builder.Property(x => x.Action).HasMaxLength(50).IsRequired();
        builder.Property(x => x.EntityName).HasMaxLength(150).IsRequired();
        builder.Property(x => x.EntityId).HasMaxLength(150).IsRequired();
        builder.Property(x => x.AffectedColumns).HasMaxLength(1000);
        builder.Property(x => x.IpAddress).HasMaxLength(64);
        builder.HasIndex(x => x.CreatedAt);
        builder.HasIndex(x => x.EntityName);
    }
}

internal sealed class MenuApprovalStepConfiguration : IEntityTypeConfiguration<MenuApprovalStep>
{
    public void Configure(EntityTypeBuilder<MenuApprovalStep> builder)
    {
        builder.ToTable("MenuApprovalSteps");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.StepName).HasMaxLength(150).IsRequired();
        builder.HasIndex(x => new { x.MenuId, x.StepOrder }).IsUnique();
        builder.HasOne(x => x.Menu)
            .WithMany(m => m.ApprovalSteps)
            .HasForeignKey(x => x.MenuId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.ApproverRole)
            .WithMany()
            .HasForeignKey(x => x.ApproverRoleId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.ApproverUser)
            .WithMany()
            .HasForeignKey(x => x.ApproverUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class ApprovalInstanceConfiguration : IEntityTypeConfiguration<ApprovalInstance>
{
    public void Configure(EntityTypeBuilder<ApprovalInstance> builder)
    {
        builder.ToTable("ApprovalInstances");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.MenuCode).HasMaxLength(100).IsRequired();
        builder.Property(x => x.MenuTitle).HasMaxLength(150).IsRequired();
        builder.Property(x => x.EntityName).HasMaxLength(120).IsRequired();
        builder.Property(x => x.DocumentNumber).HasMaxLength(80).IsRequired();
        builder.Property(x => x.DocumentTitle).HasMaxLength(250).IsRequired();
        builder.Property(x => x.DocumentSummary).HasMaxLength(500);
        builder.Property(x => x.RoutePath).HasMaxLength(250);
        builder.Property(x => x.RequestedByName).HasMaxLength(180).IsRequired();
        builder.Property(x => x.CompletedByName).HasMaxLength(180);
        builder.Property(x => x.FinalRemarks).HasMaxLength(1000);
        builder.HasIndex(x => new { x.MenuCode, x.Status });
        builder.HasIndex(x => x.EntityId);
        builder.HasQueryFilter(x => !x.IsDeleted);
    }
}

internal sealed class ApprovalInstanceStepConfiguration : IEntityTypeConfiguration<ApprovalInstanceStep>
{
    public void Configure(EntityTypeBuilder<ApprovalInstanceStep> builder)
    {
        builder.ToTable("ApprovalInstanceSteps");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.StepName).HasMaxLength(150).IsRequired();
        builder.Property(x => x.ApproverRoleCode).HasMaxLength(80);
        builder.Property(x => x.ApproverRoleName).HasMaxLength(150);
        builder.Property(x => x.ApproverUserName).HasMaxLength(180);
        builder.Property(x => x.ActionByName).HasMaxLength(180);
        builder.Property(x => x.Comments).HasMaxLength(1000);
        builder.HasIndex(x => new { x.ApprovalInstanceId, x.StepOrder }).IsUnique();
        builder.HasOne(x => x.ApprovalInstance)
            .WithMany(i => i.Steps)
            .HasForeignKey(x => x.ApprovalInstanceId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class ApprovalActionLogConfiguration : IEntityTypeConfiguration<ApprovalActionLog>
{
    public void Configure(EntityTypeBuilder<ApprovalActionLog> builder)
    {
        builder.ToTable("ApprovalActionLogs");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.ActionType).HasMaxLength(50).IsRequired();
        builder.Property(x => x.ActorName).HasMaxLength(180).IsRequired();
        builder.Property(x => x.Comments).HasMaxLength(1000);
        builder.HasOne(x => x.ApprovalInstance)
            .WithMany(i => i.ActionLogs)
            .HasForeignKey(x => x.ApprovalInstanceId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class PurchaseRequestConfiguration : IEntityTypeConfiguration<PurchaseRequest>
{
    public void Configure(EntityTypeBuilder<PurchaseRequest> builder)
    {
        builder.ToTable("PurchaseRequests");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.DocumentNumber).HasMaxLength(80).IsRequired();
        builder.Property(x => x.Title).HasMaxLength(220).IsRequired();
        builder.Property(x => x.Department).HasMaxLength(120).IsRequired();
        builder.Property(x => x.VendorName).HasMaxLength(180).IsRequired();
        builder.Property(x => x.TotalAmount).HasPrecision(18, 2);
        builder.Property(x => x.Currency).HasMaxLength(10).IsRequired();
        builder.Property(x => x.Notes).HasMaxLength(1000);
        builder.Property(x => x.SubmittedBy).HasMaxLength(180);
        builder.Property(x => x.FinalizedBy).HasMaxLength(180);
        builder.Property(x => x.StatusRemarks).HasMaxLength(1000);
        builder.HasIndex(x => x.DocumentNumber).IsUnique();
        builder.HasIndex(x => x.ApprovalStatus);
        builder.HasQueryFilter(x => !x.IsDeleted);
    }
}
