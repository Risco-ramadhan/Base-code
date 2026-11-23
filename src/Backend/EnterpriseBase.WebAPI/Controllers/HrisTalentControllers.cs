using EnterpriseBase.Application.Common.CQRS;
using EnterpriseBase.Application.Common.Models;
using EnterpriseBase.Application.Features.Hris;
using EnterpriseBase.Domain.Constants;
using EnterpriseBase.Domain.Entities;
using EnterpriseBase.WebAPI.Security;
using Microsoft.AspNetCore.Mvc;

namespace EnterpriseBase.WebAPI.Controllers;

[ApiController]
[Route("api/v1/hris/recruitment")]
[RequiresClientModule(ClientModules.HrisTalent)]
public sealed class HrisRecruitmentController(IDispatcher dispatcher) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.Hris.RecruitmentView)]
    public async Task<ActionResult<ApiResponse<RecruitmentOverviewDto>>> GetOverview(
        [FromQuery] Guid? companyId = null,
        [FromQuery] ApprovalStatus? status = null,
        [FromQuery] string? search = null,
        CancellationToken ct = default)
        => Ok(ApiResponse<RecruitmentOverviewDto>.Ok(await dispatcher.QueryAsync<GetRecruitmentOverviewQuery, RecruitmentOverviewDto>(
            new GetRecruitmentOverviewQuery(companyId, status, search), ct)));

    [HttpPost("vacancies")]
    [HasPermission(Permissions.Hris.RecruitmentManage)]
    public async Task<ActionResult<ApiResponse<JobVacancyItemDto>>> CreateVacancy([FromBody] CreateJobVacancyCommand cmd, CancellationToken ct)
        => StatusCode(201, ApiResponse<JobVacancyItemDto>.Ok(await dispatcher.SendAsync<CreateJobVacancyCommand, JobVacancyItemDto>(cmd, ct),
            cmd.SubmitImmediately ? "Job vacancy submitted for approval." : "Job vacancy saved as Draft."));

    [HttpDelete("vacancies/{id:guid}")]
    [HasPermission(Permissions.Hris.RecruitmentManage)]
    public async Task<ActionResult<ApiResponse<bool>>> DeleteVacancy(Guid id, CancellationToken ct)
        => Ok(ApiResponse<bool>.Ok(await dispatcher.SendAsync<DeleteJobVacancyCommand, bool>(new DeleteJobVacancyCommand(id), ct), "Draft vacancy deleted."));

    [HttpPost("vacancies/{id:guid}/submit")]
    [HasPermission(Permissions.Hris.RecruitmentSubmit)]
    public async Task<ActionResult<ApiResponse<JobVacancyItemDto>>> SubmitVacancy(Guid id, [FromBody] RemarksDto? req, CancellationToken ct)
        => Ok(ApiResponse<JobVacancyItemDto>.Ok(await dispatcher.SendAsync<SubmitJobVacancyCommand, JobVacancyItemDto>(new SubmitJobVacancyCommand(id, req?.Remarks), ct), "Vacancy submitted."));

    [HttpPost("vacancies/{id:guid}/approve")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<JobVacancyItemDto>>> ApproveVacancy(Guid id, [FromBody] RemarksDto? req, CancellationToken ct)
        => Ok(ApiResponse<JobVacancyItemDto>.Ok(await dispatcher.SendAsync<ApproveJobVacancyCommand, JobVacancyItemDto>(new ApproveJobVacancyCommand(id, req?.Remarks), ct), "Vacancy approved & opened."));

    [HttpPost("vacancies/{id:guid}/reject")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<JobVacancyItemDto>>> RejectVacancy(Guid id, [FromBody] RemarksDto req, CancellationToken ct)
        => Ok(ApiResponse<JobVacancyItemDto>.Ok(await dispatcher.SendAsync<RejectJobVacancyCommand, JobVacancyItemDto>(new RejectJobVacancyCommand(id, req.Remarks ?? string.Empty), ct), "Vacancy rejected (Final)."));

    [HttpPost("vacancies/{id:guid}/void")]
    [HasPermission(Permissions.Hris.RecruitmentVoid)]
    public async Task<ActionResult<ApiResponse<JobVacancyItemDto>>> VoidVacancy(Guid id, [FromBody] RemarksDto req, CancellationToken ct)
        => Ok(ApiResponse<JobVacancyItemDto>.Ok(await dispatcher.SendAsync<VoidJobVacancyCommand, JobVacancyItemDto>(new VoidJobVacancyCommand(id, req.Remarks ?? string.Empty), ct), "Vacancy voided & closed."));

    [HttpPost("applicants")]
    [HasPermission(Permissions.Hris.RecruitmentManage)]
    public async Task<ActionResult<ApiResponse<ApplicantItemDto>>> CreateApplicant([FromBody] CreateApplicantCommand cmd, CancellationToken ct)
        => StatusCode(201, ApiResponse<ApplicantItemDto>.Ok(await dispatcher.SendAsync<CreateApplicantCommand, ApplicantItemDto>(cmd, ct), "Candidate added to pipeline."));

    [HttpPut("applicants/{id:guid}/stage")]
    [HasPermission(Permissions.Hris.RecruitmentManage)]
    public async Task<ActionResult<ApiResponse<ApplicantItemDto>>> MoveStage(Guid id, [FromBody] MoveStageBody body, CancellationToken ct)
        => Ok(ApiResponse<ApplicantItemDto>.Ok(await dispatcher.SendAsync<MoveApplicantStageCommand, ApplicantItemDto>(
            new MoveApplicantStageCommand(id, body.TargetStageId, body.RatingScore, body.OfferedSalary, body.Notes), ct), "Candidate stage updated."));

    [HttpPost("applicants/{id:guid}/hire")]
    [HasPermission(Permissions.Hris.RecruitmentHire)]
    public async Task<ActionResult<ApiResponse<ApplicantItemDto>>> HireAndConvert(Guid id, [FromBody] HireConvertBody body, CancellationToken ct)
        => Ok(ApiResponse<ApplicantItemDto>.Ok(await dispatcher.SendAsync<ConvertApplicantToEmployeeCommand, ApplicantItemDto>(
            new ConvertApplicantToEmployeeCommand(id, body.EmployeeNo, body.JoinDate, body.InitialBasicSalary), ct), "Candidate hired & converted to active Employee!"));

    public sealed record RemarksDto(string? Remarks);
    public sealed record MoveStageBody(Guid TargetStageId, int? RatingScore, decimal? OfferedSalary, string? Notes);
    public sealed record HireConvertBody(string EmployeeNo, DateTime JoinDate, decimal InitialBasicSalary);
}

[ApiController]
[Route("api/v1/hris/performance")]
[RequiresClientModule(ClientModules.HrisTalent)]
public sealed class HrisPerformanceController(IDispatcher dispatcher) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.Hris.PerformanceView)]
    public async Task<ActionResult<ApiResponse<PerformanceOverviewDto>>> GetOverview(
        [FromQuery] Guid? companyId = null,
        [FromQuery] Guid? cycleId = null,
        [FromQuery] ApprovalStatus? status = null,
        CancellationToken ct = default)
        => Ok(ApiResponse<PerformanceOverviewDto>.Ok(await dispatcher.QueryAsync<GetPerformanceOverviewQuery, PerformanceOverviewDto>(
            new GetPerformanceOverviewQuery(companyId, cycleId, status), ct)));

    [HttpPost("cycles")]
    [HasPermission(Permissions.Hris.PerformanceManage)]
    public async Task<ActionResult<ApiResponse<AppraisalCycleDto>>> CreateCycle([FromBody] CreateAppraisalCycleCommand cmd, CancellationToken ct)
        => StatusCode(201, ApiResponse<AppraisalCycleDto>.Ok(await dispatcher.SendAsync<CreateAppraisalCycleCommand, AppraisalCycleDto>(cmd, ct), "Appraisal cycle created."));

    [HttpPost("appraisals")]
    [HasPermission(Permissions.Hris.PerformanceManage)]
    public async Task<ActionResult<ApiResponse<PerformanceAppraisalItemDto>>> CreateAppraisal([FromBody] CreatePerformanceAppraisalCommand cmd, CancellationToken ct)
        => StatusCode(201, ApiResponse<PerformanceAppraisalItemDto>.Ok(await dispatcher.SendAsync<CreatePerformanceAppraisalCommand, PerformanceAppraisalItemDto>(cmd, ct),
            cmd.SubmitImmediately ? "Appraisal submitted for calibration." : "Appraisal saved as Draft."));

    [HttpDelete("appraisals/{id:guid}")]
    [HasPermission(Permissions.Hris.PerformanceManage)]
    public async Task<ActionResult<ApiResponse<bool>>> DeleteAppraisal(Guid id, CancellationToken ct)
        => Ok(ApiResponse<bool>.Ok(await dispatcher.SendAsync<DeletePerformanceAppraisalCommand, bool>(new DeletePerformanceAppraisalCommand(id), ct), "Draft appraisal deleted."));

    [HttpPost("appraisals/{id:guid}/submit")]
    [HasPermission(Permissions.Hris.PerformanceSubmit)]
    public async Task<ActionResult<ApiResponse<PerformanceAppraisalItemDto>>> SubmitAppraisal(Guid id, [FromBody] RemarksDto? req, CancellationToken ct)
        => Ok(ApiResponse<PerformanceAppraisalItemDto>.Ok(await dispatcher.SendAsync<SubmitPerformanceAppraisalCommand, PerformanceAppraisalItemDto>(new SubmitPerformanceAppraisalCommand(id, req?.Remarks), ct), "Appraisal submitted."));

    [HttpPost("appraisals/{id:guid}/approve")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<PerformanceAppraisalItemDto>>> ApproveAppraisal(Guid id, [FromBody] RemarksDto? req, CancellationToken ct)
        => Ok(ApiResponse<PerformanceAppraisalItemDto>.Ok(await dispatcher.SendAsync<ApprovePerformanceAppraisalCommand, PerformanceAppraisalItemDto>(new ApprovePerformanceAppraisalCommand(id, req?.Remarks), ct), "Appraisal step approved."));

    [HttpPost("appraisals/{id:guid}/reject")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<PerformanceAppraisalItemDto>>> RejectAppraisal(Guid id, [FromBody] RemarksDto req, CancellationToken ct)
        => Ok(ApiResponse<PerformanceAppraisalItemDto>.Ok(await dispatcher.SendAsync<RejectPerformanceAppraisalCommand, PerformanceAppraisalItemDto>(new RejectPerformanceAppraisalCommand(id, req.Remarks ?? string.Empty), ct), "Appraisal rejected (Final)."));

    [HttpPost("appraisals/{id:guid}/void")]
    [HasPermission(Permissions.Hris.PerformanceVoid)]
    public async Task<ActionResult<ApiResponse<PerformanceAppraisalItemDto>>> VoidAppraisal(Guid id, [FromBody] RemarksDto req, CancellationToken ct)
        => Ok(ApiResponse<PerformanceAppraisalItemDto>.Ok(await dispatcher.SendAsync<VoidPerformanceAppraisalCommand, PerformanceAppraisalItemDto>(new VoidPerformanceAppraisalCommand(id, req.Remarks ?? string.Empty), ct), "Appraisal voided (Final)."));

    public sealed record RemarksDto(string? Remarks);
}

[ApiController]
[Route("api/v1/hris/training")]
[RequiresClientModule(ClientModules.HrisTalent)]
public sealed class HrisTrainingController(IDispatcher dispatcher) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.Hris.TrainingView)]
    public async Task<ActionResult<ApiResponse<TrainingOverviewDto>>> GetOverview(
        [FromQuery] Guid? companyId = null,
        [FromQuery] ApprovalStatus? status = null,
        CancellationToken ct = default)
        => Ok(ApiResponse<TrainingOverviewDto>.Ok(await dispatcher.QueryAsync<GetTrainingOverviewQuery, TrainingOverviewDto>(
            new GetTrainingOverviewQuery(companyId, status), ct)));

    [HttpPost("courses")]
    [HasPermission(Permissions.Hris.TrainingManage)]
    public async Task<ActionResult<ApiResponse<TrainingCourseDto>>> CreateCourse([FromBody] CreateTrainingCourseCommand cmd, CancellationToken ct)
        => StatusCode(201, ApiResponse<TrainingCourseDto>.Ok(await dispatcher.SendAsync<CreateTrainingCourseCommand, TrainingCourseDto>(cmd, ct), "Training course created."));

    [HttpPost("sessions")]
    [HasPermission(Permissions.Hris.TrainingManage)]
    public async Task<ActionResult<ApiResponse<TrainingSessionDto>>> CreateSession([FromBody] CreateTrainingSessionCommand cmd, CancellationToken ct)
        => StatusCode(201, ApiResponse<TrainingSessionDto>.Ok(await dispatcher.SendAsync<CreateTrainingSessionCommand, TrainingSessionDto>(cmd, ct), "Training session scheduled."));

    [HttpPost("enrollments")]
    [HasPermission(Permissions.Hris.TrainingManage)]
    public async Task<ActionResult<ApiResponse<TrainingEnrollmentItemDto>>> CreateEnrollment([FromBody] CreateTrainingEnrollmentCommand cmd, CancellationToken ct)
        => StatusCode(201, ApiResponse<TrainingEnrollmentItemDto>.Ok(await dispatcher.SendAsync<CreateTrainingEnrollmentCommand, TrainingEnrollmentItemDto>(cmd, ct),
            cmd.SubmitImmediately ? "Training enrollment submitted." : "Training enrollment saved as Draft."));

    [HttpPost("enrollments/{id:guid}/complete")]
    [HasPermission(Permissions.Hris.TrainingManage)]
    public async Task<ActionResult<ApiResponse<TrainingEnrollmentItemDto>>> CompleteEnrollment(Guid id, [FromBody] CompleteBody body, CancellationToken ct)
        => Ok(ApiResponse<TrainingEnrollmentItemDto>.Ok(await dispatcher.SendAsync<CompleteTrainingEnrollmentCommand, TrainingEnrollmentItemDto>(
            new CompleteTrainingEnrollmentCommand(id, body.AssessmentScore, body.CertificateNo), ct), "Training marked Completed & certificate issued."));

    [HttpDelete("enrollments/{id:guid}")]
    [HasPermission(Permissions.Hris.TrainingManage)]
    public async Task<ActionResult<ApiResponse<bool>>> DeleteEnrollment(Guid id, CancellationToken ct)
        => Ok(ApiResponse<bool>.Ok(await dispatcher.SendAsync<DeleteTrainingEnrollmentCommand, bool>(new DeleteTrainingEnrollmentCommand(id), ct), "Draft enrollment deleted."));

    [HttpPost("enrollments/{id:guid}/submit")]
    [HasPermission(Permissions.Hris.TrainingSubmit)]
    public async Task<ActionResult<ApiResponse<TrainingEnrollmentItemDto>>> SubmitEnrollment(Guid id, [FromBody] RemarksDto? req, CancellationToken ct)
        => Ok(ApiResponse<TrainingEnrollmentItemDto>.Ok(await dispatcher.SendAsync<SubmitTrainingEnrollmentCommand, TrainingEnrollmentItemDto>(new SubmitTrainingEnrollmentCommand(id, req?.Remarks), ct), "Enrollment submitted."));

    [HttpPost("enrollments/{id:guid}/approve")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<TrainingEnrollmentItemDto>>> ApproveEnrollment(Guid id, [FromBody] RemarksDto? req, CancellationToken ct)
        => Ok(ApiResponse<TrainingEnrollmentItemDto>.Ok(await dispatcher.SendAsync<ApproveTrainingEnrollmentCommand, TrainingEnrollmentItemDto>(new ApproveTrainingEnrollmentCommand(id, req?.Remarks), ct), "Enrollment approved."));

    [HttpPost("enrollments/{id:guid}/reject")]
    [HasPermission(Permissions.Approvals.Act)]
    public async Task<ActionResult<ApiResponse<TrainingEnrollmentItemDto>>> RejectEnrollment(Guid id, [FromBody] RemarksDto req, CancellationToken ct)
        => Ok(ApiResponse<TrainingEnrollmentItemDto>.Ok(await dispatcher.SendAsync<RejectTrainingEnrollmentCommand, TrainingEnrollmentItemDto>(new RejectTrainingEnrollmentCommand(id, req.Remarks ?? string.Empty), ct), "Enrollment rejected (Final)."));

    [HttpPost("enrollments/{id:guid}/void")]
    [HasPermission(Permissions.Hris.TrainingVoid)]
    public async Task<ActionResult<ApiResponse<TrainingEnrollmentItemDto>>> VoidEnrollment(Guid id, [FromBody] RemarksDto req, CancellationToken ct)
        => Ok(ApiResponse<TrainingEnrollmentItemDto>.Ok(await dispatcher.SendAsync<VoidTrainingEnrollmentCommand, TrainingEnrollmentItemDto>(new VoidTrainingEnrollmentCommand(id, req.Remarks ?? string.Empty), ct), "Enrollment voided (Final)."));

    public sealed record RemarksDto(string? Remarks);
    public sealed record CompleteBody(decimal AssessmentScore, string? CertificateNo);
}

[ApiController]
[Route("api/v1/hris/documents")]
[RequiresClientModule(ClientModules.HrisTalent)]
public sealed class HrisDocumentsController(IDispatcher dispatcher) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.Hris.DocumentsView)]
    public async Task<ActionResult<ApiResponse<DocumentsOverviewDto>>> GetOverview(
        [FromQuery] Guid? companyId = null,
        [FromQuery] Guid? employeeId = null,
        [FromQuery] Guid? documentTypeId = null,
        [FromQuery] bool onlyExpiringSoon = false,
        [FromQuery] string? search = null,
        CancellationToken ct = default)
        => Ok(ApiResponse<DocumentsOverviewDto>.Ok(await dispatcher.QueryAsync<GetDocumentsOverviewQuery, DocumentsOverviewDto>(
            new GetDocumentsOverviewQuery(companyId, employeeId, documentTypeId, onlyExpiringSoon, search), ct)));

    [HttpPost]
    [HasPermission(Permissions.Hris.DocumentsManage)]
    public async Task<ActionResult<ApiResponse<EmployeeDocumentItemDto>>> Create([FromBody] CreateEmployeeDocumentCommand cmd, CancellationToken ct)
        => StatusCode(201, ApiResponse<EmployeeDocumentItemDto>.Ok(await dispatcher.SendAsync<CreateEmployeeDocumentCommand, EmployeeDocumentItemDto>(cmd, ct), "Document registered in vault."));

    [HttpPut("{id:guid}/verify")]
    [HasPermission(Permissions.Hris.DocumentsManage)]
    public async Task<ActionResult<ApiResponse<EmployeeDocumentItemDto>>> Verify(Guid id, [FromBody] VerifyBody body, CancellationToken ct)
        => Ok(ApiResponse<EmployeeDocumentItemDto>.Ok(await dispatcher.SendAsync<VerifyEmployeeDocumentCommand, EmployeeDocumentItemDto>(
            new VerifyEmployeeDocumentCommand(id, body.IsVerified), ct), body.IsVerified ? "Document verified." : "Verification removed."));

    [HttpDelete("{id:guid}")]
    [HasPermission(Permissions.Hris.DocumentsManage)]
    public async Task<ActionResult<ApiResponse<bool>>> Delete(Guid id, CancellationToken ct)
        => Ok(ApiResponse<bool>.Ok(await dispatcher.SendAsync<DeleteEmployeeDocumentCommand, bool>(new DeleteEmployeeDocumentCommand(id), ct), "Document deleted from vault."));

    public sealed record VerifyBody(bool IsVerified);
}
