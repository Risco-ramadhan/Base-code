using EnterpriseBase.Domain.Common;

namespace EnterpriseBase.Domain.Entities;

public class HrisLegalEntity : AuditableEntity<Guid>
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? TaxId { get; set; }
    public string? Address { get; set; }
    public bool IsDefault { get; set; }
    public bool IsActive { get; set; } = true;
}

public class HrisWorkLocation : AuditableEntity<Guid>
{
    public Guid LegalEntityId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Address { get; set; }
    public string TimeZone { get; set; } = "Asia/Jakarta";
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
    public int GeofenceRadiusMeters { get; set; } = 150;
    public bool IsActive { get; set; } = true;
}

public class HrisOrgUnitType : AuditableEntity<Guid>
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public int LevelOrder { get; set; }
    public bool IsActive { get; set; } = true;
}

public class HrisOrgUnit : AuditableEntity<Guid>
{
    public Guid? ParentId { get; set; }
    public Guid OrgUnitTypeId { get; set; }
    public Guid LegalEntityId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? CostCenterCode { get; set; }
    public Guid? HeadEmployeeId { get; set; }
    public string HierarchyPath { get; set; } = "/";
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public bool IsActive { get; set; } = true;
}

public class HrisJobGrade : AuditableEntity<Guid>
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public int LevelRank { get; set; }
    public decimal? MinSalary { get; set; }
    public decimal? MaxSalary { get; set; }
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
}

public class HrisJobPosition : AuditableEntity<Guid>
{
    public string Code { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public Guid? DefaultOrgUnitId { get; set; }
    public Guid? DefaultJobGradeId { get; set; }
    public bool IsActive { get; set; } = true;
}

public class HrisEmployee : AuditableEntity<Guid>
{
    public string EmployeeNumber { get; set; } = string.Empty;
    public string? AttendanceDevicePin { get; set; }
    public Guid? UserId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string? PreferredName { get; set; }
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string? Gender { get; set; }
    public DateOnly? DateOfBirth { get; set; }
    public string? NationalId { get; set; }
    public string? TaxId { get; set; }
    public string? PtkpStatus { get; set; }
    public string? BankName { get; set; }
    public string? BankAccountNumber { get; set; }
    public string? BankAccountHolder { get; set; }
    public DateOnly JoinDate { get; set; }
    public DateOnly? ResignDate { get; set; }
    public string EmploymentStatus { get; set; } = "Active"; // Active | Probation | Suspended | Resigned | Terminated
    public string EmploymentType { get; set; } = "PKWTT"; // PKWTT | PKWT | Daily | Intern | Outsourcing
    public string? CustomAttributesJson { get; set; }
}

public class HrisEmployeeAssignment : AuditableEntity<Guid>
{
    public Guid EmployeeId { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public string ChangeReason { get; set; } = "Hire"; // Hire | Promotion | Mutation | Demotion | Restructure | Correction
    public Guid LegalEntityId { get; set; }
    public Guid OrgUnitId { get; set; }
    public Guid WorkLocationId { get; set; }
    public Guid JobPositionId { get; set; }
    public Guid? JobGradeId { get; set; }
    public Guid? DirectManagerEmployeeId { get; set; }
    public Guid? MatrixManagerEmployeeId { get; set; }
    public string? Notes { get; set; }
}

public class HrisEmployeeContract : AuditableEntity<Guid>
{
    public Guid EmployeeId { get; set; }
    public string ContractNumber { get; set; } = string.Empty;
    public string ContractType { get; set; } = "PKWTT"; // PKWTT | PKWT | Intern | Outsourcing | Daily
    public DateOnly StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
    public DateOnly? ProbationEndDate { get; set; }
    public string Status { get; set; } = "Active"; // Active | Completed | Terminated
    public string? Notes { get; set; }
}

public class HrisCustomFieldDefinition : AuditableEntity<Guid>
{
    public string EntityType { get; set; } = "Employee";
    public string FieldKey { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public string SectionName { get; set; } = "Additional Information";
    public string DataType { get; set; } = "Text"; // Text | Number | Date | Select | Boolean
    public string? OptionsJson { get; set; }
    public bool IsRequired { get; set; }
    public bool IsVisibleInList { get; set; }
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
}

public class HrisApprovalDelegation : AuditableEntity<Guid>
{
    public Guid DelegatorUserId { get; set; }
    public Guid DelegateUserId { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public string? MenuCode { get; set; }
    public string? Reason { get; set; }
    public bool IsActive { get; set; } = true;
}
