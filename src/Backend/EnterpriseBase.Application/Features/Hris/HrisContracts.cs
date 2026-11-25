using EnterpriseBase.Application.Common.CQRS;
using EnterpriseBase.Application.Common.Models;
using EnterpriseBase.Domain.Entities;

namespace EnterpriseBase.Application.Features.Hris;

// =========================================================================
// 1. REFERENCE LOOKUPS
// =========================================================================
public sealed record GetHrisLookupsQuery : IQuery<HrisLookupsDto>;

public sealed record LookupItemDto(Guid Id, string Code, string Name, Guid? ParentId = null, string? Extra = null);

public sealed record HrisLookupsDto(
    IReadOnlyList<LookupItemDto> Countries,
    IReadOnlyList<LookupItemDto> Provinces,
    IReadOnlyList<LookupItemDto> Cities,
    IReadOnlyList<LookupItemDto> Currencies,
    IReadOnlyList<LookupItemDto> Religions,
    IReadOnlyList<LookupItemDto> MaritalStatuses,
    IReadOnlyList<LookupItemDto> AddressTypes,
    IReadOnlyList<LookupItemDto> EmploymentTypes,
    IReadOnlyList<LookupItemDto> EmploymentStatuses,
    IReadOnlyList<LookupItemDto> ResignReasons);

// =========================================================================
// 2. MULTI-COMPANY ORGANIZATION STRUCTURE
// =========================================================================
public sealed record GetOrganizationOverviewQuery(Guid? CompanyId = null) : IQuery<OrganizationOverviewDto>;

public sealed record CreateCompanyCommand(string Code, string Name, string? TaxId, string? Industry, string? Address, string? Phone, string? Email) : ICommand<CompanyDto>;
public sealed record CreateLegalEntityCommand(Guid CompanyId, string Code, string Name, string? TaxId, Guid? CountryId) : ICommand<LegalEntityDto>;
public sealed record CreateBusinessUnitCommand(Guid LegalEntityId, string Code, string Name) : ICommand<OrgUnitDto>;
public sealed record CreateDivisionCommand(Guid BusinessUnitId, string Code, string Name) : ICommand<OrgUnitDto>;
public sealed record CreateDepartmentCommand(Guid DivisionId, Guid? CostCenterId, string Code, string Name) : ICommand<DepartmentDto>;
public sealed record CreateSectionCommand(Guid DepartmentId, string Code, string Name) : ICommand<OrgUnitDto>;
public sealed record CreateCostCenterCommand(Guid CompanyId, string Code, string Name) : ICommand<CostCenterDto>;
public sealed record CreateWorkLocationCommand(Guid CompanyId, string Code, string Name, string? Address, Guid? CityId, decimal? Latitude, decimal? Longitude, int GeofenceRadiusMeters = 150) : ICommand<WorkLocationDto>;

public sealed record CompanyDto(Guid Id, string Code, string Name, string? TaxId, string? Industry, string? Address, string? Phone, string? Email, bool IsActive, int EmployeeCount, int LegalEntityCount);
public sealed record LegalEntityDto(Guid Id, Guid CompanyId, string CompanyName, string Code, string Name, string? TaxId, string? CountryName, bool IsActive);
public sealed record OrgUnitDto(Guid Id, Guid ParentId, string ParentName, Guid CompanyId, string CompanyName, string Code, string Name, bool IsActive);
public sealed record DepartmentDto(Guid Id, Guid DivisionId, string DivisionName, Guid CompanyId, string CompanyName, Guid? CostCenterId, string? CostCenterCode, string Code, string Name, bool IsActive, int Headcount);
public sealed record CostCenterDto(Guid Id, Guid CompanyId, string CompanyName, string Code, string Name, bool IsActive);
public sealed record WorkLocationDto(Guid Id, Guid CompanyId, string CompanyName, string Code, string Name, string? Address, string? CityName, decimal? Latitude, decimal? Longitude, int GeofenceRadiusMeters, bool IsActive);

public sealed record OrganizationOverviewDto(
    IReadOnlyList<CompanyDto> Companies,
    IReadOnlyList<LegalEntityDto> LegalEntities,
    IReadOnlyList<OrgUnitDto> BusinessUnits,
    IReadOnlyList<OrgUnitDto> Divisions,
    IReadOnlyList<DepartmentDto> Departments,
    IReadOnlyList<OrgUnitDto> Sections,
    IReadOnlyList<CostCenterDto> CostCenters,
    IReadOnlyList<WorkLocationDto> WorkLocations);

// =========================================================================
// 3. JOB, GRADE & POSITION
// =========================================================================
public sealed record GetJobPositionOverviewQuery(Guid? CompanyId = null) : IQuery<JobPositionOverviewDto>;

public sealed record CreateJobFamilyCommand(string Code, string Name) : ICommand<LookupItemDto>;
public sealed record CreateJobCommand(string Code, string Title, Guid? JobFamilyId, Guid? JobFunctionId, string? Description) : ICommand<JobDto>;
public sealed record CreateGradeCommand(string Code, string Name, int Level, string? Band) : ICommand<GradeDto>;
public sealed record CreateGradeStepCommand(Guid GradeId, int StepNo, decimal MinSalary, decimal MidSalary, decimal MaxSalary) : ICommand<GradeStepDto>;
public sealed record CreatePositionCommand(Guid CompanyId, Guid? DepartmentId, string Code, string Name, Guid JobId, Guid GradeId, Guid? ParentPositionId, int BudgetHeadcount) : ICommand<PositionDto>;

public sealed record JobDto(Guid Id, string Code, string Title, Guid? JobFamilyId, string? JobFamilyName, Guid? JobFunctionId, string? JobFunctionName, string? Description, bool IsActive);
public sealed record GradeStepDto(Guid Id, Guid GradeId, int StepNo, decimal MinSalary, decimal MidSalary, decimal MaxSalary);
public sealed record GradeDto(Guid Id, string Code, string Name, int Level, string? Band, bool IsActive, IReadOnlyList<GradeStepDto> Steps);
public sealed record PositionDto(
    Guid Id,
    Guid CompanyId,
    string CompanyName,
    Guid? DepartmentId,
    string? DepartmentName,
    string Code,
    string Name,
    Guid JobId,
    string JobTitle,
    Guid GradeId,
    string GradeCode,
    string GradeName,
    Guid? ParentPositionId,
    string? ParentPositionName,
    int BudgetHeadcount,
    int FilledHeadcount,
    bool IsActive);

public sealed record JobPositionOverviewDto(
    IReadOnlyList<LookupItemDto> JobFamilies,
    IReadOnlyList<LookupItemDto> JobFunctions,
    IReadOnlyList<JobDto> Jobs,
    IReadOnlyList<GradeDto> Grades,
    IReadOnlyList<PositionDto> Positions);

public sealed record GetPositionHierarchyQuery(Guid? CompanyId = null, Guid? DepartmentId = null) : IQuery<PositionHierarchyOverviewDto>;

public sealed record UpdatePositionHierarchyParentCommand(
    Guid PositionId,
    Guid? NewParentPositionId,
    DateTime EffectiveDate) : ICommand<PositionDto>;

public sealed record PositionOccupantDto(
    Guid EmployeeId,
    string EmployeeNo,
    string FullName,
    string? EmploymentType,
    DateTime JoinDate);

public sealed record PositionHierarchyNodeDto(
    Guid Id,
    Guid CompanyId,
    string CompanyName,
    Guid? DepartmentId,
    string? DepartmentName,
    string Code,
    string Name,
    string JobTitle,
    string GradeCode,
    string GradeName,
    int GradeLevel,
    Guid? ParentPositionId,
    int BudgetHeadcount,
    int FilledHeadcount,
    bool IsActive,
    IReadOnlyList<PositionOccupantDto> Occupants,
    IReadOnlyList<PositionHierarchyNodeDto> Children);

public sealed record PositionHierarchyHistoryDto(
    Guid Id,
    string PositionCode,
    string PositionName,
    string ParentPositionCode,
    string ParentPositionName,
    DateTime StartDate,
    DateTime? EndDate,
    bool IsActive);

public sealed record PositionHierarchyOverviewDto(
    IReadOnlyList<PositionHierarchyNodeDto> Roots,
    int TotalPositions,
    int TotalBudgetHeadcount,
    int TotalFilledHeadcount,
    int VacantSlots,
    IReadOnlyList<PositionHierarchyHistoryDto> RecentHistories);

// =========================================================================
// 4. EMPLOYEE 360 CORE & EMPLOYMENT
// =========================================================================
public sealed record GetEmployeesQuery(
    Guid? CompanyId = null,
    Guid? DepartmentId = null,
    Guid? EmploymentStatusId = null,
    string? Search = null,
    int Page = 1,
    int PageSize = 15) : IQuery<PagedResponse<EmployeeListItemDto>>;

public sealed record GetEmployee360Query(Guid Id) : IQuery<Employee360Dto>;

public sealed record CreateEmployeeCommand(
    Guid CompanyId,
    string EmployeeNo,
    string FullName,
    string? NickName,
    string Gender,
    DateTime? DateOfBirth,
    string? PlaceOfBirth,
    Guid? NationalityId,
    Guid? ReligionId,
    Guid? MaritalStatusId,
    string? BloodType,
    DateTime HireDate,
    Guid? UserId,
    // Primary Contact
    string? EmailCompany,
    string? EmailPersonal,
    string? MobileNo,
    // Personal / Tax / BPJS
    string? KtpNumber,
    string? Npwp,
    string? BpjsKesehatanNo,
    string? BpjsTkNo,
    string TaxStatus,
    // Primary Employment
    Guid EmploymentTypeId,
    Guid EmploymentStatusId,
    Guid DepartmentId,
    Guid PositionId,
    Guid? WorkLocationId,
    DateTime? ContractStartDate,
    DateTime? ContractEndDate) : ICommand<Employee360Dto>;

public sealed record UpdateEmployeeCoreCommand(
    Guid Id,
    string FullName,
    string? NickName,
    string Gender,
    DateTime? DateOfBirth,
    string? PlaceOfBirth,
    Guid? NationalityId,
    Guid? ReligionId,
    Guid? MaritalStatusId,
    string? BloodType,
    Guid? UserId,
    bool IsActive) : ICommand<Employee360Dto>;

public sealed record UpsertPersonalDetailCommand(
    Guid EmployeeId,
    string? KtpNumber,
    string? PassportNo,
    DateTime? PassportExpiry,
    string? Npwp,
    string? BpjsKesehatanNo,
    string? BpjsTkNo,
    string? DrivingLicenseNo,
    string? VisaNo,
    string? KitasNo,
    string TaxStatus) : ICommand<PersonalDetailDto>;

public sealed record UpsertContactCommand(
    Guid EmployeeId,
    string? EmailPersonal,
    string? EmailCompany,
    string? MobileNo,
    string? EmergencyContactName,
    string? EmergencyRelation,
    string? EmergencyPhone) : ICommand<EmployeeContactDto>;

public sealed record AddEmployeeDependentCommand(
    Guid EmployeeId,
    string FullName,
    string Relationship,
    string Gender,
    DateTime? DateOfBirth,
    string? NationalIdNo,
    bool IsTaxDependent,
    bool IsBpjsCovered) : ICommand<EmployeeDependentDto>;

public sealed record DeleteEmployeeDependentCommand(Guid EmployeeId, Guid DependentId) : ICommand<bool>;

public sealed record AddEmployeeEducationCommand(
    Guid EmployeeId,
    string Degree,
    string InstitutionName,
    string? Major,
    int? StartYear,
    int? GraduationYear,
    decimal? Gpa) : ICommand<EmployeeEducationDto>;

public sealed record DeleteEmployeeEducationCommand(Guid EmployeeId, Guid EducationId) : ICommand<bool>;

public sealed record AddEmployeeExperienceCommand(
    Guid EmployeeId,
    string CompanyName,
    string JobTitle,
    DateTime StartDate,
    DateTime? EndDate,
    string? Summary) : ICommand<EmployeeExperienceDto>;

public sealed record DeleteEmployeeExperienceCommand(Guid EmployeeId, Guid ExperienceId) : ICommand<bool>;
public sealed record DeleteEmployeeCommand(Guid Id) : ICommand<bool>;

public sealed record EmployeeListItemDto(
    Guid Id,
    Guid CompanyId,
    string CompanyCode,
    string CompanyName,
    string EmployeeNo,
    string FullName,
    string Gender,
    string? EmailCompany,
    string? MobileNo,
    string? DepartmentName,
    string? PositionName,
    string? GradeCode,
    string? EmploymentTypeName,
    string? EmploymentStatusName,
    string? WorkLocationName,
    string TaxStatus,
    DateTime HireDate,
    bool HasEssAccount,
    bool IsActive);

public sealed record PersonalDetailDto(
    string? KtpNumber,
    string? PassportNo,
    DateTime? PassportExpiry,
    string? Npwp,
    string? BpjsKesehatanNo,
    string? BpjsTkNo,
    string? DrivingLicenseNo,
    string? VisaNo,
    string? KitasNo,
    string TaxStatus);

public sealed record EmployeeContactDto(
    Guid Id,
    string? EmailPersonal,
    string? EmailCompany,
    string? MobileNo,
    string? EmergencyContactName,
    string? EmergencyRelation,
    string? EmergencyPhone,
    bool IsPrimary);

public sealed record EmployeeAddressDto(
    Guid Id,
    string AddressTypeName,
    string AddressLine1,
    string? AddressLine2,
    string? CityName,
    string? ProvinceName,
    string? CountryName,
    string? PostalCode,
    bool IsPrimary);

public sealed record EmployeeDependentDto(
    Guid Id,
    string FullName,
    string Relationship,
    string Gender,
    DateTime? DateOfBirth,
    string? NationalIdNo,
    bool IsTaxDependent,
    bool IsBpjsCovered);

public sealed record EmployeeEducationDto(
    Guid Id,
    string Degree,
    string InstitutionName,
    string? Major,
    int? StartYear,
    int? GraduationYear,
    decimal? Gpa);

public sealed record EmployeeExperienceDto(
    Guid Id,
    string CompanyName,
    string JobTitle,
    DateTime StartDate,
    DateTime? EndDate,
    string? Summary);

public sealed record EmploymentSummaryDto(
    Guid Id,
    Guid CompanyId,
    string CompanyName,
    Guid EmploymentTypeId,
    string EmploymentTypeName,
    Guid EmploymentStatusId,
    string EmploymentStatusName,
    Guid DepartmentId,
    string DepartmentName,
    Guid PositionId,
    string PositionName,
    string GradeCode,
    Guid? WorkLocationId,
    string? WorkLocationName,
    DateTime JoinDate,
    DateTime? ContractStartDate,
    DateTime? ContractEndDate,
    bool IsPrimary);

public sealed record Employee360Dto(
    Guid Id,
    Guid CompanyId,
    string CompanyName,
    Guid? UserId,
    string? LinkedUsername,
    string EmployeeNo,
    string FullName,
    string? NickName,
    string Gender,
    DateTime? DateOfBirth,
    string? PlaceOfBirth,
    Guid? NationalityId,
    string? NationalityName,
    Guid? ReligionId,
    string? ReligionName,
    Guid? MaritalStatusId,
    string? MaritalStatusName,
    string? BloodType,
    DateTime HireDate,
    bool IsActive,
    PersonalDetailDto PersonalDetail,
    EmployeeContactDto? PrimaryContact,
    IReadOnlyList<EmployeeAddressDto> Addresses,
    IReadOnlyList<EmployeeDependentDto> Dependents,
    IReadOnlyList<EmployeeEducationDto> Educations,
    IReadOnlyList<EmployeeExperienceDto> Experiences,
    EmploymentSummaryDto? ActiveEmployment,
    IReadOnlyList<EmployeeMovementItemDto> Movements);

// =========================================================================
// 5. APPROVABLE CAREER MOVEMENTS (MenuCode: HR_MOVEMENTS)
// =========================================================================
public sealed record GetEmployeeMovementsQuery(
    Guid? CompanyId = null,
    ApprovalStatus? Status = null,
    string? Search = null,
    int Page = 1,
    int PageSize = 15) : IQuery<EmployeeMovementListResultDto>;

public sealed record CreateEmployeeMovementCommand(
    Guid EmployeeId,
    string MovementType,
    DateTime EffectiveDate,
    Guid ToCompanyId,
    Guid ToDepartmentId,
    Guid ToPositionId,
    Guid? ToEmploymentTypeId,
    Guid? ToWorkLocationId,
    DateTime? NewContractEndDate,
    string? Reason,
    bool SubmitImmediately = false) : ICommand<EmployeeMovementItemDto>;

public sealed record UpdateEmployeeMovementCommand(
    Guid Id,
    string MovementType,
    DateTime EffectiveDate,
    Guid ToCompanyId,
    Guid ToDepartmentId,
    Guid ToPositionId,
    Guid? ToEmploymentTypeId,
    Guid? ToWorkLocationId,
    DateTime? NewContractEndDate,
    string? Reason) : ICommand<EmployeeMovementItemDto>;

public sealed record DeleteEmployeeMovementCommand(Guid Id) : ICommand<bool>;
public sealed record SubmitEmployeeMovementCommand(Guid Id, string? Notes) : ICommand<EmployeeMovementItemDto>;
public sealed record ApproveEmployeeMovementCommand(Guid Id, string? Comments) : ICommand<EmployeeMovementItemDto>;
public sealed record RejectEmployeeMovementCommand(Guid Id, string Comments) : ICommand<EmployeeMovementItemDto>;
public sealed record VoidEmployeeMovementCommand(Guid Id, string Reason) : ICommand<EmployeeMovementItemDto>;

public sealed record EmployeeMovementSummaryCountsDto(int Draft, int Pending, int Approved, int Rejected, int Void);

public sealed record EmployeeMovementListResultDto(
    PagedResponse<EmployeeMovementItemDto> PageData,
    EmployeeMovementSummaryCountsDto Counts,
    bool MenuRequiresApproval,
    int MenuApprovalStepsCount);

public sealed record EmployeeMovementItemDto(
    Guid Id,
    string DocumentNumber,
    Guid EmployeeId,
    string EmployeeNo,
    string EmployeeName,
    string MovementType,
    DateTime EffectiveDate,
    string? FromCompanyName,
    Guid ToCompanyId,
    string ToCompanyName,
    string? FromDepartmentName,
    Guid ToDepartmentId,
    string ToDepartmentName,
    string? FromPositionName,
    Guid ToPositionId,
    string ToPositionName,
    string? Reason,
    bool IsAppliedToEmployment,
    ApprovalStatus ApprovalStatus,
    int CurrentStepOrder,
    int TotalSteps,
    Guid? ApprovalInstanceId,
    string? SubmittedBy,
    string? FinalizedBy,
    string? StatusRemarks,
    DateTime CreatedAt,
    bool CanCurrentUserApprove);
