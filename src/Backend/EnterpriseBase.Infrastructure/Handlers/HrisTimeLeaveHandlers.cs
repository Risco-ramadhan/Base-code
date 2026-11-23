using EnterpriseBase.Application.Common.CQRS;
using EnterpriseBase.Application.Common.Interfaces;
using EnterpriseBase.Application.Common.Models;
using EnterpriseBase.Application.Features.Hris;
using EnterpriseBase.Domain.Entities;
using EnterpriseBase.Domain.Entities.Hris;
using EnterpriseBase.Domain.Exceptions;
using EnterpriseBase.Infrastructure.Persistence;
using EnterpriseBase.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;

namespace EnterpriseBase.Infrastructure.Handlers;

public sealed class HrisTimeLeaveHandlers(
    AppDbContext dbContext,
    ICurrentUserService currentUser,
    ApprovalWorkflowService workflowService) :
    IQueryHandler<GetTimeLeaveSetupQuery, TimeLeaveSetupDto>,
    ICommandHandler<CreateShiftCommand, ShiftDto>,
    ICommandHandler<CreateHolidayCommand, HolidayDto>,
    ICommandHandler<CreateLeaveTypeCommand, LeaveTypeDto>,
    ICommandHandler<RecordAttendanceClockCommand, DailyAttendanceDto>,
    IQueryHandler<GetDailyAttendanceQuery, PagedResponse<DailyAttendanceDto>>,
    IQueryHandler<GetMyTodayAttendanceQuery, MyTodayAttendanceDto>,
    IQueryHandler<GetAttendanceCorrectionsQuery, AttendanceCorrectionListResultDto>,
    ICommandHandler<CreateAttendanceCorrectionCommand, AttendanceCorrectionItemDto>,
    ICommandHandler<DeleteAttendanceCorrectionCommand, bool>,
    ICommandHandler<SubmitAttendanceCorrectionCommand, AttendanceCorrectionItemDto>,
    ICommandHandler<ApproveAttendanceCorrectionCommand, AttendanceCorrectionItemDto>,
    ICommandHandler<RejectAttendanceCorrectionCommand, AttendanceCorrectionItemDto>,
    ICommandHandler<VoidAttendanceCorrectionCommand, AttendanceCorrectionItemDto>,
    IQueryHandler<GetOvertimeRequestsQuery, OvertimeListResultDto>,
    ICommandHandler<CreateOvertimeRequestCommand, OvertimeRequestItemDto>,
    ICommandHandler<DeleteOvertimeRequestCommand, bool>,
    ICommandHandler<SubmitOvertimeRequestCommand, OvertimeRequestItemDto>,
    ICommandHandler<ApproveOvertimeRequestCommand, OvertimeRequestItemDto>,
    ICommandHandler<RejectOvertimeRequestCommand, OvertimeRequestItemDto>,
    ICommandHandler<VoidOvertimeRequestCommand, OvertimeRequestItemDto>,
    IQueryHandler<GetLeaveBalancesQuery, IReadOnlyList<LeaveBalanceDto>>,
    IQueryHandler<GetLeaveLedgerQuery, IReadOnlyList<LeaveLedgerItemDto>>,
    IQueryHandler<GetLeaveRequestsQuery, LeaveRequestListResultDto>,
    ICommandHandler<CreateLeaveRequestCommand, LeaveRequestItemDto>,
    ICommandHandler<DeleteLeaveRequestCommand, bool>,
    ICommandHandler<SubmitLeaveRequestCommand, LeaveRequestItemDto>,
    ICommandHandler<ApproveLeaveRequestCommand, LeaveRequestItemDto>,
    ICommandHandler<RejectLeaveRequestCommand, LeaveRequestItemDto>,
    ICommandHandler<VoidLeaveRequestCommand, LeaveRequestItemDto>
{
    public const string OvertimeMenuCode = "HR_OVERTIME";
    public const string CorrectionMenuCode = "HR_ATTENDANCE_CORRECTION";
    public const string LeaveMenuCode = "HR_LEAVE_REQUESTS";

    // =========================================================================
    // 1. MASTER TIME & LEAVE SETUP
    // =========================================================================
    public async Task<TimeLeaveSetupDto> HandleAsync(GetTimeLeaveSetupQuery query, CancellationToken ct = default)
    {
        var shiftQuery = dbContext.HrisShifts.AsNoTracking().Include(s => s.Company).AsQueryable();
        if (query.CompanyId.HasValue) shiftQuery = shiftQuery.Where(s => s.CompanyId == query.CompanyId.Value);

        var shifts = await shiftQuery.OrderBy(s => s.Company.Code).ThenBy(s => s.Code)
            .Select(s => new ShiftDto(
                s.Id, s.CompanyId, s.Company.Name, s.Code, s.Name,
                s.StartTime.ToString(@"hh\:mm"), s.EndTime.ToString(@"hh\:mm"),
                s.BreakMinutes, s.GraceLateMinutes, s.IsOvernight, s.IsActive))
            .ToListAsync(ct);

        var calQuery = dbContext.HrisHolidayCalendars.AsNoTracking().Include(c => c.Holidays).AsQueryable();
        if (query.Year.HasValue) calQuery = calQuery.Where(c => c.Year == query.Year.Value);
        var calRaw = await calQuery.OrderByDescending(c => c.Year).ToListAsync(ct);
        var calendars = calRaw.Select(c => new HolidayCalendarDto(
            c.Id, c.Year, c.Name, c.IsDefault,
            c.Holidays.OrderBy(h => h.HolidayDate)
                .Select(h => new HolidayDto(h.Id, h.HolidayCalendarId, h.HolidayDate, h.Name, h.HolidayType, h.IsPaid))
                .ToList())).ToList();

        var leaveTypes = await dbContext.HrisLeaveTypes.AsNoTracking().OrderBy(t => t.Code)
            .Select(t => new LeaveTypeDto(t.Id, t.Code, t.Name, t.Category, t.IsPaid, t.DeductsBalance, t.RequiresAttachment, t.DefaultQuotaDays, t.IsActive))
            .ToListAsync(ct);

        var policyQuery = dbContext.HrisLeavePolicies.AsNoTracking().Include(p => p.Company).Include(p => p.LeaveType).AsQueryable();
        if (query.CompanyId.HasValue) policyQuery = policyQuery.Where(p => p.CompanyId == query.CompanyId.Value);
        var policies = await policyQuery.OrderBy(p => p.Company.Code).ThenBy(p => p.LeaveType.Code)
            .Select(p => new LeavePolicyDto(p.Id, p.CompanyId, p.Company.Name, p.LeaveTypeId, p.LeaveType.Name, p.QuotaDays, p.CarryForwardAllowed, p.MaxCarryForwardDays, p.ExpiryMonth))
            .ToListAsync(ct);

        return new TimeLeaveSetupDto(shifts, calendars, leaveTypes, policies);
    }

    public async Task<ShiftDto> HandleAsync(CreateShiftCommand cmd, CancellationToken ct = default)
    {
        var code = cmd.Code.Trim().ToUpperInvariant();
        var company = await dbContext.HrisCompanies.FirstOrDefaultAsync(c => c.Id == cmd.CompanyId, ct) ?? throw new NotFoundException("Company not found.");
        if (!TimeSpan.TryParse(cmd.StartTime, out var start) || !TimeSpan.TryParse(cmd.EndTime, out var end))
            throw new ValidationException("Invalid StartTime or EndTime format (use HH:mm).");
        if (await dbContext.HrisShifts.IgnoreQueryFilters().AnyAsync(s => s.CompanyId == company.Id && s.Code == code, ct))
            throw new ConflictException($"Shift code '{code}' already exists in {company.Name}.");

        var entity = new HrisShift
        {
            Id = Guid.NewGuid(), CompanyId = company.Id, Code = code, Name = cmd.Name.Trim(),
            StartTime = start, EndTime = end, BreakMinutes = cmd.BreakMinutes,
            GraceLateMinutes = cmd.GraceLateMinutes, IsOvernight = cmd.IsOvernight
        };
        dbContext.HrisShifts.Add(entity);
        await dbContext.SaveChangesAsync(ct);
        return new ShiftDto(entity.Id, company.Id, company.Name, entity.Code, entity.Name, entity.StartTime.ToString(@"hh\:mm"), entity.EndTime.ToString(@"hh\:mm"), entity.BreakMinutes, entity.GraceLateMinutes, entity.IsOvernight, entity.IsActive);
    }

    public async Task<HolidayDto> HandleAsync(CreateHolidayCommand cmd, CancellationToken ct = default)
    {
        var cal = await dbContext.HrisHolidayCalendars.FirstOrDefaultAsync(c => c.Id == cmd.HolidayCalendarId, ct)
            ?? throw new NotFoundException("Holiday calendar not found.");
        var date = cmd.HolidayDate.Date;
        if (await dbContext.HrisHolidays.IgnoreQueryFilters().AnyAsync(h => h.HolidayCalendarId == cal.Id && h.HolidayDate == date, ct))
            throw new ConflictException($"A holiday already exists on {date:yyyy-MM-dd}.");

        var entity = new HrisHoliday
        {
            Id = Guid.NewGuid(), HolidayCalendarId = cal.Id, HolidayDate = date,
            Name = cmd.Name.Trim(), HolidayType = string.IsNullOrWhiteSpace(cmd.HolidayType) ? "National" : cmd.HolidayType.Trim(),
            IsPaid = cmd.IsPaid
        };
        dbContext.HrisHolidays.Add(entity);
        await dbContext.SaveChangesAsync(ct);
        return new HolidayDto(entity.Id, entity.HolidayCalendarId, entity.HolidayDate, entity.Name, entity.HolidayType, entity.IsPaid);
    }

    public async Task<LeaveTypeDto> HandleAsync(CreateLeaveTypeCommand cmd, CancellationToken ct = default)
    {
        var code = cmd.Code.Trim().ToUpperInvariant();
        if (await dbContext.HrisLeaveTypes.IgnoreQueryFilters().AnyAsync(t => t.Code == code, ct))
            throw new ConflictException($"Leave type code '{code}' already exists.");

        var entity = new HrisLeaveType
        {
            Id = Guid.NewGuid(), Code = code, Name = cmd.Name.Trim(),
            Category = string.IsNullOrWhiteSpace(cmd.Category) ? "Annual" : cmd.Category.Trim(),
            IsPaid = cmd.IsPaid, DeductsBalance = cmd.DeductsBalance,
            RequiresAttachment = cmd.RequiresAttachment, DefaultQuotaDays = cmd.DefaultQuotaDays
        };
        dbContext.HrisLeaveTypes.Add(entity);
        await dbContext.SaveChangesAsync(ct);
        return new LeaveTypeDto(entity.Id, entity.Code, entity.Name, entity.Category, entity.IsPaid, entity.DeductsBalance, entity.RequiresAttachment, entity.DefaultQuotaDays, entity.IsActive);
    }

    // =========================================================================
    // 2. LIVE ATTENDANCE CLOCK-IN/OUT & DAILY MONITOR
    // =========================================================================
    public async Task<MyTodayAttendanceDto> HandleAsync(GetMyTodayAttendanceQuery query, CancellationToken ct = default)
    {
        var employee = await ResolveTargetEmployeeAsync(query.EmployeeId, ct);
        if (employee is null)
            return new MyTodayAttendanceDto(null, null, null, null, null, null, null, 150, null, null, null);

        var activeEmp = employee.Employments.FirstOrDefault(e => e.IsPrimary);
        var loc = activeEmp?.WorkLocation;
        var today = DateTime.UtcNow.AddHours(7).Date; // WIB business date

        var shift = await ResolveShiftForEmployeeDateAsync(employee.Id, employee.CompanyId, today, ct);
        var record = await dbContext.HrisDailyAttendances.AsNoTracking()
            .Include(a => a.Employee).Include(a => a.Company).Include(a => a.Shift)
            .FirstOrDefaultAsync(a => a.EmployeeId == employee.Id && a.WorkDate == today, ct);

        return new MyTodayAttendanceDto(
            employee.Id, employee.EmployeeNo, employee.FullName, employee.Company.Name,
            loc?.Name, loc?.Latitude, loc?.Longitude, loc?.GeofenceRadiusMeters ?? 150,
            shift?.Name, shift is not null ? $"{shift.StartTime:hh\\:mm} - {shift.EndTime:hh\\:mm}" : null,
            record is not null ? MapDailyAttendance(record) : null);
    }

    public async Task<DailyAttendanceDto> HandleAsync(RecordAttendanceClockCommand cmd, CancellationToken ct = default)
    {
        var employee = await ResolveTargetEmployeeAsync(cmd.EmployeeId, ct)
            ?? throw new NotFoundException("No employee profile is linked to this user account.");

        var logType = cmd.LogType.Trim().Equals("ClockOut", StringComparison.OrdinalIgnoreCase) ? "ClockOut" : "ClockIn";
        var nowWib = DateTime.UtcNow.AddHours(7);
        var workDate = nowWib.Date;

        var activeEmp = employee.Employments.FirstOrDefault(e => e.IsPrimary);
        var loc = activeEmp?.WorkLocation;
        var shift = await ResolveShiftForEmployeeDateAsync(employee.Id, employee.CompanyId, workDate, ct);

        double? distance = null;
        bool withinGeofence = true;
        if (cmd.Latitude.HasValue && cmd.Longitude.HasValue && loc?.Latitude is not null && loc.Longitude is not null)
        {
            distance = CalculateHaversineMeters((double)cmd.Latitude.Value, (double)cmd.Longitude.Value, (double)loc.Latitude.Value, (double)loc.Longitude.Value);
            withinGeofence = distance <= loc.GeofenceRadiusMeters;
        }

        dbContext.HrisAttendanceLogs.Add(new HrisAttendanceLog
        {
            Id = Guid.NewGuid(),
            EmployeeId = employee.Id,
            CompanyId = employee.CompanyId,
            LogTime = nowWib,
            LogType = logType,
            Source = string.IsNullOrWhiteSpace(cmd.Source) ? "WebESS" : cmd.Source.Trim(),
            Latitude = cmd.Latitude,
            Longitude = cmd.Longitude,
            DistanceMeters = distance,
            IsWithinGeofence = withinGeofence,
            Notes = cmd.Notes?.Trim()
        });

        var daily = await dbContext.HrisDailyAttendances
            .Include(a => a.Employee).Include(a => a.Company).Include(a => a.Shift)
            .FirstOrDefaultAsync(a => a.EmployeeId == employee.Id && a.WorkDate == workDate, ct);

        if (daily is null)
        {
            daily = new HrisDailyAttendance
            {
                Id = Guid.NewGuid(),
                EmployeeId = employee.Id,
                CompanyId = employee.CompanyId,
                WorkDate = workDate,
                ShiftId = shift?.Id,
                ScheduledIn = shift is not null ? workDate.Add(shift.StartTime) : null,
                ScheduledOut = shift is not null ? (shift.IsOvernight ? workDate.AddDays(1).Add(shift.EndTime) : workDate.Add(shift.EndTime)) : null,
                AttendanceStatus = "Present",
                IsWithinGeofence = withinGeofence
            };
            dbContext.HrisDailyAttendances.Add(daily);
        }

        if (logType == "ClockIn")
        {
            daily.ActualIn ??= nowWib;
            daily.IsWithinGeofence = daily.IsWithinGeofence && withinGeofence;
        }
        else
        {
            daily.ActualOut = nowWib;
        }

        if (!string.IsNullOrWhiteSpace(cmd.Notes)) daily.Notes = cmd.Notes.Trim();
        RecalculateDailyMetrics(daily, shift);

        await dbContext.SaveChangesAsync(ct);

        var reloaded = await dbContext.HrisDailyAttendances.AsNoTracking()
            .Include(a => a.Employee).Include(a => a.Company).Include(a => a.Shift)
            .FirstAsync(a => a.Id == daily.Id, ct);
        return MapDailyAttendance(reloaded);
    }

    public async Task<PagedResponse<DailyAttendanceDto>> HandleAsync(GetDailyAttendanceQuery query, CancellationToken ct = default)
    {
        var page = query.Page < 1 ? 1 : query.Page;
        var pageSize = Math.Clamp(query.PageSize, 1, 100);

        var q = dbContext.HrisDailyAttendances.AsNoTracking()
            .Include(a => a.Employee).Include(a => a.Company).Include(a => a.Shift)
            .AsQueryable();

        if (query.CompanyId.HasValue) q = q.Where(a => a.CompanyId == query.CompanyId.Value);
        if (query.EmployeeId.HasValue) q = q.Where(a => a.EmployeeId == query.EmployeeId.Value);
        if (query.DateFrom.HasValue) q = q.Where(a => a.WorkDate >= query.DateFrom.Value.Date);
        if (query.DateTo.HasValue) q = q.Where(a => a.WorkDate <= query.DateTo.Value.Date);
        if (!string.IsNullOrWhiteSpace(query.Status)) q = q.Where(a => a.AttendanceStatus == query.Status);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLowerInvariant();
            q = q.Where(a => a.Employee.FullName.ToLower().Contains(term) || a.Employee.EmployeeNo.ToLower().Contains(term));
        }

        var total = await q.CountAsync(ct);
        var list = await q.OrderByDescending(a => a.WorkDate).ThenBy(a => a.Employee.EmployeeNo)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);

        return new PagedResponse<DailyAttendanceDto>
        {
            Items = list.Select(MapDailyAttendance).ToList(),
            Page = page, PageSize = pageSize, TotalCount = total
        };
    }

    // =========================================================================
    // 3. ATTENDANCE CORRECTIONS (HR_ATTENDANCE_CORRECTION)
    // =========================================================================
    public async Task<AttendanceCorrectionListResultDto> HandleAsync(GetAttendanceCorrectionsQuery query, CancellationToken ct = default)
    {
        var page = query.Page < 1 ? 1 : query.Page;
        var pageSize = Math.Clamp(query.PageSize, 1, 100);
        var menu = await dbContext.Menus.AsNoTracking().Include(m => m.ApprovalSteps).FirstOrDefaultAsync(m => m.Code == CorrectionMenuCode, ct);

        var baseQ = dbContext.HrisAttendanceCorrections.AsNoTracking().AsQueryable();
        if (query.CompanyId.HasValue) baseQ = baseQ.Where(x => x.CompanyId == query.CompanyId.Value);
        var counts = await BuildCountsAsync(baseQ.Select(x => x.ApprovalStatus), ct);

        var q = dbContext.HrisAttendanceCorrections.AsNoTracking().Include(x => x.Employee).Include(x => x.Company).AsQueryable();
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

        return new AttendanceCorrectionListResultDto(
            new PagedResponse<AttendanceCorrectionItemDto>
            {
                Items = list.Select(x => MapCorrection(x, x.ApprovalInstanceId.HasValue && canActMap.GetValueOrDefault(x.ApprovalInstanceId.Value))).ToList(),
                Page = page, PageSize = pageSize, TotalCount = total
            },
            counts, menu?.RequiresApproval ?? false, menu?.ApprovalSteps.Count ?? 0);
    }

    public async Task<AttendanceCorrectionItemDto> HandleAsync(CreateAttendanceCorrectionCommand cmd, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(cmd.Reason)) throw new ValidationException("Correction reason is required.");
        if (!cmd.RequestedIn.HasValue && !cmd.RequestedOut.HasValue) throw new ValidationException("Specify RequestedIn and/or RequestedOut.");

        var emp = await dbContext.HrisEmployees.Include(e => e.Company).FirstOrDefaultAsync(e => e.Id == cmd.EmployeeId, ct)
            ?? throw new NotFoundException("Employee not found.");
        var count = await dbContext.HrisAttendanceCorrections.IgnoreQueryFilters().CountAsync(ct);

        var entity = new HrisAttendanceCorrection
        {
            Id = Guid.NewGuid(),
            DocumentNumber = $"COR-{DateTime.UtcNow:yyyyMM}-{(count + 1):D4}",
            EmployeeId = emp.Id, CompanyId = emp.CompanyId,
            WorkDate = cmd.WorkDate.Date, RequestedIn = cmd.RequestedIn, RequestedOut = cmd.RequestedOut,
            Reason = cmd.Reason.Trim(), ApprovalStatus = ApprovalStatus.Draft
        };
        dbContext.HrisAttendanceCorrections.Add(entity);

        if (cmd.SubmitImmediately)
        {
            var summary = $"{emp.FullName} ({emp.EmployeeNo}) • Date: {entity.WorkDate:yyyy-MM-dd}";
            await workflowService.SubmitAsync(entity, CorrectionMenuCode, $"Attendance Correction: {emp.FullName}", summary, entity.Reason, ct);
            if (entity.ApprovalStatus == ApprovalStatus.Approved)
                await ApplyCorrectionToAttendanceAsync(dbContext, entity, ct);
        }

        await dbContext.SaveChangesAsync(ct);
        return await ReloadCorrectionAsync(entity.Id, ct);
    }

    public async Task<bool> HandleAsync(DeleteAttendanceCorrectionCommand cmd, CancellationToken ct = default)
    {
        var entity = await dbContext.HrisAttendanceCorrections.FirstOrDefaultAsync(x => x.Id == cmd.Id, ct) ?? throw new NotFoundException("Correction not found.");
        if (!entity.IsEditable) throw new ConflictException("Only Draft corrections can be deleted.");
        dbContext.HrisAttendanceCorrections.Remove(entity);
        await dbContext.SaveChangesAsync(ct);
        return true;
    }

    public async Task<AttendanceCorrectionItemDto> HandleAsync(SubmitAttendanceCorrectionCommand cmd, CancellationToken ct = default)
    {
        var entity = await dbContext.HrisAttendanceCorrections.Include(x => x.Employee).FirstOrDefaultAsync(x => x.Id == cmd.Id, ct)
            ?? throw new NotFoundException("Correction not found.");
        var summary = $"{entity.Employee.FullName} ({entity.Employee.EmployeeNo}) • Date: {entity.WorkDate:yyyy-MM-dd}";
        await workflowService.SubmitAsync(entity, CorrectionMenuCode, $"Attendance Correction: {entity.Employee.FullName}", summary, cmd.Notes ?? entity.Reason, ct);
        if (entity.ApprovalStatus == ApprovalStatus.Approved)
            await ApplyCorrectionToAttendanceAsync(dbContext, entity, ct);
        await dbContext.SaveChangesAsync(ct);
        return await ReloadCorrectionAsync(entity.Id, ct);
    }

    public async Task<AttendanceCorrectionItemDto> HandleAsync(ApproveAttendanceCorrectionCommand cmd, CancellationToken ct = default)
    {
        var entity = await dbContext.HrisAttendanceCorrections.FirstOrDefaultAsync(x => x.Id == cmd.Id, ct) ?? throw new NotFoundException("Correction not found.");
        var inst = await LoadInstanceForEntityAsync(entity.ApprovalInstanceId, ct);
        await workflowService.ApproveAsync(inst, entity, cmd.Comments, ct);
        if (entity.ApprovalStatus == ApprovalStatus.Approved)
            await ApplyCorrectionToAttendanceAsync(dbContext, entity, ct);
        await dbContext.SaveChangesAsync(ct);
        return await ReloadCorrectionAsync(entity.Id, ct);
    }

    public async Task<AttendanceCorrectionItemDto> HandleAsync(RejectAttendanceCorrectionCommand cmd, CancellationToken ct = default)
    {
        var entity = await dbContext.HrisAttendanceCorrections.FirstOrDefaultAsync(x => x.Id == cmd.Id, ct) ?? throw new NotFoundException("Correction not found.");
        var inst = await LoadInstanceForEntityAsync(entity.ApprovalInstanceId, ct);
        await workflowService.RejectAsync(inst, entity, cmd.Comments, ct);
        await dbContext.SaveChangesAsync(ct);
        return await ReloadCorrectionAsync(entity.Id, ct);
    }

    public async Task<AttendanceCorrectionItemDto> HandleAsync(VoidAttendanceCorrectionCommand cmd, CancellationToken ct = default)
    {
        var entity = await dbContext.HrisAttendanceCorrections.FirstOrDefaultAsync(x => x.Id == cmd.Id, ct) ?? throw new NotFoundException("Correction not found.");
        await workflowService.VoidAsync(entity, cmd.Reason, ct);
        await dbContext.SaveChangesAsync(ct);
        return await ReloadCorrectionAsync(entity.Id, ct);
    }

    // =========================================================================
    // 4. APPROVABLE OVERTIME REQUESTS (HR_OVERTIME)
    // =========================================================================
    public async Task<OvertimeListResultDto> HandleAsync(GetOvertimeRequestsQuery query, CancellationToken ct = default)
    {
        var page = query.Page < 1 ? 1 : query.Page;
        var pageSize = Math.Clamp(query.PageSize, 1, 100);
        var menu = await dbContext.Menus.AsNoTracking().Include(m => m.ApprovalSteps).FirstOrDefaultAsync(m => m.Code == OvertimeMenuCode, ct);

        var baseQ = dbContext.HrisOvertimeRequests.AsNoTracking().AsQueryable();
        if (query.CompanyId.HasValue) baseQ = baseQ.Where(x => x.CompanyId == query.CompanyId.Value);
        var counts = await BuildCountsAsync(baseQ.Select(x => x.ApprovalStatus), ct);

        var q = dbContext.HrisOvertimeRequests.AsNoTracking().Include(x => x.Employee).Include(x => x.Company).AsQueryable();
        if (query.CompanyId.HasValue) q = q.Where(x => x.CompanyId == query.CompanyId.Value);
        if (query.Status.HasValue) q = q.Where(x => x.ApprovalStatus == query.Status.Value);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLowerInvariant();
            q = q.Where(x => x.DocumentNumber.ToLower().Contains(term) || x.Employee.FullName.ToLower().Contains(term) || x.Reason.ToLower().Contains(term));
        }

        var total = await q.CountAsync(ct);
        var list = await q.OrderByDescending(x => x.CreatedAt).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        var canActMap = await BuildCanActMapAsync(list.Where(x => x.ApprovalStatus == ApprovalStatus.Pending).Select(x => x.ApprovalInstanceId), ct);

        return new OvertimeListResultDto(
            new PagedResponse<OvertimeRequestItemDto>
            {
                Items = list.Select(x => MapOvertime(x, x.ApprovalInstanceId.HasValue && canActMap.GetValueOrDefault(x.ApprovalInstanceId.Value))).ToList(),
                Page = page, PageSize = pageSize, TotalCount = total
            },
            counts, menu?.RequiresApproval ?? false, menu?.ApprovalSteps.Count ?? 0);
    }

    public async Task<OvertimeRequestItemDto> HandleAsync(CreateOvertimeRequestCommand cmd, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(cmd.Reason)) throw new ValidationException("Overtime reason is required.");
        if (!TimeSpan.TryParse(cmd.StartTime, out var start) || !TimeSpan.TryParse(cmd.EndTime, out var end))
            throw new ValidationException("Invalid StartTime or EndTime format (use HH:mm).");

        var duration = end >= start ? (end - start).TotalHours : (TimeSpan.FromHours(24) - start + end).TotalHours;
        if (duration <= 0 || duration > 16) throw new ValidationException("Overtime duration must be between 0.5 and 16 hours.");

        var emp = await dbContext.HrisEmployees.Include(e => e.Company).FirstOrDefaultAsync(e => e.Id == cmd.EmployeeId, ct)
            ?? throw new NotFoundException("Employee not found.");
        var count = await dbContext.HrisOvertimeRequests.IgnoreQueryFilters().CountAsync(ct);

        var entity = new HrisOvertimeRequest
        {
            Id = Guid.NewGuid(),
            DocumentNumber = $"OT-{DateTime.UtcNow:yyyyMM}-{(count + 1):D4}",
            EmployeeId = emp.Id, CompanyId = emp.CompanyId,
            WorkDate = cmd.WorkDate.Date, StartTime = start, EndTime = end,
            DurationHours = Math.Round((decimal)duration, 2),
            OvertimeType = string.IsNullOrWhiteSpace(cmd.OvertimeType) ? "Workday" : cmd.OvertimeType.Trim(),
            Reason = cmd.Reason.Trim(), ApprovalStatus = ApprovalStatus.Draft
        };
        dbContext.HrisOvertimeRequests.Add(entity);

        if (cmd.SubmitImmediately)
        {
            var summary = $"{emp.FullName} • {entity.WorkDate:yyyy-MM-dd} ({entity.DurationHours:0.##}h {entity.OvertimeType})";
            await workflowService.SubmitAsync(entity, OvertimeMenuCode, $"Overtime: {emp.FullName}", summary, entity.Reason, ct);
            if (entity.ApprovalStatus == ApprovalStatus.Approved)
                await ApplyOvertimeToAttendanceAsync(dbContext, entity, ct);
        }

        await dbContext.SaveChangesAsync(ct);
        return await ReloadOvertimeAsync(entity.Id, ct);
    }

    public async Task<bool> HandleAsync(DeleteOvertimeRequestCommand cmd, CancellationToken ct = default)
    {
        var entity = await dbContext.HrisOvertimeRequests.FirstOrDefaultAsync(x => x.Id == cmd.Id, ct) ?? throw new NotFoundException("Overtime request not found.");
        if (!entity.IsEditable) throw new ConflictException("Only Draft overtime requests can be deleted.");
        dbContext.HrisOvertimeRequests.Remove(entity);
        await dbContext.SaveChangesAsync(ct);
        return true;
    }

    public async Task<OvertimeRequestItemDto> HandleAsync(SubmitOvertimeRequestCommand cmd, CancellationToken ct = default)
    {
        var entity = await dbContext.HrisOvertimeRequests.Include(x => x.Employee).FirstOrDefaultAsync(x => x.Id == cmd.Id, ct)
            ?? throw new NotFoundException("Overtime request not found.");
        var summary = $"{entity.Employee.FullName} • {entity.WorkDate:yyyy-MM-dd} ({entity.DurationHours:0.##}h {entity.OvertimeType})";
        await workflowService.SubmitAsync(entity, OvertimeMenuCode, $"Overtime: {entity.Employee.FullName}", summary, cmd.Notes ?? entity.Reason, ct);
        if (entity.ApprovalStatus == ApprovalStatus.Approved)
            await ApplyOvertimeToAttendanceAsync(dbContext, entity, ct);
        await dbContext.SaveChangesAsync(ct);
        return await ReloadOvertimeAsync(entity.Id, ct);
    }

    public async Task<OvertimeRequestItemDto> HandleAsync(ApproveOvertimeRequestCommand cmd, CancellationToken ct = default)
    {
        var entity = await dbContext.HrisOvertimeRequests.FirstOrDefaultAsync(x => x.Id == cmd.Id, ct) ?? throw new NotFoundException("Overtime request not found.");
        var inst = await LoadInstanceForEntityAsync(entity.ApprovalInstanceId, ct);
        await workflowService.ApproveAsync(inst, entity, cmd.Comments, ct);
        if (entity.ApprovalStatus == ApprovalStatus.Approved)
            await ApplyOvertimeToAttendanceAsync(dbContext, entity, ct);
        await dbContext.SaveChangesAsync(ct);
        return await ReloadOvertimeAsync(entity.Id, ct);
    }

    public async Task<OvertimeRequestItemDto> HandleAsync(RejectOvertimeRequestCommand cmd, CancellationToken ct = default)
    {
        var entity = await dbContext.HrisOvertimeRequests.FirstOrDefaultAsync(x => x.Id == cmd.Id, ct) ?? throw new NotFoundException("Overtime request not found.");
        var inst = await LoadInstanceForEntityAsync(entity.ApprovalInstanceId, ct);
        await workflowService.RejectAsync(inst, entity, cmd.Comments, ct);
        await dbContext.SaveChangesAsync(ct);
        return await ReloadOvertimeAsync(entity.Id, ct);
    }

    public async Task<OvertimeRequestItemDto> HandleAsync(VoidOvertimeRequestCommand cmd, CancellationToken ct = default)
    {
        var entity = await dbContext.HrisOvertimeRequests.FirstOrDefaultAsync(x => x.Id == cmd.Id, ct) ?? throw new NotFoundException("Overtime request not found.");
        await workflowService.VoidAsync(entity, cmd.Reason, ct);
        await RevertOvertimeFromAttendanceAsync(dbContext, entity, ct);
        await dbContext.SaveChangesAsync(ct);
        return await ReloadOvertimeAsync(entity.Id, ct);
    }

    // =========================================================================
    // 5. LEAVE BALANCES, LEDGER & APPROVABLE LEAVE REQUESTS (HR_LEAVE_REQUESTS)
    // =========================================================================
    public async Task<IReadOnlyList<LeaveBalanceDto>> HandleAsync(GetLeaveBalancesQuery query, CancellationToken ct = default)
    {
        var year = query.Year ?? DateTime.UtcNow.Year;
        var q = dbContext.HrisLeaveBalances.AsNoTracking()
            .Include(b => b.Employee).Include(b => b.LeaveType)
            .Where(b => b.PeriodYear == year);

        if (query.EmployeeId.HasValue) q = q.Where(b => b.EmployeeId == query.EmployeeId.Value);
        if (query.CompanyId.HasValue) q = q.Where(b => b.Employee.CompanyId == query.CompanyId.Value);

        var list = await q.OrderBy(b => b.Employee.EmployeeNo).ThenBy(b => b.LeaveType.Code).ToListAsync(ct);
        return list.Select(b => new LeaveBalanceDto(
            b.Id, b.EmployeeId, b.Employee.EmployeeNo, b.Employee.FullName,
            b.LeaveTypeId, b.LeaveType.Code, b.LeaveType.Name, b.PeriodYear,
            b.Entitlement, b.CarryForward, b.Taken, b.PendingReserved, b.AvailableBalance)).ToList();
    }

    public async Task<IReadOnlyList<LeaveLedgerItemDto>> HandleAsync(GetLeaveLedgerQuery query, CancellationToken ct = default)
    {
        return await dbContext.HrisLeaveLedgers.AsNoTracking()
            .Where(l => l.LeaveBalanceId == query.LeaveBalanceId)
            .OrderByDescending(l => l.CreatedAt)
            .Select(l => new LeaveLedgerItemDto(l.Id, l.EntryType, l.DaysDelta, l.BalanceAfter, l.Notes, l.ActorName, l.CreatedAt))
            .ToListAsync(ct);
    }

    public async Task<LeaveRequestListResultDto> HandleAsync(GetLeaveRequestsQuery query, CancellationToken ct = default)
    {
        var page = query.Page < 1 ? 1 : query.Page;
        var pageSize = Math.Clamp(query.PageSize, 1, 100);
        var menu = await dbContext.Menus.AsNoTracking().Include(m => m.ApprovalSteps).FirstOrDefaultAsync(m => m.Code == LeaveMenuCode, ct);

        var baseQ = dbContext.HrisLeaveRequests.AsNoTracking().AsQueryable();
        if (query.CompanyId.HasValue) baseQ = baseQ.Where(x => x.CompanyId == query.CompanyId.Value);
        if (query.EmployeeId.HasValue) baseQ = baseQ.Where(x => x.EmployeeId == query.EmployeeId.Value);
        var counts = await BuildCountsAsync(baseQ.Select(x => x.ApprovalStatus), ct);

        var q = dbContext.HrisLeaveRequests.AsNoTracking()
            .Include(x => x.Employee).Include(x => x.Company).Include(x => x.LeaveType).AsQueryable();
        if (query.CompanyId.HasValue) q = q.Where(x => x.CompanyId == query.CompanyId.Value);
        if (query.EmployeeId.HasValue) q = q.Where(x => x.EmployeeId == query.EmployeeId.Value);
        if (query.Status.HasValue) q = q.Where(x => x.ApprovalStatus == query.Status.Value);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLowerInvariant();
            q = q.Where(x => x.DocumentNumber.ToLower().Contains(term) || x.Employee.FullName.ToLower().Contains(term) || x.LeaveType.Name.ToLower().Contains(term));
        }

        var total = await q.CountAsync(ct);
        var list = await q.OrderByDescending(x => x.CreatedAt).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        var canActMap = await BuildCanActMapAsync(list.Where(x => x.ApprovalStatus == ApprovalStatus.Pending).Select(x => x.ApprovalInstanceId), ct);

        return new LeaveRequestListResultDto(
            new PagedResponse<LeaveRequestItemDto>
            {
                Items = list.Select(x => MapLeaveRequest(x, x.ApprovalInstanceId.HasValue && canActMap.GetValueOrDefault(x.ApprovalInstanceId.Value))).ToList(),
                Page = page, PageSize = pageSize, TotalCount = total
            },
            counts, menu?.RequiresApproval ?? false, menu?.ApprovalSteps.Count ?? 0);
    }

    public async Task<LeaveRequestItemDto> HandleAsync(CreateLeaveRequestCommand cmd, CancellationToken ct = default)
    {
        if (cmd.EndDate.Date < cmd.StartDate.Date) throw new ValidationException("EndDate cannot be earlier than StartDate.");
        if (string.IsNullOrWhiteSpace(cmd.Reason)) throw new ValidationException("Leave reason is required.");

        var emp = await dbContext.HrisEmployees.Include(e => e.Company).FirstOrDefaultAsync(e => e.Id == cmd.EmployeeId, ct)
            ?? throw new NotFoundException("Employee not found.");
        var leaveType = await dbContext.HrisLeaveTypes.FirstOrDefaultAsync(t => t.Id == cmd.LeaveTypeId, ct)
            ?? throw new NotFoundException("Leave type not found.");

        var portion = string.IsNullOrWhiteSpace(cmd.DayPortion) ? "FullDay" : cmd.DayPortion.Trim();
        var totalDays = await CalculateLeaveDaysAsync(cmd.StartDate.Date, cmd.EndDate.Date, portion, ct);
        if (totalDays <= 0) throw new ValidationException("Selected date range contains 0 working days (weekends/holidays only).");

        var count = await dbContext.HrisLeaveRequests.IgnoreQueryFilters().CountAsync(ct);
        var entity = new HrisLeaveRequest
        {
            Id = Guid.NewGuid(),
            DocumentNumber = $"LV-{DateTime.UtcNow:yyyyMM}-{(count + 1):D4}",
            EmployeeId = emp.Id, CompanyId = emp.CompanyId, LeaveTypeId = leaveType.Id,
            StartDate = cmd.StartDate.Date, EndDate = cmd.EndDate.Date,
            DayPortion = portion, TotalDays = totalDays,
            Reason = cmd.Reason.Trim(), AttachmentUrl = cmd.AttachmentUrl?.Trim(),
            ApprovalStatus = ApprovalStatus.Draft
        };
        dbContext.HrisLeaveRequests.Add(entity);

        if (cmd.SubmitImmediately)
        {
            var actorName = (await workflowService.GetCurrentActorAsync(ct)).DisplayName;
            await ReserveLeaveOnSubmitAsync(dbContext, entity, leaveType, actorName, ct);

            var summary = $"{emp.FullName} • {leaveType.Name} ({entity.StartDate:yyyy-MM-dd} to {entity.EndDate:yyyy-MM-dd}, {entity.TotalDays:0.#}d)";
            await workflowService.SubmitAsync(entity, LeaveMenuCode, $"Leave: {emp.FullName} ({leaveType.Code})", summary, entity.Reason, ct);

            if (entity.ApprovalStatus == ApprovalStatus.Approved)
                await CommitLeaveOnApproveAsync(dbContext, entity, actorName, ct);
        }

        await dbContext.SaveChangesAsync(ct);
        return await ReloadLeaveRequestAsync(entity.Id, ct);
    }

    public async Task<bool> HandleAsync(DeleteLeaveRequestCommand cmd, CancellationToken ct = default)
    {
        var entity = await dbContext.HrisLeaveRequests.FirstOrDefaultAsync(x => x.Id == cmd.Id, ct) ?? throw new NotFoundException("Leave request not found.");
        if (!entity.IsEditable) throw new ConflictException("Only Draft leave requests can be deleted.");
        dbContext.HrisLeaveRequests.Remove(entity);
        await dbContext.SaveChangesAsync(ct);
        return true;
    }

    public async Task<LeaveRequestItemDto> HandleAsync(SubmitLeaveRequestCommand cmd, CancellationToken ct = default)
    {
        var entity = await dbContext.HrisLeaveRequests.Include(x => x.Employee).Include(x => x.LeaveType)
            .FirstOrDefaultAsync(x => x.Id == cmd.Id, ct) ?? throw new NotFoundException("Leave request not found.");

        var actorName = (await workflowService.GetCurrentActorAsync(ct)).DisplayName;
        await ReserveLeaveOnSubmitAsync(dbContext, entity, entity.LeaveType, actorName, ct);

        var summary = $"{entity.Employee.FullName} • {entity.LeaveType.Name} ({entity.StartDate:yyyy-MM-dd} to {entity.EndDate:yyyy-MM-dd}, {entity.TotalDays:0.#}d)";
        await workflowService.SubmitAsync(entity, LeaveMenuCode, $"Leave: {entity.Employee.FullName} ({entity.LeaveType.Code})", summary, cmd.Notes ?? entity.Reason, ct);

        if (entity.ApprovalStatus == ApprovalStatus.Approved)
            await CommitLeaveOnApproveAsync(dbContext, entity, actorName, ct);

        await dbContext.SaveChangesAsync(ct);
        return await ReloadLeaveRequestAsync(entity.Id, ct);
    }

    public async Task<LeaveRequestItemDto> HandleAsync(ApproveLeaveRequestCommand cmd, CancellationToken ct = default)
    {
        var entity = await dbContext.HrisLeaveRequests.Include(x => x.LeaveType).FirstOrDefaultAsync(x => x.Id == cmd.Id, ct)
            ?? throw new NotFoundException("Leave request not found.");
        var inst = await LoadInstanceForEntityAsync(entity.ApprovalInstanceId, ct);
        await workflowService.ApproveAsync(inst, entity, cmd.Comments, ct);

        if (entity.ApprovalStatus == ApprovalStatus.Approved)
        {
            var actorName = (await workflowService.GetCurrentActorAsync(ct)).DisplayName;
            await CommitLeaveOnApproveAsync(dbContext, entity, actorName, ct);
        }

        await dbContext.SaveChangesAsync(ct);
        return await ReloadLeaveRequestAsync(entity.Id, ct);
    }

    public async Task<LeaveRequestItemDto> HandleAsync(RejectLeaveRequestCommand cmd, CancellationToken ct = default)
    {
        var entity = await dbContext.HrisLeaveRequests.Include(x => x.LeaveType).FirstOrDefaultAsync(x => x.Id == cmd.Id, ct)
            ?? throw new NotFoundException("Leave request not found.");
        var inst = await LoadInstanceForEntityAsync(entity.ApprovalInstanceId, ct);
        await workflowService.RejectAsync(inst, entity, cmd.Comments, ct);

        var actorName = (await workflowService.GetCurrentActorAsync(ct)).DisplayName;
        await ReleaseLeaveOnRejectAsync(dbContext, entity, actorName, ct);

        await dbContext.SaveChangesAsync(ct);
        return await ReloadLeaveRequestAsync(entity.Id, ct);
    }

    public async Task<LeaveRequestItemDto> HandleAsync(VoidLeaveRequestCommand cmd, CancellationToken ct = default)
    {
        var entity = await dbContext.HrisLeaveRequests.Include(x => x.LeaveType).FirstOrDefaultAsync(x => x.Id == cmd.Id, ct)
            ?? throw new NotFoundException("Leave request not found.");
        await workflowService.VoidAsync(entity, cmd.Reason, ct);

        var actorName = (await workflowService.GetCurrentActorAsync(ct)).DisplayName;
        await RefundLeaveOnVoidAsync(dbContext, entity, actorName, cmd.Reason, ct);

        await dbContext.SaveChangesAsync(ct);
        return await ReloadLeaveRequestAsync(entity.Id, ct);
    }

    // =========================================================================
    // STATIC SYNC CALLBACKS (ALSO CALLED BY CENTRAL APPROVAL INBOX)
    // =========================================================================
    public static async Task ApplyCorrectionToAttendanceAsync(AppDbContext db, HrisAttendanceCorrection corr, CancellationToken ct = default)
    {
        if (corr.IsAppliedToAttendance) return;

        var daily = await db.HrisDailyAttendances.Include(d => d.Shift)
            .FirstOrDefaultAsync(d => d.EmployeeId == corr.EmployeeId && d.WorkDate == corr.WorkDate.Date, ct);

        var shift = daily?.Shift ?? await db.HrisShifts.FirstOrDefaultAsync(s => s.CompanyId == corr.CompanyId && s.IsActive, ct);

        if (daily is null)
        {
            daily = new HrisDailyAttendance
            {
                Id = Guid.NewGuid(),
                EmployeeId = corr.EmployeeId,
                CompanyId = corr.CompanyId,
                WorkDate = corr.WorkDate.Date,
                ShiftId = shift?.Id,
                ScheduledIn = shift is not null ? corr.WorkDate.Date.Add(shift.StartTime) : null,
                ScheduledOut = shift is not null ? corr.WorkDate.Date.Add(shift.EndTime) : null,
                AttendanceStatus = "Present",
                IsWithinGeofence = true
            };
            db.HrisDailyAttendances.Add(daily);
        }

        if (corr.RequestedIn.HasValue) daily.ActualIn = corr.RequestedIn.Value;
        if (corr.RequestedOut.HasValue) daily.ActualOut = corr.RequestedOut.Value;
        daily.Notes = $"Corrected via {corr.DocumentNumber}: {corr.Reason}";
        RecalculateDailyMetrics(daily, shift);

        corr.IsAppliedToAttendance = true;
    }

    public static async Task ApplyOvertimeToAttendanceAsync(AppDbContext db, HrisOvertimeRequest ot, CancellationToken ct = default)
    {
        if (ot.IsAppliedToAttendance) return;
        var otMinutes = (int)Math.Round(ot.DurationHours * 60m);

        var daily = await db.HrisDailyAttendances
            .FirstOrDefaultAsync(d => d.EmployeeId == ot.EmployeeId && d.WorkDate == ot.WorkDate.Date, ct);

        if (daily is null)
        {
            daily = new HrisDailyAttendance
            {
                Id = Guid.NewGuid(),
                EmployeeId = ot.EmployeeId,
                CompanyId = ot.CompanyId,
                WorkDate = ot.WorkDate.Date,
                OvertimeMinutes = otMinutes,
                AttendanceStatus = ot.OvertimeType == "Workday" ? "Present" : ot.OvertimeType,
                Notes = $"Overtime {ot.DocumentNumber}"
            };
            db.HrisDailyAttendances.Add(daily);
        }
        else
        {
            daily.OvertimeMinutes += otMinutes;
        }

        ot.IsAppliedToAttendance = true;
    }

    public static async Task RevertOvertimeFromAttendanceAsync(AppDbContext db, HrisOvertimeRequest ot, CancellationToken ct = default)
    {
        if (!ot.IsAppliedToAttendance) return;
        var otMinutes = (int)Math.Round(ot.DurationHours * 60m);

        var daily = await db.HrisDailyAttendances
            .FirstOrDefaultAsync(d => d.EmployeeId == ot.EmployeeId && d.WorkDate == ot.WorkDate.Date, ct);
        if (daily is not null)
        {
            daily.OvertimeMinutes = Math.Max(0, daily.OvertimeMinutes - otMinutes);
        }

        ot.IsAppliedToAttendance = false;
    }

    public static async Task ReserveLeaveOnSubmitAsync(AppDbContext db, HrisLeaveRequest req, HrisLeaveType leaveType, string actorName, CancellationToken ct = default)
    {
        if (!leaveType.DeductsBalance || req.IsBalanceReserved) return;

        var balance = await db.HrisLeaveBalances
            .FirstOrDefaultAsync(b => b.EmployeeId == req.EmployeeId && b.LeaveTypeId == req.LeaveTypeId && b.PeriodYear == req.StartDate.Year, ct)
            ?? throw new ConflictException($"No leave balance found for {leaveType.Name} in year {req.StartDate.Year}.");

        if (balance.AvailableBalance < req.TotalDays)
            throw new ConflictException($"Insufficient {leaveType.Name} balance. Available: {balance.AvailableBalance:0.#} day(s), Requested: {req.TotalDays:0.#} day(s).");

        balance.PendingReserved += req.TotalDays;
        req.IsBalanceReserved = true;

        db.HrisLeaveLedgers.Add(new HrisLeaveLedger
        {
            Id = Guid.NewGuid(),
            LeaveBalanceId = balance.Id,
            LeaveRequestId = req.Id,
            EntryType = "RESERVE_ON_SUBMIT",
            DaysDelta = -req.TotalDays,
            BalanceAfter = balance.AvailableBalance,
            Notes = $"Reserved for {req.DocumentNumber} ({req.StartDate:yyyy-MM-dd} to {req.EndDate:yyyy-MM-dd})",
            ActorName = actorName
        });
    }

    public static async Task CommitLeaveOnApproveAsync(AppDbContext db, HrisLeaveRequest req, string actorName, CancellationToken ct = default)
    {
        var leaveType = req.LeaveType ?? await db.HrisLeaveTypes.FirstAsync(t => t.Id == req.LeaveTypeId, ct);

        if (leaveType.DeductsBalance && !req.IsBalanceCommitted)
        {
            var balance = await db.HrisLeaveBalances
                .FirstOrDefaultAsync(b => b.EmployeeId == req.EmployeeId && b.LeaveTypeId == req.LeaveTypeId && b.PeriodYear == req.StartDate.Year, ct);

            if (balance is not null)
            {
                if (req.IsBalanceReserved)
                {
                    balance.PendingReserved = Math.Max(0m, balance.PendingReserved - req.TotalDays);
                    req.IsBalanceReserved = false;
                }
                balance.Taken += req.TotalDays;
                req.IsBalanceCommitted = true;

                db.HrisLeaveLedgers.Add(new HrisLeaveLedger
                {
                    Id = Guid.NewGuid(),
                    LeaveBalanceId = balance.Id,
                    LeaveRequestId = req.Id,
                    EntryType = "COMMIT_ON_APPROVE",
                    DaysDelta = 0m,
                    BalanceAfter = balance.AvailableBalance,
                    Notes = $"Approved {req.DocumentNumber} — moved {req.TotalDays:0.#}d from Reserved to Taken",
                    ActorName = actorName
                });
            }
        }

        // Mark daily attendance records as Leave for each weekday in range
        for (var day = req.StartDate.Date; day <= req.EndDate.Date; day = day.AddDays(1))
        {
            if (day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) continue;

            var daily = await db.HrisDailyAttendances
                .FirstOrDefaultAsync(d => d.EmployeeId == req.EmployeeId && d.WorkDate == day, ct);

            if (daily is null)
            {
                db.HrisDailyAttendances.Add(new HrisDailyAttendance
                {
                    Id = Guid.NewGuid(),
                    EmployeeId = req.EmployeeId,
                    CompanyId = req.CompanyId,
                    WorkDate = day,
                    AttendanceStatus = "Leave",
                    Notes = $"{leaveType.Name} ({req.DocumentNumber})"
                });
            }
            else
            {
                daily.AttendanceStatus = "Leave";
                daily.Notes = $"{leaveType.Name} ({req.DocumentNumber})";
            }
        }
    }

    public static async Task ReleaseLeaveOnRejectAsync(AppDbContext db, HrisLeaveRequest req, string actorName, CancellationToken ct = default)
    {
        if (!req.IsBalanceReserved) return;

        var balance = await db.HrisLeaveBalances
            .FirstOrDefaultAsync(b => b.EmployeeId == req.EmployeeId && b.LeaveTypeId == req.LeaveTypeId && b.PeriodYear == req.StartDate.Year, ct);

        if (balance is not null)
        {
            balance.PendingReserved = Math.Max(0m, balance.PendingReserved - req.TotalDays);
            req.IsBalanceReserved = false;

            db.HrisLeaveLedgers.Add(new HrisLeaveLedger
            {
                Id = Guid.NewGuid(),
                LeaveBalanceId = balance.Id,
                LeaveRequestId = req.Id,
                EntryType = "RELEASE_ON_REJECT",
                DaysDelta = req.TotalDays,
                BalanceAfter = balance.AvailableBalance,
                Notes = $"Released reserved quota after {req.DocumentNumber} was Rejected (Final)",
                ActorName = actorName
            });
        }
    }

    public static async Task RefundLeaveOnVoidAsync(AppDbContext db, HrisLeaveRequest req, string actorName, string reason, CancellationToken ct = default)
    {
        if (req.IsBalanceCommitted)
        {
            var balance = await db.HrisLeaveBalances
                .FirstOrDefaultAsync(b => b.EmployeeId == req.EmployeeId && b.LeaveTypeId == req.LeaveTypeId && b.PeriodYear == req.StartDate.Year, ct);

            if (balance is not null)
            {
                balance.Taken = Math.Max(0m, balance.Taken - req.TotalDays);
                req.IsBalanceCommitted = false;

                db.HrisLeaveLedgers.Add(new HrisLeaveLedger
                {
                    Id = Guid.NewGuid(),
                    LeaveBalanceId = balance.Id,
                    LeaveRequestId = req.Id,
                    EntryType = "REFUND_ON_VOID",
                    DaysDelta = req.TotalDays,
                    BalanceAfter = balance.AvailableBalance,
                    Notes = $"Refunded {req.TotalDays:0.#}d after {req.DocumentNumber} was Voided: {reason}",
                    ActorName = actorName
                });
            }
        }

        // Remove/clear Leave tag on DailyAttendance
        var leaveDays = await db.HrisDailyAttendances
            .Where(d => d.EmployeeId == req.EmployeeId && d.WorkDate >= req.StartDate.Date && d.WorkDate <= req.EndDate.Date && d.AttendanceStatus == "Leave")
            .ToListAsync(ct);

        foreach (var d in leaveDays)
        {
            d.AttendanceStatus = d.ActualIn.HasValue ? "Present" : "Absent";
            d.Notes = $"Leave {req.DocumentNumber} voided";
        }
    }

    // =========================================================================
    // INTERNAL HELPERS
    // =========================================================================
    private async Task<HrisEmployee?> ResolveTargetEmployeeAsync(Guid? employeeId, CancellationToken ct)
    {
        var q = dbContext.HrisEmployees
            .Include(e => e.Company)
            .Include(e => e.Employments.Where(emp => emp.IsPrimary)).ThenInclude(emp => emp.WorkLocation)
            .AsQueryable();

        if (employeeId.HasValue)
            return await q.FirstOrDefaultAsync(e => e.Id == employeeId.Value, ct);

        if (currentUser.UserId.HasValue)
            return await q.FirstOrDefaultAsync(e => e.UserId == currentUser.UserId.Value, ct);

        return null;
    }

    private async Task<HrisShift?> ResolveShiftForEmployeeDateAsync(Guid employeeId, Guid companyId, DateTime date, CancellationToken ct)
    {
        var schedule = await dbContext.HrisEmployeeSchedules.AsNoTracking()
            .Include(s => s.Shift)
            .FirstOrDefaultAsync(s => s.EmployeeId == employeeId && s.WorkDate == date, ct);
        if (schedule?.Shift is not null) return schedule.Shift;

        return await dbContext.HrisShifts.AsNoTracking()
            .Where(s => s.CompanyId == companyId && s.IsActive)
            .OrderBy(s => s.Code)
            .FirstOrDefaultAsync(ct);
    }

    private static void RecalculateDailyMetrics(HrisDailyAttendance daily, HrisShift? shift)
    {
        if (daily.ActualIn.HasValue && daily.ScheduledIn.HasValue)
        {
            var grace = shift?.GraceLateMinutes ?? 0;
            var diff = (int)Math.Floor((daily.ActualIn.Value - daily.ScheduledIn.Value).TotalMinutes);
            daily.LateMinutes = diff > grace ? diff : 0;
            daily.AttendanceStatus = daily.LateMinutes > 0 ? "Late" : "Present";
        }

        if (daily.ActualOut.HasValue && daily.ScheduledOut.HasValue)
        {
            var early = (int)Math.Floor((daily.ScheduledOut.Value - daily.ActualOut.Value).TotalMinutes);
            daily.EarlyOutMinutes = early > 0 ? early : 0;
        }

        if (daily.ActualIn.HasValue && daily.ActualOut.HasValue && daily.ActualOut.Value > daily.ActualIn.Value)
        {
            var rawMins = (int)Math.Floor((daily.ActualOut.Value - daily.ActualIn.Value).TotalMinutes);
            var breakMins = rawMins > 300 ? (shift?.BreakMinutes ?? 60) : 0;
            daily.WorkMinutes = Math.Max(0, rawMins - breakMins);
        }
    }

    private async Task<decimal> CalculateLeaveDaysAsync(DateTime start, DateTime end, string dayPortion, CancellationToken ct)
    {
        var holidays = (await dbContext.HrisHolidays.AsNoTracking()
            .Where(h => h.HolidayDate >= start && h.HolidayDate <= end)
            .Select(h => h.HolidayDate)
            .ToListAsync(ct)).ToHashSet();

        int workingDays = 0;
        for (var d = start; d <= end; d = d.AddDays(1))
        {
            if (d.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) continue;
            if (holidays.Contains(d)) continue;
            workingDays++;
        }

        if (workingDays == 0) return 0m;
        if (workingDays == 1 && (dayPortion.Equals("FirstHalf", StringComparison.OrdinalIgnoreCase) || dayPortion.Equals("SecondHalf", StringComparison.OrdinalIgnoreCase)))
            return 0.5m;

        return workingDays;
    }

    private static double CalculateHaversineMeters(double lat1, double lon1, double lat2, double lon2)
    {
        const double R = 6371000d;
        var dLat = (lat2 - lat1) * Math.PI / 180d;
        var dLon = (lon2 - lon1) * Math.PI / 180d;
        var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                Math.Cos(lat1 * Math.PI / 180d) * Math.Cos(lat2 * Math.PI / 180d) *
                Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        return Math.Round(2 * R * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a)), 1);
    }

    private async Task<ApprovalInstance> LoadInstanceForEntityAsync(Guid? instanceId, CancellationToken ct)
    {
        if (!instanceId.HasValue) throw new ConflictException("No active approval workflow instance found.");
        return await dbContext.ApprovalInstances.Include(i => i.Steps)
            .FirstOrDefaultAsync(i => i.Id == instanceId.Value, ct)
            ?? throw new NotFoundException("Approval instance not found.");
    }

    private static async Task<WorkflowStatusCountsDto> BuildCountsAsync(IQueryable<ApprovalStatus> statuses, CancellationToken ct)
    {
        var grouped = await statuses.GroupBy(s => s).Select(g => new { Status = g.Key, Count = g.Count() }).ToListAsync(ct);
        return new WorkflowStatusCountsDto(
            grouped.FirstOrDefault(x => x.Status == ApprovalStatus.Draft)?.Count ?? 0,
            grouped.FirstOrDefault(x => x.Status == ApprovalStatus.Pending)?.Count ?? 0,
            grouped.FirstOrDefault(x => x.Status == ApprovalStatus.Approved)?.Count ?? 0,
            grouped.FirstOrDefault(x => x.Status == ApprovalStatus.Rejected)?.Count ?? 0,
            grouped.FirstOrDefault(x => x.Status == ApprovalStatus.Void)?.Count ?? 0);
    }

    private async Task<Dictionary<Guid, bool>> BuildCanActMapAsync(IEnumerable<Guid?> instanceIds, CancellationToken ct)
    {
        var ids = instanceIds.Where(id => id.HasValue).Select(id => id!.Value).Distinct().ToList();
        if (ids.Count == 0) return [];
        var actor = await workflowService.GetCurrentActorAsync(ct);
        var instances = await dbContext.ApprovalInstances.AsNoTracking().Include(i => i.Steps)
            .Where(i => ids.Contains(i.Id)).ToListAsync(ct);

        return instances.ToDictionary(
            i => i.Id,
            i => workflowService.CanActorActOnStep(actor, i.Steps.FirstOrDefault(s => s.StepOrder == i.CurrentStepOrder)));
    }

    private async Task<AttendanceCorrectionItemDto> ReloadCorrectionAsync(Guid id, CancellationToken ct)
    {
        var x = await dbContext.HrisAttendanceCorrections.AsNoTracking().Include(c => c.Employee).Include(c => c.Company).FirstAsync(c => c.Id == id, ct);
        var canAct = x.ApprovalStatus == ApprovalStatus.Pending && (await BuildCanActMapAsync([x.ApprovalInstanceId], ct)).GetValueOrDefault(x.ApprovalInstanceId ?? Guid.Empty);
        return MapCorrection(x, canAct);
    }

    private async Task<OvertimeRequestItemDto> ReloadOvertimeAsync(Guid id, CancellationToken ct)
    {
        var x = await dbContext.HrisOvertimeRequests.AsNoTracking().Include(o => o.Employee).Include(o => o.Company).FirstAsync(o => o.Id == id, ct);
        var canAct = x.ApprovalStatus == ApprovalStatus.Pending && (await BuildCanActMapAsync([x.ApprovalInstanceId], ct)).GetValueOrDefault(x.ApprovalInstanceId ?? Guid.Empty);
        return MapOvertime(x, canAct);
    }

    private async Task<LeaveRequestItemDto> ReloadLeaveRequestAsync(Guid id, CancellationToken ct)
    {
        var x = await dbContext.HrisLeaveRequests.AsNoTracking().Include(l => l.Employee).Include(l => l.Company).Include(l => l.LeaveType).FirstAsync(l => l.Id == id, ct);
        var canAct = x.ApprovalStatus == ApprovalStatus.Pending && (await BuildCanActMapAsync([x.ApprovalInstanceId], ct)).GetValueOrDefault(x.ApprovalInstanceId ?? Guid.Empty);
        return MapLeaveRequest(x, canAct);
    }

    private static DailyAttendanceDto MapDailyAttendance(HrisDailyAttendance a) => new(
        a.Id, a.EmployeeId, a.Employee.EmployeeNo, a.Employee.FullName, a.CompanyId, a.Company.Name,
        a.WorkDate, a.Shift?.Code, a.Shift?.Name, a.ScheduledIn, a.ScheduledOut, a.ActualIn, a.ActualOut,
        a.LateMinutes, a.EarlyOutMinutes, a.WorkMinutes, a.OvertimeMinutes, a.AttendanceStatus,
        a.IsWithinGeofence, a.IsLockedForPayroll, a.Notes);

    private static AttendanceCorrectionItemDto MapCorrection(HrisAttendanceCorrection x, bool canAct) => new(
        x.Id, x.DocumentNumber, x.EmployeeId, x.Employee.EmployeeNo, x.Employee.FullName, x.Company.Name,
        x.WorkDate, x.RequestedIn, x.RequestedOut, x.Reason, x.IsAppliedToAttendance,
        x.ApprovalStatus, x.CurrentStepOrder, x.TotalSteps, x.ApprovalInstanceId, x.StatusRemarks, canAct);

    private static OvertimeRequestItemDto MapOvertime(HrisOvertimeRequest x, bool canAct) => new(
        x.Id, x.DocumentNumber, x.EmployeeId, x.Employee.EmployeeNo, x.Employee.FullName, x.Company.Name,
        x.WorkDate, x.StartTime.ToString(@"hh\:mm"), x.EndTime.ToString(@"hh\:mm"), x.DurationHours,
        x.OvertimeType, x.Reason, x.IsAppliedToAttendance,
        x.ApprovalStatus, x.CurrentStepOrder, x.TotalSteps, x.ApprovalInstanceId, x.StatusRemarks, canAct);

    private static LeaveRequestItemDto MapLeaveRequest(HrisLeaveRequest x, bool canAct) => new(
        x.Id, x.DocumentNumber, x.EmployeeId, x.Employee.EmployeeNo, x.Employee.FullName, x.Company.Name,
        x.LeaveTypeId, x.LeaveType.Code, x.LeaveType.Name, x.StartDate, x.EndDate, x.DayPortion,
        x.TotalDays, x.Reason, x.AttachmentUrl, x.IsBalanceReserved, x.IsBalanceCommitted,
        x.ApprovalStatus, x.CurrentStepOrder, x.TotalSteps, x.ApprovalInstanceId, x.StatusRemarks, canAct);
}
