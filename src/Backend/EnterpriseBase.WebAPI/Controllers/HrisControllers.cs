using EnterpriseBase.Application.Common.CQRS;
using EnterpriseBase.Application.Common.Models;
using EnterpriseBase.Application.Features.Hris;
using EnterpriseBase.Domain.Constants;
using EnterpriseBase.Domain.Entities;
using EnterpriseBase.WebAPI.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EnterpriseBase.WebAPI.Controllers;

[ApiController]
[Route("api/v1/hris")]
[RequiresClientModule(ClientModules.HrisCore)]
[Authorize]
public sealed class HrisReferencesController(IDispatcher dispatcher) : ControllerBase
{
    [HttpGet("references")]
    public async Task<ActionResult<ApiResponse<HrisLookupsDto>>> GetLookups(CancellationToken ct)
    {
        var result = await dispatcher.QueryAsync<GetHrisLookupsQuery, HrisLookupsDto>(new GetHrisLookupsQuery(), ct);
        return Ok(ApiResponse<HrisLookupsDto>.Ok(result));
    }
}

[ApiController]
[Route("api/v1/hris/organization")]
[RequiresClientModule(ClientModules.HrisCore)]
public sealed class HrisOrganizationController(IDispatcher dispatcher) : ControllerBase
{
    [HttpGet("overview")]
    [HasPermission(Permissions.Hris.OrgView)]
    public async Task<ActionResult<ApiResponse<OrganizationOverviewDto>>> GetOverview([FromQuery] Guid? companyId, CancellationToken ct)
    {
        var result = await dispatcher.QueryAsync<GetOrganizationOverviewQuery, OrganizationOverviewDto>(new GetOrganizationOverviewQuery(companyId), ct);
        return Ok(ApiResponse<OrganizationOverviewDto>.Ok(result));
    }

    [HttpPost("companies")]
    [HasPermission(Permissions.Hris.OrgManage)]
    public async Task<ActionResult<ApiResponse<CompanyDto>>> CreateCompany([FromBody] CreateCompanyCommand cmd, CancellationToken ct)
        => StatusCode(201, ApiResponse<CompanyDto>.Ok(await dispatcher.SendAsync<CreateCompanyCommand, CompanyDto>(cmd, ct), "Company created."));

    [HttpPost("legal-entities")]
    [HasPermission(Permissions.Hris.OrgManage)]
    public async Task<ActionResult<ApiResponse<LegalEntityDto>>> CreateLegalEntity([FromBody] CreateLegalEntityCommand cmd, CancellationToken ct)
        => StatusCode(201, ApiResponse<LegalEntityDto>.Ok(await dispatcher.SendAsync<CreateLegalEntityCommand, LegalEntityDto>(cmd, ct), "Legal Entity created."));

    [HttpPost("business-units")]
    [HasPermission(Permissions.Hris.OrgManage)]
    public async Task<ActionResult<ApiResponse<OrgUnitDto>>> CreateBusinessUnit([FromBody] CreateBusinessUnitCommand cmd, CancellationToken ct)
        => StatusCode(201, ApiResponse<OrgUnitDto>.Ok(await dispatcher.SendAsync<CreateBusinessUnitCommand, OrgUnitDto>(cmd, ct), "Business Unit created."));

    [HttpPost("divisions")]
    [HasPermission(Permissions.Hris.OrgManage)]
    public async Task<ActionResult<ApiResponse<OrgUnitDto>>> CreateDivision([FromBody] CreateDivisionCommand cmd, CancellationToken ct)
        => StatusCode(201, ApiResponse<OrgUnitDto>.Ok(await dispatcher.SendAsync<CreateDivisionCommand, OrgUnitDto>(cmd, ct), "Division created."));

    [HttpPost("departments")]
    [HasPermission(Permissions.Hris.OrgManage)]
    public async Task<ActionResult<ApiResponse<DepartmentDto>>> CreateDepartment([FromBody] CreateDepartmentCommand cmd, CancellationToken ct)
        => StatusCode(201, ApiResponse<DepartmentDto>.Ok(await dispatcher.SendAsync<CreateDepartmentCommand, DepartmentDto>(cmd, ct), "Department created."));

    [HttpPost("sections")]
    [HasPermission(Permissions.Hris.OrgManage)]
    public async Task<ActionResult<ApiResponse<OrgUnitDto>>> CreateSection([FromBody] CreateSectionCommand cmd, CancellationToken ct)
        => StatusCode(201, ApiResponse<OrgUnitDto>.Ok(await dispatcher.SendAsync<CreateSectionCommand, OrgUnitDto>(cmd, ct), "Section created."));

    [HttpPost("cost-centers")]
    [HasPermission(Permissions.Hris.OrgManage)]
    public async Task<ActionResult<ApiResponse<CostCenterDto>>> CreateCostCenter([FromBody] CreateCostCenterCommand cmd, CancellationToken ct)
        => StatusCode(201, ApiResponse<CostCenterDto>.Ok(await dispatcher.SendAsync<CreateCostCenterCommand, CostCenterDto>(cmd, ct), "Cost Center created."));

    [HttpPost("work-locations")]
    [HasPermission(Permissions.Hris.OrgManage)]
    public async Task<ActionResult<ApiResponse<WorkLocationDto>>> CreateWorkLocation([FromBody] CreateWorkLocationCommand cmd, CancellationToken ct)
        => StatusCode(201, ApiResponse<WorkLocationDto>.Ok(await dispatcher.SendAsync<CreateWorkLocationCommand, WorkLocationDto>(cmd, ct), "Work Location created."));
}

[ApiController]
[Route("api/v1/hris/jobs")]
[RequiresClientModule(ClientModules.HrisCore)]
public sealed class HrisJobsController(IDispatcher dispatcher) : ControllerBase
{
    [HttpGet("overview")]
    [HasPermission(Permissions.Hris.JobView)]
    public async Task<ActionResult<ApiResponse<JobPositionOverviewDto>>> GetOverview([FromQuery] Guid? companyId, CancellationToken ct)
    {
        var result = await dispatcher.QueryAsync<GetJobPositionOverviewQuery, JobPositionOverviewDto>(new GetJobPositionOverviewQuery(companyId), ct);
        return Ok(ApiResponse<JobPositionOverviewDto>.Ok(result));
    }

    [HttpPost("families")]
    [HasPermission(Permissions.Hris.JobManage)]
    public async Task<ActionResult<ApiResponse<LookupItemDto>>> CreateFamily([FromBody] CreateJobFamilyCommand cmd, CancellationToken ct)
        => StatusCode(201, ApiResponse<LookupItemDto>.Ok(await dispatcher.SendAsync<CreateJobFamilyCommand, LookupItemDto>(cmd, ct), "Job Family created."));

    [HttpPost]
    [HasPermission(Permissions.Hris.JobManage)]
    public async Task<ActionResult<ApiResponse<JobDto>>> CreateJob([FromBody] CreateJobCommand cmd, CancellationToken ct)
        => StatusCode(201, ApiResponse<JobDto>.Ok(await dispatcher.SendAsync<CreateJobCommand, JobDto>(cmd, ct), "Job created."));

    [HttpPost("grades")]
    [HasPermission(Permissions.Hris.JobManage)]
    public async Task<ActionResult<ApiResponse<GradeDto>>> CreateGrade([FromBody] CreateGradeCommand cmd, CancellationToken ct)
        => StatusCode(201, ApiResponse<GradeDto>.Ok(await dispatcher.SendAsync<CreateGradeCommand, GradeDto>(cmd, ct), "Grade created."));

    [HttpPost("grade-steps")]
    [HasPermission(Permissions.Hris.JobManage)]
    public async Task<ActionResult<ApiResponse<GradeStepDto>>> CreateGradeStep([FromBody] CreateGradeStepCommand cmd, CancellationToken ct)
        => StatusCode(201, ApiResponse<GradeStepDto>.Ok(await dispatcher.SendAsync<CreateGradeStepCommand, GradeStepDto>(cmd, ct), "Grade salary step created."));

    [HttpPost("positions")]
    [HasPermission(Permissions.Hris.JobManage)]
    public async Task<ActionResult<ApiResponse<PositionDto>>> CreatePosition([FromBody] CreatePositionCommand cmd, CancellationToken ct)
        => StatusCode(201, ApiResponse<PositionDto>.Ok(await dispatcher.SendAsync<CreatePositionCommand, PositionDto>(cmd, ct), "Position created."));

    [HttpGet("hierarchy")]
    [HasPermission(Permissions.Hris.JobView)]
    public async Task<ActionResult<ApiResponse<PositionHierarchyOverviewDto>>> GetHierarchy(
        [FromQuery] Guid? companyId = null,
        [FromQuery] Guid? departmentId = null,
        CancellationToken ct = default)
        => Ok(ApiResponse<PositionHierarchyOverviewDto>.Ok(
            await dispatcher.QueryAsync<GetPositionHierarchyQuery, PositionHierarchyOverviewDto>(new GetPositionHierarchyQuery(companyId, departmentId), ct)));

    [HttpPut("positions/{id:guid}/parent")]
    [HasPermission(Permissions.Hris.JobManage)]
    public async Task<ActionResult<ApiResponse<PositionDto>>> UpdatePositionParent(
        Guid id,
        [FromBody] UpdateParentRequest req,
        CancellationToken ct)
        => Ok(ApiResponse<PositionDto>.Ok(
            await dispatcher.SendAsync<UpdatePositionHierarchyParentCommand, PositionDto>(
                new UpdatePositionHierarchyParentCommand(id, req.NewParentPositionId, req.EffectiveDate), ct),
            "Position reporting line updated."));

    public sealed record UpdateParentRequest(Guid? NewParentPositionId, DateTime EffectiveDate);
}

[ApiController]
[Route("api/v1/hris/employees")]
[RequiresClientModule(ClientModules.HrisCore)]
public sealed class HrisEmployeesController(IDispatcher dispatcher) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.Hris.EmployeesView)]
    public async Task<ActionResult<ApiResponse<PagedResponse<EmployeeListItemDto>>>> GetList(
        [FromQuery] Guid? companyId = null,
        [FromQuery] Guid? departmentId = null,
        [FromQuery] Guid? employmentStatusId = null,
        [FromQuery] string? search = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 15,
        CancellationToken ct = default)
    {
        var result = await dispatcher.QueryAsync<GetEmployeesQuery, PagedResponse<EmployeeListItemDto>>(
            new GetEmployeesQuery(companyId, departmentId, employmentStatusId, search, page, pageSize), ct);
        return Ok(ApiResponse<PagedResponse<EmployeeListItemDto>>.Ok(result));
    }

    [HttpGet("{id:guid}")]
    [HasPermission(Permissions.Hris.EmployeesView)]
    public async Task<ActionResult<ApiResponse<Employee360Dto>>> Get360(Guid id, CancellationToken ct)
        => Ok(ApiResponse<Employee360Dto>.Ok(await dispatcher.QueryAsync<GetEmployee360Query, Employee360Dto>(new GetEmployee360Query(id), ct)));

    [HttpPost]
    [HasPermission(Permissions.Hris.EmployeesCreate)]
    public async Task<ActionResult<ApiResponse<Employee360Dto>>> Create([FromBody] CreateEmployeeCommand cmd, CancellationToken ct)
        => StatusCode(201, ApiResponse<Employee360Dto>.Ok(await dispatcher.SendAsync<CreateEmployeeCommand, Employee360Dto>(cmd, ct), "Employee onboarded successfully."));

    [HttpPut("{id:guid}")]
    [HasPermission(Permissions.Hris.EmployeesEdit)]
    public async Task<ActionResult<ApiResponse<Employee360Dto>>> UpdateCore(Guid id, [FromBody] UpdateCoreRequest req, CancellationToken ct)
        => Ok(ApiResponse<Employee360Dto>.Ok(await dispatcher.SendAsync<UpdateEmployeeCoreCommand, Employee360Dto>(
            new UpdateEmployeeCoreCommand(id, req.FullName, req.NickName, req.Gender, req.DateOfBirth, req.PlaceOfBirth, req.NationalityId, req.ReligionId, req.MaritalStatusId, req.BloodType, req.UserId, req.IsActive), ct), "Employee profile updated."));

    [HttpPut("{id:guid}/personal-detail")]
    [HasPermission(Permissions.Hris.EmployeesEdit)]
    public async Task<ActionResult<ApiResponse<PersonalDetailDto>>> UpsertPersonal(Guid id, [FromBody] PersonalDetailRequest req, CancellationToken ct)
        => Ok(ApiResponse<PersonalDetailDto>.Ok(await dispatcher.SendAsync<UpsertPersonalDetailCommand, PersonalDetailDto>(
            new UpsertPersonalDetailCommand(id, req.KtpNumber, req.PassportNo, req.PassportExpiry, req.Npwp, req.BpjsKesehatanNo, req.BpjsTkNo, req.DrivingLicenseNo, req.VisaNo, req.KitasNo, req.TaxStatus), ct), "Personal & Tax/BPJS details saved."));

    [HttpPut("{id:guid}/contact")]
    [HasPermission(Permissions.Hris.EmployeesEdit)]
    public async Task<ActionResult<ApiResponse<EmployeeContactDto>>> UpsertContact(Guid id, [FromBody] ContactRequest req, CancellationToken ct)
        => Ok(ApiResponse<EmployeeContactDto>.Ok(await dispatcher.SendAsync<UpsertContactCommand, EmployeeContactDto>(
            new UpsertContactCommand(id, req.EmailPersonal, req.EmailCompany, req.MobileNo, req.EmergencyContactName, req.EmergencyRelation, req.EmergencyPhone), ct), "Contact details saved."));

    [HttpPost("{id:guid}/dependents")]
    [HasPermission(Permissions.Hris.EmployeesEdit)]
    public async Task<ActionResult<ApiResponse<EmployeeDependentDto>>> AddDependent(Guid id, [FromBody] DependentRequest req, CancellationToken ct)
        => StatusCode(201, ApiResponse<EmployeeDependentDto>.Ok(await dispatcher.SendAsync<AddEmployeeDependentCommand, EmployeeDependentDto>(
            new AddEmployeeDependentCommand(id, req.FullName, req.Relationship, req.Gender, req.DateOfBirth, req.NationalIdNo, req.IsTaxDependent, req.IsBpjsCovered), ct), "Dependent added."));

    [HttpDelete("{id:guid}/dependents/{dependentId:guid}")]
    [HasPermission(Permissions.Hris.EmployeesEdit)]
    public async Task<ActionResult<ApiResponse<bool>>> DeleteDependent(Guid id, Guid dependentId, CancellationToken ct)
        => Ok(ApiResponse<bool>.Ok(await dispatcher.SendAsync<DeleteEmployeeDependentCommand, bool>(new DeleteEmployeeDependentCommand(id, dependentId), ct), "Dependent removed."));

    [HttpPost("{id:guid}/educations")]
    [HasPermission(Permissions.Hris.EmployeesEdit)]
    public async Task<ActionResult<ApiResponse<EmployeeEducationDto>>> AddEducation(Guid id, [FromBody] EducationRequest req, CancellationToken ct)
        => StatusCode(201, ApiResponse<EmployeeEducationDto>.Ok(await dispatcher.SendAsync<AddEmployeeEducationCommand, EmployeeEducationDto>(
            new AddEmployeeEducationCommand(id, req.Degree, req.InstitutionName, req.Major, req.StartYear, req.GraduationYear, req.Gpa), ct), "Education record added."));

    [HttpDelete("{id:guid}/educations/{educationId:guid}")]
    [HasPermission(Permissions.Hris.EmployeesEdit)]
    public async Task<ActionResult<ApiResponse<bool>>> DeleteEducation(Guid id, Guid educationId, CancellationToken ct)
        => Ok(ApiResponse<bool>.Ok(await dispatcher.SendAsync<DeleteEmployeeEducationCommand, bool>(new DeleteEmployeeEducationCommand(id, educationId), ct), "Education record removed."));

    [HttpPost("{id:guid}/experiences")]
    [HasPermission(Permissions.Hris.EmployeesEdit)]
    public async Task<ActionResult<ApiResponse<EmployeeExperienceDto>>> AddExperience(Guid id, [FromBody] ExperienceRequest req, CancellationToken ct)
        => StatusCode(201, ApiResponse<EmployeeExperienceDto>.Ok(await dispatcher.SendAsync<AddEmployeeExperienceCommand, EmployeeExperienceDto>(
            new AddEmployeeExperienceCommand(id, req.CompanyName, req.JobTitle, req.StartDate, req.EndDate, req.Summary), ct), "Work experience added."));

    [HttpDelete("{id:guid}/experiences/{experienceId:guid}")]
    [HasPermission(Permissions.Hris.EmployeesEdit)]
    public async Task<ActionResult<ApiResponse<bool>>> DeleteExperience(Guid id, Guid experienceId, CancellationToken ct)
        => Ok(ApiResponse<bool>.Ok(await dispatcher.SendAsync<DeleteEmployeeExperienceCommand, bool>(new DeleteEmployeeExperienceCommand(id, experienceId), ct), "Work experience removed."));

    [HttpDelete("{id:guid}")]
    [HasPermission(Permissions.Hris.EmployeesDelete)]
    public async Task<ActionResult<ApiResponse<bool>>> Delete(Guid id, CancellationToken ct)
        => Ok(ApiResponse<bool>.Ok(await dispatcher.SendAsync<DeleteEmployeeCommand, bool>(new DeleteEmployeeCommand(id), ct), "Employee deleted."));

    public sealed record UpdateCoreRequest(string FullName, string? NickName, string Gender, DateTime? DateOfBirth, string? PlaceOfBirth, Guid? NationalityId, Guid? ReligionId, Guid? MaritalStatusId, string? BloodType, Guid? UserId, bool IsActive);
    public sealed record PersonalDetailRequest(string? KtpNumber, string? PassportNo, DateTime? PassportExpiry, string? Npwp, string? BpjsKesehatanNo, string? BpjsTkNo, string? DrivingLicenseNo, string? VisaNo, string? KitasNo, string TaxStatus);
    public sealed record ContactRequest(string? EmailPersonal, string? EmailCompany, string? MobileNo, string? EmergencyContactName, string? EmergencyRelation, string? EmergencyPhone);
    public sealed record DependentRequest(string FullName, string Relationship, string Gender, DateTime? DateOfBirth, string? NationalIdNo, bool IsTaxDependent, bool IsBpjsCovered);
    public sealed record EducationRequest(string Degree, string InstitutionName, string? Major, int? StartYear, int? GraduationYear, decimal? Gpa);
    public sealed record ExperienceRequest(string CompanyName, string JobTitle, DateTime StartDate, DateTime? EndDate, string? Summary);
}

[ApiController]
[Route("api/v1/hris/movements")]
[RequiresClientModule(ClientModules.HrisCore)]
public sealed class HrisMovementsController(IDispatcher dispatcher) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.Hris.MovementsView)]
    public async Task<ActionResult<ApiResponse<EmployeeMovementListResultDto>>> GetList(
        [FromQuery] Guid? companyId = null,
        [FromQuery] ApprovalStatus? status = null,
        [FromQuery] string? search = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 15,
        CancellationToken ct = default)
        => Ok(ApiResponse<EmployeeMovementListResultDto>.Ok(await dispatcher.QueryAsync<GetEmployeeMovementsQuery, EmployeeMovementListResultDto>(
            new GetEmployeeMovementsQuery(companyId, status, search, page, pageSize), ct)));

    [HttpPost]
    [HasPermission(Permissions.Hris.MovementsCreate)]
    public async Task<ActionResult<ApiResponse<EmployeeMovementItemDto>>> Create([FromBody] CreateEmployeeMovementCommand cmd, CancellationToken ct)
        => StatusCode(201, ApiResponse<EmployeeMovementItemDto>.Ok(await dispatcher.SendAsync<CreateEmployeeMovementCommand, EmployeeMovementItemDto>(cmd, ct),
            cmd.SubmitImmediately ? "Career movement submitted for approval." : "Career movement saved as Draft."));

    [HttpPut("{id:guid}")]
    [HasPermission(Permissions.Hris.MovementsEdit)]
    public async Task<ActionResult<ApiResponse<EmployeeMovementItemDto>>> Update(Guid id, [FromBody] UpdateMovementRequest req, CancellationToken ct)
        => Ok(ApiResponse<EmployeeMovementItemDto>.Ok(await dispatcher.SendAsync<UpdateEmployeeMovementCommand, EmployeeMovementItemDto>(
            new UpdateEmployeeMovementCommand(id, req.MovementType, req.EffectiveDate, req.ToCompanyId, req.ToDepartmentId, req.ToPositionId, req.ToEmploymentTypeId, req.ToWorkLocationId, req.NewContractEndDate, req.Reason), ct), "Draft career movement updated."));

    [HttpDelete("{id:guid}")]
    [HasPermission(Permissions.Hris.MovementsEdit)]
    public async Task<ActionResult<ApiResponse<bool>>> Delete(Guid id, CancellationToken ct)
        => Ok(ApiResponse<bool>.Ok(await dispatcher.SendAsync<DeleteEmployeeMovementCommand, bool>(new DeleteEmployeeMovementCommand(id), ct), "Draft movement deleted."));

    [HttpPost("{id:guid}/submit")]
    [HasPermission(Permissions.Hris.MovementsSubmit)]
    public async Task<ActionResult<ApiResponse<EmployeeMovementItemDto>>> Submit(Guid id, [FromBody] RemarksRequest? req, CancellationToken ct)
    {
        var result = await dispatcher.SendAsync<SubmitEmployeeMovementCommand, EmployeeMovementItemDto>(new SubmitEmployeeMovementCommand(id, req?.Remarks), ct);
        return Ok(ApiResponse<EmployeeMovementItemDto>.Ok(result, $"Movement transitioned to {result.ApprovalStatus}."));
    }

    [HttpPost("{id:guid}/approve")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<EmployeeMovementItemDto>>> Approve(Guid id, [FromBody] RemarksRequest? req, CancellationToken ct)
    {
        var result = await dispatcher.SendAsync<ApproveEmployeeMovementCommand, EmployeeMovementItemDto>(new ApproveEmployeeMovementCommand(id, req?.Remarks), ct);
        return Ok(ApiResponse<EmployeeMovementItemDto>.Ok(result, $"Approved! Status: {result.ApprovalStatus}."));
    }

    [HttpPost("{id:guid}/reject")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<EmployeeMovementItemDto>>> Reject(Guid id, [FromBody] RemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<EmployeeMovementItemDto>.Ok(await dispatcher.SendAsync<RejectEmployeeMovementCommand, EmployeeMovementItemDto>(
            new RejectEmployeeMovementCommand(id, req.Remarks ?? string.Empty), ct), "Career movement rejected (Final)."));

    [HttpPost("{id:guid}/void")]
    [HasPermission(Permissions.Hris.MovementsVoid)]
    public async Task<ActionResult<ApiResponse<EmployeeMovementItemDto>>> Void(Guid id, [FromBody] RemarksRequest req, CancellationToken ct)
        => Ok(ApiResponse<EmployeeMovementItemDto>.Ok(await dispatcher.SendAsync<VoidEmployeeMovementCommand, EmployeeMovementItemDto>(
            new VoidEmployeeMovementCommand(id, req.Remarks ?? string.Empty), ct), "Career movement voided (Final)."));

    public sealed record UpdateMovementRequest(string MovementType, DateTime EffectiveDate, Guid ToCompanyId, Guid ToDepartmentId, Guid ToPositionId, Guid? ToEmploymentTypeId, Guid? ToWorkLocationId, DateTime? NewContractEndDate, string? Reason);
    public sealed record RemarksRequest(string? Remarks);
}
