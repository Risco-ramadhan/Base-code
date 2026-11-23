using EnterpriseBase.Domain.Constants;
using EnterpriseBase.Domain.Entities;
using EnterpriseBase.Domain.Entities.Hris;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace EnterpriseBase.Infrastructure.Persistence;

internal static class HrisTimeLeaveSeedExtensions
{
    public static async Task SeedHrisPhase2TimeLeaveAsync(
        this AppDbContext db,
        Dictionary<string, AppRole> roles,
        ILogger logger,
        CancellationToken ct = default)
    {
        // 1. Seed TIME & LEAVE Navigation Menus idempotently
        var existingMenuCodes = (await db.Menus.IgnoreQueryFilters().Select(m => m.Code).ToListAsync(ct))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var phase2Menus = new List<AppMenu>
        {
            new()
            {
                Id = Guid.NewGuid(), Code = "HR_TIME_SETUP", Title = "Time & Leave Setup",
                SectionTitle = "TIME & LEAVE", Icon = "mdi-clock-edit-outline", RoutePath = "/hris/time-setup",
                PermissionCode = Permissions.Hris.TimeSetupView, RequiredModule = ClientModules.HrisTimeLeave,
                SortOrder = 15, IsVisible = true, IsSystemMenu = true
            },
            new()
            {
                Id = Guid.NewGuid(), Code = "HR_ATTENDANCE", Title = "Attendance & Clock-In",
                SectionTitle = "TIME & LEAVE", Icon = "mdi-fingerprint", RoutePath = "/hris/attendance",
                PermissionCode = Permissions.Hris.AttendanceView, RequiredModule = ClientModules.HrisTimeLeave,
                BadgeText = "LIVE", BadgeColor = "success", SortOrder = 16, IsVisible = true, IsSystemMenu = true
            },
            new()
            {
                Id = Guid.NewGuid(), Code = "HR_ATTENDANCE_CORRECTION", Title = "Attendance Corrections",
                SectionTitle = "TIME & LEAVE", Icon = "mdi-calendar-edit-outline", RoutePath = "/hris/attendance?tab=corrections",
                PermissionCode = Permissions.Hris.AttendanceView, RequiredModule = ClientModules.HrisTimeLeave,
                SortOrder = 17, IsVisible = false, IsSystemMenu = true, RequiresApproval = true
            },
            new()
            {
                Id = Guid.NewGuid(), Code = "HR_OVERTIME", Title = "Overtime Requests",
                SectionTitle = "TIME & LEAVE", Icon = "mdi-timer-plus-outline", RoutePath = "/hris/overtime",
                PermissionCode = Permissions.Hris.OvertimeView, RequiredModule = ClientModules.HrisTimeLeave,
                BadgeText = "1-STEP", BadgeColor = "warning", SortOrder = 18, IsVisible = true, IsSystemMenu = true,
                RequiresApproval = true
            },
            new()
            {
                Id = Guid.NewGuid(), Code = "HR_LEAVE_REQUESTS", Title = "Leave Management",
                SectionTitle = "TIME & LEAVE", Icon = "mdi-beach", RoutePath = "/hris/leave",
                PermissionCode = Permissions.Hris.LeaveView, RequiredModule = ClientModules.HrisTimeLeave,
                BadgeText = "2-STEP", BadgeColor = "info", SortOrder = 19, IsVisible = true, IsSystemMenu = true,
                RequiresApproval = true
            }
        };

        var newMenus = phase2Menus.Where(m => !existingMenuCodes.Contains(m.Code)).ToList();
        if (newMenus.Count > 0)
        {
            db.Menus.AddRange(newMenus);
            await db.SaveChangesAsync(ct);

            foreach (var m in newMenus)
            {
                if (roles.TryGetValue("SUPER_ADMIN", out var sa))
                    db.RoleMenus.Add(new RoleMenu { RoleId = sa.Id, MenuId = m.Id });
                if (roles.TryGetValue("ADMIN", out var adm))
                    db.RoleMenus.Add(new RoleMenu { RoleId = adm.Id, MenuId = m.Id });
                if (roles.TryGetValue("STAFF", out var stf) && m.Code != "HR_TIME_SETUP")
                    db.RoleMenus.Add(new RoleMenu { RoleId = stf.Id, MenuId = m.Id });
            }

            var allPerms = await db.Permissions.ToListAsync(ct);
            if (roles.TryGetValue("ADMIN", out var adminRole))
            {
                var existing = (await db.RolePermissions.Where(rp => rp.RoleId == adminRole.Id).Select(rp => rp.PermissionId).ToListAsync(ct)).ToHashSet();
                foreach (var p in allPerms.Where(p => p.RequiredModule == ClientModules.HrisTimeLeave && !existing.Contains(p.Id)))
                    db.RolePermissions.Add(new RolePermission { RoleId = adminRole.Id, PermissionId = p.Id });
            }

            if (roles.TryGetValue("STAFF", out var staffRole))
            {
                var existing = (await db.RolePermissions.Where(rp => rp.RoleId == staffRole.Id).Select(rp => rp.PermissionId).ToListAsync(ct)).ToHashSet();
                var staffCodes = new HashSet<string>
                {
                    Permissions.Hris.AttendanceView, Permissions.Hris.AttendanceClock, Permissions.Hris.AttendanceCorrect,
                    Permissions.Hris.OvertimeView, Permissions.Hris.OvertimeCreate, Permissions.Hris.OvertimeSubmit,
                    Permissions.Hris.LeaveView, Permissions.Hris.LeaveCreate, Permissions.Hris.LeaveSubmit
                };
                foreach (var p in allPerms.Where(p => staffCodes.Contains(p.Code) && !existing.Contains(p.Id)))
                    db.RolePermissions.Add(new RolePermission { RoleId = staffRole.Id, PermissionId = p.Id });
            }

            await db.SaveChangesAsync(ct);
        }

        // 2. Seed Approval Steps on HR_OVERTIME, HR_ATTENDANCE_CORRECTION, HR_LEAVE_REQUESTS
        await EnsureStepsAsync(db, "HR_ATTENDANCE_CORRECTION", [(1, "HR / Admin Verification", roles["ADMIN"].Id)], ct);
        await EnsureStepsAsync(db, "HR_OVERTIME", [(1, "Supervisor / Admin Overtime Approval", roles["ADMIN"].Id)], ct);
        await EnsureStepsAsync(db, "HR_LEAVE_REQUESTS",
        [
            (1, "Manager / Admin Leave Review", roles["ADMIN"].Id),
            (2, "Executive / HR Director Final Approval", roles["SUPER_ADMIN"].Id)
        ], ct);

        // 3. Seed Shifts, Holiday Calendar 2026, Leave Types, Policies, Balances & Samples
        if (await db.HrisShifts.IgnoreQueryFilters().AnyAsync(ct))
            return;

        var companies = await db.HrisCompanies.OrderBy(c => c.Code).ToListAsync(ct);
        if (companies.Count == 0) return;

        var shiftsByCompany = new Dictionary<Guid, HrisShift>();
        foreach (var comp in companies)
        {
            var reg = new HrisShift { Id = Guid.NewGuid(), CompanyId = comp.Id, Code = "SHIFT-REG", Name = "Regular Office (08:30 - 17:30)", StartTime = new TimeSpan(8, 30, 0), EndTime = new TimeSpan(17, 30, 0), BreakMinutes = 60, GraceLateMinutes = 15, IsOvernight = false };
            var morning = new HrisShift { Id = Guid.NewGuid(), CompanyId = comp.Id, Code = "SHIFT-AM", Name = "Early Ops (07:00 - 16:00)", StartTime = new TimeSpan(7, 0, 0), EndTime = new TimeSpan(16, 0, 0), BreakMinutes = 60, GraceLateMinutes = 10, IsOvernight = false };
            var night = new HrisShift { Id = Guid.NewGuid(), CompanyId = comp.Id, Code = "SHIFT-NIGHT", Name = "Night NOC (22:00 - 07:00)", StartTime = new TimeSpan(22, 0, 0), EndTime = new TimeSpan(7, 0, 0), BreakMinutes = 60, GraceLateMinutes = 15, IsOvernight = true };
            db.HrisShifts.AddRange(reg, morning, night);
            shiftsByCompany[comp.Id] = reg;

            db.HrisWorkPatterns.Add(new HrisWorkPattern { Id = Guid.NewGuid(), CompanyId = comp.Id, Code = "WP-5-2", Name = "Standard 5-Day (Mon-Fri)", DefaultShiftId = reg.Id });
        }

        // Indonesian Holiday Calendar 2026
        var year = DateTime.UtcNow.Year;
        var cal = new HrisHolidayCalendar { Id = Guid.NewGuid(), Year = year, Name = $"Indonesia National Holidays {year}", IsDefault = true };
        db.HrisHolidayCalendars.Add(cal);
        db.HrisHolidays.AddRange(
            new HrisHoliday { Id = Guid.NewGuid(), HolidayCalendarId = cal.Id, HolidayDate = new DateTime(year, 1, 1), Name = "Tahun Baru Masehi", HolidayType = "National", IsPaid = true },
            new HrisHoliday { Id = Guid.NewGuid(), HolidayCalendarId = cal.Id, HolidayDate = new DateTime(year, 5, 1), Name = "Hari Buruh Internasional", HolidayType = "National", IsPaid = true },
            new HrisHoliday { Id = Guid.NewGuid(), HolidayCalendarId = cal.Id, HolidayDate = new DateTime(year, 8, 17), Name = "Hari Kemerdekaan RI", HolidayType = "National", IsPaid = true },
            new HrisHoliday { Id = Guid.NewGuid(), HolidayCalendarId = cal.Id, HolidayDate = new DateTime(year, 12, 25), Name = "Hari Raya Natal", HolidayType = "National", IsPaid = true });

        // Leave Types
        var ltAnnual = new HrisLeaveType { Id = Guid.NewGuid(), Code = "ANNUAL", Name = "Annual Leave (Cuti Tahunan)", Category = "Annual", IsPaid = true, DeductsBalance = true, RequiresAttachment = false, DefaultQuotaDays = 12m };
        var ltSick = new HrisLeaveType { Id = Guid.NewGuid(), Code = "SICK", Name = "Sick Leave (Cuti Sakit)", Category = "Medical", IsPaid = true, DeductsBalance = false, RequiresAttachment = true, DefaultQuotaDays = 14m };
        var ltMaternity = new HrisLeaveType { Id = Guid.NewGuid(), Code = "MATERNITY", Name = "Maternity Leave (Cuti Melahirkan)", Category = "Special", IsPaid = true, DeductsBalance = false, RequiresAttachment = true, DefaultQuotaDays = 90m };
        var ltSpecial = new HrisLeaveType { Id = Guid.NewGuid(), Code = "SPECIAL", Name = "Marriage / Bereavement (Izin Khusus)", Category = "Special", IsPaid = true, DeductsBalance = false, RequiresAttachment = false, DefaultQuotaDays = 3m };
        var ltUnpaid = new HrisLeaveType { Id = Guid.NewGuid(), Code = "UNPAID", Name = "Unpaid Leave (Cuti di Luar Tanggungan)", Category = "Unpaid", IsPaid = false, DeductsBalance = false, RequiresAttachment = false, DefaultQuotaDays = 0m };
        db.HrisLeaveTypes.AddRange(ltAnnual, ltSick, ltMaternity, ltSpecial, ltUnpaid);

        foreach (var comp in companies)
        {
            db.HrisLeavePolicies.Add(new HrisLeavePolicy { Id = Guid.NewGuid(), CompanyId = comp.Id, LeaveTypeId = ltAnnual.Id, QuotaDays = 12m, CarryForwardAllowed = true, MaxCarryForwardDays = 5m, ExpiryMonth = 3 });
            db.HrisLeavePolicies.Add(new HrisLeavePolicy { Id = Guid.NewGuid(), CompanyId = comp.Id, LeaveTypeId = ltSick.Id, QuotaDays = 14m, CarryForwardAllowed = false, MaxCarryForwardDays = 0m, ExpiryMonth = 12 });
        }

        // Seed Leave Balances & Accrual Ledgers + Recent Daily Attendance for all employees
        var employees = await db.HrisEmployees.OrderBy(e => e.EmployeeNo).ToListAsync(ct);
        var todayWib = DateTime.UtcNow.AddHours(7).Date;
        var yesterday = todayWib.AddDays(-1);
        if (yesterday.DayOfWeek == DayOfWeek.Sunday) yesterday = yesterday.AddDays(-2);
        else if (yesterday.DayOfWeek == DayOfWeek.Saturday) yesterday = yesterday.AddDays(-1);

        var annualBalances = new Dictionary<Guid, HrisLeaveBalance>();
        foreach (var emp in employees)
        {
            var balAnnual = new HrisLeaveBalance { Id = Guid.NewGuid(), EmployeeId = emp.Id, LeaveTypeId = ltAnnual.Id, PeriodYear = year, Entitlement = 12m, CarryForward = 2m, Taken = 0m, PendingReserved = 0m };
            var balSick = new HrisLeaveBalance { Id = Guid.NewGuid(), EmployeeId = emp.Id, LeaveTypeId = ltSick.Id, PeriodYear = year, Entitlement = 14m, CarryForward = 0m, Taken = 0m, PendingReserved = 0m };
            db.HrisLeaveBalances.AddRange(balAnnual, balSick);
            annualBalances[emp.Id] = balAnnual;

            db.HrisLeaveLedgers.Add(new HrisLeaveLedger
            {
                Id = Guid.NewGuid(), LeaveBalanceId = balAnnual.Id, EntryType = "ACCRUAL",
                DaysDelta = 14m, BalanceAfter = 14m, Notes = $"Annual {year} entitlement (12d) + carry-forward (2d)", ActorName = "SYSTEM"
            });

            var shift = shiftsByCompany.GetValueOrDefault(emp.CompanyId);
            db.HrisDailyAttendances.Add(new HrisDailyAttendance
            {
                Id = Guid.NewGuid(), EmployeeId = emp.Id, CompanyId = emp.CompanyId,
                WorkDate = yesterday, ShiftId = shift?.Id,
                ScheduledIn = yesterday.AddHours(8).AddMinutes(30), ScheduledOut = yesterday.AddHours(17).AddMinutes(30),
                ActualIn = yesterday.AddHours(8).AddMinutes(22), ActualOut = yesterday.AddHours(17).AddMinutes(40),
                LateMinutes = 0, EarlyOutMinutes = 0, WorkMinutes = 498, OvertimeMinutes = 0,
                AttendanceStatus = "Present", IsWithinGeofence = true, Notes = "Regular attendance"
            });
        }

        // Seed Sample Pending Leave Request & Overtime Request
        var sampleEmp = employees.FirstOrDefault(e => e.EmployeeNo == "HQ-2024-003") ?? employees.First();
        var requesterUser = await db.Users.FirstOrDefaultAsync(u => u.Id == sampleEmp.UserId, ct) ?? await db.Users.FirstAsync(ct);

        // Next Monday..Tuesday for leave request
        var nextMon = todayWib.AddDays(((int)DayOfWeek.Monday - (int)todayWib.DayOfWeek + 7) % 7);
        if (nextMon <= todayWib) nextMon = nextMon.AddDays(7);
        var nextTue = nextMon.AddDays(1);

        var lvPendingId = Guid.NewGuid();
        var lvInstId = Guid.NewGuid();
        var lvPending = new HrisLeaveRequest
        {
            Id = lvPendingId, DocumentNumber = $"LV-{year}11-0001",
            EmployeeId = sampleEmp.Id, CompanyId = sampleEmp.CompanyId, LeaveTypeId = ltAnnual.Id,
            StartDate = nextMon, EndDate = nextTue, DayPortion = "FullDay", TotalDays = 2m,
            Reason = "Family holiday trip to Yogyakarta",
            IsBalanceReserved = true, IsBalanceCommitted = false,
            ApprovalStatus = ApprovalStatus.Pending, CurrentStepOrder = 1, TotalSteps = 2,
            ApprovalInstanceId = lvInstId, SubmittedAt = DateTime.UtcNow.AddHours(-2), SubmittedBy = sampleEmp.FullName
        };

        var bal = annualBalances[sampleEmp.Id];
        bal.PendingReserved = 2m;
        db.HrisLeaveLedgers.Add(new HrisLeaveLedger
        {
            Id = Guid.NewGuid(), LeaveBalanceId = bal.Id, LeaveRequestId = lvPendingId,
            EntryType = "RESERVE_ON_SUBMIT", DaysDelta = -2m, BalanceAfter = bal.AvailableBalance,
            Notes = $"Reserved for {lvPending.DocumentNumber} ({nextMon:yyyy-MM-dd} to {nextTue:yyyy-MM-dd})", ActorName = sampleEmp.FullName
        });

        var lvInst = new ApprovalInstance
        {
            Id = lvInstId, MenuCode = "HR_LEAVE_REQUESTS", MenuTitle = "Leave Management",
            EntityName = nameof(HrisLeaveRequest), EntityId = lvPendingId,
            DocumentNumber = lvPending.DocumentNumber,
            DocumentTitle = $"Leave: {sampleEmp.FullName} (ANNUAL)",
            DocumentSummary = $"{sampleEmp.FullName} • Annual Leave ({nextMon:yyyy-MM-dd} to {nextTue:yyyy-MM-dd}, 2d)",
            RoutePath = "/hris/leave", Status = ApprovalStatus.Pending, CurrentStepOrder = 1, TotalSteps = 2,
            RequestedByUserId = requesterUser.Id, RequestedByName = sampleEmp.FullName, RequestedAt = DateTime.UtcNow.AddHours(-2),
            Steps =
            [
                new ApprovalInstanceStep { Id = Guid.NewGuid(), ApprovalInstanceId = lvInstId, StepOrder = 1, StepName = "Manager / Admin Leave Review", ApproverRoleId = roles["ADMIN"].Id, ApproverRoleCode = "ADMIN", ApproverRoleName = roles["ADMIN"].Name, StepStatus = ApprovalStatus.Pending },
                new ApprovalInstanceStep { Id = Guid.NewGuid(), ApprovalInstanceId = lvInstId, StepOrder = 2, StepName = "Executive / HR Director Final Approval", ApproverRoleId = roles["SUPER_ADMIN"].Id, ApproverRoleCode = "SUPER_ADMIN", ApproverRoleName = roles["SUPER_ADMIN"].Name, StepStatus = ApprovalStatus.Pending }
            ],
            ActionLogs =
            [
                new ApprovalActionLog { Id = Guid.NewGuid(), ApprovalInstanceId = lvInstId, StepOrder = 1, ActionType = "SUBMIT", FromStatus = ApprovalStatus.Draft, ToStatus = ApprovalStatus.Pending, ActorUserId = requesterUser.Id, ActorName = sampleEmp.FullName, Comments = lvPending.Reason, CreatedAt = DateTime.UtcNow.AddHours(-2) }
            ]
        };

        var otDraft = new HrisOvertimeRequest
        {
            Id = Guid.NewGuid(), DocumentNumber = $"OT-{year}11-0001",
            EmployeeId = sampleEmp.Id, CompanyId = sampleEmp.CompanyId,
            WorkDate = yesterday, StartTime = new TimeSpan(18, 0, 0), EndTime = new TimeSpan(20, 30, 0),
            DurationHours = 2.5m, OvertimeType = "Workday",
            Reason = "Monthly financial reconciliation & HRIS data migration support",
            ApprovalStatus = ApprovalStatus.Draft
        };

        db.HrisLeaveRequests.Add(lvPending);
        db.ApprovalInstances.Add(lvInst);
        db.HrisOvertimeRequests.Add(otDraft);
        await db.SaveChangesAsync(ct);

        logger.LogInformation("Seeded HRIS Phase 2 Time & Leave data: Shifts, Holidays, Leave Types/Balances/Ledgers, Daily Attendance, Leave & Overtime samples.");
    }

    private static async Task EnsureStepsAsync(AppDbContext db, string menuCode, List<(int Order, string Name, Guid RoleId)> steps, CancellationToken ct)
    {
        var menu = await db.Menus.FirstOrDefaultAsync(m => m.Code == menuCode, ct);
        if (menu is null || await db.MenuApprovalSteps.AnyAsync(s => s.MenuId == menu.Id, ct)) return;

        menu.RequiresApproval = true;
        foreach (var (order, name, roleId) in steps)
        {
            db.MenuApprovalSteps.Add(new MenuApprovalStep
            {
                Id = Guid.NewGuid(), MenuId = menu.Id, StepOrder = order, StepName = name,
                ApproverRoleId = roleId, IsMandatory = true
            });
        }
        await db.SaveChangesAsync(ct);
    }
}
