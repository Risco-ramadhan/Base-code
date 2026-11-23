using System.Globalization;
using System.Text;
using EnterpriseBase.Application.Common.CQRS;
using EnterpriseBase.Application.Features.Hris;
using EnterpriseBase.Domain.Entities;
using EnterpriseBase.Domain.Entities.Hris;
using EnterpriseBase.Domain.Exceptions;
using EnterpriseBase.Infrastructure.Persistence;
using EnterpriseBase.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;

namespace EnterpriseBase.Infrastructure.Handlers;

public sealed class HrisPhase5Handlers(
    AppDbContext dbContext,
    ApprovalWorkflowService workflowService) :
    // Benefits
    IQueryHandler<GetBenefitsOverviewQuery, BenefitsOverviewDto>,
    ICommandHandler<CreateBenefitPlanCommand, BenefitPlanDto>,
    ICommandHandler<CreateBenefitEnrollmentCommand, BenefitEnrollmentItemDto>,
    ICommandHandler<DeleteBenefitEnrollmentCommand, bool>,
    ICommandHandler<SubmitBenefitEnrollmentCommand, BenefitEnrollmentItemDto>,
    ICommandHandler<ApproveBenefitEnrollmentCommand, BenefitEnrollmentItemDto>,
    ICommandHandler<RejectBenefitEnrollmentCommand, BenefitEnrollmentItemDto>,
    ICommandHandler<VoidBenefitEnrollmentCommand, BenefitEnrollmentItemDto>,
    // Analytics & Export
    IQueryHandler<GetHrisAnalyticsQuery, HrisAnalyticsDto>,
    IQueryHandler<ExportPayrollBankCsvQuery, PayrollCsvExportDto>
{
    public const string BenefitsMenuCode = "HR_BENEFITS";

    // =========================================================================
    // 1. EMPLOYEE BENEFITS ENROLLMENT (HR_BENEFITS)
    // =========================================================================
    public async Task<BenefitsOverviewDto> HandleAsync(GetBenefitsOverviewQuery query, CancellationToken ct = default)
    {
        var menu = await dbContext.Menus.AsNoTracking().Include(m => m.ApprovalSteps)
            .FirstOrDefaultAsync(m => m.Code == BenefitsMenuCode, ct);

        var plansRaw = await dbContext.HrisBenefitPlans.AsNoTracking()
            .Include(p => p.Coverages)
            .OrderBy(p => p.Code)
            .ToListAsync(ct);

        var plans = plansRaw.Select(p => new BenefitPlanDto(
            p.Id, p.Code, p.Name, p.BenefitType, p.Provider, p.Description, p.IsActive,
            p.Coverages.OrderByDescending(c => c.AnnualLimitAmount).Select(c => new BenefitCoverageDto(
                c.Id, p.Id, p.Code, p.Name, p.BenefitType, p.Provider,
                c.Code, c.Name, c.AnnualLimitAmount, c.MonthlyEmployerCost, c.MonthlyEmployeeShare)).ToList()
        )).ToList();

        var coverages = plans.SelectMany(p => p.Coverages).ToList();

        var baseEnr = dbContext.HrisBenefitEnrollments.AsNoTracking().AsQueryable();
        if (query.CompanyId.HasValue) baseEnr = baseEnr.Where(e => e.CompanyId == query.CompanyId.Value);
        var counts = await BuildCountsAsync(baseEnr.Select(e => e.ApprovalStatus), ct);

        var enrQ = dbContext.HrisBenefitEnrollments.AsNoTracking()
            .Include(e => e.Company)
            .Include(e => e.Employee)
            .Include(e => e.BenefitCoverage).ThenInclude(c => c.BenefitPlan)
            .AsQueryable();
        if (query.CompanyId.HasValue) enrQ = enrQ.Where(e => e.CompanyId == query.CompanyId.Value);
        if (query.Status.HasValue) enrQ = enrQ.Where(e => e.ApprovalStatus == query.Status.Value);

        var list = await enrQ.OrderByDescending(e => e.CreatedAt).ToListAsync(ct);
        var canActMap = await BuildCanActMapAsync(list.Where(e => e.ApprovalStatus == ApprovalStatus.Pending).Select(e => e.ApprovalInstanceId), ct);

        var approvedEnr = list.Where(e => e.ApprovalStatus == ApprovalStatus.Approved).ToList();

        return new BenefitsOverviewDto(
            plans,
            coverages,
            list.Select(e => MapEnrollment(e, e.ApprovalInstanceId.HasValue && canActMap.GetValueOrDefault(e.ApprovalInstanceId.Value))).ToList(),
            counts,
            approvedEnr.Sum(e => e.MonthlyEmployerCost),
            approvedEnr.Sum(e => e.MonthlyEmployeeShare),
            menu?.RequiresApproval ?? false,
            menu?.ApprovalSteps.Count ?? 0);
    }

    public async Task<BenefitPlanDto> HandleAsync(CreateBenefitPlanCommand cmd, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(cmd.Code) || string.IsNullOrWhiteSpace(cmd.Name))
            throw new ValidationException("Benefit plan Code and Name are required.");
        var code = cmd.Code.Trim().ToUpperInvariant();
        if (await dbContext.HrisBenefitPlans.IgnoreQueryFilters().AnyAsync(p => p.Code == code, ct))
            throw new ConflictException($"Benefit plan '{code}' already exists.");

        var entity = new HrisBenefitPlan
        {
            Id = Guid.NewGuid(),
            Code = code,
            Name = cmd.Name.Trim(),
            BenefitType = string.IsNullOrWhiteSpace(cmd.BenefitType) ? "HealthInsurance" : cmd.BenefitType.Trim(),
            Provider = string.IsNullOrWhiteSpace(cmd.Provider) ? "Internal HR" : cmd.Provider.Trim(),
            Description = cmd.Description?.Trim(),
            IsActive = true
        };
        dbContext.HrisBenefitPlans.Add(entity);
        await dbContext.SaveChangesAsync(ct);
        return new BenefitPlanDto(entity.Id, entity.Code, entity.Name, entity.BenefitType, entity.Provider, entity.Description, entity.IsActive, []);
    }

    public async Task<BenefitEnrollmentItemDto> HandleAsync(CreateBenefitEnrollmentCommand cmd, CancellationToken ct = default)
    {
        var emp = await dbContext.HrisEmployees.FirstOrDefaultAsync(e => e.Id == cmd.EmployeeId, ct) ?? throw new NotFoundException("Employee not found.");
        var cov = await dbContext.HrisBenefitCoverages.Include(c => c.BenefitPlan).FirstOrDefaultAsync(c => c.Id == cmd.BenefitCoverageId, ct)
            ?? throw new NotFoundException("Benefit coverage tier not found.");

        var count = await dbContext.HrisBenefitEnrollments.IgnoreQueryFilters().CountAsync(ct);
        var entity = new HrisBenefitEnrollment
        {
            Id = Guid.NewGuid(),
            DocumentNumber = $"BEN-{DateTime.UtcNow:yyyyMM}-{(count + 1):D4}",
            CompanyId = emp.CompanyId,
            EmployeeId = emp.Id,
            BenefitCoverageId = cov.Id,
            EffectiveFrom = cmd.EffectiveFrom.Date,
            EffectiveTo = cmd.EffectiveTo?.Date,
            DependentCount = Math.Max(0, cmd.DependentCount),
            MonthlyEmployerCost = cov.MonthlyEmployerCost,
            MonthlyEmployeeShare = cov.MonthlyEmployeeShare,
            PolicyNumber = string.IsNullOrWhiteSpace(cmd.PolicyNumber) ? $"POL-{DateTime.UtcNow:yyyy}-{(count + 1):D4}" : cmd.PolicyNumber.Trim(),
            Notes = cmd.Notes?.Trim(),
            ApprovalStatus = ApprovalStatus.Draft
        };
        dbContext.HrisBenefitEnrollments.Add(entity);

        if (cmd.SubmitImmediately)
        {
            var summary = $"{emp.FullName} • {cov.BenefitPlan.Name} ({cov.Name}) • Co. Rp {cov.MonthlyEmployerCost:N0}/mo";
            await workflowService.SubmitAsync(entity, BenefitsMenuCode, $"Benefit: {cov.BenefitPlan.Name}", summary, entity.Notes, ct);
        }

        await dbContext.SaveChangesAsync(ct);
        return await ReloadEnrollmentAsync(entity.Id, ct);
    }

    public async Task<bool> HandleAsync(DeleteBenefitEnrollmentCommand cmd, CancellationToken ct = default)
    {
        var entity = await dbContext.HrisBenefitEnrollments.FirstOrDefaultAsync(e => e.Id == cmd.Id, ct) ?? throw new NotFoundException("Benefit enrollment not found.");
        if (!entity.IsEditable) throw new ConflictException("Only Draft benefit enrollments can be deleted.");
        dbContext.HrisBenefitEnrollments.Remove(entity);
        await dbContext.SaveChangesAsync(ct);
        return true;
    }

    public async Task<BenefitEnrollmentItemDto> HandleAsync(SubmitBenefitEnrollmentCommand cmd, CancellationToken ct = default)
    {
        var entity = await dbContext.HrisBenefitEnrollments.Include(e => e.Employee)
            .Include(e => e.BenefitCoverage).ThenInclude(c => c.BenefitPlan)
            .FirstOrDefaultAsync(e => e.Id == cmd.Id, ct) ?? throw new NotFoundException("Benefit enrollment not found.");
        var summary = $"{entity.Employee.FullName} • {entity.BenefitCoverage.BenefitPlan.Name} ({entity.BenefitCoverage.Name})";
        await workflowService.SubmitAsync(entity, BenefitsMenuCode, $"Benefit: {entity.BenefitCoverage.BenefitPlan.Name}", summary, cmd.Notes ?? entity.Notes, ct);
        await dbContext.SaveChangesAsync(ct);
        return await ReloadEnrollmentAsync(entity.Id, ct);
    }

    public async Task<BenefitEnrollmentItemDto> HandleAsync(ApproveBenefitEnrollmentCommand cmd, CancellationToken ct = default)
    {
        var entity = await dbContext.HrisBenefitEnrollments.FirstOrDefaultAsync(e => e.Id == cmd.Id, ct) ?? throw new NotFoundException("Benefit enrollment not found.");
        var inst = await LoadInstanceAsync(entity.ApprovalInstanceId, ct);
        await workflowService.ApproveAsync(inst, entity, cmd.Comments, ct);
        await dbContext.SaveChangesAsync(ct);
        return await ReloadEnrollmentAsync(entity.Id, ct);
    }

    public async Task<BenefitEnrollmentItemDto> HandleAsync(RejectBenefitEnrollmentCommand cmd, CancellationToken ct = default)
    {
        var entity = await dbContext.HrisBenefitEnrollments.FirstOrDefaultAsync(e => e.Id == cmd.Id, ct) ?? throw new NotFoundException("Benefit enrollment not found.");
        var inst = await LoadInstanceAsync(entity.ApprovalInstanceId, ct);
        await workflowService.RejectAsync(inst, entity, cmd.Comments, ct);
        await dbContext.SaveChangesAsync(ct);
        return await ReloadEnrollmentAsync(entity.Id, ct);
    }

    public async Task<BenefitEnrollmentItemDto> HandleAsync(VoidBenefitEnrollmentCommand cmd, CancellationToken ct = default)
    {
        var entity = await dbContext.HrisBenefitEnrollments.FirstOrDefaultAsync(e => e.Id == cmd.Id, ct) ?? throw new NotFoundException("Benefit enrollment not found.");
        await workflowService.VoidAsync(entity, cmd.Reason, ct);
        await dbContext.SaveChangesAsync(ct);
        return await ReloadEnrollmentAsync(entity.Id, ct);
    }

    // =========================================================================
    // 2. EXECUTIVE HRIS ANALYTICS DASHBOARD
    // =========================================================================
    public async Task<HrisAnalyticsDto> HandleAsync(GetHrisAnalyticsQuery query, CancellationToken ct = default)
    {
        var companyId = query.CompanyId;

        var companies = await dbContext.HrisCompanies.AsNoTracking()
            .Where(c => !companyId.HasValue || c.Id == companyId.Value)
            .OrderBy(c => c.Code).ToListAsync(ct);

        var activeEmps = await dbContext.HrisEmployees.AsNoTracking()
            .Where(e => e.IsActive && (!companyId.HasValue || e.CompanyId == companyId.Value))
            .ToListAsync(ct);

        var compensations = await dbContext.HrisEmployeeCompensations.AsNoTracking()
            .Where(c => c.IsActive && (!companyId.HasValue || c.CompanyId == companyId.Value))
            .ToListAsync(ct);

        var compByCompany = compensations.GroupBy(c => c.CompanyId)
            .ToDictionary(g => g.Key, g => g.Sum(x => x.BasicSalary + x.PositionAllowance + x.TransportAllowance + x.MealAllowance));

        var empByCompany = activeEmps.GroupBy(e => e.CompanyId).ToDictionary(g => g.Key, g => g.Count());

        var companyMetrics = companies.Select(c => new CompanyHeadcountMetricDto(
            c.Id, c.Code, c.Name,
            empByCompany.GetValueOrDefault(c.Id),
            compByCompany.GetValueOrDefault(c.Id))).ToList();

        // Department breakdown from primary employments
        var primaryEmployments = await dbContext.HrisEmployments.AsNoTracking()
            .Include(e => e.Department)
            .Where(e => e.IsPrimary && (!companyId.HasValue || e.CompanyId == companyId.Value))
            .ToListAsync(ct);

        var totalDeptCount = Math.Max(1, primaryEmployments.Count);
        var deptBreakdown = primaryEmployments
            .GroupBy(e => e.Department?.Name ?? "Unassigned")
            .OrderByDescending(g => g.Count())
            .Select(g => new BreakdownBucketDto(g.Key, g.Count(), Math.Round((decimal)g.Count() * 100m / totalDeptCount, 1)))
            .ToList();

        // Payroll & Finance
        var latestRuns = await dbContext.HrisPayrollRuns.AsNoTracking()
            .Where(r => r.ApprovalStatus != ApprovalStatus.Rejected && r.ApprovalStatus != ApprovalStatus.Void && (!companyId.HasValue || r.CompanyId == companyId.Value))
            .OrderByDescending(r => r.CreatedAt)
            .Take(5)
            .ToListAsync(ct);
        var latestRun = latestRuns.FirstOrDefault();

        var activeLoans = await dbContext.HrisEmployeeLoans.AsNoTracking()
            .Where(l => l.ApprovalStatus == ApprovalStatus.Approved && l.RemainingBalance > 0 && (!companyId.HasValue || l.CompanyId == companyId.Value))
            .ToListAsync(ct);

        var unpaidExpenses = await dbContext.HrisExpenseClaims.AsNoTracking()
            .Where(e => !e.IsPaidInPayroll && (e.ApprovalStatus == ApprovalStatus.Approved || e.ApprovalStatus == ApprovalStatus.Pending) && (!companyId.HasValue || e.CompanyId == companyId.Value))
            .ToListAsync(ct);

        var activeBenefits = await dbContext.HrisBenefitEnrollments.AsNoTracking()
            .Where(b => b.ApprovalStatus == ApprovalStatus.Approved && (!companyId.HasValue || b.CompanyId == companyId.Value))
            .ToListAsync(ct);

        // Attendance & Leave
        var attList = await dbContext.HrisDailyAttendances.AsNoTracking()
            .Where(a => !companyId.HasValue || a.CompanyId == companyId.Value)
            .ToListAsync(ct);
        var pendingLeaves = await dbContext.HrisLeaveRequests.AsNoTracking()
            .CountAsync(l => l.ApprovalStatus == ApprovalStatus.Pending && (!companyId.HasValue || l.CompanyId == companyId.Value), ct);

        // Talent & Compliance
        var openVacancies = await dbContext.HrisJobVacancies.AsNoTracking()
            .CountAsync(v => v.ApprovalStatus == ApprovalStatus.Approved && v.VacancyStatus == "Open" && (!companyId.HasValue || v.CompanyId == companyId.Value), ct);

        var applicants = await dbContext.HrisApplicants.AsNoTracking()
            .Include(a => a.CurrentStage).Include(a => a.JobVacancy)
            .Where(a => !companyId.HasValue || a.JobVacancy.CompanyId == companyId.Value)
            .ToListAsync(ct);
        var stages = await dbContext.HrisRecruitmentStages.AsNoTracking().OrderBy(s => s.SortOrder).ToListAsync(ct);
        var totalApplicants = Math.Max(1, applicants.Count);
        var funnel = stages.Select(s =>
        {
            var cnt = applicants.Count(a => a.CurrentStageId == s.Id);
            return new BreakdownBucketDto(s.Name, cnt, Math.Round((decimal)cnt * 100m / totalApplicants, 1));
        }).ToList();

        var appraisals = await dbContext.HrisPerformanceAppraisals.AsNoTracking()
            .Where(a => a.ApprovalStatus != ApprovalStatus.Void && a.ApprovalStatus != ApprovalStatus.Rejected && (!companyId.HasValue || a.CompanyId == companyId.Value))
            .ToListAsync(ct);
        var avgScore = appraisals.Count > 0 ? Math.Round(appraisals.Average(a => a.TotalScore), 2) : 0m;
        var totalApr = Math.Max(1, appraisals.Count);
        var ratingDist = appraisals.GroupBy(a => a.FinalRating)
            .OrderBy(g => g.Key)
            .Select(g => new BreakdownBucketDto(g.Key, g.Count(), Math.Round((decimal)g.Count() * 100m / totalApr, 1)))
            .ToList();

        var enrollments = await dbContext.HrisTrainingEnrollments.AsNoTracking()
            .Where(e => e.ApprovalStatus == ApprovalStatus.Approved && (!companyId.HasValue || e.CompanyId == companyId.Value))
            .ToListAsync(ct);

        var today = DateTime.UtcNow.Date;
        var docs = await dbContext.HrisEmployeeDocuments.AsNoTracking()
            .Where(d => d.ExpiryDate != null && (!companyId.HasValue || d.CompanyId == companyId.Value))
            .Select(d => d.ExpiryDate!.Value)
            .ToListAsync(ct);
        var expiredDocs = docs.Count(d => d.Date < today);
        var expiringSoonDocs = docs.Count(d => d.Date >= today && (d.Date - today).TotalDays <= 60);

        var pendingApprovals = await dbContext.ApprovalInstances.AsNoTracking()
            .CountAsync(i => i.Status == ApprovalStatus.Pending, ct);

        return new HrisAnalyticsDto(
            TotalCompanies: companies.Count,
            TotalActiveEmployees: activeEmps.Count,
            TotalMonthlyFixedPayroll: compensations.Sum(x => x.BasicSalary + x.PositionAllowance + x.TransportAllowance + x.MealAllowance),
            LatestPayrollNetThp: latestRun?.TotalNetTakeHomePay ?? 0m,
            LatestPayrollPph21: latestRun?.TotalPph21Tax ?? 0m,
            LatestPayrollBpjsTotal: (latestRun?.TotalBpjsEmployee ?? 0m) + (latestRun?.TotalBpjsEmployer ?? 0m),
            ActiveLoanPortfolio: activeLoans.Sum(l => l.RemainingBalance),
            PendingExpenseClaimsAmount: unpaidExpenses.Sum(e => e.Amount),
            MonthlyBenefitsEmployerCost: activeBenefits.Sum(b => b.MonthlyEmployerCost),
            ActiveBenefitEnrollments: activeBenefits.Count,
            TotalAttendanceRecords: attList.Count,
            LateAttendanceCount: attList.Count(a => a.LateMinutes > 0),
            TotalOvertimeHours: Math.Round(attList.Sum(a => a.OvertimeMinutes) / 60m, 1),
            PendingLeaveRequests: pendingLeaves,
            OpenJobVacancies: openVacancies,
            ActiveCandidatesInPipeline: applicants.Count(a => !a.CurrentStage.IsFinalRejected && !a.CurrentStage.IsFinalHired),
            AverageAppraisalScore: avgScore,
            CompletedTrainingsCount: enrollments.Count(e => e.AttendanceStatus == "Completed"),
            ActiveTrainingEnrollments: enrollments.Count,
            ExpiringSoonDocumentsCount: expiringSoonDocs,
            ExpiredDocumentsCount: expiredDocs,
            TotalPendingApprovals: pendingApprovals,
            CompanyMetrics: companyMetrics,
            DepartmentBreakdown: deptBreakdown,
            RecruitmentFunnel: funnel,
            RatingDistribution: ratingDist);
    }

    // =========================================================================
    // 3. PAYROLL BANK TRANSFER CSV EXPORT (BCA / Mandiri / BNI Bulk Format)
    // =========================================================================
    public async Task<PayrollCsvExportDto> HandleAsync(ExportPayrollBankCsvQuery query, CancellationToken ct = default)
    {
        var run = await dbContext.HrisPayrollRuns.AsNoTracking()
            .Include(r => r.Company)
            .Include(r => r.PayrollPeriod)
            .Include(r => r.Slips).ThenInclude(s => s.Employee)
            .FirstOrDefaultAsync(r => r.Id == query.PayrollRunId, ct)
            ?? throw new NotFoundException("Payroll run not found.");

        var sb = new StringBuilder();
        sb.AppendLine("EmployeeNo,EmployeeName,BankName,BankAccountNo,NetTakeHomePay,Currency,PaymentReference,PeriodCode,CompanyName");

        decimal totalTransfer = 0m;
        var orderedSlips = run.Slips.OrderBy(s => s.Employee.EmployeeNo).ToList();
        foreach (var slip in orderedSlips)
        {
            totalTransfer += slip.NetTakeHomePay;
            sb.AppendLine(string.Join(',',
                CsvEscape(slip.Employee.EmployeeNo),
                CsvEscape(slip.Employee.FullName),
                CsvEscape(slip.BankName ?? "UNASSIGNED"),
                CsvEscape(slip.BankAccountNo ?? string.Empty),
                slip.NetTakeHomePay.ToString("0", CultureInfo.InvariantCulture),
                "IDR",
                CsvEscape(slip.PayslipNo),
                CsvEscape(run.PayrollPeriod.PeriodCode),
                CsvEscape(run.Company.Name)));
        }

        return new PayrollCsvExportDto(
            FileName: $"BankTransfer_{run.DocumentNumber}.csv",
            ContentType: "text/csv; charset=utf-8",
            CsvContent: sb.ToString(),
            RowCount: orderedSlips.Count,
            TotalTransferAmount: totalTransfer);
    }

    // =========================================================================
    // HELPERS
    // =========================================================================
    private static string CsvEscape(string? value)
    {
        var s = value ?? string.Empty;
        return s.Contains(',') || s.Contains('"') || s.Contains('\n')
            ? $"\"{s.Replace("\"", "\"\"")}\""
            : s;
    }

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

    private async Task<BenefitEnrollmentItemDto> ReloadEnrollmentAsync(Guid id, CancellationToken ct)
    {
        var e = await dbContext.HrisBenefitEnrollments.AsNoTracking()
            .Include(x => x.Company).Include(x => x.Employee)
            .Include(x => x.BenefitCoverage).ThenInclude(c => c.BenefitPlan)
            .FirstAsync(x => x.Id == id, ct);
        var canAct = e.ApprovalStatus == ApprovalStatus.Pending && (await BuildCanActMapAsync([e.ApprovalInstanceId], ct)).GetValueOrDefault(e.ApprovalInstanceId ?? Guid.Empty);
        return MapEnrollment(e, canAct);
    }

    private static BenefitEnrollmentItemDto MapEnrollment(HrisBenefitEnrollment e, bool canAct) => new(
        e.Id, e.DocumentNumber, e.CompanyId, e.Company.Name, e.EmployeeId, e.Employee.EmployeeNo, e.Employee.FullName,
        e.BenefitCoverageId, e.BenefitCoverage.BenefitPlan.Name, e.BenefitCoverage.BenefitPlan.BenefitType, e.BenefitCoverage.BenefitPlan.Provider,
        e.BenefitCoverage.Name, e.BenefitCoverage.AnnualLimitAmount,
        e.EffectiveFrom, e.EffectiveTo, e.DependentCount, e.MonthlyEmployerCost, e.MonthlyEmployeeShare,
        e.PolicyNumber, e.Notes, e.ApprovalStatus, e.CurrentStepOrder, e.TotalSteps, e.ApprovalInstanceId, e.StatusRemarks, canAct);
}
