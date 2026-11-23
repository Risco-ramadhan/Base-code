using EnterpriseBase.Domain.Common;

namespace EnterpriseBase.Domain.Entities.Hris;

// =========================================================================
// 3. EMPLOYEE CORE (MULTI-COMPANY + OPTIONAL ESS USER LINK)
// =========================================================================
public class HrisEmployee : AuditableEntity<Guid>
{
    public Guid CompanyId { get; set; }
    public HrisCompany Company { get; set; } = null!;

    /// <summary>Optional 1:1 link to EnterpriseBase AppUser for Employee Self-Service (ESS) login.</summary>
    public Guid? UserId { get; set; }
    public AppUser? User { get; set; }

    public string EmployeeNo { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string? NickName { get; set; }
    public string Gender { get; set; } = "Male"; // Male | Female
    public DateTime? DateOfBirth { get; set; }
    public string? PlaceOfBirth { get; set; }

    public Guid? NationalityId { get; set; }
    public HrisCountry? Nationality { get; set; }

    public Guid? ReligionId { get; set; }
    public HrisReligion? Religion { get; set; }

    public Guid? MaritalStatusId { get; set; }
    public HrisMaritalStatus? MaritalStatus { get; set; }

    public string? BloodType { get; set; }
    public string? PhotoUrl { get; set; }
    public DateTime HireDate { get; set; }
    public bool IsActive { get; set; } = true;

    public HrisPersonalDetail? PersonalDetail { get; set; }
    public ICollection<HrisEmployeeContact> Contacts { get; set; } = [];
    public ICollection<HrisEmployeeAddress> Addresses { get; set; } = [];
    public ICollection<HrisEmployeeDependent> Dependents { get; set; } = [];
    public ICollection<HrisEmployeeEducation> Educations { get; set; } = [];
    public ICollection<HrisEmployeeExperience> Experiences { get; set; } = [];
    public ICollection<HrisEmployment> Employments { get; set; } = [];
    public ICollection<HrisEmployeeMovement> Movements { get; set; } = [];
}

public class HrisPersonalDetail : AuditableEntity<Guid>
{
    public Guid EmployeeId { get; set; }
    public HrisEmployee Employee { get; set; } = null!;

    public string? KtpNumber { get; set; }
    public string? PassportNo { get; set; }
    public DateTime? PassportExpiry { get; set; }
    public string? Npwp { get; set; }
    public string? BpjsKesehatanNo { get; set; }
    public string? BpjsTkNo { get; set; }
    public string? DrivingLicenseNo { get; set; }
    public string? VisaNo { get; set; }
    public string? KitasNo { get; set; }
    /// <summary>Indonesia PTKP Tax Status: TK/0, TK/1, TK/2, TK/3, K/0, K/1, K/2, K/3</summary>
    public string TaxStatus { get; set; } = "TK/0";
}

public class HrisEmployeeContact : AuditableEntity<Guid>
{
    public Guid EmployeeId { get; set; }
    public HrisEmployee Employee { get; set; } = null!;

    public string? EmailPersonal { get; set; }
    public string? EmailCompany { get; set; }
    public string? MobileNo { get; set; }
    public string? EmergencyContactName { get; set; }
    public string? EmergencyRelation { get; set; }
    public string? EmergencyPhone { get; set; }
    public bool IsPrimary { get; set; } = true;
}

public class HrisEmployeeAddress : AuditableEntity<Guid>
{
    public Guid EmployeeId { get; set; }
    public HrisEmployee Employee { get; set; } = null!;

    public Guid AddressTypeId { get; set; }
    public HrisAddressType AddressType { get; set; } = null!;

    public string AddressLine1 { get; set; } = string.Empty;
    public string? AddressLine2 { get; set; }
    public Guid? CityId { get; set; }
    public HrisCity? City { get; set; }
    public Guid? ProvinceId { get; set; }
    public HrisProvince? Province { get; set; }
    public Guid? CountryId { get; set; }
    public HrisCountry? Country { get; set; }
    public string? PostalCode { get; set; }
    public bool IsPrimary { get; set; } = true;
}

public class HrisEmployeeDependent : AuditableEntity<Guid>
{
    public Guid EmployeeId { get; set; }
    public HrisEmployee Employee { get; set; } = null!;

    public string FullName { get; set; } = string.Empty;
    public string Relationship { get; set; } = "Spouse"; // Spouse | Child | Parent
    public string Gender { get; set; } = "Female";
    public DateTime? DateOfBirth { get; set; }
    public string? NationalIdNo { get; set; }
    public bool IsTaxDependent { get; set; } = true; // Counts toward PTKP
    public bool IsBpjsCovered { get; set; } = true;  // Covered under BPJS Kesehatan
}

public class HrisEmployeeEducation : AuditableEntity<Guid>
{
    public Guid EmployeeId { get; set; }
    public HrisEmployee Employee { get; set; } = null!;

    public string Degree { get; set; } = "S1"; // SMA, D3, S1, S2, S3
    public string InstitutionName { get; set; } = string.Empty;
    public string? Major { get; set; }
    public int? StartYear { get; set; }
    public int? GraduationYear { get; set; }
    public decimal? Gpa { get; set; }
}

public class HrisEmployeeExperience : AuditableEntity<Guid>
{
    public Guid EmployeeId { get; set; }
    public HrisEmployee Employee { get; set; } = null!;

    public string CompanyName { get; set; } = string.Empty;
    public string JobTitle { get; set; } = string.Empty;
    public DateTime StartDate { get; set; }
    public DateTime? EndDate { get; set; }
    public string? Summary { get; set; }
}

// =========================================================================
// 4. EMPLOYMENT & APPROVABLE CAREER MOVEMENT
// =========================================================================
public class HrisEmployment : AuditableEntity<Guid>
{
    public Guid EmployeeId { get; set; }
    public HrisEmployee Employee { get; set; } = null!;

    public Guid CompanyId { get; set; }
    public HrisCompany Company { get; set; } = null!;

    public Guid EmploymentTypeId { get; set; }
    public HrisEmploymentType EmploymentType { get; set; } = null!;

    public Guid EmploymentStatusId { get; set; }
    public HrisEmploymentStatus EmploymentStatus { get; set; } = null!;

    public Guid PositionId { get; set; }
    public HrisPosition Position { get; set; } = null!;

    public Guid DepartmentId { get; set; }
    public HrisDepartment Department { get; set; } = null!;

    public Guid? CostCenterId { get; set; }
    public HrisCostCenter? CostCenter { get; set; }

    public Guid? WorkLocationId { get; set; }
    public HrisWorkLocation? WorkLocation { get; set; }

    public Guid? ManagerEmployeeId { get; set; }
    public HrisEmployee? ManagerEmployee { get; set; }

    public DateTime JoinDate { get; set; }
    public DateTime? ProbationStartDate { get; set; }
    public DateTime? ProbationEndDate { get; set; }
    public DateTime? ConfirmationDate { get; set; }
    public DateTime? ContractStartDate { get; set; }
    public DateTime? ContractEndDate { get; set; }
    public DateTime? ResignDate { get; set; }
    public Guid? ResignReasonId { get; set; }
    public HrisResignReason? ResignReason { get; set; }
    public DateTime? RehireDate { get; set; }
    public bool IsPrimary { get; set; } = true;
}

/// <summary>
/// Approvable HR Career Movement (Promotion, Mutation, Demotion, Transfer, Contract Renewal).
/// Bound to MenuCode "HR_MOVEMENTS". When Approved, automatically updates HrisEmployment!
/// </summary>
public class HrisEmployeeMovement : ApprovableEntity<Guid>
{
    public Guid EmployeeId { get; set; }
    public HrisEmployee Employee { get; set; } = null!;

    public string MovementType { get; set; } = "Promotion"; // Promotion | Mutation | Demotion | CompanyTransfer | ContractRenewal
    public DateTime EffectiveDate { get; set; }

    public Guid? FromCompanyId { get; set; }
    public Guid ToCompanyId { get; set; }
    public HrisCompany ToCompany { get; set; } = null!;

    public Guid? FromDepartmentId { get; set; }
    public Guid ToDepartmentId { get; set; }
    public HrisDepartment ToDepartment { get; set; } = null!;

    public Guid? FromPositionId { get; set; }
    public Guid ToPositionId { get; set; }
    public HrisPosition ToPosition { get; set; } = null!;

    public Guid? ToEmploymentTypeId { get; set; }
    public HrisEmploymentType? ToEmploymentType { get; set; }

    public Guid? ToWorkLocationId { get; set; }
    public HrisWorkLocation? ToWorkLocation { get; set; }

    public DateTime? NewContractEndDate { get; set; }
    public string? Reason { get; set; }
    public bool IsAppliedToEmployment { get; set; }
}
