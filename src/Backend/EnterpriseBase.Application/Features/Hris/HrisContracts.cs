using EnterpriseBase.Application.Common.CQRS;
using EnterpriseBase.Application.Common.Models;

namespace EnterpriseBase.Application.Features.Hris;

// =============================================================================
// 1. Legal Entities
// =============================================================================
public sealed record GetLegalEntitiesQuery(bool IncludeInactive = true) : IQuery<IReadOnlyList<LegalEntityDto>>;
public sealed record CreateLegalEntityCommand(string Code, string Name, string? TaxId, string? Address, bool IsDefault, bool IsActive = true) : ICommand<LegalEntityDto>;
public sealed record UpdateLegalEntityCommand(Guid Id, string Name, string? TaxId, string? Address, bool IsDefault, bool IsActive) : ICommand<LegalEntityDto>;
public sealed record DeleteLegalEntityCommand(Guid Id) : ICommand<bool>;

public sealed record LegalEntityDto(
    Guid Id,
    string Code,
    string Name,
    string? TaxId,
    string? Address,
    bool IsDefault,
    bool IsActive);

// =============================================================================
// 2. Work Locations (Geofence & Timezone ready for Mobile / Attendance Device)
// =============================================================================
public sealed record GetWorkLocationsQuery(Guid? LegalEntityId = null, bool IncludeInactive = true) : IQuery<IReadOnlyList<WorkLocationDto>>;
public sealed record CreateWorkLocationCommand(
    Guid LegalEntityId,
    string Code,
    string Name,
    string? Address,
    string TimeZone,
    decimal? Latitude,
    decimal? Longitude,
    int GeofenceRadiusMeters = 150,
    bool IsActive = true) : ICommand<WorkLocationDto>;

public sealed record UpdateWorkLocationCommand(
    Guid Id,
    Guid LegalEntityId,
    string Name,
    string? Address,
    string TimeZone,
    decimal? Latitude,
    decimal? Longitude,
    int GeofenceRadiusMeters,
    bool IsActive) : ICommand<WorkLocationDto>;

public sealed record DeleteWorkLocationCommand(Guid Id) : ICommand<bool>;

public sealed record WorkLocationDto(
    Guid Id,
    Guid LegalEntityId,
    string LegalEntityName,
    string Code,
    string Name,
    string? Address,
    string TimeZone,
    decimal? Latitude,
    decimal? Longitude,
    int GeofenceRadiusMeters,
    bool IsActive);

// =============================================================================
// 3. Dynamic Org Unit Types & Org Units Tree
// =============================================================================
public sealed record GetOrgUnitTypesQuery : IQuery<IReadOnlyList<OrgUnitTypeDto>>;
public sealed record CreateOrgUnitTypeCommand(string Code, string Name, int LevelOrder, bool IsActive = true) : ICommand<OrgUnitTypeDto>;
public sealed record UpdateOrgUnitTypeCommand(Guid Id, string Name, int LevelOrder, bool IsActive) : ICommand<OrgUnitTypeDto>;
public sealed record DeleteOrgUnitTypeCommand(Guid Id) : ICommand<bool>;

public sealed record OrgUnitTypeDto(
    Guid Id,
    string Code,
    string Name,
    int LevelOrder,
    bool IsActive);

public sealed record GetOrgUnitsQuery(Guid? LegalEntityId = null, bool IncludeInactive = true) : IQuery<IReadOnlyList<OrgUnitDto>>;
public sealed record CreateOrgUnitCommand(
    Guid? ParentId,
    Guid OrgUnitTypeId,
    Guid LegalEntityId,
    string Code,
    string Name,
    string? CostCenterCode,
    Guid? HeadEmployeeId,
    DateOnly? EffectiveFrom = null,
    bool IsActive = true) : ICommand<OrgUnitDto>;

public sealed record UpdateOrgUnitCommand(
    Guid Id,
    Guid? ParentId,
    Guid OrgUnitTypeId,
    Guid LegalEntityId,
    string Name,
    string? CostCenterCode,
    Guid? HeadEmployeeId,
    DateOnly EffectiveFrom,
    DateOnly? EffectiveTo,
    bool IsActive) : ICommand<OrgUnitDto>;

public sealed record DeleteOrgUnitCommand(Guid Id) : ICommand<bool>;

public sealed record OrgUnitDto(
    Guid Id,
    Guid? ParentId,
    Guid OrgUnitTypeId,
    string OrgUnitTypeCode,
    string OrgUnitTypeName,
    int LevelOrder,
    Guid LegalEntityId,
    string LegalEntityName,
    string Code,
    string Name,
    string? CostCenterCode,
    Guid? HeadEmployeeId,
    string? HeadEmployeeName,
    string HierarchyPath,
    DateOnly EffectiveFrom,
    DateOnly? EffectiveTo,
    bool IsActive,
    int EmployeeCount);

// =============================================================================
// 4. Job Grades & Job Positions
// =============================================================================
public sealed record GetJobGradesQuery : IQuery<IReadOnlyList<JobGradeDto>>;
public sealed record CreateJobGradeCommand(string Code, string Name, int LevelRank, decimal? MinSalary, decimal? MaxSalary, string? Description, bool IsActive = true) : ICommand<JobGradeDto>;
public sealed record UpdateJobGradeCommand(Guid Id, string Name, int LevelRank, decimal? MinSalary, decimal? MaxSalary, string? Description, bool IsActive) : ICommand<JobGradeDto>;
public sealed record DeleteJobGradeCommand(Guid Id) : ICommand<bool>;

public sealed record JobGradeDto(
    Guid Id,
    string Code,
    string Name,
    int LevelRank,
    decimal? MinSalary,
    decimal? MaxSalary,
    string? Description,
    bool IsActive);

public sealed record GetJobPositionsQuery : IQuery<IReadOnlyList<JobPositionDto>>;
public sealed record CreateJobPositionCommand(string Code, string Title, Guid? DefaultOrgUnitId, Guid? DefaultJobGradeId, bool IsActive = true) : ICommand<JobPositionDto>;
public sealed record UpdateJobPositionCommand(Guid Id, string Title, Guid? DefaultOrgUnitId, Guid? DefaultJobGradeId, bool IsActive) : ICommand<JobPositionDto>;
public sealed record DeleteJobPositionCommand(Guid Id) : ICommand<bool>;

public sealed record JobPositionDto(
    Guid Id,
    string Code,
    string Title,
    Guid? DefaultOrgUnitId,
    string? DefaultOrgUnitName,
    Guid? DefaultJobGradeId,
    string? DefaultJobGradeName,
    bool IsActive);

// =============================================================================
// 5. Employees, Effective-Dated Assignments & Contracts
// =============================================================================
public sealed record GetEmployeesQuery(
    string? Search = null,
    Guid? LegalEntityId = null,
    Guid? OrgUnitId = null,
    Guid? WorkLocationId = null,
    string? EmploymentStatus = null,
    string? EmploymentType = null,
    int Page = 1,
    int PageSize = 15) : IQuery<EmployeeListResultDto>;

public sealed record GetEmployeeDetailQuery(Guid Id) : IQuery<EmployeeDetailDto>;
public sealed record GetMyEmployeeProfileQuery : IQuery<EmployeeDetailDto?>;

public sealed record CreateEmployeeCommand(
    string EmployeeNumber,
    string? AttendanceDevicePin,
    Guid? UserId,
    string FullName,
    string? PreferredName,
    string? Email,
    string? Phone,
    string? Gender,
    DateOnly? DateOfBirth,
    string? NationalId,
    string? TaxId,
    string? PtkpStatus,
    string? BankName,
    string? BankAccountNumber,
    string? BankAccountHolder,
    DateOnly JoinDate,
    string EmploymentStatus,
    string EmploymentType,
    Dictionary<string, object?>? CustomAttributes,
    // Initial effective-dated assignment
    Guid LegalEntityId,
    Guid OrgUnitId,
    Guid WorkLocationId,
    Guid JobPositionId,
    Guid? JobGradeId,
    Guid? DirectManagerEmployeeId,
    Guid? MatrixManagerEmployeeId,
    // Optional initial contract
    string? InitialContractNumber = null,
    DateOnly? InitialContractEndDate = null,
    DateOnly? ProbationEndDate = null) : ICommand<EmployeeDetailDto>;

public sealed record UpdateEmployeeCommand(
    Guid Id,
    string? AttendanceDevicePin,
    Guid? UserId,
    string FullName,
    string? PreferredName,
    string? Email,
    string? Phone,
    string? Gender,
    DateOnly? DateOfBirth,
    string? NationalId,
    string? TaxId,
    string? PtkpStatus,
    string? BankName,
    string? BankAccountNumber,
    string? BankAccountHolder,
    DateOnly JoinDate,
    DateOnly? ResignDate,
    string EmploymentStatus,
    string EmploymentType,
    Dictionary<string, object?>? CustomAttributes) : ICommand<EmployeeDetailDto>;

public sealed record DeleteEmployeeCommand(Guid Id) : ICommand<bool>;

public sealed record RecordEmployeeAssignmentCommand(
    Guid EmployeeId,
    DateOnly EffectiveFrom,
    string ChangeReason,
    Guid LegalEntityId,
    Guid OrgUnitId,
    Guid WorkLocationId,
    Guid JobPositionId,
    Guid? JobGradeId,
    Guid? DirectManagerEmployeeId,
    Guid? MatrixManagerEmployeeId,
    string? Notes) : ICommand<EmployeeAssignmentDto>;

public sealed record CreateEmployeeContractCommand(
    Guid EmployeeId,
    string ContractNumber,
    string ContractType,
    DateOnly StartDate,
    DateOnly? EndDate,
    DateOnly? ProbationEndDate,
    string Status,
    string? Notes) : ICommand<EmployeeContractDto>;

public sealed record UpdateEmployeeContractCommand(
    Guid Id,
    string ContractNumber,
    string ContractType,
    DateOnly StartDate,
    DateOnly? EndDate,
    DateOnly? ProbationEndDate,
    string Status,
    string? Notes) : ICommand<EmployeeContractDto>;

public sealed record GetExpiringContractsQuery(int WithinDays = 60) : IQuery<IReadOnlyList<ExpiringContractDto>>;

public sealed record EmployeeStatusCountsDto(int Total, int Active, int Probation, int Resigned, int ExpiringContracts);

public sealed record EmployeeListItemDto(
    Guid Id,
    string EmployeeNumber,
    string? AttendanceDevicePin,
    Guid? UserId,
    string FullName,
    string? Email,
    string? Phone,
    DateOnly JoinDate,
    string EmploymentStatus,
    string EmploymentType,
    string? LegalEntityName,
    string? OrgUnitName,
    string? WorkLocationName,
    string? JobPositionTitle,
    string? JobGradeName,
    string? DirectManagerName,
    DateOnly? ActiveContractEndDate,
    Dictionary<string, object?> CustomAttributes);

public sealed record EmployeeListResultDto(
    PagedResponse<EmployeeListItemDto> PageData,
    EmployeeStatusCountsDto Counts,
    string EffectiveDataScope);

public sealed record EmployeeAssignmentDto(
    Guid Id,
    Guid EmployeeId,
    DateOnly EffectiveFrom,
    DateOnly? EffectiveTo,
    string ChangeReason,
    Guid LegalEntityId,
    string LegalEntityName,
    Guid OrgUnitId,
    string OrgUnitName,
    Guid WorkLocationId,
    string WorkLocationName,
    Guid JobPositionId,
    string JobPositionTitle,
    Guid? JobGradeId,
    string? JobGradeName,
    Guid? DirectManagerEmployeeId,
    string? DirectManagerName,
    Guid? MatrixManagerEmployeeId,
    string? MatrixManagerName,
    string? Notes,
    bool IsCurrent);

public sealed record EmployeeContractDto(
    Guid Id,
    Guid EmployeeId,
    string ContractNumber,
    string ContractType,
    DateOnly StartDate,
    DateOnly? EndDate,
    DateOnly? ProbationEndDate,
    string Status,
    string? Notes,
    int? DaysRemaining);

public sealed record ExpiringContractDto(
    Guid ContractId,
    Guid EmployeeId,
    string EmployeeNumber,
    string EmployeeName,
    string? OrgUnitName,
    string ContractNumber,
    string ContractType,
    DateOnly EndDate,
    int DaysRemaining);

public sealed record EmployeeDetailDto(
    Guid Id,
    string EmployeeNumber,
    string? AttendanceDevicePin,
    Guid? UserId,
    string? LinkedUsername,
    string FullName,
    string? PreferredName,
    string? Email,
    string? Phone,
    string? Gender,
    DateOnly? DateOfBirth,
    string? NationalId,
    string? TaxId,
    string? PtkpStatus,
    string? BankName,
    string? BankAccountNumber,
    string? BankAccountHolder,
    bool SensitiveDataMasked,
    DateOnly JoinDate,
    DateOnly? ResignDate,
    string EmploymentStatus,
    string EmploymentType,
    Dictionary<string, object?> CustomAttributes,
    EmployeeAssignmentDto? CurrentAssignment,
    IReadOnlyList<EmployeeAssignmentDto> Assignments,
    IReadOnlyList<EmployeeContractDto> Contracts);

// =============================================================================
// 6. Custom Field Definitions
// =============================================================================
public sealed record GetCustomFieldDefinitionsQuery(string EntityType = "Employee", bool IncludeInactive = true)
    : IQuery<IReadOnlyList<CustomFieldDefinitionDto>>;

public sealed record CreateCustomFieldDefinitionCommand(
    string EntityType,
    string FieldKey,
    string Label,
    string SectionName,
    string DataType,
    IReadOnlyList<string>? Options,
    bool IsRequired,
    bool IsVisibleInList,
    int SortOrder,
    bool IsActive = true) : ICommand<CustomFieldDefinitionDto>;

public sealed record UpdateCustomFieldDefinitionCommand(
    Guid Id,
    string Label,
    string SectionName,
    string DataType,
    IReadOnlyList<string>? Options,
    bool IsRequired,
    bool IsVisibleInList,
    int SortOrder,
    bool IsActive) : ICommand<CustomFieldDefinitionDto>;

public sealed record DeleteCustomFieldDefinitionCommand(Guid Id) : ICommand<bool>;

public sealed record CustomFieldDefinitionDto(
    Guid Id,
    string EntityType,
    string FieldKey,
    string Label,
    string SectionName,
    string DataType,
    IReadOnlyList<string> Options,
    bool IsRequired,
    bool IsVisibleInList,
    int SortOrder,
    bool IsActive);

// =============================================================================
// 7. Approval Delegations (Out-of-Office)
// =============================================================================
public sealed record GetApprovalDelegationsQuery(bool ActiveOnly = false) : IQuery<IReadOnlyList<ApprovalDelegationDto>>;

public sealed record CreateApprovalDelegationCommand(
    Guid DelegatorUserId,
    Guid DelegateUserId,
    DateOnly StartDate,
    DateOnly EndDate,
    string? MenuCode,
    string? Reason) : ICommand<ApprovalDelegationDto>;

public sealed record DeleteApprovalDelegationCommand(Guid Id) : ICommand<bool>;

public sealed record ApprovalDelegationDto(
    Guid Id,
    Guid DelegatorUserId,
    string DelegatorName,
    Guid DelegateUserId,
    string DelegateName,
    DateOnly StartDate,
    DateOnly EndDate,
    string? MenuCode,
    string? Reason,
    bool IsActive,
    bool IsCurrentlyEffective);
