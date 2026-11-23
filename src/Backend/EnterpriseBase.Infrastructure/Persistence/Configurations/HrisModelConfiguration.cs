using EnterpriseBase.Domain.Entities.Hris;
using Microsoft.EntityFrameworkCore;

namespace EnterpriseBase.Infrastructure.Persistence.Configurations;

internal static class HrisModelConfiguration
{
    public static void ApplyHrisConfigurations(this ModelBuilder modelBuilder)
    {
        // Reference Entities
        modelBuilder.Entity<HrisCountry>(b =>
        {
            b.ToTable("MST_Country");
            b.HasKey(x => x.Id);
            b.Property(x => x.Code).HasMaxLength(20).IsRequired();
            b.Property(x => x.Name).HasMaxLength(120).IsRequired();
            b.HasIndex(x => x.Code).IsUnique();
            b.HasQueryFilter(x => !x.IsDeleted);
        });

        modelBuilder.Entity<HrisProvince>(b =>
        {
            b.ToTable("MST_Province");
            b.HasKey(x => x.Id);
            b.Property(x => x.Code).HasMaxLength(30).IsRequired();
            b.Property(x => x.Name).HasMaxLength(120).IsRequired();
            b.HasIndex(x => x.Code).IsUnique();
            b.HasOne(x => x.Country).WithMany().HasForeignKey(x => x.CountryId).OnDelete(DeleteBehavior.Restrict);
            b.HasQueryFilter(x => !x.IsDeleted);
        });

        modelBuilder.Entity<HrisCity>(b =>
        {
            b.ToTable("MST_City");
            b.HasKey(x => x.Id);
            b.Property(x => x.Code).HasMaxLength(30).IsRequired();
            b.Property(x => x.Name).HasMaxLength(120).IsRequired();
            b.HasIndex(x => x.Code).IsUnique();
            b.HasOne(x => x.Province).WithMany().HasForeignKey(x => x.ProvinceId).OnDelete(DeleteBehavior.Restrict);
            b.HasQueryFilter(x => !x.IsDeleted);
        });

        modelBuilder.Entity<HrisCurrency>(b =>
        {
            b.ToTable("MST_Currency");
            b.HasKey(x => x.Id);
            b.Property(x => x.Code).HasMaxLength(10).IsRequired();
            b.Property(x => x.Name).HasMaxLength(80).IsRequired();
            b.Property(x => x.Symbol).HasMaxLength(10).IsRequired();
            b.HasIndex(x => x.Code).IsUnique();
            b.HasQueryFilter(x => !x.IsDeleted);
        });

        modelBuilder.Entity<HrisLanguage>(b =>
        {
            b.ToTable("MST_Language");
            b.HasKey(x => x.Id);
            b.Property(x => x.Code).HasMaxLength(15).IsRequired();
            b.Property(x => x.Name).HasMaxLength(80).IsRequired();
            b.HasIndex(x => x.Code).IsUnique();
            b.HasQueryFilter(x => !x.IsDeleted);
        });

        modelBuilder.Entity<HrisTimezone>(b =>
        {
            b.ToTable("MST_Timezone");
            b.HasKey(x => x.Id);
            b.Property(x => x.Code).HasMaxLength(60).IsRequired();
            b.Property(x => x.Name).HasMaxLength(100).IsRequired();
            b.Property(x => x.Offset).HasMaxLength(20).IsRequired();
            b.HasIndex(x => x.Code).IsUnique();
            b.HasQueryFilter(x => !x.IsDeleted);
        });

        modelBuilder.Entity<HrisReligion>(b =>
        {
            b.ToTable("MST_Religion");
            b.HasKey(x => x.Id);
            b.Property(x => x.Code).HasMaxLength(30).IsRequired();
            b.Property(x => x.Name).HasMaxLength(80).IsRequired();
            b.HasIndex(x => x.Code).IsUnique();
            b.HasQueryFilter(x => !x.IsDeleted);
        });

        modelBuilder.Entity<HrisAddressType>(b =>
        {
            b.ToTable("MST_AddressType");
            b.HasKey(x => x.Id);
            b.Property(x => x.Code).HasMaxLength(30).IsRequired();
            b.Property(x => x.Name).HasMaxLength(80).IsRequired();
            b.HasIndex(x => x.Code).IsUnique();
            b.HasQueryFilter(x => !x.IsDeleted);
        });

        modelBuilder.Entity<HrisMaritalStatus>(b =>
        {
            b.ToTable("MST_MaritalStatus");
            b.HasKey(x => x.Id);
            b.Property(x => x.Code).HasMaxLength(30).IsRequired();
            b.Property(x => x.Name).HasMaxLength(80).IsRequired();
            b.HasIndex(x => x.Code).IsUnique();
            b.HasQueryFilter(x => !x.IsDeleted);
        });

        modelBuilder.Entity<HrisEmploymentType>(b =>
        {
            b.ToTable("MST_EmploymentType");
            b.HasKey(x => x.Id);
            b.Property(x => x.Code).HasMaxLength(30).IsRequired();
            b.Property(x => x.Name).HasMaxLength(100).IsRequired();
            b.Property(x => x.Description).HasMaxLength(300);
            b.HasIndex(x => x.Code).IsUnique();
            b.HasQueryFilter(x => !x.IsDeleted);
        });

        modelBuilder.Entity<HrisEmploymentStatus>(b =>
        {
            b.ToTable("MST_EmploymentStatus");
            b.HasKey(x => x.Id);
            b.Property(x => x.Code).HasMaxLength(30).IsRequired();
            b.Property(x => x.Name).HasMaxLength(100).IsRequired();
            b.HasIndex(x => x.Code).IsUnique();
            b.HasQueryFilter(x => !x.IsDeleted);
        });

        modelBuilder.Entity<HrisResignReason>(b =>
        {
            b.ToTable("MST_ResignReason");
            b.HasKey(x => x.Id);
            b.Property(x => x.Code).HasMaxLength(30).IsRequired();
            b.Property(x => x.Name).HasMaxLength(120).IsRequired();
            b.Property(x => x.Description).HasMaxLength(300);
            b.HasIndex(x => x.Code).IsUnique();
            b.HasQueryFilter(x => !x.IsDeleted);
        });

        // Organization Structure
        modelBuilder.Entity<HrisCompany>(b =>
        {
            b.ToTable("MST_Company");
            b.HasKey(x => x.Id);
            b.Property(x => x.Code).HasMaxLength(40).IsRequired();
            b.Property(x => x.Name).HasMaxLength(200).IsRequired();
            b.Property(x => x.TaxId).HasMaxLength(50);
            b.Property(x => x.Industry).HasMaxLength(120);
            b.Property(x => x.Address).HasMaxLength(400);
            b.Property(x => x.Phone).HasMaxLength(50);
            b.Property(x => x.Email).HasMaxLength(150);
            b.HasIndex(x => x.Code).IsUnique();
            b.HasQueryFilter(x => !x.IsDeleted);
        });

        modelBuilder.Entity<HrisLegalEntity>(b =>
        {
            b.ToTable("MST_LegalEntity");
            b.HasKey(x => x.Id);
            b.Property(x => x.Code).HasMaxLength(40).IsRequired();
            b.Property(x => x.Name).HasMaxLength(200).IsRequired();
            b.Property(x => x.TaxId).HasMaxLength(50);
            b.HasIndex(x => x.Code).IsUnique();
            b.HasOne(x => x.Company).WithMany(c => c.LegalEntities).HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.Country).WithMany().HasForeignKey(x => x.CountryId).OnDelete(DeleteBehavior.Restrict);
            b.HasQueryFilter(x => !x.IsDeleted);
        });

        modelBuilder.Entity<HrisBusinessUnit>(b =>
        {
            b.ToTable("MST_BusinessUnit");
            b.HasKey(x => x.Id);
            b.Property(x => x.Code).HasMaxLength(40).IsRequired();
            b.Property(x => x.Name).HasMaxLength(150).IsRequired();
            b.HasIndex(x => x.Code).IsUnique();
            b.HasOne(x => x.LegalEntity).WithMany(l => l.BusinessUnits).HasForeignKey(x => x.LegalEntityId).OnDelete(DeleteBehavior.Restrict);
            b.HasQueryFilter(x => !x.IsDeleted);
        });

        modelBuilder.Entity<HrisDivision>(b =>
        {
            b.ToTable("MST_Division");
            b.HasKey(x => x.Id);
            b.Property(x => x.Code).HasMaxLength(40).IsRequired();
            b.Property(x => x.Name).HasMaxLength(150).IsRequired();
            b.HasIndex(x => x.Code).IsUnique();
            b.HasOne(x => x.BusinessUnit).WithMany(bu => bu.Divisions).HasForeignKey(x => x.BusinessUnitId).OnDelete(DeleteBehavior.Restrict);
            b.HasQueryFilter(x => !x.IsDeleted);
        });

        modelBuilder.Entity<HrisProfitCenter>(b =>
        {
            b.ToTable("MST_ProfitCenter");
            b.HasKey(x => x.Id);
            b.Property(x => x.Code).HasMaxLength(40).IsRequired();
            b.Property(x => x.Name).HasMaxLength(150).IsRequired();
            b.HasIndex(x => x.Code).IsUnique();
            b.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.ParentProfitCenter).WithMany().HasForeignKey(x => x.ParentProfitCenterId).OnDelete(DeleteBehavior.Restrict);
            b.HasQueryFilter(x => !x.IsDeleted);
        });

        modelBuilder.Entity<HrisCostCenter>(b =>
        {
            b.ToTable("MST_CostCenter");
            b.HasKey(x => x.Id);
            b.Property(x => x.Code).HasMaxLength(40).IsRequired();
            b.Property(x => x.Name).HasMaxLength(150).IsRequired();
            b.HasIndex(x => x.Code).IsUnique();
            b.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.ProfitCenter).WithMany().HasForeignKey(x => x.ProfitCenterId).OnDelete(DeleteBehavior.Restrict);
            b.HasQueryFilter(x => !x.IsDeleted);
        });

        modelBuilder.Entity<HrisDepartment>(b =>
        {
            b.ToTable("MST_Department");
            b.HasKey(x => x.Id);
            b.Property(x => x.Code).HasMaxLength(40).IsRequired();
            b.Property(x => x.Name).HasMaxLength(150).IsRequired();
            b.HasIndex(x => x.Code).IsUnique();
            b.HasOne(x => x.Division).WithMany(d => d.Departments).HasForeignKey(x => x.DivisionId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.CostCenter).WithMany().HasForeignKey(x => x.CostCenterId).OnDelete(DeleteBehavior.Restrict);
            b.HasQueryFilter(x => !x.IsDeleted);
        });

        modelBuilder.Entity<HrisSection>(b =>
        {
            b.ToTable("MST_Section");
            b.HasKey(x => x.Id);
            b.Property(x => x.Code).HasMaxLength(40).IsRequired();
            b.Property(x => x.Name).HasMaxLength(150).IsRequired();
            b.HasIndex(x => x.Code).IsUnique();
            b.HasOne(x => x.Department).WithMany(d => d.Sections).HasForeignKey(x => x.DepartmentId).OnDelete(DeleteBehavior.Restrict);
            b.HasQueryFilter(x => !x.IsDeleted);
        });

        modelBuilder.Entity<HrisProject>(b =>
        {
            b.ToTable("MST_Project");
            b.HasKey(x => x.Id);
            b.Property(x => x.Code).HasMaxLength(40).IsRequired();
            b.Property(x => x.Name).HasMaxLength(180).IsRequired();
            b.HasIndex(x => x.Code).IsUnique();
            b.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
            b.HasQueryFilter(x => !x.IsDeleted);
        });

        modelBuilder.Entity<HrisWorkLocation>(b =>
        {
            b.ToTable("MST_WorkLocation");
            b.HasKey(x => x.Id);
            b.Property(x => x.Code).HasMaxLength(40).IsRequired();
            b.Property(x => x.Name).HasMaxLength(180).IsRequired();
            b.Property(x => x.Address).HasMaxLength(400);
            b.Property(x => x.Latitude).HasPrecision(9, 6);
            b.Property(x => x.Longitude).HasPrecision(9, 6);
            b.HasIndex(x => x.Code).IsUnique();
            b.HasOne(x => x.Company).WithMany(c => c.WorkLocations).HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.City).WithMany().HasForeignKey(x => x.CityId).OnDelete(DeleteBehavior.Restrict);
            b.HasQueryFilter(x => !x.IsDeleted);
        });

        // Job & Position
        modelBuilder.Entity<HrisJobFamily>(b =>
        {
            b.ToTable("MST_JobFamily");
            b.HasKey(x => x.Id);
            b.Property(x => x.Code).HasMaxLength(40).IsRequired();
            b.Property(x => x.Name).HasMaxLength(150).IsRequired();
            b.HasIndex(x => x.Code).IsUnique();
            b.HasQueryFilter(x => !x.IsDeleted);
        });

        modelBuilder.Entity<HrisJobCategory>(b =>
        {
            b.ToTable("MST_JobCategory");
            b.HasKey(x => x.Id);
            b.Property(x => x.Code).HasMaxLength(40).IsRequired();
            b.Property(x => x.Name).HasMaxLength(150).IsRequired();
            b.HasIndex(x => x.Code).IsUnique();
            b.HasOne(x => x.JobFamily).WithMany().HasForeignKey(x => x.JobFamilyId).OnDelete(DeleteBehavior.Restrict);
            b.HasQueryFilter(x => !x.IsDeleted);
        });

        modelBuilder.Entity<HrisJobFunction>(b =>
        {
            b.ToTable("MST_JobFunction");
            b.HasKey(x => x.Id);
            b.Property(x => x.Code).HasMaxLength(40).IsRequired();
            b.Property(x => x.Name).HasMaxLength(150).IsRequired();
            b.HasIndex(x => x.Code).IsUnique();
            b.HasQueryFilter(x => !x.IsDeleted);
        });

        modelBuilder.Entity<HrisJob>(b =>
        {
            b.ToTable("MST_Job");
            b.HasKey(x => x.Id);
            b.Property(x => x.Code).HasMaxLength(40).IsRequired();
            b.Property(x => x.Title).HasMaxLength(180).IsRequired();
            b.Property(x => x.Description).HasMaxLength(500);
            b.HasIndex(x => x.Code).IsUnique();
            b.HasOne(x => x.JobFamily).WithMany().HasForeignKey(x => x.JobFamilyId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.JobCategory).WithMany().HasForeignKey(x => x.JobCategoryId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.JobFunction).WithMany().HasForeignKey(x => x.JobFunctionId).OnDelete(DeleteBehavior.Restrict);
            b.HasQueryFilter(x => !x.IsDeleted);
        });

        modelBuilder.Entity<HrisGrade>(b =>
        {
            b.ToTable("MST_Grade");
            b.HasKey(x => x.Id);
            b.Property(x => x.Code).HasMaxLength(30).IsRequired();
            b.Property(x => x.Name).HasMaxLength(120).IsRequired();
            b.Property(x => x.Band).HasMaxLength(50);
            b.HasIndex(x => x.Code).IsUnique();
            b.HasQueryFilter(x => !x.IsDeleted);
        });

        modelBuilder.Entity<HrisGradeStep>(b =>
        {
            b.ToTable("MST_GradeStep");
            b.HasKey(x => x.Id);
            b.Property(x => x.MinSalary).HasPrecision(18, 2);
            b.Property(x => x.MidSalary).HasPrecision(18, 2);
            b.Property(x => x.MaxSalary).HasPrecision(18, 2);
            b.HasIndex(x => new { x.GradeId, x.StepNo }).IsUnique();
            b.HasOne(x => x.Grade).WithMany(g => g.Steps).HasForeignKey(x => x.GradeId).OnDelete(DeleteBehavior.Restrict);
            b.HasQueryFilter(x => !x.IsDeleted);
        });

        modelBuilder.Entity<HrisPosition>(b =>
        {
            b.ToTable("MST_Position");
            b.HasKey(x => x.Id);
            b.Property(x => x.Code).HasMaxLength(50).IsRequired();
            b.Property(x => x.Name).HasMaxLength(180).IsRequired();
            b.HasIndex(x => new { x.CompanyId, x.Code }).IsUnique();
            b.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.Department).WithMany().HasForeignKey(x => x.DepartmentId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.Job).WithMany().HasForeignKey(x => x.JobId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.Grade).WithMany().HasForeignKey(x => x.GradeId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.ParentPosition).WithMany().HasForeignKey(x => x.ParentPositionId).OnDelete(DeleteBehavior.Restrict);
            b.HasQueryFilter(x => !x.IsDeleted);
        });

        modelBuilder.Entity<HrisPositionHierarchy>(b =>
        {
            b.ToTable("MST_PositionHierarchy");
            b.HasKey(x => x.Id);
            b.HasOne(x => x.Position).WithMany().HasForeignKey(x => x.PositionId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.ParentPosition).WithMany().HasForeignKey(x => x.ParentPositionId).OnDelete(DeleteBehavior.Restrict);
            b.HasQueryFilter(x => !x.IsDeleted);
        });

        // Employee Core & Employment
        modelBuilder.Entity<HrisEmployee>(b =>
        {
            b.ToTable("MST_Employee");
            b.HasKey(x => x.Id);
            b.Property(x => x.EmployeeNo).HasMaxLength(50).IsRequired();
            b.Property(x => x.FullName).HasMaxLength(200).IsRequired();
            b.Property(x => x.NickName).HasMaxLength(80);
            b.Property(x => x.Gender).HasMaxLength(20).IsRequired();
            b.Property(x => x.PlaceOfBirth).HasMaxLength(120);
            b.Property(x => x.BloodType).HasMaxLength(10);
            b.Property(x => x.PhotoUrl).HasMaxLength(500);
            b.HasIndex(x => new { x.CompanyId, x.EmployeeNo }).IsUnique();
            b.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.Nationality).WithMany().HasForeignKey(x => x.NationalityId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.Religion).WithMany().HasForeignKey(x => x.ReligionId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.MaritalStatus).WithMany().HasForeignKey(x => x.MaritalStatusId).OnDelete(DeleteBehavior.Restrict);
            b.HasQueryFilter(x => !x.IsDeleted);
        });

        modelBuilder.Entity<HrisPersonalDetail>(b =>
        {
            b.ToTable("MST_PersonalDetail");
            b.HasKey(x => x.Id);
            b.Property(x => x.KtpNumber).HasMaxLength(50);
            b.Property(x => x.PassportNo).HasMaxLength(50);
            b.Property(x => x.Npwp).HasMaxLength(50);
            b.Property(x => x.BpjsKesehatanNo).HasMaxLength(50);
            b.Property(x => x.BpjsTkNo).HasMaxLength(50);
            b.Property(x => x.DrivingLicenseNo).HasMaxLength(50);
            b.Property(x => x.VisaNo).HasMaxLength(50);
            b.Property(x => x.KitasNo).HasMaxLength(50);
            b.Property(x => x.TaxStatus).HasMaxLength(20).IsRequired();
            b.HasIndex(x => x.EmployeeId).IsUnique();
            b.HasOne(x => x.Employee).WithOne(e => e.PersonalDetail).HasForeignKey<HrisPersonalDetail>(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
            b.HasQueryFilter(x => !x.IsDeleted);
        });

        modelBuilder.Entity<HrisEmployeeContact>(b =>
        {
            b.ToTable("MST_Contact");
            b.HasKey(x => x.Id);
            b.Property(x => x.EmailPersonal).HasMaxLength(180);
            b.Property(x => x.EmailCompany).HasMaxLength(180);
            b.Property(x => x.MobileNo).HasMaxLength(50);
            b.Property(x => x.EmergencyContactName).HasMaxLength(150);
            b.Property(x => x.EmergencyRelation).HasMaxLength(80);
            b.Property(x => x.EmergencyPhone).HasMaxLength(50);
            b.HasOne(x => x.Employee).WithMany(e => e.Contacts).HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
            b.HasQueryFilter(x => !x.IsDeleted);
        });

        modelBuilder.Entity<HrisEmployeeAddress>(b =>
        {
            b.ToTable("MST_Address");
            b.HasKey(x => x.Id);
            b.Property(x => x.AddressLine1).HasMaxLength(300).IsRequired();
            b.Property(x => x.AddressLine2).HasMaxLength(300);
            b.Property(x => x.PostalCode).HasMaxLength(20);
            b.HasOne(x => x.Employee).WithMany(e => e.Addresses).HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.AddressType).WithMany().HasForeignKey(x => x.AddressTypeId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.City).WithMany().HasForeignKey(x => x.CityId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.Province).WithMany().HasForeignKey(x => x.ProvinceId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.Country).WithMany().HasForeignKey(x => x.CountryId).OnDelete(DeleteBehavior.Restrict);
            b.HasQueryFilter(x => !x.IsDeleted);
        });

        modelBuilder.Entity<HrisEmployeeDependent>(b =>
        {
            b.ToTable("MST_EmployeeDependent");
            b.HasKey(x => x.Id);
            b.Property(x => x.FullName).HasMaxLength(180).IsRequired();
            b.Property(x => x.Relationship).HasMaxLength(50).IsRequired();
            b.Property(x => x.Gender).HasMaxLength(20).IsRequired();
            b.Property(x => x.NationalIdNo).HasMaxLength(50);
            b.HasOne(x => x.Employee).WithMany(e => e.Dependents).HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
            b.HasQueryFilter(x => !x.IsDeleted);
        });

        modelBuilder.Entity<HrisEmployeeEducation>(b =>
        {
            b.ToTable("MST_EmployeeEducation");
            b.HasKey(x => x.Id);
            b.Property(x => x.Degree).HasMaxLength(40).IsRequired();
            b.Property(x => x.InstitutionName).HasMaxLength(200).IsRequired();
            b.Property(x => x.Major).HasMaxLength(150);
            b.Property(x => x.Gpa).HasPrecision(4, 2);
            b.HasOne(x => x.Employee).WithMany(e => e.Educations).HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
            b.HasQueryFilter(x => !x.IsDeleted);
        });

        modelBuilder.Entity<HrisEmployeeExperience>(b =>
        {
            b.ToTable("MST_EmployeeExperience");
            b.HasKey(x => x.Id);
            b.Property(x => x.CompanyName).HasMaxLength(200).IsRequired();
            b.Property(x => x.JobTitle).HasMaxLength(150).IsRequired();
            b.Property(x => x.Summary).HasMaxLength(500);
            b.HasOne(x => x.Employee).WithMany(e => e.Experiences).HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
            b.HasQueryFilter(x => !x.IsDeleted);
        });

        modelBuilder.Entity<HrisEmployment>(b =>
        {
            b.ToTable("TRX_Employment");
            b.HasKey(x => x.Id);
            b.HasOne(x => x.Employee).WithMany(e => e.Employments).HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.EmploymentType).WithMany().HasForeignKey(x => x.EmploymentTypeId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.EmploymentStatus).WithMany().HasForeignKey(x => x.EmploymentStatusId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.Position).WithMany().HasForeignKey(x => x.PositionId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.Department).WithMany().HasForeignKey(x => x.DepartmentId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.CostCenter).WithMany().HasForeignKey(x => x.CostCenterId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.WorkLocation).WithMany().HasForeignKey(x => x.WorkLocationId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.ManagerEmployee).WithMany().HasForeignKey(x => x.ManagerEmployeeId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.ResignReason).WithMany().HasForeignKey(x => x.ResignReasonId).OnDelete(DeleteBehavior.Restrict);
            b.HasQueryFilter(x => !x.IsDeleted);
        });

        modelBuilder.Entity<HrisEmployeeMovement>(b =>
        {
            b.ToTable("TRX_EmployeeMovement");
            b.HasKey(x => x.Id);
            b.Property(x => x.DocumentNumber).HasMaxLength(80).IsRequired();
            b.Property(x => x.MovementType).HasMaxLength(50).IsRequired();
            b.Property(x => x.Reason).HasMaxLength(800);
            b.Property(x => x.SubmittedBy).HasMaxLength(180);
            b.Property(x => x.FinalizedBy).HasMaxLength(180);
            b.Property(x => x.StatusRemarks).HasMaxLength(1000);
            b.HasIndex(x => x.DocumentNumber).IsUnique();
            b.HasIndex(x => x.ApprovalStatus);
            b.HasOne(x => x.Employee).WithMany(e => e.Movements).HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.ToCompany).WithMany().HasForeignKey(x => x.ToCompanyId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.ToDepartment).WithMany().HasForeignKey(x => x.ToDepartmentId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.ToPosition).WithMany().HasForeignKey(x => x.ToPositionId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.ToEmploymentType).WithMany().HasForeignKey(x => x.ToEmploymentTypeId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.ToWorkLocation).WithMany().HasForeignKey(x => x.ToWorkLocationId).OnDelete(DeleteBehavior.Restrict);
            b.HasQueryFilter(x => !x.IsDeleted);
        });
    }
}
