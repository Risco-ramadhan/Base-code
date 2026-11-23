using EnterpriseBase.Application.Common.CQRS;
using EnterpriseBase.Application.Features.Hris;
using EnterpriseBase.Domain.Entities;
using EnterpriseBase.Domain.Entities.Hris;
using EnterpriseBase.Domain.Exceptions;
using EnterpriseBase.Infrastructure.Persistence;
using EnterpriseBase.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;

namespace EnterpriseBase.Infrastructure.Handlers;

public sealed class HrisTalentHandlers(
    AppDbContext dbContext,
    ApprovalWorkflowService workflowService) :
    // Recruitment
    IQueryHandler<GetRecruitmentOverviewQuery, RecruitmentOverviewDto>,
    ICommandHandler<CreateJobVacancyCommand, JobVacancyItemDto>,
    ICommandHandler<DeleteJobVacancyCommand, bool>,
    ICommandHandler<SubmitJobVacancyCommand, JobVacancyItemDto>,
    ICommandHandler<ApproveJobVacancyCommand, JobVacancyItemDto>,
    ICommandHandler<RejectJobVacancyCommand, JobVacancyItemDto>,
    ICommandHandler<VoidJobVacancyCommand, JobVacancyItemDto>,
    ICommandHandler<CreateApplicantCommand, ApplicantItemDto>,
    ICommandHandler<MoveApplicantStageCommand, ApplicantItemDto>,
    ICommandHandler<ConvertApplicantToEmployeeCommand, ApplicantItemDto>,
    // Performance
    IQueryHandler<GetPerformanceOverviewQuery, PerformanceOverviewDto>,
    ICommandHandler<CreateAppraisalCycleCommand, AppraisalCycleDto>,
    ICommandHandler<CreatePerformanceAppraisalCommand, PerformanceAppraisalItemDto>,
    ICommandHandler<DeletePerformanceAppraisalCommand, bool>,
    ICommandHandler<SubmitPerformanceAppraisalCommand, PerformanceAppraisalItemDto>,
    ICommandHandler<ApprovePerformanceAppraisalCommand, PerformanceAppraisalItemDto>,
    ICommandHandler<RejectPerformanceAppraisalCommand, PerformanceAppraisalItemDto>,
    ICommandHandler<VoidPerformanceAppraisalCommand, PerformanceAppraisalItemDto>,
    // Training
    IQueryHandler<GetTrainingOverviewQuery, TrainingOverviewDto>,
    ICommandHandler<CreateTrainingCourseCommand, TrainingCourseDto>,
    ICommandHandler<CreateTrainingSessionCommand, TrainingSessionDto>,
    ICommandHandler<CreateTrainingEnrollmentCommand, TrainingEnrollmentItemDto>,
    ICommandHandler<CompleteTrainingEnrollmentCommand, TrainingEnrollmentItemDto>,
    ICommandHandler<DeleteTrainingEnrollmentCommand, bool>,
    ICommandHandler<SubmitTrainingEnrollmentCommand, TrainingEnrollmentItemDto>,
    ICommandHandler<ApproveTrainingEnrollmentCommand, TrainingEnrollmentItemDto>,
    ICommandHandler<RejectTrainingEnrollmentCommand, TrainingEnrollmentItemDto>,
    ICommandHandler<VoidTrainingEnrollmentCommand, TrainingEnrollmentItemDto>,
    // Documents
    IQueryHandler<GetDocumentsOverviewQuery, DocumentsOverviewDto>,
    ICommandHandler<CreateEmployeeDocumentCommand, EmployeeDocumentItemDto>,
    ICommandHandler<VerifyEmployeeDocumentCommand, EmployeeDocumentItemDto>,
    ICommandHandler<DeleteEmployeeDocumentCommand, bool>
{
    public const string RecruitmentMenuCode = "HR_RECRUITMENT";
    public const string PerformanceMenuCode = "HR_PERFORMANCE";
    public const string TrainingMenuCode = "HR_TRAINING";

    // =========================================================================
    // 1. RECRUITMENT & APPLICANT TRACKING (ATS)
    // =========================================================================
    public async Task<RecruitmentOverviewDto> HandleAsync(GetRecruitmentOverviewQuery query, CancellationToken ct = default)
    {
        var menu = await dbContext.Menus.AsNoTracking().Include(m => m.ApprovalSteps)
            .FirstOrDefaultAsync(m => m.Code == RecruitmentMenuCode, ct);

        var stages = await dbContext.HrisRecruitmentStages.AsNoTracking()
            .OrderBy(s => s.SortOrder)
            .Select(s => new RecruitmentStageDto(s.Id, s.Code, s.Name, s.SortOrder, s.Color, s.IsFinalHired, s.IsFinalRejected))
            .ToListAsync(ct);

        var baseVac = dbContext.HrisJobVacancies.AsNoTracking().AsQueryable();
        if (query.CompanyId.HasValue) baseVac = baseVac.Where(v => v.CompanyId == query.CompanyId.Value);
        var counts = await BuildCountsAsync(baseVac.Select(v => v.ApprovalStatus), ct);

        var vacQ = dbContext.HrisJobVacancies.AsNoTracking()
            .Include(v => v.Company).Include(v => v.Department).Include(v => v.Position).Include(v => v.Applicants)
            .AsQueryable();
        if (query.CompanyId.HasValue) vacQ = vacQ.Where(v => v.CompanyId == query.CompanyId.Value);
        if (query.Status.HasValue) vacQ = vacQ.Where(v => v.ApprovalStatus == query.Status.Value);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var t = query.Search.Trim().ToLowerInvariant();
            vacQ = vacQ.Where(v => v.Title.ToLower().Contains(t) || v.DocumentNumber.ToLower().Contains(t));
        }

        var vacList = await vacQ.OrderByDescending(v => v.CreatedAt).ToListAsync(ct);
        var canActMap = await BuildCanActMapAsync(vacList.Where(v => v.ApprovalStatus == ApprovalStatus.Pending).Select(v => v.ApprovalInstanceId), ct);

        var appQ = dbContext.HrisApplicants.AsNoTracking()
            .Include(a => a.JobVacancy).ThenInclude(v => v.Company)
            .Include(a => a.CurrentStage)
            .AsQueryable();
        if (query.CompanyId.HasValue) appQ = appQ.Where(a => a.JobVacancy.CompanyId == query.CompanyId.Value);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var t = query.Search.Trim().ToLowerInvariant();
            appQ = appQ.Where(a => a.FullName.ToLower().Contains(t) || a.Email.ToLower().Contains(t) || a.JobVacancy.Title.ToLower().Contains(t));
        }
        var appList = await appQ.OrderByDescending(a => a.AppliedAt).ToListAsync(ct);

        return new RecruitmentOverviewDto(
            stages,
            vacList.Select(v => MapVacancy(v, v.ApprovalInstanceId.HasValue && canActMap.GetValueOrDefault(v.ApprovalInstanceId.Value))).ToList(),
            appList.Select(MapApplicant).ToList(),
            counts,
            menu?.RequiresApproval ?? false,
            menu?.ApprovalSteps.Count ?? 0);
    }

    public async Task<JobVacancyItemDto> HandleAsync(CreateJobVacancyCommand cmd, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(cmd.Title) || cmd.HeadcountNeeded < 1)
            throw new ValidationException("Vacancy title and Headcount (>= 1) are required.");

        var company = await dbContext.HrisCompanies.FirstOrDefaultAsync(c => c.Id == cmd.CompanyId, ct) ?? throw new NotFoundException("Company not found.");
        var dept = await dbContext.HrisDepartments.FirstOrDefaultAsync(d => d.Id == cmd.DepartmentId, ct) ?? throw new NotFoundException("Department not found.");
        var pos = await dbContext.HrisPositions.FirstOrDefaultAsync(p => p.Id == cmd.PositionId, ct) ?? throw new NotFoundException("Position not found.");

        var count = await dbContext.HrisJobVacancies.IgnoreQueryFilters().CountAsync(ct);
        var entity = new HrisJobVacancy
        {
            Id = Guid.NewGuid(),
            DocumentNumber = $"VAC-{DateTime.UtcNow:yyyyMM}-{(count + 1):D4}",
            CompanyId = company.Id,
            DepartmentId = dept.Id,
            PositionId = pos.Id,
            Title = cmd.Title.Trim(),
            HeadcountNeeded = cmd.HeadcountNeeded,
            SalaryRangeMin = cmd.SalaryRangeMin,
            SalaryRangeMax = cmd.SalaryRangeMax,
            EmploymentType = string.IsNullOrWhiteSpace(cmd.EmploymentType) ? "Permanent" : cmd.EmploymentType.Trim(),
            TargetHireDate = cmd.TargetHireDate.Date,
            Description = cmd.Description?.Trim(),
            VacancyStatus = "Draft",
            ApprovalStatus = ApprovalStatus.Draft
        };
        dbContext.HrisJobVacancies.Add(entity);

        if (cmd.SubmitImmediately)
        {
            var summary = $"{company.Name} • {entity.Title} ({entity.HeadcountNeeded} HC) • {dept.Name}";
            await workflowService.SubmitAsync(entity, RecruitmentMenuCode, $"Vacancy: {entity.Title}", summary, entity.Description, ct);
            if (entity.ApprovalStatus == ApprovalStatus.Approved) entity.VacancyStatus = "Open";
        }

        await dbContext.SaveChangesAsync(ct);
        return await ReloadVacancyAsync(entity.Id, ct);
    }

    public async Task<bool> HandleAsync(DeleteJobVacancyCommand cmd, CancellationToken ct = default)
    {
        var entity = await dbContext.HrisJobVacancies.FirstOrDefaultAsync(v => v.Id == cmd.Id, ct) ?? throw new NotFoundException("Vacancy not found.");
        if (!entity.IsEditable) throw new ConflictException("Only Draft job vacancies can be deleted.");
        dbContext.HrisJobVacancies.Remove(entity);
        await dbContext.SaveChangesAsync(ct);
        return true;
    }

    public async Task<JobVacancyItemDto> HandleAsync(SubmitJobVacancyCommand cmd, CancellationToken ct = default)
    {
        var entity = await dbContext.HrisJobVacancies.Include(v => v.Company).Include(v => v.Department)
            .FirstOrDefaultAsync(v => v.Id == cmd.Id, ct) ?? throw new NotFoundException("Vacancy not found.");
        var summary = $"{entity.Company.Name} • {entity.Title} ({entity.HeadcountNeeded} HC) • {entity.Department.Name}";
        await workflowService.SubmitAsync(entity, RecruitmentMenuCode, $"Vacancy: {entity.Title}", summary, cmd.Notes ?? entity.Description, ct);
        if (entity.ApprovalStatus == ApprovalStatus.Approved) entity.VacancyStatus = "Open";
        await dbContext.SaveChangesAsync(ct);
        return await ReloadVacancyAsync(entity.Id, ct);
    }

    public async Task<JobVacancyItemDto> HandleAsync(ApproveJobVacancyCommand cmd, CancellationToken ct = default)
    {
        var entity = await dbContext.HrisJobVacancies.FirstOrDefaultAsync(v => v.Id == cmd.Id, ct) ?? throw new NotFoundException("Vacancy not found.");
        var inst = await LoadInstanceAsync(entity.ApprovalInstanceId, ct);
        await workflowService.ApproveAsync(inst, entity, cmd.Comments, ct);
        if (entity.ApprovalStatus == ApprovalStatus.Approved) entity.VacancyStatus = "Open";
        await dbContext.SaveChangesAsync(ct);
        return await ReloadVacancyAsync(entity.Id, ct);
    }

    public async Task<JobVacancyItemDto> HandleAsync(RejectJobVacancyCommand cmd, CancellationToken ct = default)
    {
        var entity = await dbContext.HrisJobVacancies.FirstOrDefaultAsync(v => v.Id == cmd.Id, ct) ?? throw new NotFoundException("Vacancy not found.");
        var inst = await LoadInstanceAsync(entity.ApprovalInstanceId, ct);
        await workflowService.RejectAsync(inst, entity, cmd.Comments, ct);
        entity.VacancyStatus = "Closed";
        await dbContext.SaveChangesAsync(ct);
        return await ReloadVacancyAsync(entity.Id, ct);
    }

    public async Task<JobVacancyItemDto> HandleAsync(VoidJobVacancyCommand cmd, CancellationToken ct = default)
    {
        var entity = await dbContext.HrisJobVacancies.FirstOrDefaultAsync(v => v.Id == cmd.Id, ct) ?? throw new NotFoundException("Vacancy not found.");
        await workflowService.VoidAsync(entity, cmd.Reason, ct);
        entity.VacancyStatus = "Closed";
        await dbContext.SaveChangesAsync(ct);
        return await ReloadVacancyAsync(entity.Id, ct);
    }

    public async Task<ApplicantItemDto> HandleAsync(CreateApplicantCommand cmd, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(cmd.FullName) || string.IsNullOrWhiteSpace(cmd.Email))
            throw new ValidationException("Applicant Full Name and Email are required.");

        var vacancy = await dbContext.HrisJobVacancies.FirstOrDefaultAsync(v => v.Id == cmd.JobVacancyId, ct)
            ?? throw new NotFoundException("Job vacancy not found.");
        if (vacancy.ApprovalStatus != ApprovalStatus.Approved || vacancy.VacancyStatus == "Closed")
            throw new ConflictException("Candidates can only be added to an Approved & Open job vacancy.");

        var firstStage = await dbContext.HrisRecruitmentStages.OrderBy(s => s.SortOrder).FirstOrDefaultAsync(ct)
            ?? throw new ConflictException("Recruitment stages are not configured.");

        var count = await dbContext.HrisApplicants.IgnoreQueryFilters().CountAsync(ct);
        var applicant = new HrisApplicant
        {
            Id = Guid.NewGuid(),
            JobVacancyId = vacancy.Id,
            CurrentStageId = firstStage.Id,
            ApplicantNo = $"APP-{DateTime.UtcNow:yyyyMM}-{(count + 1):D4}",
            FullName = cmd.FullName.Trim(),
            Email = cmd.Email.Trim(),
            PhoneNumber = cmd.PhoneNumber?.Trim(),
            Source = string.IsNullOrWhiteSpace(cmd.Source) ? "LinkedIn" : cmd.Source.Trim(),
            ExpectedSalary = cmd.ExpectedSalary,
            Notes = cmd.Notes?.Trim(),
            AppliedAt = DateTime.UtcNow
        };
        dbContext.HrisApplicants.Add(applicant);
        await dbContext.SaveChangesAsync(ct);
        return await ReloadApplicantAsync(applicant.Id, ct);
    }

    public async Task<ApplicantItemDto> HandleAsync(MoveApplicantStageCommand cmd, CancellationToken ct = default)
    {
        var applicant = await dbContext.HrisApplicants.FirstOrDefaultAsync(a => a.Id == cmd.ApplicantId, ct)
            ?? throw new NotFoundException("Applicant not found.");
        var stage = await dbContext.HrisRecruitmentStages.FirstOrDefaultAsync(s => s.Id == cmd.TargetStageId, ct)
            ?? throw new NotFoundException("Recruitment stage not found.");

        applicant.CurrentStageId = stage.Id;
        if (cmd.RatingScore.HasValue) applicant.RatingScore = Math.Clamp(cmd.RatingScore.Value, 1, 5);
        if (cmd.OfferedSalary.HasValue) applicant.OfferedSalary = cmd.OfferedSalary.Value;
        if (!string.IsNullOrWhiteSpace(cmd.Notes)) applicant.Notes = cmd.Notes.Trim();

        await dbContext.SaveChangesAsync(ct);
        return await ReloadApplicantAsync(applicant.Id, ct);
    }

    public async Task<ApplicantItemDto> HandleAsync(ConvertApplicantToEmployeeCommand cmd, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(cmd.EmployeeNo) || cmd.InitialBasicSalary <= 0)
            throw new ValidationException("Employee No and positive Initial Basic Salary are required.");

        var applicant = await dbContext.HrisApplicants
            .Include(a => a.JobVacancy)
            .FirstOrDefaultAsync(a => a.Id == cmd.ApplicantId, ct)
            ?? throw new NotFoundException("Applicant not found.");

        if (applicant.ConvertedEmployeeId.HasValue)
            throw new ConflictException("Applicant has already been converted into an Employee.");

        var vacancy = applicant.JobVacancy;
        var empNo = cmd.EmployeeNo.Trim().ToUpperInvariant();
        if (await dbContext.HrisEmployees.IgnoreQueryFilters().AnyAsync(e => e.CompanyId == vacancy.CompanyId && e.EmployeeNo == empNo, ct))
            throw new ConflictException($"Employee No '{empNo}' already exists in this company.");

        var hiredStage = await dbContext.HrisRecruitmentStages.FirstOrDefaultAsync(s => s.IsFinalHired, ct)
            ?? throw new ConflictException("HIRED recruitment stage not found.");

        var empType = await dbContext.HrisEmploymentTypes.FirstOrDefaultAsync(t => t.Name.Contains(vacancy.EmploymentType), ct)
            ?? await dbContext.HrisEmploymentTypes.FirstAsync(ct);
        var empStatus = await dbContext.HrisEmploymentStatuses.FirstOrDefaultAsync(s => s.Code == "ACTIVE", ct)
            ?? await dbContext.HrisEmploymentStatuses.FirstAsync(ct);
        var workLoc = await dbContext.HrisWorkLocations.FirstOrDefaultAsync(w => w.CompanyId == vacancy.CompanyId, ct)
            ?? await dbContext.HrisWorkLocations.FirstOrDefaultAsync(ct);

        var newEmp = new HrisEmployee
        {
            Id = Guid.NewGuid(),
            CompanyId = vacancy.CompanyId,
            EmployeeNo = empNo,
            FullName = applicant.FullName,
            Gender = "Unspecified",
            HireDate = cmd.JoinDate.Date,
            IsActive = true
        };
        dbContext.HrisEmployees.Add(newEmp);

        dbContext.HrisPersonalDetails.Add(new HrisPersonalDetail
        {
            Id = Guid.NewGuid(),
            EmployeeId = newEmp.Id,
            TaxStatus = "TK/0"
        });

        dbContext.HrisEmployeeContacts.Add(new HrisEmployeeContact
        {
            Id = Guid.NewGuid(),
            EmployeeId = newEmp.Id,
            EmailPersonal = applicant.Email,
            EmailCompany = applicant.Email,
            MobileNo = applicant.PhoneNumber ?? "+62 812-0000-0000"
        });

        dbContext.HrisEmployments.Add(new HrisEmployment
        {
            Id = Guid.NewGuid(),
            EmployeeId = newEmp.Id,
            CompanyId = vacancy.CompanyId,
            DepartmentId = vacancy.DepartmentId,
            PositionId = vacancy.PositionId,
            WorkLocationId = workLoc?.Id,
            EmploymentTypeId = empType.Id,
            EmploymentStatusId = empStatus.Id,
            JoinDate = cmd.JoinDate.Date,
            IsPrimary = true
        });

        dbContext.HrisEmployeeCompensations.Add(new HrisEmployeeCompensation
        {
            Id = Guid.NewGuid(),
            EmployeeId = newEmp.Id,
            CompanyId = vacancy.CompanyId,
            BasicSalary = cmd.InitialBasicSalary,
            PositionAllowance = 0m,
            TransportAllowance = 500_000m,
            MealAllowance = 500_000m,
            EffectiveDate = cmd.JoinDate.Date,
            IsActive = true
        });

        applicant.CurrentStageId = hiredStage.Id;
        applicant.OfferedSalary ??= cmd.InitialBasicSalary;
        applicant.ConvertedEmployeeId = newEmp.Id;

        vacancy.HiredCount += 1;
        if (vacancy.HiredCount >= vacancy.HeadcountNeeded)
            vacancy.VacancyStatus = "Filled";

        await dbContext.SaveChangesAsync(ct);
        return await ReloadApplicantAsync(applicant.Id, ct);
    }

    // =========================================================================
    // 2. PERFORMANCE MANAGEMENT & KPI APPRAISALS
    // =========================================================================
    public async Task<PerformanceOverviewDto> HandleAsync(GetPerformanceOverviewQuery query, CancellationToken ct = default)
    {
        var menu = await dbContext.Menus.AsNoTracking().Include(m => m.ApprovalSteps)
            .FirstOrDefaultAsync(m => m.Code == PerformanceMenuCode, ct);

        var cycQ = dbContext.HrisAppraisalCycles.AsNoTracking().Include(c => c.Company).AsQueryable();
        if (query.CompanyId.HasValue) cycQ = cycQ.Where(c => c.CompanyId == query.CompanyId.Value);
        var cycles = await cycQ.OrderByDescending(c => c.Year).ThenByDescending(c => c.StartDate)
            .Select(c => new AppraisalCycleDto(c.Id, c.CompanyId, c.Company.Name, c.Code, c.Name, c.Year, c.StartDate, c.EndDate, c.IsActive))
            .ToListAsync(ct);

        var templates = await dbContext.HrisKpiTemplates.AsNoTracking().OrderBy(t => t.Code)
            .Select(t => new KpiTemplateDto(t.Id, t.Code, t.Name, t.Category, t.DefaultWeightPercent, t.MeasurementUnit, t.Description))
            .ToListAsync(ct);

        var baseApr = dbContext.HrisPerformanceAppraisals.AsNoTracking().AsQueryable();
        if (query.CompanyId.HasValue) baseApr = baseApr.Where(a => a.CompanyId == query.CompanyId.Value);
        if (query.CycleId.HasValue) baseApr = baseApr.Where(a => a.AppraisalCycleId == query.CycleId.Value);
        var counts = await BuildCountsAsync(baseApr.Select(a => a.ApprovalStatus), ct);

        var aprQ = dbContext.HrisPerformanceAppraisals.AsNoTracking()
            .Include(a => a.Company).Include(a => a.AppraisalCycle).Include(a => a.Employee).Include(a => a.KpiResults)
            .AsQueryable();
        if (query.CompanyId.HasValue) aprQ = aprQ.Where(a => a.CompanyId == query.CompanyId.Value);
        if (query.CycleId.HasValue) aprQ = aprQ.Where(a => a.AppraisalCycleId == query.CycleId.Value);
        if (query.Status.HasValue) aprQ = aprQ.Where(a => a.ApprovalStatus == query.Status.Value);

        var list = await aprQ.OrderByDescending(a => a.CreatedAt).ToListAsync(ct);
        var canActMap = await BuildCanActMapAsync(list.Where(a => a.ApprovalStatus == ApprovalStatus.Pending).Select(a => a.ApprovalInstanceId), ct);

        return new PerformanceOverviewDto(
            cycles,
            templates,
            list.Select(a => MapAppraisal(a, a.ApprovalInstanceId.HasValue && canActMap.GetValueOrDefault(a.ApprovalInstanceId.Value))).ToList(),
            counts,
            menu?.RequiresApproval ?? false,
            menu?.ApprovalSteps.Count ?? 0);
    }

    public async Task<AppraisalCycleDto> HandleAsync(CreateAppraisalCycleCommand cmd, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(cmd.Code) || string.IsNullOrWhiteSpace(cmd.Name))
            throw new ValidationException("Cycle code and name are required.");
        var comp = await dbContext.HrisCompanies.FirstOrDefaultAsync(c => c.Id == cmd.CompanyId, ct) ?? throw new NotFoundException("Company not found.");
        var code = cmd.Code.Trim().ToUpperInvariant();
        if (await dbContext.HrisAppraisalCycles.IgnoreQueryFilters().AnyAsync(c => c.CompanyId == comp.Id && c.Code == code, ct))
            throw new ConflictException($"Appraisal cycle '{code}' already exists for {comp.Name}.");

        var entity = new HrisAppraisalCycle
        {
            Id = Guid.NewGuid(),
            CompanyId = comp.Id,
            Code = code,
            Name = cmd.Name.Trim(),
            Year = cmd.Year,
            StartDate = cmd.StartDate.Date,
            EndDate = cmd.EndDate.Date,
            IsActive = true
        };
        dbContext.HrisAppraisalCycles.Add(entity);
        await dbContext.SaveChangesAsync(ct);
        return new AppraisalCycleDto(entity.Id, comp.Id, comp.Name, entity.Code, entity.Name, entity.Year, entity.StartDate, entity.EndDate, entity.IsActive);
    }

    public async Task<PerformanceAppraisalItemDto> HandleAsync(CreatePerformanceAppraisalCommand cmd, CancellationToken ct = default)
    {
        if (cmd.KpiGoals is null || cmd.KpiGoals.Count == 0)
            throw new ValidationException("At least one KPI goal is required.");

        var totalWeight = cmd.KpiGoals.Sum(g => g.WeightPercent);
        if (Math.Abs(totalWeight - 100m) > 0.01m)
            throw new ValidationException($"Total KPI weights must equal 100% (currently {totalWeight:0.##}%).");

        var cycle = await dbContext.HrisAppraisalCycles.FirstOrDefaultAsync(c => c.Id == cmd.AppraisalCycleId, ct) ?? throw new NotFoundException("Appraisal cycle not found.");
        var emp = await dbContext.HrisEmployees.FirstOrDefaultAsync(e => e.Id == cmd.EmployeeId, ct) ?? throw new NotFoundException("Employee not found.");

        var count = await dbContext.HrisPerformanceAppraisals.IgnoreQueryFilters().CountAsync(ct);
        var appraisal = new HrisPerformanceAppraisal
        {
            Id = Guid.NewGuid(),
            DocumentNumber = $"APR-{cycle.Code}-{(count + 1):D4}",
            CompanyId = emp.CompanyId,
            AppraisalCycleId = cycle.Id,
            EmployeeId = emp.Id,
            ReviewerName = string.IsNullOrWhiteSpace(cmd.ReviewerName) ? "Line Manager" : cmd.ReviewerName.Trim(),
            EmployeeSelfComment = cmd.EmployeeSelfComment?.Trim(),
            ManagerSummary = cmd.ManagerSummary?.Trim(),
            ApprovalStatus = ApprovalStatus.Draft
        };

        decimal totalScore = 0m;
        foreach (var g in cmd.KpiGoals)
        {
            var clampedScore = Math.Clamp(g.Score, 0m, 100m);
            var weighted = Math.Round(clampedScore * g.WeightPercent / 100m, 2);
            totalScore += weighted;
            appraisal.KpiResults.Add(new HrisPerformanceKpiResult
            {
                Id = Guid.NewGuid(),
                AppraisalId = appraisal.Id,
                KpiTemplateId = g.KpiTemplateId,
                KpiName = g.KpiName.Trim(),
                Category = string.IsNullOrWhiteSpace(g.Category) ? "Operational" : g.Category.Trim(),
                WeightPercent = g.WeightPercent,
                TargetValue = g.TargetValue.Trim(),
                ActualValue = g.ActualValue.Trim(),
                Score = clampedScore,
                WeightedScore = weighted,
                Notes = g.Notes?.Trim()
            });
        }

        appraisal.TotalScore = Math.Round(totalScore, 2);
        appraisal.FinalRating = ComputeFinalRating(appraisal.TotalScore);
        dbContext.HrisPerformanceAppraisals.Add(appraisal);

        if (cmd.SubmitImmediately)
        {
            var summary = $"{emp.FullName} • {cycle.Code} • Score {appraisal.TotalScore:0.##} ({appraisal.FinalRating})";
            await workflowService.SubmitAsync(appraisal, PerformanceMenuCode, $"Appraisal: {emp.FullName} ({cycle.Code})", summary, appraisal.ManagerSummary, ct);
        }

        await dbContext.SaveChangesAsync(ct);
        return await ReloadAppraisalAsync(appraisal.Id, ct);
    }

    public async Task<bool> HandleAsync(DeletePerformanceAppraisalCommand cmd, CancellationToken ct = default)
    {
        var entity = await dbContext.HrisPerformanceAppraisals.FirstOrDefaultAsync(a => a.Id == cmd.Id, ct) ?? throw new NotFoundException("Appraisal not found.");
        if (!entity.IsEditable) throw new ConflictException("Only Draft performance appraisals can be deleted.");
        dbContext.HrisPerformanceAppraisals.Remove(entity);
        await dbContext.SaveChangesAsync(ct);
        return true;
    }

    public async Task<PerformanceAppraisalItemDto> HandleAsync(SubmitPerformanceAppraisalCommand cmd, CancellationToken ct = default)
    {
        var entity = await dbContext.HrisPerformanceAppraisals.Include(a => a.Employee).Include(a => a.AppraisalCycle)
            .FirstOrDefaultAsync(a => a.Id == cmd.Id, ct) ?? throw new NotFoundException("Appraisal not found.");
        var summary = $"{entity.Employee.FullName} • {entity.AppraisalCycle.Code} • Score {entity.TotalScore:0.##} ({entity.FinalRating})";
        await workflowService.SubmitAsync(entity, PerformanceMenuCode, $"Appraisal: {entity.Employee.FullName} ({entity.AppraisalCycle.Code})", summary, cmd.Notes ?? entity.ManagerSummary, ct);
        await dbContext.SaveChangesAsync(ct);
        return await ReloadAppraisalAsync(entity.Id, ct);
    }

    public async Task<PerformanceAppraisalItemDto> HandleAsync(ApprovePerformanceAppraisalCommand cmd, CancellationToken ct = default)
    {
        var entity = await dbContext.HrisPerformanceAppraisals.FirstOrDefaultAsync(a => a.Id == cmd.Id, ct) ?? throw new NotFoundException("Appraisal not found.");
        var inst = await LoadInstanceAsync(entity.ApprovalInstanceId, ct);
        await workflowService.ApproveAsync(inst, entity, cmd.Comments, ct);
        await dbContext.SaveChangesAsync(ct);
        return await ReloadAppraisalAsync(entity.Id, ct);
    }

    public async Task<PerformanceAppraisalItemDto> HandleAsync(RejectPerformanceAppraisalCommand cmd, CancellationToken ct = default)
    {
        var entity = await dbContext.HrisPerformanceAppraisals.FirstOrDefaultAsync(a => a.Id == cmd.Id, ct) ?? throw new NotFoundException("Appraisal not found.");
        var inst = await LoadInstanceAsync(entity.ApprovalInstanceId, ct);
        await workflowService.RejectAsync(inst, entity, cmd.Comments, ct);
        await dbContext.SaveChangesAsync(ct);
        return await ReloadAppraisalAsync(entity.Id, ct);
    }

    public async Task<PerformanceAppraisalItemDto> HandleAsync(VoidPerformanceAppraisalCommand cmd, CancellationToken ct = default)
    {
        var entity = await dbContext.HrisPerformanceAppraisals.FirstOrDefaultAsync(a => a.Id == cmd.Id, ct) ?? throw new NotFoundException("Appraisal not found.");
        await workflowService.VoidAsync(entity, cmd.Reason, ct);
        await dbContext.SaveChangesAsync(ct);
        return await ReloadAppraisalAsync(entity.Id, ct);
    }

    // =========================================================================
    // 3. TRAINING & DEVELOPMENT (LMS)
    // =========================================================================
    public async Task<TrainingOverviewDto> HandleAsync(GetTrainingOverviewQuery query, CancellationToken ct = default)
    {
        var menu = await dbContext.Menus.AsNoTracking().Include(m => m.ApprovalSteps)
            .FirstOrDefaultAsync(m => m.Code == TrainingMenuCode, ct);

        var courses = await dbContext.HrisTrainingCourses.AsNoTracking().OrderBy(c => c.Code)
            .Select(c => new TrainingCourseDto(c.Id, c.Code, c.Title, c.Category, c.Provider, c.DurationHours, c.CostPerParticipant, c.IsMandatory, c.Description))
            .ToListAsync(ct);

        var sessQ = dbContext.HrisTrainingSessions.AsNoTracking()
            .Include(s => s.Company).Include(s => s.Course).Include(s => s.Enrollments).AsQueryable();
        if (query.CompanyId.HasValue) sessQ = sessQ.Where(s => s.CompanyId == query.CompanyId.Value);
        var sessions = (await sessQ.OrderByDescending(s => s.StartDate).ToListAsync(ct))
            .Select(s => new TrainingSessionDto(
                s.Id, s.CompanyId, s.Company.Name, s.CourseId, s.Course.Code, s.Course.Title,
                s.SessionCode, s.TrainerName, s.LocationOrUrl, s.StartDate, s.EndDate,
                s.MaxParticipants,
                s.Enrollments.Count(e => e.ApprovalStatus == ApprovalStatus.Approved),
                s.Course.CostPerParticipant,
                s.Status))
            .ToList();

        var baseEnr = dbContext.HrisTrainingEnrollments.AsNoTracking().AsQueryable();
        if (query.CompanyId.HasValue) baseEnr = baseEnr.Where(e => e.CompanyId == query.CompanyId.Value);
        var counts = await BuildCountsAsync(baseEnr.Select(e => e.ApprovalStatus), ct);

        var enrQ = dbContext.HrisTrainingEnrollments.AsNoTracking()
            .Include(e => e.Company).Include(e => e.Employee)
            .Include(e => e.TrainingSession).ThenInclude(s => s.Course)
            .AsQueryable();
        if (query.CompanyId.HasValue) enrQ = enrQ.Where(e => e.CompanyId == query.CompanyId.Value);
        if (query.Status.HasValue) enrQ = enrQ.Where(e => e.ApprovalStatus == query.Status.Value);

        var enrList = await enrQ.OrderByDescending(e => e.CreatedAt).ToListAsync(ct);
        var canActMap = await BuildCanActMapAsync(enrList.Where(e => e.ApprovalStatus == ApprovalStatus.Pending).Select(e => e.ApprovalInstanceId), ct);

        return new TrainingOverviewDto(
            courses,
            sessions,
            enrList.Select(e => MapEnrollment(e, e.ApprovalInstanceId.HasValue && canActMap.GetValueOrDefault(e.ApprovalInstanceId.Value))).ToList(),
            counts,
            menu?.RequiresApproval ?? false,
            menu?.ApprovalSteps.Count ?? 0);
    }

    public async Task<TrainingCourseDto> HandleAsync(CreateTrainingCourseCommand cmd, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(cmd.Code) || string.IsNullOrWhiteSpace(cmd.Title))
            throw new ValidationException("Course code and title are required.");
        var code = cmd.Code.Trim().ToUpperInvariant();
        if (await dbContext.HrisTrainingCourses.IgnoreQueryFilters().AnyAsync(c => c.Code == code, ct))
            throw new ConflictException($"Training course '{code}' already exists.");

        var entity = new HrisTrainingCourse
        {
            Id = Guid.NewGuid(),
            Code = code,
            Title = cmd.Title.Trim(),
            Category = string.IsNullOrWhiteSpace(cmd.Category) ? "Technical" : cmd.Category.Trim(),
            Provider = string.IsNullOrWhiteSpace(cmd.Provider) ? "Internal Academy" : cmd.Provider.Trim(),
            DurationHours = Math.Max(1m, cmd.DurationHours),
            CostPerParticipant = Math.Max(0m, cmd.CostPerParticipant),
            IsMandatory = cmd.IsMandatory,
            Description = cmd.Description?.Trim()
        };
        dbContext.HrisTrainingCourses.Add(entity);
        await dbContext.SaveChangesAsync(ct);
        return new TrainingCourseDto(entity.Id, entity.Code, entity.Title, entity.Category, entity.Provider, entity.DurationHours, entity.CostPerParticipant, entity.IsMandatory, entity.Description);
    }

    public async Task<TrainingSessionDto> HandleAsync(CreateTrainingSessionCommand cmd, CancellationToken ct = default)
    {
        var comp = await dbContext.HrisCompanies.FirstOrDefaultAsync(c => c.Id == cmd.CompanyId, ct) ?? throw new NotFoundException("Company not found.");
        var course = await dbContext.HrisTrainingCourses.FirstOrDefaultAsync(c => c.Id == cmd.CourseId, ct) ?? throw new NotFoundException("Training course not found.");

        var count = await dbContext.HrisTrainingSessions.IgnoreQueryFilters().CountAsync(ct);
        var entity = new HrisTrainingSession
        {
            Id = Guid.NewGuid(),
            CompanyId = comp.Id,
            CourseId = course.Id,
            SessionCode = $"SES-{DateTime.UtcNow:yyyyMM}-{(count + 1):D3}",
            TrainerName = string.IsNullOrWhiteSpace(cmd.TrainerName) ? "Certified Instructor" : cmd.TrainerName.Trim(),
            LocationOrUrl = string.IsNullOrWhiteSpace(cmd.LocationOrUrl) ? "Online Zoom" : cmd.LocationOrUrl.Trim(),
            StartDate = cmd.StartDate.Date,
            EndDate = cmd.EndDate.Date < cmd.StartDate.Date ? cmd.StartDate.Date : cmd.EndDate.Date,
            MaxParticipants = Math.Max(1, cmd.MaxParticipants),
            Status = "Scheduled"
        };
        dbContext.HrisTrainingSessions.Add(entity);
        await dbContext.SaveChangesAsync(ct);
        return new TrainingSessionDto(entity.Id, comp.Id, comp.Name, course.Id, course.Code, course.Title, entity.SessionCode, entity.TrainerName, entity.LocationOrUrl, entity.StartDate, entity.EndDate, entity.MaxParticipants, 0, course.CostPerParticipant, entity.Status);
    }

    public async Task<TrainingEnrollmentItemDto> HandleAsync(CreateTrainingEnrollmentCommand cmd, CancellationToken ct = default)
    {
        var session = await dbContext.HrisTrainingSessions.Include(s => s.Course).Include(s => s.Enrollments)
            .FirstOrDefaultAsync(s => s.Id == cmd.TrainingSessionId, ct) ?? throw new NotFoundException("Training session not found.");
        var emp = await dbContext.HrisEmployees.FirstOrDefaultAsync(e => e.Id == cmd.EmployeeId, ct) ?? throw new NotFoundException("Employee not found.");

        if (session.Enrollments.Count(e => e.ApprovalStatus == ApprovalStatus.Approved) >= session.MaxParticipants)
            throw new ConflictException($"Training session {session.SessionCode} is already full ({session.MaxParticipants} seats).");

        var count = await dbContext.HrisTrainingEnrollments.IgnoreQueryFilters().CountAsync(ct);
        var entity = new HrisTrainingEnrollment
        {
            Id = Guid.NewGuid(),
            DocumentNumber = $"TRN-{DateTime.UtcNow:yyyyMM}-{(count + 1):D4}",
            CompanyId = emp.CompanyId,
            TrainingSessionId = session.Id,
            EmployeeId = emp.Id,
            EstimatedCost = session.Course.CostPerParticipant,
            AttendanceStatus = "Pending",
            Notes = cmd.Notes?.Trim(),
            ApprovalStatus = ApprovalStatus.Draft
        };
        dbContext.HrisTrainingEnrollments.Add(entity);

        if (cmd.SubmitImmediately)
        {
            var summary = $"{emp.FullName} • {session.Course.Title} ({session.SessionCode}) • Est. Rp {entity.EstimatedCost:N0}";
            await workflowService.SubmitAsync(entity, TrainingMenuCode, $"Training: {session.Course.Title}", summary, entity.Notes, ct);
            if (entity.ApprovalStatus == ApprovalStatus.Approved) entity.AttendanceStatus = "Enrolled";
        }

        await dbContext.SaveChangesAsync(ct);
        return await ReloadEnrollmentAsync(entity.Id, ct);
    }

    public async Task<TrainingEnrollmentItemDto> HandleAsync(CompleteTrainingEnrollmentCommand cmd, CancellationToken ct = default)
    {
        var entity = await dbContext.HrisTrainingEnrollments.FirstOrDefaultAsync(e => e.Id == cmd.EnrollmentId, ct)
            ?? throw new NotFoundException("Training enrollment not found.");
        if (entity.ApprovalStatus != ApprovalStatus.Approved)
            throw new ConflictException("Only Approved training enrollments can be marked Completed.");

        entity.AttendanceStatus = "Completed";
        entity.AssessmentScore = Math.Clamp(cmd.AssessmentScore, 0m, 100m);
        entity.CertificateNo = string.IsNullOrWhiteSpace(cmd.CertificateNo)
            ? $"CERT-{DateTime.UtcNow:yyyy}-{Random.Shared.Next(1000, 9999)}"
            : cmd.CertificateNo.Trim();
        await dbContext.SaveChangesAsync(ct);
        return await ReloadEnrollmentAsync(entity.Id, ct);
    }

    public async Task<bool> HandleAsync(DeleteTrainingEnrollmentCommand cmd, CancellationToken ct = default)
    {
        var entity = await dbContext.HrisTrainingEnrollments.FirstOrDefaultAsync(e => e.Id == cmd.Id, ct) ?? throw new NotFoundException("Enrollment not found.");
        if (!entity.IsEditable) throw new ConflictException("Only Draft training enrollments can be deleted.");
        dbContext.HrisTrainingEnrollments.Remove(entity);
        await dbContext.SaveChangesAsync(ct);
        return true;
    }

    public async Task<TrainingEnrollmentItemDto> HandleAsync(SubmitTrainingEnrollmentCommand cmd, CancellationToken ct = default)
    {
        var entity = await dbContext.HrisTrainingEnrollments.Include(e => e.Employee)
            .Include(e => e.TrainingSession).ThenInclude(s => s.Course)
            .FirstOrDefaultAsync(e => e.Id == cmd.Id, ct) ?? throw new NotFoundException("Enrollment not found.");
        var summary = $"{entity.Employee.FullName} • {entity.TrainingSession.Course.Title} • Est. Rp {entity.EstimatedCost:N0}";
        await workflowService.SubmitAsync(entity, TrainingMenuCode, $"Training: {entity.TrainingSession.Course.Title}", summary, cmd.Notes ?? entity.Notes, ct);
        if (entity.ApprovalStatus == ApprovalStatus.Approved) entity.AttendanceStatus = "Enrolled";
        await dbContext.SaveChangesAsync(ct);
        return await ReloadEnrollmentAsync(entity.Id, ct);
    }

    public async Task<TrainingEnrollmentItemDto> HandleAsync(ApproveTrainingEnrollmentCommand cmd, CancellationToken ct = default)
    {
        var entity = await dbContext.HrisTrainingEnrollments.FirstOrDefaultAsync(e => e.Id == cmd.Id, ct) ?? throw new NotFoundException("Enrollment not found.");
        var inst = await LoadInstanceAsync(entity.ApprovalInstanceId, ct);
        await workflowService.ApproveAsync(inst, entity, cmd.Comments, ct);
        if (entity.ApprovalStatus == ApprovalStatus.Approved) entity.AttendanceStatus = "Enrolled";
        await dbContext.SaveChangesAsync(ct);
        return await ReloadEnrollmentAsync(entity.Id, ct);
    }

    public async Task<TrainingEnrollmentItemDto> HandleAsync(RejectTrainingEnrollmentCommand cmd, CancellationToken ct = default)
    {
        var entity = await dbContext.HrisTrainingEnrollments.FirstOrDefaultAsync(e => e.Id == cmd.Id, ct) ?? throw new NotFoundException("Enrollment not found.");
        var inst = await LoadInstanceAsync(entity.ApprovalInstanceId, ct);
        await workflowService.RejectAsync(inst, entity, cmd.Comments, ct);
        await dbContext.SaveChangesAsync(ct);
        return await ReloadEnrollmentAsync(entity.Id, ct);
    }

    public async Task<TrainingEnrollmentItemDto> HandleAsync(VoidTrainingEnrollmentCommand cmd, CancellationToken ct = default)
    {
        var entity = await dbContext.HrisTrainingEnrollments.FirstOrDefaultAsync(e => e.Id == cmd.Id, ct) ?? throw new NotFoundException("Enrollment not found.");
        await workflowService.VoidAsync(entity, cmd.Reason, ct);
        entity.AttendanceStatus = "Cancelled";
        await dbContext.SaveChangesAsync(ct);
        return await ReloadEnrollmentAsync(entity.Id, ct);
    }

    // =========================================================================
    // 4. EMPLOYEE DOCUMENT VAULT
    // =========================================================================
    public async Task<DocumentsOverviewDto> HandleAsync(GetDocumentsOverviewQuery query, CancellationToken ct = default)
    {
        var types = await dbContext.HrisDocumentTypes.AsNoTracking().OrderBy(t => t.Code)
            .Select(t => new DocumentTypeDto(t.Id, t.Code, t.Name, t.Category, t.RequiresExpiry))
            .ToListAsync(ct);

        var q = dbContext.HrisEmployeeDocuments.AsNoTracking()
            .Include(d => d.Company).Include(d => d.Employee).Include(d => d.DocumentType)
            .AsQueryable();

        if (query.CompanyId.HasValue) q = q.Where(d => d.CompanyId == query.CompanyId.Value);
        if (query.EmployeeId.HasValue) q = q.Where(d => d.EmployeeId == query.EmployeeId.Value);
        if (query.DocumentTypeId.HasValue) q = q.Where(d => d.DocumentTypeId == query.DocumentTypeId.Value);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var t = query.Search.Trim().ToLowerInvariant();
            q = q.Where(d => d.Title.ToLower().Contains(t) || d.DocumentNo.ToLower().Contains(t) || d.Employee.FullName.ToLower().Contains(t));
        }

        var allDocs = (await q.OrderBy(d => d.ExpiryDate == null).ThenBy(d => d.ExpiryDate).ThenByDescending(d => d.CreatedAt).ToListAsync(ct))
            .Select(MapDocument)
            .ToList();

        var total = allDocs.Count;
        var verified = allDocs.Count(d => d.IsVerified);
        var expiringSoon = allDocs.Count(d => d.ExpiryStatus == "ExpiringSoon");
        var expired = allDocs.Count(d => d.ExpiryStatus == "Expired");

        var filtered = query.OnlyExpiringSoon
            ? allDocs.Where(d => d.ExpiryStatus is "ExpiringSoon" or "Expired").ToList()
            : allDocs;

        return new DocumentsOverviewDto(types, filtered, total, verified, expiringSoon, expired);
    }

    public async Task<EmployeeDocumentItemDto> HandleAsync(CreateEmployeeDocumentCommand cmd, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(cmd.DocumentNo) || string.IsNullOrWhiteSpace(cmd.Title))
            throw new ValidationException("Document No and Title are required.");

        var emp = await dbContext.HrisEmployees.FirstOrDefaultAsync(e => e.Id == cmd.EmployeeId, ct) ?? throw new NotFoundException("Employee not found.");
        var docType = await dbContext.HrisDocumentTypes.FirstOrDefaultAsync(t => t.Id == cmd.DocumentTypeId, ct) ?? throw new NotFoundException("Document type not found.");
        if (docType.RequiresExpiry && !cmd.ExpiryDate.HasValue)
            throw new ValidationException($"Document type '{docType.Name}' requires an Expiry Date.");

        var entity = new HrisEmployeeDocument
        {
            Id = Guid.NewGuid(),
            CompanyId = emp.CompanyId,
            EmployeeId = emp.Id,
            DocumentTypeId = docType.Id,
            DocumentNo = cmd.DocumentNo.Trim(),
            Title = cmd.Title.Trim(),
            FileName = string.IsNullOrWhiteSpace(cmd.FileName) ? $"{cmd.DocumentNo.Trim()}.pdf" : cmd.FileName.Trim(),
            FileUrl = cmd.FileUrl?.Trim(),
            IssueDate = cmd.IssueDate.Date,
            ExpiryDate = cmd.ExpiryDate?.Date,
            IsVerified = false,
            Notes = cmd.Notes?.Trim()
        };
        dbContext.HrisEmployeeDocuments.Add(entity);
        await dbContext.SaveChangesAsync(ct);

        var loaded = await dbContext.HrisEmployeeDocuments.AsNoTracking()
            .Include(d => d.Company).Include(d => d.Employee).Include(d => d.DocumentType)
            .FirstAsync(d => d.Id == entity.Id, ct);
        return MapDocument(loaded);
    }

    public async Task<EmployeeDocumentItemDto> HandleAsync(VerifyEmployeeDocumentCommand cmd, CancellationToken ct = default)
    {
        var entity = await dbContext.HrisEmployeeDocuments.FirstOrDefaultAsync(d => d.Id == cmd.Id, ct) ?? throw new NotFoundException("Document not found.");
        entity.IsVerified = cmd.IsVerified;
        await dbContext.SaveChangesAsync(ct);

        var loaded = await dbContext.HrisEmployeeDocuments.AsNoTracking()
            .Include(d => d.Company).Include(d => d.Employee).Include(d => d.DocumentType)
            .FirstAsync(d => d.Id == entity.Id, ct);
        return MapDocument(loaded);
    }

    public async Task<bool> HandleAsync(DeleteEmployeeDocumentCommand cmd, CancellationToken ct = default)
    {
        var entity = await dbContext.HrisEmployeeDocuments.FirstOrDefaultAsync(d => d.Id == cmd.Id, ct) ?? throw new NotFoundException("Document not found.");
        dbContext.HrisEmployeeDocuments.Remove(entity);
        await dbContext.SaveChangesAsync(ct);
        return true;
    }

    // =========================================================================
    // HELPERS & MAPPERS
    // =========================================================================
    public static string ComputeFinalRating(decimal totalScore) => totalScore switch
    {
        >= 90m => "A - Exceptional",
        >= 80m => "B - Exceeds Expectations",
        >= 70m => "C - Meets Expectations",
        >= 60m => "D - Needs Improvement",
        _ => "E - Unsatisfactory"
    };

    private async Task<ApprovalInstance> LoadInstanceAsync(Guid? id, CancellationToken ct)
    {
        if (!id.HasValue) throw new ConflictException("No active approval workflow instance found.");
        return await dbContext.ApprovalInstances.Include(i => i.Steps).FirstOrDefaultAsync(i => i.Id == id.Value, ct)
            ?? throw new NotFoundException("Approval instance not found.");
    }

    private static async Task<WorkflowStatusCountsDto> BuildCountsAsync(IQueryable<ApprovalStatus> statuses, CancellationToken ct)
    {
        var g = await statuses.GroupBy(s => s).Select(x => new { Status = x.Key, Count = x.Count() }).ToListAsync(ct);
        return new WorkflowStatusCountsDto(
            g.FirstOrDefault(x => x.Status == ApprovalStatus.Draft)?.Count ?? 0,
            g.FirstOrDefault(x => x.Status == ApprovalStatus.Pending)?.Count ?? 0,
            g.FirstOrDefault(x => x.Status == ApprovalStatus.Approved)?.Count ?? 0,
            g.FirstOrDefault(x => x.Status == ApprovalStatus.Rejected)?.Count ?? 0,
            g.FirstOrDefault(x => x.Status == ApprovalStatus.Void)?.Count ?? 0);
    }

    private async Task<Dictionary<Guid, bool>> BuildCanActMapAsync(IEnumerable<Guid?> instanceIds, CancellationToken ct)
    {
        var ids = instanceIds.Where(id => id.HasValue).Select(id => id!.Value).Distinct().ToList();
        if (ids.Count == 0) return [];
        var actor = await workflowService.GetCurrentActorAsync(ct);
        var instances = await dbContext.ApprovalInstances.AsNoTracking().Include(i => i.Steps)
            .Where(i => ids.Contains(i.Id)).ToListAsync(ct);
        return instances.ToDictionary(i => i.Id, i => workflowService.CanActorActOnStep(actor, i.Steps.FirstOrDefault(s => s.StepOrder == i.CurrentStepOrder)));
    }

    private async Task<JobVacancyItemDto> ReloadVacancyAsync(Guid id, CancellationToken ct)
    {
        var v = await dbContext.HrisJobVacancies.AsNoTracking()
            .Include(x => x.Company).Include(x => x.Department).Include(x => x.Position).Include(x => x.Applicants)
            .FirstAsync(x => x.Id == id, ct);
        var canAct = v.ApprovalStatus == ApprovalStatus.Pending && (await BuildCanActMapAsync([v.ApprovalInstanceId], ct)).GetValueOrDefault(v.ApprovalInstanceId ?? Guid.Empty);
        return MapVacancy(v, canAct);
    }

    private async Task<ApplicantItemDto> ReloadApplicantAsync(Guid id, CancellationToken ct)
    {
        var a = await dbContext.HrisApplicants.AsNoTracking()
            .Include(x => x.JobVacancy).ThenInclude(v => v.Company).Include(x => x.CurrentStage)
            .FirstAsync(x => x.Id == id, ct);
        return MapApplicant(a);
    }

    private async Task<PerformanceAppraisalItemDto> ReloadAppraisalAsync(Guid id, CancellationToken ct)
    {
        var a = await dbContext.HrisPerformanceAppraisals.AsNoTracking()
            .Include(x => x.Company).Include(x => x.AppraisalCycle).Include(x => x.Employee).Include(x => x.KpiResults)
            .FirstAsync(x => x.Id == id, ct);
        var canAct = a.ApprovalStatus == ApprovalStatus.Pending && (await BuildCanActMapAsync([a.ApprovalInstanceId], ct)).GetValueOrDefault(a.ApprovalInstanceId ?? Guid.Empty);
        return MapAppraisal(a, canAct);
    }

    private async Task<TrainingEnrollmentItemDto> ReloadEnrollmentAsync(Guid id, CancellationToken ct)
    {
        var e = await dbContext.HrisTrainingEnrollments.AsNoTracking()
            .Include(x => x.Company).Include(x => x.Employee).Include(x => x.TrainingSession).ThenInclude(s => s.Course)
            .FirstAsync(x => x.Id == id, ct);
        var canAct = e.ApprovalStatus == ApprovalStatus.Pending && (await BuildCanActMapAsync([e.ApprovalInstanceId], ct)).GetValueOrDefault(e.ApprovalInstanceId ?? Guid.Empty);
        return MapEnrollment(e, canAct);
    }

    private static JobVacancyItemDto MapVacancy(HrisJobVacancy v, bool canAct) => new(
        v.Id, v.DocumentNumber, v.CompanyId, v.Company.Name, v.DepartmentId, v.Department.Name,
        v.PositionId, v.Position.Name, v.Title, v.HeadcountNeeded, v.HiredCount, v.Applicants.Count,
        v.SalaryRangeMin, v.SalaryRangeMax, v.EmploymentType, v.TargetHireDate, v.Description, v.VacancyStatus,
        v.ApprovalStatus, v.CurrentStepOrder, v.TotalSteps, v.ApprovalInstanceId, v.StatusRemarks, canAct);

    private static ApplicantItemDto MapApplicant(HrisApplicant a) => new(
        a.Id, a.JobVacancyId, a.JobVacancy.Title, a.JobVacancy.Company.Name,
        a.CurrentStageId, a.CurrentStage.Code, a.CurrentStage.Name, a.CurrentStage.Color, a.CurrentStage.IsFinalHired,
        a.ApplicantNo, a.FullName, a.Email, a.PhoneNumber, a.Source,
        a.ExpectedSalary, a.OfferedSalary, a.RatingScore, a.Notes, a.AppliedAt, a.ConvertedEmployeeId);

    private static PerformanceAppraisalItemDto MapAppraisal(HrisPerformanceAppraisal a, bool canAct) => new(
        a.Id, a.DocumentNumber, a.CompanyId, a.Company.Name, a.AppraisalCycleId, a.AppraisalCycle.Code, a.AppraisalCycle.Name,
        a.EmployeeId, a.Employee.EmployeeNo, a.Employee.FullName, a.ReviewerName, a.TotalScore, a.FinalRating,
        a.EmployeeSelfComment, a.ManagerSummary,
        a.KpiResults.Select(k => new PerformanceKpiResultDto(k.Id, k.KpiName, k.Category, k.WeightPercent, k.TargetValue, k.ActualValue, k.Score, k.WeightedScore, k.Notes)).ToList(),
        a.ApprovalStatus, a.CurrentStepOrder, a.TotalSteps, a.ApprovalInstanceId, a.StatusRemarks, canAct);

    private static TrainingEnrollmentItemDto MapEnrollment(HrisTrainingEnrollment e, bool canAct) => new(
        e.Id, e.DocumentNumber, e.CompanyId, e.Company.Name, e.TrainingSessionId, e.TrainingSession.SessionCode,
        e.TrainingSession.Course.Title, e.TrainingSession.StartDate, e.EmployeeId, e.Employee.EmployeeNo, e.Employee.FullName,
        e.EstimatedCost, e.AttendanceStatus, e.AssessmentScore, e.CertificateNo, e.Notes,
        e.ApprovalStatus, e.CurrentStepOrder, e.TotalSteps, e.ApprovalInstanceId, e.StatusRemarks, canAct);

    private static EmployeeDocumentItemDto MapDocument(HrisEmployeeDocument d)
    {
        int? daysLeft = d.ExpiryDate.HasValue ? (int)(d.ExpiryDate.Value.Date - DateTime.UtcNow.Date).TotalDays : null;
        var status = !daysLeft.HasValue
            ? "NoExpiry"
            : daysLeft.Value < 0
                ? "Expired"
                : daysLeft.Value <= 60
                    ? "ExpiringSoon"
                    : "Valid";

        return new EmployeeDocumentItemDto(
            d.Id, d.CompanyId, d.Company.Name, d.EmployeeId, d.Employee.EmployeeNo, d.Employee.FullName,
            d.DocumentTypeId, d.DocumentType.Code, d.DocumentType.Name, d.DocumentType.Category,
            d.DocumentNo, d.Title, d.FileName, d.FileUrl, d.IssueDate, d.ExpiryDate, daysLeft, status, d.IsVerified, d.Notes);
    }
}
