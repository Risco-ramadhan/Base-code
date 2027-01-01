using EnterpriseBase.Application.Common.CQRS;
using EnterpriseBase.Application.Common.Models;
using EnterpriseBase.Application.Features.Hris;
using EnterpriseBase.Domain.Constants;
using EnterpriseBase.WebAPI.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EnterpriseBase.WebAPI.Controllers;

[ApiController]
[Route("api/v1/hris")]
[RequiresClientModule(ClientModules.HrisCore)]
public sealed class HrisOrganizationController(IDispatcher dispatcher) : ControllerBase
{
    // Legal Entities
    [HttpGet("legal-entities")]
    [HasPermission(Permissions.Hris.OrgView)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<LegalEntityDto>>>> GetLegalEntities(
        [FromQuery] bool includeInactive = true, CancellationToken ct = default)
    {
        var result = await dispatcher.QueryAsync<GetLegalEntitiesQuery, IReadOnlyList<LegalEntityDto>>(
            new GetLegalEntitiesQuery(includeInactive), ct);
        return Ok(ApiResponse<IReadOnlyList<LegalEntityDto>>.Ok(result));
    }

    [HttpPost("legal-entities")]
    [HasPermission(Permissions.Hris.OrgManage)]
    public async Task<ActionResult<ApiResponse<LegalEntityDto>>> CreateLegalEntity(
        [FromBody] CreateLegalEntityCommand cmd, CancellationToken ct)
    {
        var result = await dispatcher.SendAsync<CreateLegalEntityCommand, LegalEntityDto>(cmd, ct);
        return StatusCode(StatusCodes.Status201Created, ApiResponse<LegalEntityDto>.Ok(result, "Legal entity created."));
    }

    [HttpPut("legal-entities/{id:guid}")]
    [HasPermission(Permissions.Hris.OrgManage)]
    public async Task<ActionResult<ApiResponse<LegalEntityDto>>> UpdateLegalEntity(
        Guid id, [FromBody] UpdateLegalEntityRequest req, CancellationToken ct)
    {
        var result = await dispatcher.SendAsync<UpdateLegalEntityCommand, LegalEntityDto>(
            new UpdateLegalEntityCommand(id, req.Name, req.TaxId, req.Address, req.IsDefault, req.IsActive), ct);
        return Ok(ApiResponse<LegalEntityDto>.Ok(result, "Legal entity updated."));
    }

    [HttpDelete("legal-entities/{id:guid}")]
    [HasPermission(Permissions.Hris.OrgManage)]
    public async Task<ActionResult<ApiResponse<bool>>> DeleteLegalEntity(Guid id, CancellationToken ct)
    {
        var result = await dispatcher.SendAsync<DeleteLegalEntityCommand, bool>(new DeleteLegalEntityCommand(id), ct);
        return Ok(ApiResponse<bool>.Ok(result, "Legal entity deleted."));
    }

    // Work Locations
    [HttpGet("work-locations")]
    [HasPermission(Permissions.Hris.OrgView)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<WorkLocationDto>>>> GetWorkLocations(
        [FromQuery] Guid? legalEntityId = null, [FromQuery] bool includeInactive = true, CancellationToken ct = default)
    {
        var result = await dispatcher.QueryAsync<GetWorkLocationsQuery, IReadOnlyList<WorkLocationDto>>(
            new GetWorkLocationsQuery(legalEntityId, includeInactive), ct);
        return Ok(ApiResponse<IReadOnlyList<WorkLocationDto>>.Ok(result));
    }

    [HttpPost("work-locations")]
    [HasPermission(Permissions.Hris.OrgManage)]
    public async Task<ActionResult<ApiResponse<WorkLocationDto>>> CreateWorkLocation(
        [FromBody] CreateWorkLocationCommand cmd, CancellationToken ct)
    {
        var result = await dispatcher.SendAsync<CreateWorkLocationCommand, WorkLocationDto>(cmd, ct);
        return StatusCode(StatusCodes.Status201Created, ApiResponse<WorkLocationDto>.Ok(result, "Work location created."));
    }

    [HttpPut("work-locations/{id:guid}")]
    [HasPermission(Permissions.Hris.OrgManage)]
    public async Task<ActionResult<ApiResponse<WorkLocationDto>>> UpdateWorkLocation(
        Guid id, [FromBody] UpdateWorkLocationRequest req, CancellationToken ct)
    {
        var result = await dispatcher.SendAsync<UpdateWorkLocationCommand, WorkLocationDto>(
            new UpdateWorkLocationCommand(id, req.LegalEntityId, req.Name, req.Address, req.TimeZone,
                req.Latitude, req.Longitude, req.GeofenceRadiusMeters, req.IsActive), ct);
        return Ok(ApiResponse<WorkLocationDto>.Ok(result, "Work location updated."));
    }

    [HttpDelete("work-locations/{id:guid}")]
    [HasPermission(Permissions.Hris.OrgManage)]
    public async Task<ActionResult<ApiResponse<bool>>> DeleteWorkLocation(Guid id, CancellationToken ct)
    {
        var result = await dispatcher.SendAsync<DeleteWorkLocationCommand, bool>(new DeleteWorkLocationCommand(id), ct);
        return Ok(ApiResponse<bool>.Ok(result, "Work location deleted."));
    }

    // Org Unit Types
    [HttpGet("org-unit-types")]
    [HasPermission(Permissions.Hris.OrgView)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<OrgUnitTypeDto>>>> GetOrgUnitTypes(CancellationToken ct)
    {
        var result = await dispatcher.QueryAsync<GetOrgUnitTypesQuery, IReadOnlyList<OrgUnitTypeDto>>(
            new GetOrgUnitTypesQuery(), ct);
        return Ok(ApiResponse<IReadOnlyList<OrgUnitTypeDto>>.Ok(result));
    }

    [HttpPost("org-unit-types")]
    [HasPermission(Permissions.Hris.OrgManage)]
    public async Task<ActionResult<ApiResponse<OrgUnitTypeDto>>> CreateOrgUnitType(
        [FromBody] CreateOrgUnitTypeCommand cmd, CancellationToken ct)
    {
        var result = await dispatcher.SendAsync<CreateOrgUnitTypeCommand, OrgUnitTypeDto>(cmd, ct);
        return StatusCode(StatusCodes.Status201Created, ApiResponse<OrgUnitTypeDto>.Ok(result, "Org unit type created."));
    }

    [HttpPut("org-unit-types/{id:guid}")]
    [HasPermission(Permissions.Hris.OrgManage)]
    public async Task<ActionResult<ApiResponse<OrgUnitTypeDto>>> UpdateOrgUnitType(
        Guid id, [FromBody] UpdateOrgUnitTypeRequest req, CancellationToken ct)
    {
        var result = await dispatcher.SendAsync<UpdateOrgUnitTypeCommand, OrgUnitTypeDto>(
            new UpdateOrgUnitTypeCommand(id, req.Name, req.LevelOrder, req.IsActive), ct);
        return Ok(ApiResponse<OrgUnitTypeDto>.Ok(result, "Org unit type updated."));
    }

    [HttpDelete("org-unit-types/{id:guid}")]
    [HasPermission(Permissions.Hris.OrgManage)]
    public async Task<ActionResult<ApiResponse<bool>>> DeleteOrgUnitType(Guid id, CancellationToken ct)
    {
        var result = await dispatcher.SendAsync<DeleteOrgUnitTypeCommand, bool>(new DeleteOrgUnitTypeCommand(id), ct);
        return Ok(ApiResponse<bool>.Ok(result, "Org unit type deleted."));
    }

    // Org Units
    [HttpGet("org-units")]
    [HasPermission(Permissions.Hris.OrgView)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<OrgUnitDto>>>> GetOrgUnits(
        [FromQuery] Guid? legalEntityId = null, [FromQuery] bool includeInactive = true, CancellationToken ct = default)
    {
        var result = await dispatcher.QueryAsync<GetOrgUnitsQuery, IReadOnlyList<OrgUnitDto>>(
            new GetOrgUnitsQuery(legalEntityId, includeInactive), ct);
        return Ok(ApiResponse<IReadOnlyList<OrgUnitDto>>.Ok(result));
    }

    [HttpPost("org-units")]
    [HasPermission(Permissions.Hris.OrgManage)]
    public async Task<ActionResult<ApiResponse<OrgUnitDto>>> CreateOrgUnit(
        [FromBody] CreateOrgUnitCommand cmd, CancellationToken ct)
    {
        var result = await dispatcher.SendAsync<CreateOrgUnitCommand, OrgUnitDto>(cmd, ct);
        return StatusCode(StatusCodes.Status201Created, ApiResponse<OrgUnitDto>.Ok(result, "Org unit created."));
    }

    [HttpPut("org-units/{id:guid}")]
    [HasPermission(Permissions.Hris.OrgManage)]
    public async Task<ActionResult<ApiResponse<OrgUnitDto>>> UpdateOrgUnit(
        Guid id, [FromBody] UpdateOrgUnitRequest req, CancellationToken ct)
    {
        var result = await dispatcher.SendAsync<UpdateOrgUnitCommand, OrgUnitDto>(
            new UpdateOrgUnitCommand(id, req.ParentId, req.OrgUnitTypeId, req.LegalEntityId, req.Name,
                req.CostCenterCode, req.HeadEmployeeId, req.EffectiveFrom, req.EffectiveTo, req.IsActive), ct);
        return Ok(ApiResponse<OrgUnitDto>.Ok(result, "Org unit updated."));
    }

    [HttpDelete("org-units/{id:guid}")]
    [HasPermission(Permissions.Hris.OrgManage)]
    public async Task<ActionResult<ApiResponse<bool>>> DeleteOrgUnit(Guid id, CancellationToken ct)
    {
        var result = await dispatcher.SendAsync<DeleteOrgUnitCommand, bool>(new DeleteOrgUnitCommand(id), ct);
        return Ok(ApiResponse<bool>.Ok(result, "Org unit deleted."));
    }

    // Job Grades
    [HttpGet("job-grades")]
    [HasPermission(Permissions.Hris.OrgView)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<JobGradeDto>>>> GetJobGrades(CancellationToken ct)
    {
        var result = await dispatcher.QueryAsync<GetJobGradesQuery, IReadOnlyList<JobGradeDto>>(new GetJobGradesQuery(), ct);
        return Ok(ApiResponse<IReadOnlyList<JobGradeDto>>.Ok(result));
    }

    [HttpPost("job-grades")]
    [HasPermission(Permissions.Hris.OrgManage)]
    public async Task<ActionResult<ApiResponse<JobGradeDto>>> CreateJobGrade(
        [FromBody] CreateJobGradeCommand cmd, CancellationToken ct)
    {
        var result = await dispatcher.SendAsync<CreateJobGradeCommand, JobGradeDto>(cmd, ct);
        return StatusCode(StatusCodes.Status201Created, ApiResponse<JobGradeDto>.Ok(result, "Job grade created."));
    }

    [HttpPut("job-grades/{id:guid}")]
    [HasPermission(Permissions.Hris.OrgManage)]
    public async Task<ActionResult<ApiResponse<JobGradeDto>>> UpdateJobGrade(
        Guid id, [FromBody] UpdateJobGradeRequest req, CancellationToken ct)
    {
        var result = await dispatcher.SendAsync<UpdateJobGradeCommand, JobGradeDto>(
            new UpdateJobGradeCommand(id, req.Name, req.LevelRank, req.MinSalary, req.MaxSalary, req.Description, req.IsActive), ct);
        return Ok(ApiResponse<JobGradeDto>.Ok(result, "Job grade updated."));
    }

    [HttpDelete("job-grades/{id:guid}")]
    [HasPermission(Permissions.Hris.OrgManage)]
    public async Task<ActionResult<ApiResponse<bool>>> DeleteJobGrade(Guid id, CancellationToken ct)
    {
        var result = await dispatcher.SendAsync<DeleteJobGradeCommand, bool>(new DeleteJobGradeCommand(id), ct);
        return Ok(ApiResponse<bool>.Ok(result, "Job grade deleted."));
    }

    // Job Positions
    [HttpGet("job-positions")]
    [HasPermission(Permissions.Hris.OrgView)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<JobPositionDto>>>> GetJobPositions(CancellationToken ct)
    {
        var result = await dispatcher.QueryAsync<GetJobPositionsQuery, IReadOnlyList<JobPositionDto>>(new GetJobPositionsQuery(), ct);
        return Ok(ApiResponse<IReadOnlyList<JobPositionDto>>.Ok(result));
    }

    [HttpPost("job-positions")]
    [HasPermission(Permissions.Hris.OrgManage)]
    public async Task<ActionResult<ApiResponse<JobPositionDto>>> CreateJobPosition(
        [FromBody] CreateJobPositionCommand cmd, CancellationToken ct)
    {
        var result = await dispatcher.SendAsync<CreateJobPositionCommand, JobPositionDto>(cmd, ct);
        return StatusCode(StatusCodes.Status201Created, ApiResponse<JobPositionDto>.Ok(result, "Job position created."));
    }

    [HttpPut("job-positions/{id:guid}")]
    [HasPermission(Permissions.Hris.OrgManage)]
    public async Task<ActionResult<ApiResponse<JobPositionDto>>> UpdateJobPosition(
        Guid id, [FromBody] UpdateJobPositionRequest req, CancellationToken ct)
    {
        var result = await dispatcher.SendAsync<UpdateJobPositionCommand, JobPositionDto>(
            new UpdateJobPositionCommand(id, req.Title, req.DefaultOrgUnitId, req.DefaultJobGradeId, req.IsActive), ct);
        return Ok(ApiResponse<JobPositionDto>.Ok(result, "Job position updated."));
    }

    [HttpDelete("job-positions/{id:guid}")]
    [HasPermission(Permissions.Hris.OrgManage)]
    public async Task<ActionResult<ApiResponse<bool>>> DeleteJobPosition(Guid id, CancellationToken ct)
    {
        var result = await dispatcher.SendAsync<DeleteJobPositionCommand, bool>(new DeleteJobPositionCommand(id), ct);
        return Ok(ApiResponse<bool>.Ok(result, "Job position deleted."));
    }

    // Custom Fields
    [HttpGet("custom-fields")]
    [Authorize]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<CustomFieldDefinitionDto>>>> GetCustomFields(
        [FromQuery] string entityType = "Employee", [FromQuery] bool includeInactive = false, CancellationToken ct = default)
    {
        var result = await dispatcher.QueryAsync<GetCustomFieldDefinitionsQuery, IReadOnlyList<CustomFieldDefinitionDto>>(
            new GetCustomFieldDefinitionsQuery(entityType, includeInactive), ct);
        return Ok(ApiResponse<IReadOnlyList<CustomFieldDefinitionDto>>.Ok(result));
    }

    [HttpPost("custom-fields")]
    [HasPermission(Permissions.Hris.CustomFieldsManage)]
    public async Task<ActionResult<ApiResponse<CustomFieldDefinitionDto>>> CreateCustomField(
        [FromBody] CreateCustomFieldDefinitionCommand cmd, CancellationToken ct)
    {
        var result = await dispatcher.SendAsync<CreateCustomFieldDefinitionCommand, CustomFieldDefinitionDto>(cmd, ct);
        return StatusCode(StatusCodes.Status201Created, ApiResponse<CustomFieldDefinitionDto>.Ok(result, "Custom field created."));
    }

    [HttpPut("custom-fields/{id:guid}")]
    [HasPermission(Permissions.Hris.CustomFieldsManage)]
    public async Task<ActionResult<ApiResponse<CustomFieldDefinitionDto>>> UpdateCustomField(
        Guid id, [FromBody] UpdateCustomFieldRequest req, CancellationToken ct)
    {
        var result = await dispatcher.SendAsync<UpdateCustomFieldDefinitionCommand, CustomFieldDefinitionDto>(
            new UpdateCustomFieldDefinitionCommand(id, req.Label, req.SectionName, req.DataType, req.Options,
                req.IsRequired, req.IsVisibleInList, req.SortOrder, req.IsActive), ct);
        return Ok(ApiResponse<CustomFieldDefinitionDto>.Ok(result, "Custom field updated."));
    }

    [HttpDelete("custom-fields/{id:guid}")]
    [HasPermission(Permissions.Hris.CustomFieldsManage)]
    public async Task<ActionResult<ApiResponse<bool>>> DeleteCustomField(Guid id, CancellationToken ct)
    {
        var result = await dispatcher.SendAsync<DeleteCustomFieldDefinitionCommand, bool>(new DeleteCustomFieldDefinitionCommand(id), ct);
        return Ok(ApiResponse<bool>.Ok(result, "Custom field deleted."));
    }

    // Approval Delegations
    [HttpGet("delegations")]
    [HasPermission(Permissions.Hris.DelegationsManage)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<ApprovalDelegationDto>>>> GetDelegations(
        [FromQuery] bool activeOnly = false, CancellationToken ct = default)
    {
        var result = await dispatcher.QueryAsync<GetApprovalDelegationsQuery, IReadOnlyList<ApprovalDelegationDto>>(
            new GetApprovalDelegationsQuery(activeOnly), ct);
        return Ok(ApiResponse<IReadOnlyList<ApprovalDelegationDto>>.Ok(result));
    }

    [HttpPost("delegations")]
    [HasPermission(Permissions.Hris.DelegationsManage)]
    public async Task<ActionResult<ApiResponse<ApprovalDelegationDto>>> CreateDelegation(
        [FromBody] CreateApprovalDelegationCommand cmd, CancellationToken ct)
    {
        var result = await dispatcher.SendAsync<CreateApprovalDelegationCommand, ApprovalDelegationDto>(cmd, ct);
        return StatusCode(StatusCodes.Status201Created, ApiResponse<ApprovalDelegationDto>.Ok(result, "Delegation created."));
    }

    [HttpDelete("delegations/{id:guid}")]
    [HasPermission(Permissions.Hris.DelegationsManage)]
    public async Task<ActionResult<ApiResponse<bool>>> DeleteDelegation(Guid id, CancellationToken ct)
    {
        var result = await dispatcher.SendAsync<DeleteApprovalDelegationCommand, bool>(new DeleteApprovalDelegationCommand(id), ct);
        return Ok(ApiResponse<bool>.Ok(result, "Delegation revoked."));
    }

    public sealed record UpdateLegalEntityRequest(string Name, string? TaxId, string? Address, bool IsDefault, bool IsActive);
    public sealed record UpdateWorkLocationRequest(Guid LegalEntityId, string Name, string? Address, string TimeZone, decimal? Latitude, decimal? Longitude, int GeofenceRadiusMeters, bool IsActive);
    public sealed record UpdateOrgUnitTypeRequest(string Name, int LevelOrder, bool IsActive);
    public sealed record UpdateOrgUnitRequest(Guid? ParentId, Guid OrgUnitTypeId, Guid LegalEntityId, string Name, string? CostCenterCode, Guid? HeadEmployeeId, DateOnly EffectiveFrom, DateOnly? EffectiveTo, bool IsActive);
    public sealed record UpdateJobGradeRequest(string Name, int LevelRank, decimal? MinSalary, decimal? MaxSalary, string? Description, bool IsActive);
    public sealed record UpdateJobPositionRequest(string Title, Guid? DefaultOrgUnitId, Guid? DefaultJobGradeId, bool IsActive);
    public sealed record UpdateCustomFieldRequest(string Label, string SectionName, string DataType, IReadOnlyList<string>? Options, bool IsRequired, bool IsVisibleInList, int SortOrder, bool IsActive);
}

[ApiController]
[Route("api/v1/hris/employees")]
[RequiresClientModule(ClientModules.HrisCore)]
public sealed class HrisEmployeesController(IDispatcher dispatcher) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.Hris.EmployeesView)]
    public async Task<ActionResult<ApiResponse<EmployeeListResultDto>>> GetEmployees(
        [FromQuery] string? search = null,
        [FromQuery] Guid? legalEntityId = null,
        [FromQuery] Guid? orgUnitId = null,
        [FromQuery] Guid? workLocationId = null,
        [FromQuery] string? status = null,
        [FromQuery] string? employmentType = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 15,
        CancellationToken ct = default)
    {
        var result = await dispatcher.QueryAsync<GetEmployeesQuery, EmployeeListResultDto>(
            new GetEmployeesQuery(search, legalEntityId, orgUnitId, workLocationId, status, employmentType, page, pageSize), ct);
        return Ok(ApiResponse<EmployeeListResultDto>.Ok(result));
    }

    /// <summary>
    /// Self-service (ESS) profile endpoint for web & separate native mobile apps.
    /// </summary>
    [HttpGet("me")]
    [Authorize]
    public async Task<ActionResult<ApiResponse<EmployeeDetailDto?>>> GetMyProfile(CancellationToken ct)
    {
        var result = await dispatcher.QueryAsync<GetMyEmployeeProfileQuery, EmployeeDetailDto?>(
            new GetMyEmployeeProfileQuery(), ct);
        return Ok(ApiResponse<EmployeeDetailDto?>.Ok(result));
    }

    [HttpGet("{id:guid}")]
    [HasPermission(Permissions.Hris.EmployeesView)]
    public async Task<ActionResult<ApiResponse<EmployeeDetailDto>>> GetById(Guid id, CancellationToken ct)
    {
        var result = await dispatcher.QueryAsync<GetEmployeeDetailQuery, EmployeeDetailDto>(
            new GetEmployeeDetailQuery(id), ct);
        return Ok(ApiResponse<EmployeeDetailDto>.Ok(result));
    }

    [HttpPost]
    [HasPermission(Permissions.Hris.EmployeesCreate)]
    public async Task<ActionResult<ApiResponse<EmployeeDetailDto>>> Create(
        [FromBody] CreateEmployeeCommand cmd, CancellationToken ct)
    {
        var result = await dispatcher.SendAsync<CreateEmployeeCommand, EmployeeDetailDto>(cmd, ct);
        return StatusCode(StatusCodes.Status201Created, ApiResponse<EmployeeDetailDto>.Ok(result, "Employee created."));
    }

    [HttpPut("{id:guid}")]
    [HasPermission(Permissions.Hris.EmployeesEdit)]
    public async Task<ActionResult<ApiResponse<EmployeeDetailDto>>> Update(
        Guid id, [FromBody] UpdateEmployeeRequest req, CancellationToken ct)
    {
        var result = await dispatcher.SendAsync<UpdateEmployeeCommand, EmployeeDetailDto>(
            new UpdateEmployeeCommand(id, req.AttendanceDevicePin, req.UserId, req.FullName, req.PreferredName,
                req.Email, req.Phone, req.Gender, req.DateOfBirth, req.NationalId, req.TaxId, req.PtkpStatus,
                req.BankName, req.BankAccountNumber, req.BankAccountHolder, req.JoinDate, req.ResignDate,
                req.EmploymentStatus, req.EmploymentType, req.CustomAttributes), ct);
        return Ok(ApiResponse<EmployeeDetailDto>.Ok(result, "Employee updated."));
    }

    [HttpDelete("{id:guid}")]
    [HasPermission(Permissions.Hris.EmployeesDelete)]
    public async Task<ActionResult<ApiResponse<bool>>> Delete(Guid id, CancellationToken ct)
    {
        var result = await dispatcher.SendAsync<DeleteEmployeeCommand, bool>(new DeleteEmployeeCommand(id), ct);
        return Ok(ApiResponse<bool>.Ok(result, "Employee deleted."));
    }

    [HttpPost("{id:guid}/assignments")]
    [HasPermission(Permissions.Hris.EmployeesManageAssignments)]
    public async Task<ActionResult<ApiResponse<EmployeeAssignmentDto>>> RecordAssignment(
        Guid id, [FromBody] RecordAssignmentRequest req, CancellationToken ct)
    {
        var result = await dispatcher.SendAsync<RecordEmployeeAssignmentCommand, EmployeeAssignmentDto>(
            new RecordEmployeeAssignmentCommand(id, req.EffectiveFrom, req.ChangeReason, req.LegalEntityId,
                req.OrgUnitId, req.WorkLocationId, req.JobPositionId, req.JobGradeId,
                req.DirectManagerEmployeeId, req.MatrixManagerEmployeeId, req.Notes), ct);
        return StatusCode(StatusCodes.Status201Created, ApiResponse<EmployeeAssignmentDto>.Ok(result, "Effective-dated assignment recorded."));
    }

    [HttpPost("{id:guid}/contracts")]
    [HasPermission(Permissions.Hris.EmployeesManageAssignments)]
    public async Task<ActionResult<ApiResponse<EmployeeContractDto>>> CreateContract(
        Guid id, [FromBody] CreateContractRequest req, CancellationToken ct)
    {
        var result = await dispatcher.SendAsync<CreateEmployeeContractCommand, EmployeeContractDto>(
            new CreateEmployeeContractCommand(id, req.ContractNumber, req.ContractType, req.StartDate,
                req.EndDate, req.ProbationEndDate, req.Status, req.Notes), ct);
        return StatusCode(StatusCodes.Status201Created, ApiResponse<EmployeeContractDto>.Ok(result, "Contract recorded."));
    }

    [HttpPut("contracts/{contractId:guid}")]
    [HasPermission(Permissions.Hris.EmployeesManageAssignments)]
    public async Task<ActionResult<ApiResponse<EmployeeContractDto>>> UpdateContract(
        Guid contractId, [FromBody] CreateContractRequest req, CancellationToken ct)
    {
        var result = await dispatcher.SendAsync<UpdateEmployeeContractCommand, EmployeeContractDto>(
            new UpdateEmployeeContractCommand(contractId, req.ContractNumber, req.ContractType, req.StartDate,
                req.EndDate, req.ProbationEndDate, req.Status, req.Notes), ct);
        return Ok(ApiResponse<EmployeeContractDto>.Ok(result, "Contract updated."));
    }

    [HttpGet("contracts/expiring")]
    [HasPermission(Permissions.Hris.EmployeesView)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<ExpiringContractDto>>>> GetExpiringContracts(
        [FromQuery] int withinDays = 60, CancellationToken ct = default)
    {
        var result = await dispatcher.QueryAsync<GetExpiringContractsQuery, IReadOnlyList<ExpiringContractDto>>(
            new GetExpiringContractsQuery(withinDays), ct);
        return Ok(ApiResponse<IReadOnlyList<ExpiringContractDto>>.Ok(result));
    }

    public sealed record UpdateEmployeeRequest(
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
        Dictionary<string, object?>? CustomAttributes);

    public sealed record RecordAssignmentRequest(
        DateOnly EffectiveFrom,
        string ChangeReason,
        Guid LegalEntityId,
        Guid OrgUnitId,
        Guid WorkLocationId,
        Guid JobPositionId,
        Guid? JobGradeId,
        Guid? DirectManagerEmployeeId,
        Guid? MatrixManagerEmployeeId,
        string? Notes);

    public sealed record CreateContractRequest(
        string ContractNumber,
        string ContractType,
        DateOnly StartDate,
        DateOnly? EndDate,
        DateOnly? ProbationEndDate,
        string Status,
        string? Notes);
}
