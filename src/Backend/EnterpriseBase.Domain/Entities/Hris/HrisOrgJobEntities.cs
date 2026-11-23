using EnterpriseBase.Domain.Common;

namespace EnterpriseBase.Domain.Entities.Hris;

// =========================================================================
// 1. MULTI-COMPANY ORGANIZATION STRUCTURE
// =========================================================================
public class HrisCompany : AuditableEntity<Guid>
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? TaxId { get; set; } // NPWP Perusahaan
    public string? Industry { get; set; }
    public string? Address { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public bool IsActive { get; set; } = true;

    public ICollection<HrisLegalEntity> LegalEntities { get; set; } = [];
    public ICollection<HrisWorkLocation> WorkLocations { get; set; } = [];
}

public class HrisLegalEntity : AuditableEntity<Guid>
{
    public Guid CompanyId { get; set; }
    public HrisCompany Company { get; set; } = null!;

    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? TaxId { get; set; }
    public Guid? CountryId { get; set; }
    public HrisCountry? Country { get; set; }
    public bool IsActive { get; set; } = true;

    public ICollection<HrisBusinessUnit> BusinessUnits { get; set; } = [];
}

public class HrisBusinessUnit : AuditableEntity<Guid>
{
    public Guid LegalEntityId { get; set; }
    public HrisLegalEntity LegalEntity { get; set; } = null!;

    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;

    public ICollection<HrisDivision> Divisions { get; set; } = [];
}

public class HrisDivision : AuditableEntity<Guid>
{
    public Guid BusinessUnitId { get; set; }
    public HrisBusinessUnit BusinessUnit { get; set; } = null!;

    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;

    public ICollection<HrisDepartment> Departments { get; set; } = [];
}

public class HrisDepartment : AuditableEntity<Guid>
{
    public Guid DivisionId { get; set; }
    public HrisDivision Division { get; set; } = null!;

    public Guid? CostCenterId { get; set; }
    public HrisCostCenter? CostCenter { get; set; }

    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;

    public ICollection<HrisSection> Sections { get; set; } = [];
}

public class HrisSection : AuditableEntity<Guid>
{
    public Guid DepartmentId { get; set; }
    public HrisDepartment Department { get; set; } = null!;

    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
}

public class HrisProfitCenter : AuditableEntity<Guid>
{
    public Guid CompanyId { get; set; }
    public HrisCompany Company { get; set; } = null!;

    public Guid? ParentProfitCenterId { get; set; }
    public HrisProfitCenter? ParentProfitCenter { get; set; }

    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
}

public class HrisCostCenter : AuditableEntity<Guid>
{
    public Guid CompanyId { get; set; }
    public HrisCompany Company { get; set; } = null!;

    public Guid? ProfitCenterId { get; set; }
    public HrisProfitCenter? ProfitCenter { get; set; }

    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
}

public class HrisProject : AuditableEntity<Guid>
{
    public Guid CompanyId { get; set; }
    public HrisCompany Company { get; set; } = null!;

    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public DateTime? StartDate { get; set; }
    public DateTime? EndDate { get; set; }
    public bool IsActive { get; set; } = true;
}

public class HrisWorkLocation : AuditableEntity<Guid>
{
    public Guid CompanyId { get; set; }
    public HrisCompany Company { get; set; } = null!;

    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Address { get; set; }
    public Guid? CityId { get; set; }
    public HrisCity? City { get; set; }
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
    public int GeofenceRadiusMeters { get; set; } = 150;
    public bool IsActive { get; set; } = true;
}

// =========================================================================
// 2. JOB, GRADE & POSITION
// =========================================================================
public class HrisJobFamily : AuditableEntity<Guid>
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
}

public class HrisJobCategory : AuditableEntity<Guid>
{
    public Guid JobFamilyId { get; set; }
    public HrisJobFamily JobFamily { get; set; } = null!;
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
}

public class HrisJobFunction : AuditableEntity<Guid>
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
}

public class HrisJob : AuditableEntity<Guid>
{
    public string Code { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public Guid? JobFamilyId { get; set; }
    public HrisJobFamily? JobFamily { get; set; }
    public Guid? JobCategoryId { get; set; }
    public HrisJobCategory? JobCategory { get; set; }
    public Guid? JobFunctionId { get; set; }
    public HrisJobFunction? JobFunction { get; set; }
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
}

public class HrisGrade : AuditableEntity<Guid>
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public int Level { get; set; }
    public string? Band { get; set; }
    public bool IsActive { get; set; } = true;

    public ICollection<HrisGradeStep> Steps { get; set; } = [];
}

public class HrisGradeStep : AuditableEntity<Guid>
{
    public Guid GradeId { get; set; }
    public HrisGrade Grade { get; set; } = null!;
    public int StepNo { get; set; }
    public decimal MinSalary { get; set; }
    public decimal MidSalary { get; set; }
    public decimal MaxSalary { get; set; }
    public bool IsActive { get; set; } = true;
}

public class HrisPosition : AuditableEntity<Guid>
{
    public Guid CompanyId { get; set; }
    public HrisCompany Company { get; set; } = null!;

    public Guid? DepartmentId { get; set; }
    public HrisDepartment? Department { get; set; }

    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;

    public Guid JobId { get; set; }
    public HrisJob Job { get; set; } = null!;

    public Guid GradeId { get; set; }
    public HrisGrade Grade { get; set; } = null!;

    public Guid? ParentPositionId { get; set; }
    public HrisPosition? ParentPosition { get; set; }

    public int BudgetHeadcount { get; set; } = 1;
    public bool IsActive { get; set; } = true;
}

public class HrisPositionHierarchy : AuditableEntity<Guid>
{
    public Guid PositionId { get; set; }
    public HrisPosition Position { get; set; } = null!;

    public Guid ParentPositionId { get; set; }
    public HrisPosition ParentPosition { get; set; } = null!;

    public DateTime StartDate { get; set; }
    public DateTime? EndDate { get; set; }
    public bool IsActive { get; set; } = true;
}
