using System.Globalization;
using EnterpriseBase.Application.Common.CQRS;
using EnterpriseBase.Application.Common.Models;
using EnterpriseBase.Application.Features.Hris;
using EnterpriseBase.Domain.Entities;
using EnterpriseBase.Domain.Entities.Hris;
using EnterpriseBase.Domain.Exceptions;
using EnterpriseBase.Infrastructure.Persistence;
using EnterpriseBase.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;

namespace EnterpriseBase.Infrastructure.Handlers;

public sealed class HrisPayrollHandlers(
    AppDbContext dbContext,
    ApprovalWorkflowService workflowService) :
    IQueryHandler<GetPayrollSetupQuery, PayrollSetupDto>,
    ICommandHandler<UpsertEmployeeCompensationCommand, EmployeeCompensationDto>,
    ICommandHandler<CreatePayrollPeriodCommand, PayrollPeriodDto>,
    IQueryHandler<GetPayrollRunsQuery, PayrollRunListResultDto>,
    IQueryHandler<GetPayrollRunDetailQuery, PayrollRunDetailDto>,
    ICommandHandler<GeneratePayrollRunCommand, PayrollRunDetailDto>,
    ICommandHandler<DeletePayrollRunCommand, bool>,
    ICommandHandler<SubmitPayrollRunCommand, PayrollRunDetailDto>,
    ICommandHandler<ApprovePayrollRunCommand, PayrollRunDetailDto>,
    ICommandHandler<RejectPayrollRunCommand, PayrollRunDetailDto>,
    ICommandHandler<VoidPayrollRunCommand, PayrollRunDetailDto>,
    IQueryHandler<GetEmployeeLoansQuery, EmployeeLoanListResultDto>,
    ICommandHandler<CreateEmployeeLoanCommand, EmployeeLoanItemDto>,
    ICommandHandler<DeleteEmployeeLoanCommand, bool>,
    ICommandHandler<SubmitEmployeeLoanCommand, EmployeeLoanItemDto>,
    ICommandHandler<ApproveEmployeeLoanCommand, EmployeeLoanItemDto>,
    ICommandHandler<RejectEmployeeLoanCommand, EmployeeLoanItemDto>,
    ICommandHandler<VoidEmployeeLoanCommand, EmployeeLoanItemDto>,
    IQueryHandler<GetExpenseClaimsQuery, ExpenseClaimListResultDto>,
    ICommandHandler<CreateExpenseClaimCommand, ExpenseClaimItemDto>,
    ICommandHandler<DeleteExpenseClaimCommand, bool>,
    ICommandHandler<SubmitExpenseClaimCommand, ExpenseClaimItemDto>,
    ICommandHandler<ApproveExpenseClaimCommand, ExpenseClaimItemDto>,
    ICommandHandler<RejectExpenseClaimCommand, ExpenseClaimItemDto>,
    ICommandHandler<VoidExpenseClaimCommand, ExpenseClaimItemDto>
{
    public const string PayrollRunsMenuCode = "HR_PAYROLL_RUNS";
    public const string LoansMenuCode = "HR_LOANS";
    public const string ExpensesMenuCode = "HR_EXPENSES";

    // =========================================================================
    // 1. PAYROLL SETUP (COMPENSATION, BPJS, PERIODS, EXPENSE CATEGORIES)
    // =========================================================================
    public async Task<PayrollSetupDto> HandleAsync(GetPayrollSetupQuery query, CancellationToken ct = default)
    {
        var compQuery = dbContext.HrisEmployeeCompensations.AsNoTracking()
            .Include(c => c.Employee).ThenInclude(e => e.PersonalDetail)
            .Include(c => c.Company)
            .Where(c => c.IsActive);
        if (query.CompanyId.HasValue) compQuery = compQuery.Where(c => c.CompanyId == query.CompanyId.Value);

        var bankAccounts = await dbContext.HrisEmployeeBankAccounts.AsNoTracking()
            .Include(b => b.Bank)
            .Where(b => b.IsPayrollPrimary)
            .ToDictionaryAsync(b => b.EmployeeId, ct);

        var compList = await compQuery.OrderBy(c => c.Company.Code).ThenBy(c => c.Employee.EmployeeNo).ToListAsync(ct);
        var compensations = compList.Select(c =>
        {
            bankAccounts.TryGetValue(c.EmployeeId, out var bank);
            return new EmployeeCompensationDto(
                c.Id, c.EmployeeId, c.Employee.EmployeeNo, c.Employee.FullName,
                c.CompanyId, c.Company.Name, c.Employee.PersonalDetail?.TaxStatus ?? "TK/0",
                c.BasicSalary, c.PositionAllowance, c.TransportAllowance, c.MealAllowance,
                c.BasicSalary + c.PositionAllowance + c.TransportAllowance + c.MealAllowance,
                bank?.Bank.Name, bank?.AccountNumber, c.EffectiveDate);
        }).ToList();

        var bpjsQuery = dbContext.HrisBpjsConfigs.AsNoTracking().Include(b => b.Company).AsQueryable();
        if (query.CompanyId.HasValue) bpjsQuery = bpjsQuery.Where(b => b.CompanyId == query.CompanyId.Value);
        var bpjsConfigs = await bpjsQuery.OrderBy(b => b.Company.Code)
            .Select(b => new BpjsConfigDto(
                b.Id, b.CompanyId, b.Company.Name,
                b.KesehatanEmployerRate, b.KesehatanEmployeeRate, b.KesehatanWageCap,
                b.JkkEmployerRate, b.JkmEmployerRate, b.JhtEmployerRate, b.JhtEmployeeRate,
                b.JpEmployerRate, b.JpEmployeeRate, b.JpWageCap))
            .ToListAsync(ct);

        var periodQuery = dbContext.HrisPayrollPeriods.AsNoTracking().Include(p => p.Company).AsQueryable();
        if (query.CompanyId.HasValue) periodQuery = periodQuery.Where(p => p.CompanyId == query.CompanyId.Value);
        var periods = await periodQuery.OrderByDescending(p => p.Year).ThenByDescending(p => p.Month)
            .Select(p => new PayrollPeriodDto(p.Id, p.CompanyId, p.Company.Name, p.PeriodCode, p.PeriodName, p.Year, p.Month, p.StartDate, p.EndDate, p.PayDate, p.IsClosed))
            .ToListAsync(ct);

        var categories = await dbContext.HrisExpenseCategories.AsNoTracking().OrderBy(c => c.Code)
            .Select(c => new ExpenseCategoryDto(c.Id, c.Code, c.Name, c.IsReimbursable, c.MaxLimitPerClaim))
            .ToListAsync(ct);

        return new PayrollSetupDto(compensations, bpjsConfigs, periods, categories);
    }

    public async Task<EmployeeCompensationDto> HandleAsync(UpsertEmployeeCompensationCommand cmd, CancellationToken ct = default)
    {
        if (cmd.BasicSalary <= 0) throw new ValidationException("Basic salary must be greater than zero.");

        var emp = await dbContext.HrisEmployees.Include(e => e.Company).Include(e => e.PersonalDetail)
            .FirstOrDefaultAsync(e => e.Id == cmd.EmployeeId, ct) ?? throw new NotFoundException("Employee not found.");

        var existing = await dbContext.HrisEmployeeCompensations.FirstOrDefaultAsync(c => c.EmployeeId == emp.Id && c.IsActive, ct);
        if (existing is null)
        {
            existing = new HrisEmployeeCompensation { Id = Guid.NewGuid(), EmployeeId = emp.Id, CompanyId = emp.CompanyId, IsActive = true };
            dbContext.HrisEmployeeCompensations.Add(existing);
        }

        existing.CompanyId = emp.CompanyId;
        existing.BasicSalary = cmd.BasicSalary;
        existing.PositionAllowance = Math.Max(0, cmd.PositionAllowance);
        existing.TransportAllowance = Math.Max(0, cmd.TransportAllowance);
        existing.MealAllowance = Math.Max(0, cmd.MealAllowance);
        existing.EffectiveDate = cmd.EffectiveDate.Date;

        await dbContext.SaveChangesAsync(ct);

        var bank = await dbContext.HrisEmployeeBankAccounts.AsNoTracking().Include(b => b.Bank)
            .FirstOrDefaultAsync(b => b.EmployeeId == emp.Id && b.IsPayrollPrimary, ct);

        return new EmployeeCompensationDto(
            existing.Id, emp.Id, emp.EmployeeNo, emp.FullName, emp.CompanyId, emp.Company.Name,
            emp.PersonalDetail?.TaxStatus ?? "TK/0",
            existing.BasicSalary, existing.PositionAllowance, existing.TransportAllowance, existing.MealAllowance,
            existing.BasicSalary + existing.PositionAllowance + existing.TransportAllowance + existing.MealAllowance,
            bank?.Bank.Name, bank?.AccountNumber, existing.EffectiveDate);
    }

    public async Task<PayrollPeriodDto> HandleAsync(CreatePayrollPeriodCommand cmd, CancellationToken ct = default)
    {
        if (cmd.Month is < 1 or > 12 || cmd.Year < 2020) throw new ValidationException("Invalid Year or Month.");
        var comp = await dbContext.HrisCompanies.FirstOrDefaultAsync(c => c.Id == cmd.CompanyId, ct) ?? throw new NotFoundException("Company not found.");
        var code = $"{cmd.Year}-{cmd.Month:D2}";
        if (await dbContext.HrisPayrollPeriods.IgnoreQueryFilters().AnyAsync(p => p.CompanyId == comp.Id && p.PeriodCode == code, ct))
            throw new ConflictException($"Payroll period '{code}' already exists for {comp.Name}.");

        var start = new DateTime(cmd.Year, cmd.Month, 1);
        var end = start.AddMonths(1).AddDays(-1);
        var name = start.ToString("MMMM yyyy", CultureInfo.InvariantCulture);

        var entity = new HrisPayrollPeriod
        {
            Id = Guid.NewGuid(), CompanyId = comp.Id, PeriodCode = code, PeriodName = name,
            Year = cmd.Year, Month = cmd.Month, StartDate = start, EndDate = end, PayDate = cmd.PayDate.Date
        };
        dbContext.HrisPayrollPeriods.Add(entity);
        await dbContext.SaveChangesAsync(ct);
        return new PayrollPeriodDto(entity.Id, comp.Id, comp.Name, entity.PeriodCode, entity.PeriodName, entity.Year, entity.Month, entity.StartDate, entity.EndDate, entity.PayDate, entity.IsClosed);
    }

    // =========================================================================
    // 2. APPROVABLE PAYROLL RUNS & ITEMIZED PAYSLIPS (HR_PAYROLL_RUNS)
    // =========================================================================
    public async Task<PayrollRunListResultDto> HandleAsync(GetPayrollRunsQuery query, CancellationToken ct = default)
    {
        var page = query.Page < 1 ? 1 : query.Page;
        var pageSize = Math.Clamp(query.PageSize, 1, 100);
        var menu = await dbContext.Menus.AsNoTracking().Include(m => m.ApprovalSteps).FirstOrDefaultAsync(m => m.Code == PayrollRunsMenuCode, ct);

        var baseQ = dbContext.HrisPayrollRuns.AsNoTracking().AsQueryable();
        if (query.CompanyId.HasValue) baseQ = baseQ.Where(r => r.CompanyId == query.CompanyId.Value);
        var counts = await BuildCountsAsync(baseQ.Select(r => r.ApprovalStatus), ct);

        var q = dbContext.HrisPayrollRuns.AsNoTracking()
            .Include(r => r.Company).Include(r => r.PayrollPeriod).AsQueryable();
        if (query.CompanyId.HasValue) q = q.Where(r => r.CompanyId == query.CompanyId.Value);
        if (query.Status.HasValue) q = q.Where(r => r.ApprovalStatus == query.Status.Value);

        var total = await q.CountAsync(ct);
        var list = await q.OrderByDescending(r => r.CreatedAt).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        var canActMap = await BuildCanActMapAsync(list.Where(x => x.ApprovalStatus == ApprovalStatus.Pending).Select(x => x.ApprovalInstanceId), ct);

        return new PayrollRunListResultDto(
            new PagedResponse<PayrollRunSummaryDto>
            {
                Items = list.Select(r => MapRunSummary(r, r.ApprovalInstanceId.HasValue && canActMap.GetValueOrDefault(r.ApprovalInstanceId.Value))).ToList(),
                Page = page, PageSize = pageSize, TotalCount = total
            },
            counts, menu?.RequiresApproval ?? false, menu?.ApprovalSteps.Count ?? 0);
    }

    public async Task<PayrollRunDetailDto> HandleAsync(GetPayrollRunDetailQuery query, CancellationToken ct = default)
    {
        var run = await dbContext.HrisPayrollRuns.AsNoTracking()
            .Include(r => r.Company).Include(r => r.PayrollPeriod)
            .Include(r => r.Slips).ThenInclude(s => s.Employee)
            .Include(r => r.Slips).ThenInclude(s => s.Details)
            .FirstOrDefaultAsync(r => r.Id == query.PayrollRunId, ct)
            ?? throw new NotFoundException("Payroll run not found.");

        var canAct = run.ApprovalStatus == ApprovalStatus.Pending &&
                     (await BuildCanActMapAsync([run.ApprovalInstanceId], ct)).GetValueOrDefault(run.ApprovalInstanceId ?? Guid.Empty);

        return MapRunDetail(run, canAct);
    }

    public async Task<PayrollRunDetailDto> HandleAsync(GeneratePayrollRunCommand cmd, CancellationToken ct = default)
    {
        var company = await dbContext.HrisCompanies.FirstOrDefaultAsync(c => c.Id == cmd.CompanyId, ct)
            ?? throw new NotFoundException("Company not found.");
        var period = await dbContext.HrisPayrollPeriods.FirstOrDefaultAsync(p => p.Id == cmd.PayrollPeriodId && p.CompanyId == company.Id, ct)
            ?? throw new NotFoundException("Payroll period not found for selected company.");

        var bpjs = await dbContext.HrisBpjsConfigs.AsNoTracking().FirstOrDefaultAsync(b => b.CompanyId == company.Id, ct)
            ?? new HrisBpjsConfig { CompanyId = company.Id };

        var comps = await dbContext.HrisEmployeeCompensations.AsNoTracking()
            .Include(c => c.Employee).ThenInclude(e => e.PersonalDetail)
            .Where(c => c.CompanyId == company.Id && c.IsActive && c.Employee.IsActive)
            .OrderBy(c => c.Employee.EmployeeNo)
            .ToListAsync(ct);

        if (comps.Count == 0)
            throw new ConflictException($"No active employees with salary compensation found in {company.Name}.");

        var empIds = comps.Select(c => c.EmployeeId).ToList();

        var bankMap = await dbContext.HrisEmployeeBankAccounts.AsNoTracking().Include(b => b.Bank)
            .Where(b => empIds.Contains(b.EmployeeId) && b.IsPayrollPrimary)
            .ToDictionaryAsync(b => b.EmployeeId, ct);

        var otMap = await dbContext.HrisDailyAttendances.AsNoTracking()
            .Where(a => empIds.Contains(a.EmployeeId) && a.WorkDate >= period.StartDate && a.WorkDate <= period.EndDate && !a.IsLockedForPayroll)
            .GroupBy(a => a.EmployeeId)
            .Select(g => new { EmployeeId = g.Key, TotalOtMins = g.Sum(x => x.OvertimeMinutes) })
            .ToDictionaryAsync(x => x.EmployeeId, x => x.TotalOtMins, ct);

        var reimbMap = await dbContext.HrisExpenseClaims.AsNoTracking()
            .Where(e => empIds.Contains(e.EmployeeId) && e.ApprovalStatus == ApprovalStatus.Approved && !e.IsPaidInPayroll)
            .GroupBy(e => e.EmployeeId)
            .Select(g => new { EmployeeId = g.Key, TotalReimb = g.Sum(x => x.Amount) })
            .ToDictionaryAsync(x => x.EmployeeId, x => x.TotalReimb, ct);

        var activeLoans = await dbContext.HrisEmployeeLoans.AsNoTracking()
            .Where(l => empIds.Contains(l.EmployeeId) && l.ApprovalStatus == ApprovalStatus.Approved && l.RemainingBalance > 0 && l.StartDeductionDate <= period.EndDate)
            .ToListAsync(ct);
        var loanMap = activeLoans.GroupBy(l => l.EmployeeId)
            .ToDictionary(g => g.Key, g => g.Sum(l => Math.Min(l.MonthlyInstallment, l.RemainingBalance)));

        var count = await dbContext.HrisPayrollRuns.IgnoreQueryFilters().CountAsync(ct);
        var run = new HrisPayrollRun
        {
            Id = Guid.NewGuid(),
            DocumentNumber = $"PAY-{period.PeriodCode}-{(count + 1):D3}",
            CompanyId = company.Id,
            PayrollPeriodId = period.Id,
            Notes = cmd.Notes?.Trim() ?? $"Monthly payroll batch for {company.Name} ({period.PeriodName})",
            ApprovalStatus = ApprovalStatus.Draft
        };

        foreach (var comp in comps)
        {
            bankMap.TryGetValue(comp.EmployeeId, out var bank);
            var input = new PayrollCalculationInput(
                comp.Employee,
                comp,
                bpjs,
                comp.Employee.PersonalDetail?.TaxStatus ?? "TK/0",
                otMap.GetValueOrDefault(comp.EmployeeId),
                reimbMap.GetValueOrDefault(comp.EmployeeId),
                loanMap.GetValueOrDefault(comp.EmployeeId),
                bank?.Bank.Name,
                bank?.AccountNumber);

            var slip = IndonesiaPayrollCalculator.CalculateSlip(run.Id, $"{period.PeriodCode}-{(count + 1):D2}", input);
            run.Slips.Add(slip);
        }

        run.EmployeeCount = run.Slips.Count;
        run.TotalGrossSalary = run.Slips.Sum(s => s.BasicSalary + s.TotalAllowances);
        run.TotalAllowances = run.Slips.Sum(s => s.TotalAllowances);
        run.TotalOvertimePay = run.Slips.Sum(s => s.OvertimePay);
        run.TotalReimbursements = run.Slips.Sum(s => s.Reimbursements);
        run.TotalBpjsEmployee = run.Slips.Sum(s => s.BpjsKesehatanEmployee + s.BpjsJhtEmployee + s.BpjsJpEmployee);
        run.TotalBpjsEmployer = run.Slips.Sum(s => s.BpjsEmployerTotal);
        run.TotalPph21Tax = run.Slips.Sum(s => s.Pph21Tax);
        run.TotalLoanDeductions = run.Slips.Sum(s => s.LoanDeduction);
        run.TotalNetTakeHomePay = run.Slips.Sum(s => s.NetTakeHomePay);

        dbContext.HrisPayrollRuns.Add(run);

        if (cmd.SubmitImmediately)
        {
            var summary = $"{company.Name} • {period.PeriodName} • {run.EmployeeCount} employees • Net THP Rp {run.TotalNetTakeHomePay:N0}";
            await workflowService.SubmitAsync(run, PayrollRunsMenuCode, $"Payroll Run: {company.Code} ({period.PeriodCode})", summary, run.Notes, ct);
            if (run.ApprovalStatus == ApprovalStatus.Approved)
                await FinalizePayrollRunOnApproveAsync(dbContext, run, ct);
        }

        await dbContext.SaveChangesAsync(ct);
        return await HandleAsync(new GetPayrollRunDetailQuery(run.Id), ct);
    }

    public async Task<bool> HandleAsync(DeletePayrollRunCommand cmd, CancellationToken ct = default)
    {
        var run = await dbContext.HrisPayrollRuns.FirstOrDefaultAsync(r => r.Id == cmd.Id, ct) ?? throw new NotFoundException("Payroll run not found.");
        if (!run.IsEditable) throw new ConflictException("Only Draft payroll runs can be deleted.");
        dbContext.HrisPayrollRuns.Remove(run);
        await dbContext.SaveChangesAsync(ct);
        return true;
    }

    public async Task<PayrollRunDetailDto> HandleAsync(SubmitPayrollRunCommand cmd, CancellationToken ct = default)
    {
        var run = await dbContext.HrisPayrollRuns.Include(r => r.Company).Include(r => r.PayrollPeriod)
            .FirstOrDefaultAsync(r => r.Id == cmd.Id, ct) ?? throw new NotFoundException("Payroll run not found.");
        var summary = $"{run.Company.Name} • {run.PayrollPeriod.PeriodName} • {run.EmployeeCount} employees • Net THP Rp {run.TotalNetTakeHomePay:N0}";
        await workflowService.SubmitAsync(run, PayrollRunsMenuCode, $"Payroll Run: {run.Company.Code} ({run.PayrollPeriod.PeriodCode})", summary, cmd.Notes ?? run.Notes, ct);
        if (run.ApprovalStatus == ApprovalStatus.Approved)
            await FinalizePayrollRunOnApproveAsync(dbContext, run, ct);
        await dbContext.SaveChangesAsync(ct);
        return await HandleAsync(new GetPayrollRunDetailQuery(run.Id), ct);
    }

    public async Task<PayrollRunDetailDto> HandleAsync(ApprovePayrollRunCommand cmd, CancellationToken ct = default)
    {
        var run = await dbContext.HrisPayrollRuns.Include(r => r.PayrollPeriod).Include(r => r.Slips)
            .FirstOrDefaultAsync(r => r.Id == cmd.Id, ct) ?? throw new NotFoundException("Payroll run not found.");
        var inst = await LoadInstanceAsync(run.ApprovalInstanceId, ct);
        await workflowService.ApproveAsync(inst, run, cmd.Comments, ct);
        if (run.ApprovalStatus == ApprovalStatus.Approved)
            await FinalizePayrollRunOnApproveAsync(dbContext, run, ct);
        await dbContext.SaveChangesAsync(ct);
        return await HandleAsync(new GetPayrollRunDetailQuery(run.Id), ct);
    }

    public async Task<PayrollRunDetailDto> HandleAsync(RejectPayrollRunCommand cmd, CancellationToken ct = default)
    {
        var run = await dbContext.HrisPayrollRuns.FirstOrDefaultAsync(r => r.Id == cmd.Id, ct) ?? throw new NotFoundException("Payroll run not found.");
        var inst = await LoadInstanceAsync(run.ApprovalInstanceId, ct);
        await workflowService.RejectAsync(inst, run, cmd.Comments, ct);
        await dbContext.SaveChangesAsync(ct);
        return await HandleAsync(new GetPayrollRunDetailQuery(run.Id), ct);
    }

    public async Task<PayrollRunDetailDto> HandleAsync(VoidPayrollRunCommand cmd, CancellationToken ct = default)
    {
        var run = await dbContext.HrisPayrollRuns.Include(r => r.PayrollPeriod).Include(r => r.Slips)
            .FirstOrDefaultAsync(r => r.Id == cmd.Id, ct) ?? throw new NotFoundException("Payroll run not found.");
        await workflowService.VoidAsync(run, cmd.Reason, ct);
        await RevertPayrollRunOnVoidAsync(dbContext, run, ct);
        await dbContext.SaveChangesAsync(ct);
        return await HandleAsync(new GetPayrollRunDetailQuery(run.Id), ct);
    }

    // =========================================================================
    // 3. APPROVABLE EMPLOYEE LOANS (HR_LOANS)
    // =========================================================================
    public async Task<EmployeeLoanListResultDto> HandleAsync(GetEmployeeLoansQuery query, CancellationToken ct = default)
    {
        var page = query.Page < 1 ? 1 : query.Page;
        var pageSize = Math.Clamp(query.PageSize, 1, 100);
        var menu = await dbContext.Menus.AsNoTracking().Include(m => m.ApprovalSteps).FirstOrDefaultAsync(m => m.Code == LoansMenuCode, ct);

        var baseQ = dbContext.HrisEmployeeLoans.AsNoTracking().AsQueryable();
        if (query.CompanyId.HasValue) baseQ = baseQ.Where(x => x.CompanyId == query.CompanyId.Value);
        var counts = await BuildCountsAsync(baseQ.Select(x => x.ApprovalStatus), ct);

        var q = dbContext.HrisEmployeeLoans.AsNoTracking().Include(x => x.Employee).Include(x => x.Company).AsQueryable();
        if (query.CompanyId.HasValue) q = q.Where(x => x.CompanyId == query.CompanyId.Value);
        if (query.Status.HasValue) q = q.Where(x => x.ApprovalStatus == query.Status.Value);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLowerInvariant();
            q = q.Where(x => x.DocumentNumber.ToLower().Contains(term) || x.Employee.FullName.ToLower().Contains(term));
        }

        var total = await q.CountAsync(ct);
        var list = await q.OrderByDescending(x => x.CreatedAt).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        var canActMap = await BuildCanActMapAsync(list.Where(x => x.ApprovalStatus == ApprovalStatus.Pending).Select(x => x.ApprovalInstanceId), ct);

        return new EmployeeLoanListResultDto(
            new PagedResponse<EmployeeLoanItemDto>
            {
                Items = list.Select(x => MapLoan(x, x.ApprovalInstanceId.HasValue && canActMap.GetValueOrDefault(x.ApprovalInstanceId.Value))).ToList(),
                Page = page, PageSize = pageSize, TotalCount = total
            },
            counts, menu?.RequiresApproval ?? false, menu?.ApprovalSteps.Count ?? 0);
    }

    public async Task<EmployeeLoanItemDto> HandleAsync(CreateEmployeeLoanCommand cmd, CancellationToken ct = default)
    {
        if (cmd.PrincipalAmount <= 0 || cmd.TenorMonths is < 1 or > 60)
            throw new ValidationException("Principal amount must be > 0 and Tenor must be 1–60 months.");
        if (string.IsNullOrWhiteSpace(cmd.Reason)) throw new ValidationException("Loan reason is required.");

        var emp = await dbContext.HrisEmployees.FirstOrDefaultAsync(e => e.Id == cmd.EmployeeId, ct) ?? throw new NotFoundException("Employee not found.");
        var count = await dbContext.HrisEmployeeLoans.IgnoreQueryFilters().CountAsync(ct);
        var installment = Math.Ceiling(cmd.PrincipalAmount / cmd.TenorMonths);

        var entity = new HrisEmployeeLoan
        {
            Id = Guid.NewGuid(),
            DocumentNumber = $"LN-{DateTime.UtcNow:yyyyMM}-{(count + 1):D4}",
            EmployeeId = emp.Id, CompanyId = emp.CompanyId,
            LoanType = string.IsNullOrWhiteSpace(cmd.LoanType) ? "CashAdvance" : cmd.LoanType.Trim(),
            PrincipalAmount = cmd.PrincipalAmount, TenorMonths = cmd.TenorMonths,
            MonthlyInstallment = installment, RemainingBalance = cmd.PrincipalAmount,
            StartDeductionDate = cmd.StartDeductionDate.Date, Reason = cmd.Reason.Trim(),
            ApprovalStatus = ApprovalStatus.Draft
        };
        dbContext.HrisEmployeeLoans.Add(entity);

        if (cmd.SubmitImmediately)
        {
            var summary = $"{emp.FullName} • {entity.LoanType} • Rp {entity.PrincipalAmount:N0} ({entity.TenorMonths}x Rp {entity.MonthlyInstallment:N0})";
            await workflowService.SubmitAsync(entity, LoansMenuCode, $"Loan: {emp.FullName}", summary, entity.Reason, ct);
        }

        await dbContext.SaveChangesAsync(ct);
        return await ReloadLoanAsync(entity.Id, ct);
    }

    public async Task<bool> HandleAsync(DeleteEmployeeLoanCommand cmd, CancellationToken ct = default)
    {
        var entity = await dbContext.HrisEmployeeLoans.FirstOrDefaultAsync(x => x.Id == cmd.Id, ct) ?? throw new NotFoundException("Loan not found.");
        if (!entity.IsEditable) throw new ConflictException("Only Draft loans can be deleted.");
        dbContext.HrisEmployeeLoans.Remove(entity);
        await dbContext.SaveChangesAsync(ct);
        return true;
    }

    public async Task<EmployeeLoanItemDto> HandleAsync(SubmitEmployeeLoanCommand cmd, CancellationToken ct = default)
    {
        var entity = await dbContext.HrisEmployeeLoans.Include(x => x.Employee).FirstOrDefaultAsync(x => x.Id == cmd.Id, ct) ?? throw new NotFoundException("Loan not found.");
        var summary = $"{entity.Employee.FullName} • {entity.LoanType} • Rp {entity.PrincipalAmount:N0}";
        await workflowService.SubmitAsync(entity, LoansMenuCode, $"Loan: {entity.Employee.FullName}", summary, cmd.Notes ?? entity.Reason, ct);
        await dbContext.SaveChangesAsync(ct);
        return await ReloadLoanAsync(entity.Id, ct);
    }

    public async Task<EmployeeLoanItemDto> HandleAsync(ApproveEmployeeLoanCommand cmd, CancellationToken ct = default)
    {
        var entity = await dbContext.HrisEmployeeLoans.FirstOrDefaultAsync(x => x.Id == cmd.Id, ct) ?? throw new NotFoundException("Loan not found.");
        var inst = await LoadInstanceAsync(entity.ApprovalInstanceId, ct);
        await workflowService.ApproveAsync(inst, entity, cmd.Comments, ct);
        await dbContext.SaveChangesAsync(ct);
        return await ReloadLoanAsync(entity.Id, ct);
    }

    public async Task<EmployeeLoanItemDto> HandleAsync(RejectEmployeeLoanCommand cmd, CancellationToken ct = default)
    {
        var entity = await dbContext.HrisEmployeeLoans.FirstOrDefaultAsync(x => x.Id == cmd.Id, ct) ?? throw new NotFoundException("Loan not found.");
        var inst = await LoadInstanceAsync(entity.ApprovalInstanceId, ct);
        await workflowService.RejectAsync(inst, entity, cmd.Comments, ct);
        await dbContext.SaveChangesAsync(ct);
        return await ReloadLoanAsync(entity.Id, ct);
    }

    public async Task<EmployeeLoanItemDto> HandleAsync(VoidEmployeeLoanCommand cmd, CancellationToken ct = default)
    {
        var entity = await dbContext.HrisEmployeeLoans.FirstOrDefaultAsync(x => x.Id == cmd.Id, ct) ?? throw new NotFoundException("Loan not found.");
        await workflowService.VoidAsync(entity, cmd.Reason, ct);
        entity.RemainingBalance = 0;
        await dbContext.SaveChangesAsync(ct);
        return await ReloadLoanAsync(entity.Id, ct);
    }

    // =========================================================================
    // 4. APPROVABLE TRAVEL & EXPENSE CLAIMS (HR_EXPENSES)
    // =========================================================================
    public async Task<ExpenseClaimListResultDto> HandleAsync(GetExpenseClaimsQuery query, CancellationToken ct = default)
    {
        var page = query.Page < 1 ? 1 : query.Page;
        var pageSize = Math.Clamp(query.PageSize, 1, 100);
        var menu = await dbContext.Menus.AsNoTracking().Include(m => m.ApprovalSteps).FirstOrDefaultAsync(m => m.Code == ExpensesMenuCode, ct);

        var baseQ = dbContext.HrisExpenseClaims.AsNoTracking().AsQueryable();
        if (query.CompanyId.HasValue) baseQ = baseQ.Where(x => x.CompanyId == query.CompanyId.Value);
        var counts = await BuildCountsAsync(baseQ.Select(x => x.ApprovalStatus), ct);

        var q = dbContext.HrisExpenseClaims.AsNoTracking()
            .Include(x => x.Employee).Include(x => x.Company).Include(x => x.ExpenseCategory).AsQueryable();
        if (query.CompanyId.HasValue) q = q.Where(x => x.CompanyId == query.CompanyId.Value);
        if (query.Status.HasValue) q = q.Where(x => x.ApprovalStatus == query.Status.Value);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLowerInvariant();
            q = q.Where(x => x.DocumentNumber.ToLower().Contains(term) || x.Title.ToLower().Contains(term) || x.Employee.FullName.ToLower().Contains(term));
        }

        var total = await q.CountAsync(ct);
        var list = await q.OrderByDescending(x => x.CreatedAt).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        var canActMap = await BuildCanActMapAsync(list.Where(x => x.ApprovalStatus == ApprovalStatus.Pending).Select(x => x.ApprovalInstanceId), ct);

        return new ExpenseClaimListResultDto(
            new PagedResponse<ExpenseClaimItemDto>
            {
                Items = list.Select(x => MapExpense(x, x.ApprovalInstanceId.HasValue && canActMap.GetValueOrDefault(x.ApprovalInstanceId.Value))).ToList(),
                Page = page, PageSize = pageSize, TotalCount = total
            },
            counts, menu?.RequiresApproval ?? false, menu?.ApprovalSteps.Count ?? 0);
    }

    public async Task<ExpenseClaimItemDto> HandleAsync(CreateExpenseClaimCommand cmd, CancellationToken ct = default)
    {
        if (cmd.Amount <= 0 || string.IsNullOrWhiteSpace(cmd.Title))
            throw new ValidationException("Title and positive Amount are required.");

        var emp = await dbContext.HrisEmployees.FirstOrDefaultAsync(e => e.Id == cmd.EmployeeId, ct) ?? throw new NotFoundException("Employee not found.");
        var cat = await dbContext.HrisExpenseCategories.FirstOrDefaultAsync(c => c.Id == cmd.ExpenseCategoryId, ct) ?? throw new NotFoundException("Expense category not found.");
        if (cat.MaxLimitPerClaim.HasValue && cmd.Amount > cat.MaxLimitPerClaim.Value)
            throw new ValidationException($"Claim exceeds maximum limit of Rp {cat.MaxLimitPerClaim.Value:N0} for category {cat.Name}.");

        var count = await dbContext.HrisExpenseClaims.IgnoreQueryFilters().CountAsync(ct);
        var entity = new HrisExpenseClaim
        {
            Id = Guid.NewGuid(),
            DocumentNumber = $"EXP-{DateTime.UtcNow:yyyyMM}-{(count + 1):D4}",
            EmployeeId = emp.Id, CompanyId = emp.CompanyId, ExpenseCategoryId = cat.Id,
            ExpenseDate = cmd.ExpenseDate.Date, Title = cmd.Title.Trim(), Destination = cmd.Destination?.Trim(),
            Amount = cmd.Amount, Currency = "IDR", ReceiptUrl = cmd.ReceiptUrl?.Trim(), Notes = cmd.Notes?.Trim(),
            ApprovalStatus = ApprovalStatus.Draft
        };
        dbContext.HrisExpenseClaims.Add(entity);

        if (cmd.SubmitImmediately)
        {
            var summary = $"{emp.FullName} • {cat.Name} • {entity.Title} • Rp {entity.Amount:N0}";
            await workflowService.SubmitAsync(entity, ExpensesMenuCode, $"Expense: {entity.Title}", summary, entity.Notes, ct);
        }

        await dbContext.SaveChangesAsync(ct);
        return await ReloadExpenseAsync(entity.Id, ct);
    }

    public async Task<bool> HandleAsync(DeleteExpenseClaimCommand cmd, CancellationToken ct = default)
    {
        var entity = await dbContext.HrisExpenseClaims.FirstOrDefaultAsync(x => x.Id == cmd.Id, ct) ?? throw new NotFoundException("Expense claim not found.");
        if (!entity.IsEditable) throw new ConflictException("Only Draft expense claims can be deleted.");
        dbContext.HrisExpenseClaims.Remove(entity);
        await dbContext.SaveChangesAsync(ct);
        return true;
    }

    public async Task<ExpenseClaimItemDto> HandleAsync(SubmitExpenseClaimCommand cmd, CancellationToken ct = default)
    {
        var entity = await dbContext.HrisExpenseClaims.Include(x => x.Employee).Include(x => x.ExpenseCategory).FirstOrDefaultAsync(x => x.Id == cmd.Id, ct)
            ?? throw new NotFoundException("Expense claim not found.");
        var summary = $"{entity.Employee.FullName} • {entity.ExpenseCategory.Name} • Rp {entity.Amount:N0}";
        await workflowService.SubmitAsync(entity, ExpensesMenuCode, $"Expense: {entity.Title}", summary, cmd.Notes ?? entity.Notes, ct);
        await dbContext.SaveChangesAsync(ct);
        return await ReloadExpenseAsync(entity.Id, ct);
    }

    public async Task<ExpenseClaimItemDto> HandleAsync(ApproveExpenseClaimCommand cmd, CancellationToken ct = default)
    {
        var entity = await dbContext.HrisExpenseClaims.FirstOrDefaultAsync(x => x.Id == cmd.Id, ct) ?? throw new NotFoundException("Expense claim not found.");
        var inst = await LoadInstanceAsync(entity.ApprovalInstanceId, ct);
        await workflowService.ApproveAsync(inst, entity, cmd.Comments, ct);
        await dbContext.SaveChangesAsync(ct);
        return await ReloadExpenseAsync(entity.Id, ct);
    }

    public async Task<ExpenseClaimItemDto> HandleAsync(RejectExpenseClaimCommand cmd, CancellationToken ct = default)
    {
        var entity = await dbContext.HrisExpenseClaims.FirstOrDefaultAsync(x => x.Id == cmd.Id, ct) ?? throw new NotFoundException("Expense claim not found.");
        var inst = await LoadInstanceAsync(entity.ApprovalInstanceId, ct);
        await workflowService.RejectAsync(inst, entity, cmd.Comments, ct);
        await dbContext.SaveChangesAsync(ct);
        return await ReloadExpenseAsync(entity.Id, ct);
    }

    public async Task<ExpenseClaimItemDto> HandleAsync(VoidExpenseClaimCommand cmd, CancellationToken ct = default)
    {
        var entity = await dbContext.HrisExpenseClaims.FirstOrDefaultAsync(x => x.Id == cmd.Id, ct) ?? throw new NotFoundException("Expense claim not found.");
        if (entity.IsPaidInPayroll) throw new ConflictException("Cannot void an expense claim that has already been disbursed in a finalized Payroll Run.");
        await workflowService.VoidAsync(entity, cmd.Reason, ct);
        await dbContext.SaveChangesAsync(ct);
        return await ReloadExpenseAsync(entity.Id, ct);
    }

    // =========================================================================
    // STATIC SYNC CALLBACKS FOR PAYROLL FINALIZATION & VOID ROLLBACK
    // =========================================================================
    public static async Task FinalizePayrollRunOnApproveAsync(AppDbContext db, HrisPayrollRun run, CancellationToken ct = default)
    {
        if (run.IsFinalizedToLedgers) return;

        var period = run.PayrollPeriod ?? await db.HrisPayrollPeriods.FirstAsync(p => p.Id == run.PayrollPeriodId, ct);
        var empIds = run.Slips.Count > 0
            ? run.Slips.Select(s => s.EmployeeId).ToList()
            : await db.HrisPayrollSlips.Where(s => s.PayrollRunId == run.Id).Select(s => s.EmployeeId).ToListAsync(ct);

        // 1. Lock daily attendance for this payroll period
        var attendances = await db.HrisDailyAttendances
            .Where(a => empIds.Contains(a.EmployeeId) && a.WorkDate >= period.StartDate && a.WorkDate <= period.EndDate)
            .ToListAsync(ct);
        foreach (var att in attendances) att.IsLockedForPayroll = true;

        // 2. Mark approved expense claims as disbursed in this payroll run
        var claims = await db.HrisExpenseClaims
            .Where(e => empIds.Contains(e.EmployeeId) && e.ApprovalStatus == ApprovalStatus.Approved && !e.IsPaidInPayroll)
            .ToListAsync(ct);
        foreach (var cl in claims)
        {
            cl.IsPaidInPayroll = true;
            cl.PaidInPayrollRunId = run.Id;
        }

        // 3. Deduct active approved loan balances & record installments
        var loans = await db.HrisEmployeeLoans
            .Where(l => empIds.Contains(l.EmployeeId) && l.ApprovalStatus == ApprovalStatus.Approved && l.RemainingBalance > 0 && l.StartDeductionDate <= period.EndDate)
            .ToListAsync(ct);
        foreach (var loan in loans)
        {
            var paid = Math.Min(loan.MonthlyInstallment, loan.RemainingBalance);
            loan.RemainingBalance -= paid;
            var prevCount = await db.HrisLoanInstallments.CountAsync(i => i.EmployeeLoanId == loan.Id, ct);
            db.HrisLoanInstallments.Add(new HrisLoanInstallment
            {
                Id = Guid.NewGuid(),
                EmployeeLoanId = loan.Id,
                PayrollRunId = run.Id,
                InstallmentNo = prevCount + 1,
                AmountPaid = paid,
                BalanceAfter = loan.RemainingBalance
            });
        }

        period.IsClosed = true;
        run.IsFinalizedToLedgers = true;
    }

    public static async Task RevertPayrollRunOnVoidAsync(AppDbContext db, HrisPayrollRun run, CancellationToken ct = default)
    {
        if (!run.IsFinalizedToLedgers) return;

        var period = run.PayrollPeriod ?? await db.HrisPayrollPeriods.FirstAsync(p => p.Id == run.PayrollPeriodId, ct);
        var empIds = await db.HrisPayrollSlips.Where(s => s.PayrollRunId == run.Id).Select(s => s.EmployeeId).ToListAsync(ct);

        // 1. Unlock daily attendance
        var attendances = await db.HrisDailyAttendances
            .Where(a => empIds.Contains(a.EmployeeId) && a.WorkDate >= period.StartDate && a.WorkDate <= period.EndDate && a.IsLockedForPayroll)
            .ToListAsync(ct);
        foreach (var att in attendances) att.IsLockedForPayroll = false;

        // 2. Unmark expense claims tied to this run
        var claims = await db.HrisExpenseClaims.Where(e => e.PaidInPayrollRunId == run.Id).ToListAsync(ct);
        foreach (var cl in claims)
        {
            cl.IsPaidInPayroll = false;
            cl.PaidInPayrollRunId = null;
        }

        // 3. Refund loan installments tied to this run
        var installments = await db.HrisLoanInstallments.Include(i => i.EmployeeLoan)
            .Where(i => i.PayrollRunId == run.Id).ToListAsync(ct);
        foreach (var inst in installments)
        {
            inst.EmployeeLoan.RemainingBalance += inst.AmountPaid;
        }
        db.HrisLoanInstallments.RemoveRange(installments);

        period.IsClosed = false;
        run.IsFinalizedToLedgers = false;
    }

    // =========================================================================
    // HELPERS
    // =========================================================================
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

    private async Task<EmployeeLoanItemDto> ReloadLoanAsync(Guid id, CancellationToken ct)
    {
        var x = await dbContext.HrisEmployeeLoans.AsNoTracking().Include(l => l.Employee).Include(l => l.Company).FirstAsync(l => l.Id == id, ct);
        var canAct = x.ApprovalStatus == ApprovalStatus.Pending && (await BuildCanActMapAsync([x.ApprovalInstanceId], ct)).GetValueOrDefault(x.ApprovalInstanceId ?? Guid.Empty);
        return MapLoan(x, canAct);
    }

    private async Task<ExpenseClaimItemDto> ReloadExpenseAsync(Guid id, CancellationToken ct)
    {
        var x = await dbContext.HrisExpenseClaims.AsNoTracking().Include(e => e.Employee).Include(e => e.Company).Include(e => e.ExpenseCategory).FirstAsync(e => e.Id == id, ct);
        var canAct = x.ApprovalStatus == ApprovalStatus.Pending && (await BuildCanActMapAsync([x.ApprovalInstanceId], ct)).GetValueOrDefault(x.ApprovalInstanceId ?? Guid.Empty);
        return MapExpense(x, canAct);
    }

    private static PayrollRunSummaryDto MapRunSummary(HrisPayrollRun r, bool canAct) => new(
        r.Id, r.DocumentNumber, r.CompanyId, r.Company.Name, r.PayrollPeriodId,
        r.PayrollPeriod.PeriodCode, r.PayrollPeriod.PeriodName, r.PayrollPeriod.PayDate,
        r.EmployeeCount, r.TotalGrossSalary, r.TotalOvertimePay, r.TotalReimbursements,
        r.TotalBpjsEmployee, r.TotalBpjsEmployer, r.TotalPph21Tax, r.TotalLoanDeductions,
        r.TotalNetTakeHomePay, r.IsFinalizedToLedgers,
        r.ApprovalStatus, r.CurrentStepOrder, r.TotalSteps, r.ApprovalInstanceId, r.StatusRemarks, canAct);

    private static PayrollRunDetailDto MapRunDetail(HrisPayrollRun r, bool canAct) => new(
        MapRunSummary(r, canAct),
        r.Slips.OrderBy(s => s.Employee.EmployeeNo).Select(s => new PayrollSlipDto(
            s.Id, s.EmployeeId, s.Employee.EmployeeNo, s.Employee.FullName, s.PayslipNo,
            s.TaxStatus, s.TerCategory, s.TerRatePercent,
            s.BasicSalary, s.TotalAllowances, s.OvertimePay, s.Reimbursements, s.TaxableGross,
            s.BpjsKesehatanEmployee, s.BpjsJhtEmployee, s.BpjsJpEmployee, s.BpjsEmployerTotal,
            s.Pph21Tax, s.LoanDeduction, s.TotalEarnings, s.TotalDeductions, s.NetTakeHomePay,
            s.BankName, s.BankAccountNo,
            s.Details.Select(d => new PayrollDetailLineDto(d.ComponentCode, d.ComponentName, d.ComponentType, d.IsTaxable, d.Amount, d.CalculationNote)).ToList())).ToList());

    private static EmployeeLoanItemDto MapLoan(HrisEmployeeLoan x, bool canAct) => new(
        x.Id, x.DocumentNumber, x.EmployeeId, x.Employee.EmployeeNo, x.Employee.FullName, x.Company.Name,
        x.LoanType, x.PrincipalAmount, x.TenorMonths, x.MonthlyInstallment, x.RemainingBalance,
        x.StartDeductionDate, x.Reason, x.ApprovalStatus, x.CurrentStepOrder, x.TotalSteps,
        x.ApprovalInstanceId, x.StatusRemarks, canAct);

    private static ExpenseClaimItemDto MapExpense(HrisExpenseClaim x, bool canAct) => new(
        x.Id, x.DocumentNumber, x.EmployeeId, x.Employee.EmployeeNo, x.Employee.FullName, x.Company.Name,
        x.ExpenseCategoryId, x.ExpenseCategory.Name, x.ExpenseDate, x.Title, x.Destination,
        x.Amount, x.Currency, x.Notes, x.IsPaidInPayroll, x.ApprovalStatus, x.CurrentStepOrder, x.TotalSteps,
        x.ApprovalInstanceId, x.StatusRemarks, canAct);
}
