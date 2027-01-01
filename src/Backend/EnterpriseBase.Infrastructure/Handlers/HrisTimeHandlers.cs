using System.Data;
using System.Text.Json;
using Dapper;
using EnterpriseBase.Application.Common.CQRS;
using EnterpriseBase.Application.Common.Models;
using EnterpriseBase.Application.Features.HrisTime;
using EnterpriseBase.Domain.Entities;
using EnterpriseBase.Domain.Exceptions;
using EnterpriseBase.Infrastructure.Persistence.Dapper;
using EnterpriseBase.Infrastructure.Services;

namespace EnterpriseBase.Infrastructure.Handlers;

public sealed class HrisTimeHandlers(
    ISqlConnectionFactory connectionFactory,
    IDapperUnitOfWork unitOfWork,
    IDapperAuditService auditService,
    HrisScopeService scopeService,
    ShiftRosterEngine rosterEngine,
    AttendanceRecalculationService recalcService,
    ApprovalWorkflowService workflowService) :
    IQueryHandler<GetShiftDefinitionsQuery, IReadOnlyList<ShiftDefinitionDto>>,
    ICommandHandler<SaveShiftDefinitionCommand, ShiftDefinitionDto>,
    ICommandHandler<DeleteShiftDefinitionCommand, bool>,
    IQueryHandler<GetWorkSchedulesQuery, IReadOnlyList<WorkScheduleDto>>,
    ICommandHandler<SaveWorkScheduleCommand, WorkScheduleDto>,
    ICommandHandler<AssignEmployeeScheduleCommand, bool>,
    ICommandHandler<SaveRosterOverrideCommand, bool>,
    IQueryHandler<GetRosterMatrixQuery, IReadOnlyList<RosterEmployeeRowDto>>,
    IQueryHandler<GetHolidaysQuery, IReadOnlyList<HolidayDto>>,
    ICommandHandler<CreateHolidayCommand, HolidayDto>,
    ICommandHandler<DeleteHolidayCommand, bool>,
    IQueryHandler<GetAttendanceDevicesQuery, IReadOnlyList<AttendanceDeviceDto>>,
    ICommandHandler<CreateAttendanceDeviceCommand, AttendanceDeviceCreatedDto>,
    ICommandHandler<RotateDeviceKeyCommand, AttendanceDeviceCreatedDto>,
    ICommandHandler<DeleteAttendanceDeviceCommand, bool>,
    ICommandHandler<MobilePunchCommand, PunchIngestResultDto>,
    ICommandHandler<MobileBatchSyncCommand, IReadOnlyList<PunchIngestResultDto>>,
    ICommandHandler<DeviceIngestCommand, IReadOnlyList<PunchIngestResultDto>>,
    ICommandHandler<DeviceHeartbeatCommand, bool>,
    IQueryHandler<GetRawLogsQuery, PagedResponse<RawLogItemDto>>,
    IQueryHandler<GetDailySummariesQuery, DailyAttendanceListResultDto>,
    ICommandHandler<RecalculateAttendanceCommand, int>,
    ICommandHandler<LockAttendancePeriodCommand, int>,
    IQueryHandler<GetDailyInspectorQuery, DailyInspectorDto>,
    IQueryHandler<GetAttendanceCorrectionsQuery, PagedResponse<AttendanceCorrectionDto>>,
    ICommandHandler<CreateAttendanceCorrectionCommand, AttendanceCorrectionDto>,
    ICommandHandler<SubmitAttendanceCorrectionCommand, AttendanceCorrectionDto>,
    ICommandHandler<ActOnAttendanceCorrectionCommand, AttendanceCorrectionDto>
{
    public const string CorrectionMenuCode = "HRIS_ATTENDANCE_CORRECTIONS";

    // =========================================================================
    // 1. Shift Definitions
    // =========================================================================
    public async Task<IReadOnlyList<ShiftDefinitionDto>> HandleAsync(GetShiftDefinitionsQuery query, CancellationToken ct = default)
    {
        await using var lease = await connectionFactory.OpenConnectionAsync(ct);
        var rows = await lease.Connection.QueryAsync<HrisShiftDefinition>(new CommandDefinition(
            "SELECT * FROM HrisShiftDefinitions WHERE IsDeleted = 0 ORDER BY StartTime ASC, Code ASC;", cancellationToken: ct));
        return rows.Select(MapShift).ToList();
    }

    public async Task<ShiftDefinitionDto> HandleAsync(SaveShiftDefinitionCommand cmd, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(cmd.Code) || string.IsNullOrWhiteSpace(cmd.Name))
            throw new ValidationException("Shift Code and Name are required.");

        var code = cmd.Code.Trim().ToUpperInvariant();
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var now = DateTime.UtcNow;
        var actor = auditService.CurrentActor;
        var isCross = cmd.IsCrossMidnight || string.CompareOrdinal(cmd.EndTime, cmd.StartTime) <= 0;

        if (!cmd.Id.HasValue)
        {
            var dup = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition(
                "SELECT COUNT(1) FROM HrisShiftDefinitions WHERE UPPER(Code) = @Code AND IsDeleted = 0;",
                new { Code = code }, scope.Transaction, cancellationToken: ct));
            if (dup > 0) throw new ConflictException($"Shift code '{code}' already exists.");

            var shift = new HrisShiftDefinition
            {
                Id = Guid.NewGuid(),
                Code = code,
                Name = cmd.Name.Trim(),
                ShiftMode = isCross ? "CrossMidnight" : cmd.ShiftMode,
                StartTime = cmd.StartTime.Trim(),
                EndTime = cmd.EndTime.Trim(),
                IsCrossMidnight = isCross,
                CoreStartTime = cmd.CoreStartTime,
                CoreEndTime = cmd.CoreEndTime,
                RequiredWorkMinutes = cmd.RequiredWorkMinutes,
                BreakMinutes = cmd.BreakMinutes,
                AutoDeductBreakAfterMinutes = cmd.AutoDeductBreakAfterMinutes,
                CheckInWindowBeforeMinutes = cmd.CheckInWindowBeforeMinutes,
                CheckOutWindowAfterMinutes = cmd.CheckOutWindowAfterMinutes,
                LateGraceMinutes = cmd.LateGraceMinutes,
                EarlyLeaveGraceMinutes = cmd.EarlyLeaveGraceMinutes,
                HalfDayThresholdMinutes = cmd.HalfDayThresholdMinutes,
                IsNightShift = cmd.IsNightShift || isCross,
                ColorHex = string.IsNullOrWhiteSpace(cmd.ColorHex) ? "#1E3A5F" : cmd.ColorHex,
                IsActive = cmd.IsActive,
                CreatedAt = now,
                CreatedBy = actor
            };

            await scope.Connection.ExecuteAsync(new CommandDefinition("""
                INSERT INTO HrisShiftDefinitions
                    (Id, Code, Name, ShiftMode, StartTime, EndTime, IsCrossMidnight, CoreStartTime, CoreEndTime,
                     RequiredWorkMinutes, BreakMinutes, AutoDeductBreakAfterMinutes, CheckInWindowBeforeMinutes,
                     CheckOutWindowAfterMinutes, LateGraceMinutes, EarlyLeaveGraceMinutes, HalfDayThresholdMinutes,
                     IsNightShift, ColorHex, IsActive, CreatedAt, CreatedBy, IsDeleted)
                VALUES
                    (@Id, @Code, @Name, @ShiftMode, @StartTime, @EndTime, @IsCrossMidnight, @CoreStartTime, @CoreEndTime,
                     @RequiredWorkMinutes, @BreakMinutes, @AutoDeductBreakAfterMinutes, @CheckInWindowBeforeMinutes,
                     @CheckOutWindowAfterMinutes, @LateGraceMinutes, @EarlyLeaveGraceMinutes, @HalfDayThresholdMinutes,
                     @IsNightShift, @ColorHex, @IsActive, @CreatedAt, @CreatedBy, 0);
                """, shift, scope.Transaction, cancellationToken: ct));

            await auditService.WriteCreateAsync(scope.Connection, scope.Transaction, nameof(HrisShiftDefinition), shift.Id, shift, ct);
            await scope.CommitAsync(ct);
            return MapShift(shift);
        }

        var old = await scope.Connection.QueryFirstOrDefaultAsync<HrisShiftDefinition>(new CommandDefinition(
            "SELECT * FROM HrisShiftDefinitions WHERE Id = @Id AND IsDeleted = 0;",
            new { Id = cmd.Id.Value }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Shift definition not found.");

        var updated = new HrisShiftDefinition
        {
            Id = old.Id,
            Code = old.Code,
            Name = cmd.Name.Trim(),
            ShiftMode = isCross ? "CrossMidnight" : cmd.ShiftMode,
            StartTime = cmd.StartTime.Trim(),
            EndTime = cmd.EndTime.Trim(),
            IsCrossMidnight = isCross,
            CoreStartTime = cmd.CoreStartTime,
            CoreEndTime = cmd.CoreEndTime,
            RequiredWorkMinutes = cmd.RequiredWorkMinutes,
            BreakMinutes = cmd.BreakMinutes,
            AutoDeductBreakAfterMinutes = cmd.AutoDeductBreakAfterMinutes,
            CheckInWindowBeforeMinutes = cmd.CheckInWindowBeforeMinutes,
            CheckOutWindowAfterMinutes = cmd.CheckOutWindowAfterMinutes,
            LateGraceMinutes = cmd.LateGraceMinutes,
            EarlyLeaveGraceMinutes = cmd.EarlyLeaveGraceMinutes,
            HalfDayThresholdMinutes = cmd.HalfDayThresholdMinutes,
            IsNightShift = cmd.IsNightShift || isCross,
            ColorHex = string.IsNullOrWhiteSpace(cmd.ColorHex) ? old.ColorHex : cmd.ColorHex,
            IsActive = cmd.IsActive,
            CreatedAt = old.CreatedAt,
            CreatedBy = old.CreatedBy,
            UpdatedAt = now,
            UpdatedBy = actor
        };

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            UPDATE HrisShiftDefinitions
            SET Name = @Name, ShiftMode = @ShiftMode, StartTime = @StartTime, EndTime = @EndTime,
                IsCrossMidnight = @IsCrossMidnight, CoreStartTime = @CoreStartTime, CoreEndTime = @CoreEndTime,
                RequiredWorkMinutes = @RequiredWorkMinutes, BreakMinutes = @BreakMinutes,
                AutoDeductBreakAfterMinutes = @AutoDeductBreakAfterMinutes,
                CheckInWindowBeforeMinutes = @CheckInWindowBeforeMinutes,
                CheckOutWindowAfterMinutes = @CheckOutWindowAfterMinutes,
                LateGraceMinutes = @LateGraceMinutes, EarlyLeaveGraceMinutes = @EarlyLeaveGraceMinutes,
                HalfDayThresholdMinutes = @HalfDayThresholdMinutes, IsNightShift = @IsNightShift,
                ColorHex = @ColorHex, IsActive = @IsActive, UpdatedAt = @UpdatedAt, UpdatedBy = @UpdatedBy
            WHERE Id = @Id;
            """, updated, scope.Transaction, cancellationToken: ct));

        await auditService.WriteUpdateAsync(scope.Connection, scope.Transaction, nameof(HrisShiftDefinition), old.Id, old, updated, ct);
        await scope.CommitAsync(ct);
        return MapShift(updated);
    }

    public async Task<bool> HandleAsync(DeleteShiftDefinitionCommand cmd, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var old = await scope.Connection.QueryFirstOrDefaultAsync<HrisShiftDefinition>(new CommandDefinition(
            "SELECT * FROM HrisShiftDefinitions WHERE Id = @Id AND IsDeleted = 0;",
            new { cmd.Id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Shift definition not found.");

        await scope.Connection.ExecuteAsync(new CommandDefinition(
            "UPDATE HrisShiftDefinitions SET IsDeleted = 1, DeletedAt = @Now, DeletedBy = @Actor WHERE Id = @Id;",
            new { Now = DateTime.UtcNow, Actor = auditService.CurrentActor, cmd.Id }, scope.Transaction, cancellationToken: ct));

        await auditService.WriteSoftDeleteAsync(scope.Connection, scope.Transaction, nameof(HrisShiftDefinition), old.Id, old, ct);
        await scope.CommitAsync(ct);
        return true;
    }

    // =========================================================================
    // 2. Work Schedules, Cyclic Assignments & Roster Matrix
    // =========================================================================
    public async Task<IReadOnlyList<WorkScheduleDto>> HandleAsync(GetWorkSchedulesQuery query, CancellationToken ct = default)
    {
        await using var lease = await connectionFactory.OpenConnectionAsync(ct);
        return await LoadWorkSchedulesAsync(lease.Connection, null, ct);
    }

    public async Task<WorkScheduleDto> HandleAsync(SaveWorkScheduleCommand cmd, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(cmd.Code) || string.IsNullOrWhiteSpace(cmd.Name))
            throw new ValidationException("Schedule Code and Name are required.");
        if (cmd.CycleLengthDays < 1 || cmd.CycleLengthDays > 60)
            throw new ValidationException("CycleLengthDays must be between 1 and 60.");

        var code = cmd.Code.Trim().ToUpperInvariant();
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var now = DateTime.UtcNow;
        var actor = auditService.CurrentActor;
        Guid schedId;

        if (!cmd.Id.HasValue)
        {
            var dup = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition(
                "SELECT COUNT(1) FROM HrisWorkSchedules WHERE UPPER(Code) = @Code AND IsDeleted = 0;",
                new { Code = code }, scope.Transaction, cancellationToken: ct));
            if (dup > 0) throw new ConflictException($"Work schedule code '{code}' already exists.");

            schedId = Guid.NewGuid();
            await scope.Connection.ExecuteAsync(new CommandDefinition("""
                INSERT INTO HrisWorkSchedules
                    (Id, Code, Name, WorkWeekType, CycleLengthDays, ReferenceAnchorDate, OvertimePolicyId,
                     IsActive, CreatedAt, CreatedBy, IsDeleted)
                VALUES
                    (@Id, @Code, @Name, @WorkWeekType, @CycleLengthDays, @Anchor, @OtPolicyId,
                     @IsActive, @Now, @Actor, 0);
                """,
                new
                {
                    Id = schedId, Code = code, Name = cmd.Name.Trim(), cmd.WorkWeekType,
                    cmd.CycleLengthDays, Anchor = cmd.ReferenceAnchorDate, OtPolicyId = cmd.OvertimePolicyId,
                    cmd.IsActive, Now = now, Actor = actor
                }, scope.Transaction, cancellationToken: ct));
        }
        else
        {
            schedId = cmd.Id.Value;
            await scope.Connection.ExecuteAsync(new CommandDefinition("""
                UPDATE HrisWorkSchedules
                SET Name = @Name, WorkWeekType = @WorkWeekType, CycleLengthDays = @CycleLengthDays,
                    ReferenceAnchorDate = @Anchor, OvertimePolicyId = @OtPolicyId, IsActive = @IsActive,
                    UpdatedAt = @Now, UpdatedBy = @Actor
                WHERE Id = @Id AND IsDeleted = 0;
                """,
                new
                {
                    Id = schedId, Name = cmd.Name.Trim(), cmd.WorkWeekType, cmd.CycleLengthDays,
                    Anchor = cmd.ReferenceAnchorDate, OtPolicyId = cmd.OvertimePolicyId,
                    cmd.IsActive, Now = now, Actor = actor
                }, scope.Transaction, cancellationToken: ct));

            await scope.Connection.ExecuteAsync(new CommandDefinition(
                "DELETE FROM HrisWorkScheduleDays WHERE WorkScheduleId = @Id;",
                new { Id = schedId }, scope.Transaction, cancellationToken: ct));
        }

        foreach (var day in cmd.Days.OrderBy(d => d.DayIndex))
        {
            await scope.Connection.ExecuteAsync(new CommandDefinition("""
                INSERT INTO HrisWorkScheduleDays (Id, WorkScheduleId, DayIndex, DayType, ShiftDefinitionId)
                VALUES (@Id, @SchedId, @DayIndex, @DayType, @ShiftId);
                """,
                new { Id = Guid.NewGuid(), SchedId = schedId, day.DayIndex, day.DayType, ShiftId = day.ShiftDefinitionId },
                scope.Transaction, cancellationToken: ct));
        }

        var loaded = (await LoadWorkSchedulesAsync(scope.Connection, scope.Transaction, ct)).First(s => s.Id == schedId);
        await scope.CommitAsync(ct);
        return loaded;
    }

    public async Task<bool> HandleAsync(AssignEmployeeScheduleCommand cmd, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var now = DateTime.UtcNow;
        var actor = auditService.CurrentActor;

        var current = await scope.Connection.QueryFirstOrDefaultAsync<HrisEmployeeSchedule>(new CommandDefinition("""
            SELECT * FROM HrisEmployeeSchedules
            WHERE EmployeeId = @EmpId AND EffectiveTo IS NULL AND IsDeleted = 0
            ORDER BY EffectiveFrom DESC;
            """, new { EmpId = cmd.EmployeeId }, scope.Transaction, cancellationToken: ct));

        if (current is not null)
        {
            if (cmd.EffectiveFrom <= current.EffectiveFrom)
            {
                // Replace in place if same or earlier effective date override requested
                await scope.Connection.ExecuteAsync(new CommandDefinition(
                    "UPDATE HrisEmployeeSchedules SET IsDeleted = 1, DeletedAt = @Now, DeletedBy = @Actor WHERE Id = @Id;",
                    new { Now = now, Actor = actor, current.Id }, scope.Transaction, cancellationToken: ct));
            }
            else
            {
                await scope.Connection.ExecuteAsync(new CommandDefinition(
                    "UPDATE HrisEmployeeSchedules SET EffectiveTo = @Close, UpdatedAt = @Now, UpdatedBy = @Actor WHERE Id = @Id;",
                    new { Close = cmd.EffectiveFrom.AddDays(-1), Now = now, Actor = actor, current.Id },
                    scope.Transaction, cancellationToken: ct));
            }
        }

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO HrisEmployeeSchedules
                (Id, EmployeeId, WorkScheduleId, CycleOffsetDays, EffectiveFrom, EffectiveTo, Notes,
                 CreatedAt, CreatedBy, IsDeleted)
            VALUES
                (@Id, @EmpId, @SchedId, @Offset, @EffFrom, NULL, @Notes, @Now, @Actor, 0);
            """,
            new
            {
                Id = Guid.NewGuid(), EmpId = cmd.EmployeeId, SchedId = cmd.WorkScheduleId,
                Offset = cmd.CycleOffsetDays, EffFrom = cmd.EffectiveFrom, Notes = cmd.Notes?.Trim(),
                Now = now, Actor = actor
            }, scope.Transaction, cancellationToken: ct));

        await scope.CommitAsync(ct);
        return true;
    }

    public async Task<bool> HandleAsync(SaveRosterOverrideCommand cmd, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var now = DateTime.UtcNow;
        var actor = auditService.CurrentActor;

        var existing = await scope.Connection.QueryFirstOrDefaultAsync<HrisShiftRosterOverride>(new CommandDefinition(
            "SELECT * FROM HrisShiftRosterOverrides WHERE EmployeeId = @EmpId AND WorkDate = @Date AND IsDeleted = 0;",
            new { EmpId = cmd.EmployeeId, Date = cmd.WorkDate }, scope.Transaction, cancellationToken: ct));

        if (existing is null)
        {
            await scope.Connection.ExecuteAsync(new CommandDefinition("""
                INSERT INTO HrisShiftRosterOverrides
                    (Id, EmployeeId, WorkDate, DayType, ShiftDefinitionId, SourceType, Reason, CreatedAt, CreatedBy, IsDeleted)
                VALUES
                    (@Id, @EmpId, @Date, @DayType, @ShiftId, @Src, @Reason, @Now, @Actor, 0);
                """,
                new
                {
                    Id = Guid.NewGuid(), EmpId = cmd.EmployeeId, Date = cmd.WorkDate,
                    cmd.DayType, ShiftId = cmd.ShiftDefinitionId, Src = cmd.SourceType,
                    Reason = cmd.Reason?.Trim(), Now = now, Actor = actor
                }, scope.Transaction, cancellationToken: ct));
        }
        else
        {
            await scope.Connection.ExecuteAsync(new CommandDefinition("""
                UPDATE HrisShiftRosterOverrides
                SET DayType = @DayType, ShiftDefinitionId = @ShiftId, SourceType = @Src, Reason = @Reason,
                    UpdatedAt = @Now, UpdatedBy = @Actor
                WHERE Id = @Id;
                """,
                new
                {
                    existing.Id, cmd.DayType, ShiftId = cmd.ShiftDefinitionId, Src = cmd.SourceType,
                    Reason = cmd.Reason?.Trim(), Now = now, Actor = actor
                }, scope.Transaction, cancellationToken: ct));
        }

        await recalcService.RecalculateDayAsync(scope.Connection, scope.Transaction, cmd.EmployeeId, cmd.WorkDate,
            $"Roster override ({cmd.SourceType})", actor, ct);

        await scope.CommitAsync(ct);
        return true;
    }

    public async Task<IReadOnlyList<RosterEmployeeRowDto>> HandleAsync(GetRosterMatrixQuery query, CancellationToken ct = default)
    {
        if (query.ToDate < query.FromDate || (query.ToDate.DayNumber - query.FromDate.DayNumber) > 31)
            throw new ValidationException("Roster range must be between 1 and 31 days.");

        await using var lease = await connectionFactory.OpenConnectionAsync(ct);
        var dataScope = await scopeService.ResolveScopeAsync(lease.Connection, null, ct);

        var emps = (await lease.Connection.QueryAsync<ScopedEmpRow>(new CommandDefinition("""
            SELECT e.Id, e.EmployeeNumber, e.FullName, a.LegalEntityId, a.OrgUnitId, o.Name AS OrgUnitName,
                   o.HierarchyPath, a.DirectManagerEmployeeId, a.MatrixManagerEmployeeId
            FROM HrisEmployees e
            LEFT JOIN HrisEmployeeAssignments a ON a.EmployeeId = e.Id AND a.EffectiveTo IS NULL AND a.IsDeleted = 0
            LEFT JOIN HrisOrgUnits o ON o.Id = a.OrgUnitId AND o.IsDeleted = 0
            WHERE e.IsDeleted = 0 AND e.EmploymentStatus IN ('Active', 'Probation')
            ORDER BY e.EmployeeNumber ASC;
            """, cancellationToken: ct)))
            .Where(r => scopeService.CanAccessEmployee(dataScope, r.Id, r.LegalEntityId, r.HierarchyPath, r.DirectManagerEmployeeId, r.MatrixManagerEmployeeId))
            .Where(r => !query.OrgUnitId.HasValue || r.OrgUnitId == query.OrgUnitId)
            .ToList();

        var result = new List<RosterEmployeeRowDto>();
        foreach (var emp in emps)
        {
            var days = new List<RosterDayCellDto>();
            string? schedCode = null;
            int offset = 0;

            for (var d = query.FromDate; d <= query.ToDate; d = d.AddDays(1))
            {
                var ctx = await rosterEngine.ResolveForEmployeeDateAsync(lease.Connection, null, emp.Id, d, ct);
                schedCode ??= ctx.ScheduleCode;
                offset = ctx.CycleOffsetDays;
                days.Add(new RosterDayCellDto(
                    d, ctx.DayType, ctx.Shift?.Id, ctx.Shift?.Code, ctx.Shift?.Name,
                    ctx.Shift?.ColorHex, ctx.IsOverride, ctx.HolidayName));
            }

            result.Add(new RosterEmployeeRowDto(emp.Id, emp.EmployeeNumber, emp.FullName, emp.OrgUnitName, schedCode, offset, days));
        }

        return result;
    }

    // =========================================================================
    // 3. Holidays
    // =========================================================================
    public async Task<IReadOnlyList<HolidayDto>> HandleAsync(GetHolidaysQuery query, CancellationToken ct = default)
    {
        await using var lease = await connectionFactory.OpenConnectionAsync(ct);
        var rows = (await lease.Connection.QueryAsync<HolidayRow>(new CommandDefinition("""
            SELECT h.Id, h.HolidayDate, h.Name, h.HolidayType, h.LegalEntityId, le.Name AS LegalEntityName,
                   h.WorkLocationId, wl.Name AS WorkLocationName, h.ReducesAnnualLeave
            FROM HrisHolidays h
            LEFT JOIN HrisLegalEntities le ON le.Id = h.LegalEntityId AND le.IsDeleted = 0
            LEFT JOIN HrisWorkLocations wl ON wl.Id = h.WorkLocationId AND wl.IsDeleted = 0
            WHERE h.IsDeleted = 0
            ORDER BY h.HolidayDate ASC;
            """, cancellationToken: ct))).ToList();

        if (query.Year.HasValue)
            rows = rows.Where(r => r.HolidayDate.Year == query.Year.Value).ToList();

        return rows.Select(r => new HolidayDto(
            r.Id, r.HolidayDate, r.Name, r.HolidayType, r.LegalEntityId, r.LegalEntityName,
            r.WorkLocationId, r.WorkLocationName, r.ReducesAnnualLeave)).ToList();
    }

    public async Task<HolidayDto> HandleAsync(CreateHolidayCommand cmd, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(cmd.Name))
            throw new ValidationException("Holiday Name is required.");

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var entity = new HrisHoliday
        {
            Id = Guid.NewGuid(),
            HolidayDate = cmd.HolidayDate,
            Name = cmd.Name.Trim(),
            HolidayType = string.IsNullOrWhiteSpace(cmd.HolidayType) ? "National" : cmd.HolidayType.Trim(),
            LegalEntityId = cmd.LegalEntityId,
            WorkLocationId = cmd.WorkLocationId,
            ReducesAnnualLeave = cmd.ReducesAnnualLeave,
            CreatedAt = DateTime.UtcNow,
            CreatedBy = auditService.CurrentActor
        };

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO HrisHolidays (Id, HolidayDate, Name, HolidayType, LegalEntityId, WorkLocationId, ReducesAnnualLeave, CreatedAt, CreatedBy, IsDeleted)
            VALUES (@Id, @HolidayDate, @Name, @HolidayType, @LegalEntityId, @WorkLocationId, @ReducesAnnualLeave, @CreatedAt, @CreatedBy, 0);
            """, entity, scope.Transaction, cancellationToken: ct));

        await auditService.WriteCreateAsync(scope.Connection, scope.Transaction, nameof(HrisHoliday), entity.Id, entity, ct);
        await scope.CommitAsync(ct);

        return new HolidayDto(entity.Id, entity.HolidayDate, entity.Name, entity.HolidayType, entity.LegalEntityId, null, entity.WorkLocationId, null, entity.ReducesAnnualLeave);
    }

    public async Task<bool> HandleAsync(DeleteHolidayCommand cmd, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        await scope.Connection.ExecuteAsync(new CommandDefinition(
            "UPDATE HrisHolidays SET IsDeleted = 1, DeletedAt = @Now, DeletedBy = @Actor WHERE Id = @Id;",
            new { Now = DateTime.UtcNow, Actor = auditService.CurrentActor, cmd.Id }, scope.Transaction, cancellationToken: ct));
        await scope.CommitAsync(ct);
        return true;
    }

    // =========================================================================
    // 4. Attendance Devices (ZKTeco / Fingerspot / Webhook Registry)
    // =========================================================================
    public async Task<IReadOnlyList<AttendanceDeviceDto>> HandleAsync(GetAttendanceDevicesQuery query, CancellationToken ct = default)
    {
        await using var lease = await connectionFactory.OpenConnectionAsync(ct);
        var now = DateTime.UtcNow;
        var rows = await lease.Connection.QueryAsync<DeviceRow>(new CommandDefinition("""
            SELECT d.Id, d.SerialNumber, d.Name, d.WorkLocationId, wl.Name AS WorkLocationName,
                   d.VendorType, d.ApiKeyPrefix, d.DebounceSeconds, d.LastHeartbeatAtUtc, d.LastSyncAtUtc, d.IsActive
            FROM HrisAttendanceDevices d
            INNER JOIN HrisWorkLocations wl ON wl.Id = d.WorkLocationId
            WHERE d.IsDeleted = 0
            ORDER BY d.Name ASC;
            """, cancellationToken: ct));

        return rows.Select(r => new AttendanceDeviceDto(
            r.Id, r.SerialNumber, r.Name, r.WorkLocationId, r.WorkLocationName, r.VendorType,
            r.ApiKeyPrefix, r.DebounceSeconds, r.LastHeartbeatAtUtc, r.LastSyncAtUtc,
            r.LastHeartbeatAtUtc.HasValue && (now - r.LastHeartbeatAtUtc.Value).TotalMinutes <= 15,
            r.IsActive)).ToList();
    }

    public async Task<AttendanceDeviceCreatedDto> HandleAsync(CreateAttendanceDeviceCommand cmd, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(cmd.SerialNumber) || string.IsNullOrWhiteSpace(cmd.Name))
            throw new ValidationException("SerialNumber and Name are required.");

        var sn = cmd.SerialNumber.Trim().ToUpperInvariant();
        var plainKey = AttendanceIngestionHelper.GenerateDeviceApiKey();
        var hash = AttendanceIngestionHelper.HashApiKey(plainKey);
        var prefix = plainKey[..Math.Min(12, plainKey.Length)];

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var locName = await scope.Connection.QueryFirstOrDefaultAsync<string>(new CommandDefinition(
            "SELECT Name FROM HrisWorkLocations WHERE Id = @Id AND IsDeleted = 0;",
            new { Id = cmd.WorkLocationId }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Work location not found.");

        var dup = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM HrisAttendanceDevices WHERE UPPER(SerialNumber) = @SN AND IsDeleted = 0;",
            new { SN = sn }, scope.Transaction, cancellationToken: ct));
        if (dup > 0) throw new ConflictException($"Device serial number '{sn}' already exists.");

        var dev = new HrisAttendanceDevice
        {
            Id = Guid.NewGuid(),
            SerialNumber = sn,
            Name = cmd.Name.Trim(),
            WorkLocationId = cmd.WorkLocationId,
            VendorType = string.IsNullOrWhiteSpace(cmd.VendorType) ? "ZKTeco_ADMS" : cmd.VendorType.Trim(),
            ApiKeyHash = hash,
            ApiKeyPrefix = prefix,
            DebounceSeconds = Math.Clamp(cmd.DebounceSeconds, 0, 1800),
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            CreatedBy = auditService.CurrentActor
        };

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO HrisAttendanceDevices
                (Id, SerialNumber, Name, WorkLocationId, VendorType, ApiKeyHash, ApiKeyPrefix,
                 DebounceSeconds, IsActive, CreatedAt, CreatedBy, IsDeleted)
            VALUES
                (@Id, @SerialNumber, @Name, @WorkLocationId, @VendorType, @ApiKeyHash, @ApiKeyPrefix,
                 @DebounceSeconds, 1, @CreatedAt, @CreatedBy, 0);
            """, dev, scope.Transaction, cancellationToken: ct));

        await auditService.WriteCreateAsync(scope.Connection, scope.Transaction, nameof(HrisAttendanceDevice), dev.Id,
            new { dev.SerialNumber, dev.Name, dev.VendorType, dev.WorkLocationId }, ct);
        await scope.CommitAsync(ct);

        return new AttendanceDeviceCreatedDto(
            new AttendanceDeviceDto(dev.Id, dev.SerialNumber, dev.Name, dev.WorkLocationId, locName, dev.VendorType, dev.ApiKeyPrefix, dev.DebounceSeconds, null, null, false, true),
            plainKey);
    }

    public async Task<AttendanceDeviceCreatedDto> HandleAsync(RotateDeviceKeyCommand cmd, CancellationToken ct = default)
    {
        var plainKey = AttendanceIngestionHelper.GenerateDeviceApiKey();
        var hash = AttendanceIngestionHelper.HashApiKey(plainKey);
        var prefix = plainKey[..Math.Min(12, plainKey.Length)];

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var dev = await scope.Connection.QueryFirstOrDefaultAsync<HrisAttendanceDevice>(new CommandDefinition(
            "SELECT * FROM HrisAttendanceDevices WHERE Id = @Id AND IsDeleted = 0;",
            new { Id = cmd.DeviceId }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Attendance device not found.");

        await scope.Connection.ExecuteAsync(new CommandDefinition(
            "UPDATE HrisAttendanceDevices SET ApiKeyHash = @Hash, ApiKeyPrefix = @Prefix, UpdatedAt = @Now, UpdatedBy = @Actor WHERE Id = @Id;",
            new { Hash = hash, Prefix = prefix, Now = DateTime.UtcNow, Actor = auditService.CurrentActor, dev.Id },
            scope.Transaction, cancellationToken: ct));

        var locName = await scope.Connection.QueryFirstOrDefaultAsync<string>(new CommandDefinition(
            "SELECT Name FROM HrisWorkLocations WHERE Id = @Id;", new { Id = dev.WorkLocationId }, scope.Transaction, cancellationToken: ct)) ?? string.Empty;

        await scope.CommitAsync(ct);
        return new AttendanceDeviceCreatedDto(
            new AttendanceDeviceDto(dev.Id, dev.SerialNumber, dev.Name, dev.WorkLocationId, locName, dev.VendorType, prefix, dev.DebounceSeconds, dev.LastHeartbeatAtUtc, dev.LastSyncAtUtc, false, dev.IsActive),
            plainKey);
    }

    public async Task<bool> HandleAsync(DeleteAttendanceDeviceCommand cmd, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        await scope.Connection.ExecuteAsync(new CommandDefinition(
            "UPDATE HrisAttendanceDevices SET IsDeleted = 1, IsActive = 0, DeletedAt = @Now, DeletedBy = @Actor WHERE Id = @Id;",
            new { Now = DateTime.UtcNow, Actor = auditService.CurrentActor, Id = cmd.DeviceId }, scope.Transaction, cancellationToken: ct));
        await scope.CommitAsync(ct);
        return true;
    }

    // =========================================================================
    // 5. Hybrid Punch Ingestion (Mobile Offline + Geofence + Device API Key)
    // =========================================================================
    public async Task<PunchIngestResultDto> HandleAsync(MobilePunchCommand cmd, CancellationToken ct = default)
    {
        var results = await HandleAsync(new MobileBatchSyncCommand([cmd]), ct);
        return results[0];
    }

    public async Task<IReadOnlyList<PunchIngestResultDto>> HandleAsync(MobileBatchSyncCommand cmd, CancellationToken ct = default)
    {
        if (cmd.Punches.Count == 0)
            return [];
        if (cmd.Punches.Count > 100)
            throw new ValidationException("Maximum 100 punches per batch sync.");

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var dataScope = await scopeService.ResolveScopeAsync(scope.Connection, scope.Transaction, ct);
        if (!dataScope.EmployeeId.HasValue)
            throw new ValidationException("Your user account is not linked to an employee record.");

        var empId = dataScope.EmployeeId.Value;
        var loc = await scope.Connection.QueryFirstOrDefaultAsync<HrisWorkLocation>(new CommandDefinition("""
            SELECT wl.*
            FROM HrisEmployeeAssignments a
            INNER JOIN HrisWorkLocations wl ON wl.Id = a.WorkLocationId
            WHERE a.EmployeeId = @EmpId AND a.EffectiveTo IS NULL AND a.IsDeleted = 0;
            """, new { EmpId = empId }, scope.Transaction, cancellationToken: ct));

        var tz = loc?.TimeZone ?? "Asia/Jakarta";
        var results = new List<PunchIngestResultDto>();
        var affectedDates = new HashSet<DateOnly>();

        foreach (var p in cmd.Punches)
        {
            var eventId = string.IsNullOrWhiteSpace(p.ClientEventId) ? Guid.NewGuid().ToString("N") : p.ClientEventId.Trim();
            var exists = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition(
                "SELECT COUNT(1) FROM HrisAttendanceRawLogs WHERE ClientEventId = @EventId;",
                new { EventId = eventId }, scope.Transaction, cancellationToken: ct));
            if (exists > 0)
            {
                results.Add(new PunchIngestResultDto(eventId, "DuplicateIgnored", "Event already ingested.", null, null, null, null, []));
                continue;
            }

            var punchUtc = p.PunchTimeUtc.HasValue
                ? DateTime.SpecifyKind(p.PunchTimeUtc.Value.ToUniversalTime(), DateTimeKind.Utc)
                : DateTime.UtcNow;

            decimal? distMeters = null;
            bool? withinGeofence = null;
            var anomalies = new List<string>();

            if (p.Latitude.HasValue && p.Longitude.HasValue && loc?.Latitude is not null && loc.Longitude is not null)
            {
                distMeters = AttendanceIngestionHelper.ComputeHaversineMeters(
                    p.Latitude.Value, p.Longitude.Value, loc.Latitude.Value, loc.Longitude.Value);
                withinGeofence = distMeters.Value <= loc.GeofenceRadiusMeters;
                if (withinGeofence == false) anomalies.Add("OUTSIDE_GEOFENCE");
            }
            if (p.IsMockLocationSuspected) anomalies.Add("MOCK_GPS");

            var source = p.Latitude.HasValue || p.IsOfflineSynced ? "MobileApp" : "WebClock";
            var rawId = Guid.NewGuid();
            await scope.Connection.ExecuteAsync(new CommandDefinition("""
                INSERT INTO HrisAttendanceRawLogs
                    (Id, ClientEventId, EmployeeId, DeviceId, DevicePin, Source, PunchTimeUtc, TimeZone,
                     PunchDirection, Latitude, Longitude, GpsAccuracyMeters, DistanceMeters, IsWithinGeofence,
                     IsMockLocationSuspected, LivenessScore, PhotoReferenceUrl, IsOfflineSynced, IngestedAtUtc, Notes)
                VALUES
                    (@Id, @ClientEventId, @EmployeeId, NULL, NULL, @Source, @PunchTimeUtc, @TimeZone,
                     @PunchDirection, @Latitude, @Longitude, @GpsAccuracyMeters, @DistanceMeters, @IsWithinGeofence,
                     @IsMockLocationSuspected, @LivenessScore, @PhotoReferenceUrl, @IsOfflineSynced, @Now, @Notes);
                """,
                new
                {
                    Id = rawId, ClientEventId = eventId, EmployeeId = empId, Source = source,
                    PunchTimeUtc = punchUtc, TimeZone = tz,
                    PunchDirection = string.IsNullOrWhiteSpace(p.PunchDirection) ? "Auto" : p.PunchDirection,
                    p.Latitude, p.Longitude, p.GpsAccuracyMeters, DistanceMeters = distMeters,
                    IsWithinGeofence = withinGeofence, p.IsMockLocationSuspected, p.LivenessScore,
                    p.PhotoReferenceUrl, p.IsOfflineSynced, Now = DateTime.UtcNow, p.Notes
                }, scope.Transaction, cancellationToken: ct));

            var anchorDate = await rosterEngine.ResolveAnchorWorkDateForPunchAsync(scope.Connection, scope.Transaction, empId, punchUtc, tz, ct);
            affectedDates.Add(anchorDate);

            results.Add(new PunchIngestResultDto(eventId, "Accepted", null, rawId, anchorDate, withinGeofence, distMeters, anomalies));
        }

        foreach (var d in affectedDates)
        {
            await recalcService.RecalculateDayAsync(scope.Connection, scope.Transaction, empId, d,
                "Mobile/Web punch ingested", auditService.CurrentActor, ct);
        }

        await scope.CommitAsync(ct);
        return results;
    }

    public async Task<IReadOnlyList<PunchIngestResultDto>> HandleAsync(DeviceIngestCommand cmd, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(cmd.ApiKey))
            throw new UnauthorizedException("X-Device-Key header is required.");

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var hash = AttendanceIngestionHelper.HashApiKey(cmd.ApiKey);

        var device = await scope.Connection.QueryFirstOrDefaultAsync<HrisAttendanceDevice>(new CommandDefinition(
            "SELECT * FROM HrisAttendanceDevices WHERE ApiKeyHash = @Hash AND IsActive = 1 AND IsDeleted = 0;",
            new { Hash = hash }, scope.Transaction, cancellationToken: ct))
            ?? throw new UnauthorizedException("Invalid or inactive device API key.");

        var locTz = await scope.Connection.QueryFirstOrDefaultAsync<string>(new CommandDefinition(
            "SELECT TimeZone FROM HrisWorkLocations WHERE Id = @Id;",
            new { Id = device.WorkLocationId }, scope.Transaction, cancellationToken: ct)) ?? "Asia/Jakarta";

        var results = new List<PunchIngestResultDto>();
        var affected = new HashSet<(Guid EmpId, DateOnly WorkDate)>();
        var now = DateTime.UtcNow;

        foreach (var p in cmd.Punches)
        {
            var pin = p.DevicePin.Trim();
            var punchUtc = DateTime.SpecifyKind(p.PunchTimeUtc.ToUniversalTime(), DateTimeKind.Utc);
            var eventId = string.IsNullOrWhiteSpace(p.ClientEventId)
                ? $"DEV:{device.SerialNumber}:{pin}:{punchUtc:yyyyMMddHHmmss}"
                : p.ClientEventId.Trim();

            var exists = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition(
                "SELECT COUNT(1) FROM HrisAttendanceRawLogs WHERE ClientEventId = @EventId;",
                new { EventId = eventId }, scope.Transaction, cancellationToken: ct));
            if (exists > 0)
            {
                results.Add(new PunchIngestResultDto(eventId, "DuplicateIgnored", "Duplicate event ID.", null, null, null, null, []));
                continue;
            }

            var empId = await scope.Connection.QueryFirstOrDefaultAsync<Guid?>(new CommandDefinition(
                "SELECT Id FROM HrisEmployees WHERE AttendanceDevicePin = @Pin AND IsDeleted = 0;",
                new { Pin = pin }, scope.Transaction, cancellationToken: ct));

            if (!empId.HasValue)
            {
                results.Add(new PunchIngestResultDto(eventId, "Rejected", $"No employee mapped to PIN '{pin}'.", null, null, null, null, []));
                continue;
            }

            // Hardware debouncing
            if (device.DebounceSeconds > 0)
            {
                var winStart = punchUtc.AddSeconds(-device.DebounceSeconds);
                var winEnd = punchUtc.AddSeconds(device.DebounceSeconds);
                var nearby = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition("""
                    SELECT COUNT(1) FROM HrisAttendanceRawLogs
                    WHERE EmployeeId = @EmpId AND PunchTimeUtc >= @Start AND PunchTimeUtc <= @End;
                    """, new { EmpId = empId.Value, Start = winStart, End = winEnd }, scope.Transaction, cancellationToken: ct));
                if (nearby > 0)
                {
                    results.Add(new PunchIngestResultDto(eventId, "Debounced", $"Ignored duplicate punch within {device.DebounceSeconds}s.", null, null, null, null, []));
                    continue;
                }
            }

            var rawId = Guid.NewGuid();
            await scope.Connection.ExecuteAsync(new CommandDefinition("""
                INSERT INTO HrisAttendanceRawLogs
                    (Id, ClientEventId, EmployeeId, DeviceId, DevicePin, Source, PunchTimeUtc, TimeZone,
                     PunchDirection, IsMockLocationSuspected, IsOfflineSynced, IngestedAtUtc, Notes)
                VALUES
                    (@Id, @ClientEventId, @EmployeeId, @DeviceId, @DevicePin, 'BiometricDevice', @PunchTimeUtc, @TimeZone,
                     @PunchDirection, 0, 0, @Now, @Notes);
                """,
                new
                {
                    Id = rawId, ClientEventId = eventId, EmployeeId = empId.Value, DeviceId = device.Id,
                    DevicePin = pin, PunchTimeUtc = punchUtc, TimeZone = locTz,
                    PunchDirection = string.IsNullOrWhiteSpace(p.PunchDirection) ? "Auto" : p.PunchDirection,
                    Now = now, Notes = $"Synced from {device.Name} ({device.VendorType})"
                }, scope.Transaction, cancellationToken: ct));

            var anchorDate = await rosterEngine.ResolveAnchorWorkDateForPunchAsync(scope.Connection, scope.Transaction, empId.Value, punchUtc, locTz, ct);
            affected.Add((empId.Value, anchorDate));
            results.Add(new PunchIngestResultDto(eventId, "Accepted", null, rawId, anchorDate, true, 0m, []));
        }

        await scope.Connection.ExecuteAsync(new CommandDefinition(
            "UPDATE HrisAttendanceDevices SET LastSyncAtUtc = @Now, LastHeartbeatAtUtc = @Now WHERE Id = @Id;",
            new { Now = now, device.Id }, scope.Transaction, cancellationToken: ct));

        foreach (var (empId, date) in affected)
        {
            await recalcService.RecalculateDayAsync(scope.Connection, scope.Transaction, empId, date,
                $"Biometric sync ({device.SerialNumber})", $"DEVICE:{device.SerialNumber}", ct);
        }

        await scope.CommitAsync(ct);
        return results;
    }

    public async Task<bool> HandleAsync(DeviceHeartbeatCommand cmd, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(cmd.ApiKey))
            throw new UnauthorizedException("X-Device-Key header is required.");

        await using var lease = await connectionFactory.OpenConnectionAsync(ct);
        var hash = AttendanceIngestionHelper.HashApiKey(cmd.ApiKey);
        var affected = await lease.Connection.ExecuteAsync(new CommandDefinition(
            "UPDATE HrisAttendanceDevices SET LastHeartbeatAtUtc = @Now WHERE ApiKeyHash = @Hash AND IsActive = 1 AND IsDeleted = 0;",
            new { Now = DateTime.UtcNow, Hash = hash }, cancellationToken: ct));
        if (affected == 0)
            throw new UnauthorizedException("Invalid or inactive device API key.");
        return true;
    }

    // =========================================================================
    // 6. Raw Logs, Daily Summaries, Recalculate, Payroll Lock & Inspector
    // =========================================================================
    public async Task<PagedResponse<RawLogItemDto>> HandleAsync(GetRawLogsQuery query, CancellationToken ct = default)
    {
        await using var lease = await connectionFactory.OpenConnectionAsync(ct);
        var dataScope = await scopeService.ResolveScopeAsync(lease.Connection, null, ct);

        var rows = (await lease.Connection.QueryAsync<RawLogJoinedRow>(new CommandDefinition("""
            SELECT r.Id, r.ClientEventId, r.EmployeeId, e.EmployeeNumber, e.FullName AS EmployeeName,
                   d.Name AS DeviceName, r.Source, r.PunchTimeUtc, r.TimeZone, r.PunchDirection,
                   r.Latitude, r.Longitude, r.DistanceMeters, r.IsWithinGeofence, r.IsMockLocationSuspected,
                   r.LivenessScore, r.IsOfflineSynced, r.IngestedAtUtc, r.Notes,
                   a.LegalEntityId, o.HierarchyPath, a.DirectManagerEmployeeId, a.MatrixManagerEmployeeId
            FROM HrisAttendanceRawLogs r
            INNER JOIN HrisEmployees e ON e.Id = r.EmployeeId
            LEFT JOIN HrisAttendanceDevices d ON d.Id = r.DeviceId
            LEFT JOIN HrisEmployeeAssignments a ON a.EmployeeId = e.Id AND a.EffectiveTo IS NULL AND a.IsDeleted = 0
            LEFT JOIN HrisOrgUnits o ON o.Id = a.OrgUnitId
            ORDER BY r.PunchTimeUtc DESC;
            """, cancellationToken: ct)))
            .Where(r => scopeService.CanAccessEmployee(dataScope, r.EmployeeId, r.LegalEntityId, r.HierarchyPath, r.DirectManagerEmployeeId, r.MatrixManagerEmployeeId))
            .Where(r => !query.EmployeeId.HasValue || r.EmployeeId == query.EmployeeId)
            .ToList();

        if (query.FromDate.HasValue)
            rows = rows.Where(r => DateOnly.FromDateTime(r.PunchTimeUtc) >= query.FromDate.Value).ToList();
        if (query.ToDate.HasValue)
            rows = rows.Where(r => DateOnly.FromDateTime(r.PunchTimeUtc) <= query.ToDate.Value).ToList();

        var page = query.Page < 1 ? 1 : query.Page;
        var pageSize = Math.Clamp(query.PageSize, 1, 100);
        return new PagedResponse<RawLogItemDto>
        {
            Items = rows.Skip((page - 1) * pageSize).Take(pageSize).Select(MapRawLog).ToList(),
            Page = page,
            PageSize = pageSize,
            TotalCount = rows.Count
        };
    }

    public async Task<DailyAttendanceListResultDto> HandleAsync(GetDailySummariesQuery query, CancellationToken ct = default)
    {
        await using var lease = await connectionFactory.OpenConnectionAsync(ct);
        var dataScope = await scopeService.ResolveScopeAsync(lease.Connection, null, ct);

        var rows = (await lease.Connection.QueryAsync<DailyJoinedRow>(new CommandDefinition("""
            SELECT s.Id, s.EmployeeId, e.EmployeeNumber, e.FullName AS EmployeeName, o.Name AS OrgUnitName,
                   s.WorkDate, sh.Code AS ShiftCode, sh.Name AS ShiftName, s.DayType,
                   s.PlannedStartUtc, s.PlannedEndUtc, s.ActualCheckInUtc, s.ActualCheckOutUtc,
                   s.LateMinutes, s.EarlyLeaveMinutes, s.WorkedMinutes, s.BreakMinutes,
                   s.ApprovedOvertimeMinutes, s.OvertimeIndexUnits, s.OvertimeMealAllowanceEligible,
                   s.ToilEarnedHours, s.AttendanceStatus, s.AnomalyFlagsJson, s.IsLockedForPayroll,
                   a.LegalEntityId, a.OrgUnitId, a.WorkLocationId, o.HierarchyPath,
                   a.DirectManagerEmployeeId, a.MatrixManagerEmployeeId
            FROM HrisAttendanceDailySummaries s
            INNER JOIN HrisEmployees e ON e.Id = s.EmployeeId AND e.IsDeleted = 0
            LEFT JOIN HrisShiftDefinitions sh ON sh.Id = s.ShiftDefinitionId
            LEFT JOIN HrisEmployeeAssignments a ON a.EmployeeId = e.Id AND a.EffectiveTo IS NULL AND a.IsDeleted = 0
            LEFT JOIN HrisOrgUnits o ON o.Id = a.OrgUnitId
            WHERE s.WorkDate >= @From AND s.WorkDate <= @To
            ORDER BY s.WorkDate DESC, e.EmployeeNumber ASC;
            """, new { From = query.FromDate, To = query.ToDate }, cancellationToken: ct)))
            .Where(r => scopeService.CanAccessEmployee(dataScope, r.EmployeeId, r.LegalEntityId, r.HierarchyPath, r.DirectManagerEmployeeId, r.MatrixManagerEmployeeId))
            .Where(r => !query.EmployeeId.HasValue || r.EmployeeId == query.EmployeeId)
            .Where(r => !query.OrgUnitId.HasValue || r.OrgUnitId == query.OrgUnitId)
            .Where(r => !query.WorkLocationId.HasValue || r.WorkLocationId == query.WorkLocationId)
            .ToList();

        var counts = new AttendanceStatusCountsDto(
            Total: rows.Count,
            Present: rows.Count(r => r.AttendanceStatus == "Present"),
            Late: rows.Count(r => r.AttendanceStatus == "Late"),
            Absent: rows.Count(r => r.AttendanceStatus == "Absent"),
            OnLeave: rows.Count(r => r.AttendanceStatus == "OnLeave"),
            Incomplete: rows.Count(r => r.AttendanceStatus == "IncompletePunch"),
            Anomalies: rows.Count(r => !string.IsNullOrWhiteSpace(r.AnomalyFlagsJson)));

        IEnumerable<DailyJoinedRow> filtered = rows;
        if (!string.IsNullOrWhiteSpace(query.Status))
            filtered = filtered.Where(r => r.AttendanceStatus.Equals(query.Status.Trim(), StringComparison.OrdinalIgnoreCase));

        var materialized = filtered.ToList();
        var page = query.Page < 1 ? 1 : query.Page;
        var pageSize = Math.Clamp(query.PageSize, 1, 100);

        return new DailyAttendanceListResultDto(
            new PagedResponse<DailySummaryDto>
            {
                Items = materialized.Skip((page - 1) * pageSize).Take(pageSize).Select(MapDaily).ToList(),
                Page = page,
                PageSize = pageSize,
                TotalCount = materialized.Count
            },
            counts);
    }

    public async Task<int> HandleAsync(RecalculateAttendanceCommand cmd, CancellationToken ct = default)
    {
        if (cmd.ToDate < cmd.FromDate || (cmd.ToDate.DayNumber - cmd.FromDate.DayNumber) > 62)
            throw new ValidationException("Recalculation range must be between 1 and 62 days.");

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var empIds = cmd.EmployeeId.HasValue
            ? [cmd.EmployeeId.Value]
            : (await scope.Connection.QueryAsync<Guid>(new CommandDefinition(
                "SELECT Id FROM HrisEmployees WHERE IsDeleted = 0 AND EmploymentStatus IN ('Active', 'Probation');",
                transaction: scope.Transaction, cancellationToken: ct))).ToList();

        int count = 0;
        var actor = auditService.CurrentActor;
        var reason = string.IsNullOrWhiteSpace(cmd.Reason) ? "Manual recalculation" : cmd.Reason.Trim();

        foreach (var empId in empIds)
        {
            for (var d = cmd.FromDate; d <= cmd.ToDate; d = d.AddDays(1))
            {
                await recalcService.RecalculateDayAsync(scope.Connection, scope.Transaction, empId, d, reason, actor, ct);
                count++;
            }
        }

        await scope.CommitAsync(ct);
        return count;
    }

    public async Task<int> HandleAsync(LockAttendancePeriodCommand cmd, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var where = "WorkDate >= @From AND WorkDate <= @To AND IsLockedForPayroll = 0";
        if (cmd.EmployeeId.HasValue) where += " AND EmployeeId = @EmpId";

        var affected = await scope.Connection.ExecuteAsync(new CommandDefinition(
            $"UPDATE HrisAttendanceDailySummaries SET IsLockedForPayroll = 1, LockedAtUtc = @Now WHERE {where};",
            new { From = cmd.FromDate, To = cmd.ToDate, EmpId = cmd.EmployeeId, Now = DateTime.UtcNow },
            scope.Transaction, cancellationToken: ct));

        await scope.CommitAsync(ct);
        return affected;
    }

    public async Task<DailyInspectorDto> HandleAsync(GetDailyInspectorQuery query, CancellationToken ct = default)
    {
        await using var lease = await connectionFactory.OpenConnectionAsync(ct);
        var summaryRow = await lease.Connection.QueryFirstOrDefaultAsync<DailyJoinedRow>(new CommandDefinition("""
            SELECT s.Id, s.EmployeeId, e.EmployeeNumber, e.FullName AS EmployeeName, o.Name AS OrgUnitName,
                   s.WorkDate, sh.Code AS ShiftCode, sh.Name AS ShiftName, s.DayType,
                   s.PlannedStartUtc, s.PlannedEndUtc, s.ActualCheckInUtc, s.ActualCheckOutUtc,
                   s.LateMinutes, s.EarlyLeaveMinutes, s.WorkedMinutes, s.BreakMinutes,
                   s.ApprovedOvertimeMinutes, s.OvertimeIndexUnits, s.OvertimeMealAllowanceEligible,
                   s.ToilEarnedHours, s.AttendanceStatus, s.AnomalyFlagsJson, s.IsLockedForPayroll
            FROM HrisAttendanceDailySummaries s
            INNER JOIN HrisEmployees e ON e.Id = s.EmployeeId
            LEFT JOIN HrisShiftDefinitions sh ON sh.Id = s.ShiftDefinitionId
            LEFT JOIN HrisEmployeeAssignments a ON a.EmployeeId = e.Id AND a.EffectiveTo IS NULL AND a.IsDeleted = 0
            LEFT JOIN HrisOrgUnits o ON o.Id = a.OrgUnitId
            WHERE s.EmployeeId = @EmpId AND s.WorkDate = @Date;
            """, new { EmpId = query.EmployeeId, Date = query.WorkDate }, cancellationToken: ct));

        var rawStart = query.WorkDate.ToDateTime(TimeOnly.MinValue).AddHours(-12);
        var rawEnd = query.WorkDate.AddDays(1).ToDateTime(TimeOnly.MaxValue).AddHours(12);
        var logs = (await lease.Connection.QueryAsync<RawLogJoinedRow>(new CommandDefinition("""
            SELECT r.Id, r.ClientEventId, r.EmployeeId, e.EmployeeNumber, e.FullName AS EmployeeName,
                   d.Name AS DeviceName, r.Source, r.PunchTimeUtc, r.TimeZone, r.PunchDirection,
                   r.Latitude, r.Longitude, r.DistanceMeters, r.IsWithinGeofence, r.IsMockLocationSuspected,
                   r.LivenessScore, r.IsOfflineSynced, r.IngestedAtUtc, r.Notes
            FROM HrisAttendanceRawLogs r
            INNER JOIN HrisEmployees e ON e.Id = r.EmployeeId
            LEFT JOIN HrisAttendanceDevices d ON d.Id = r.DeviceId
            WHERE r.EmployeeId = @EmpId AND r.PunchTimeUtc >= @Start AND r.PunchTimeUtc <= @End
            ORDER BY r.PunchTimeUtc ASC;
            """, new { EmpId = query.EmployeeId, Start = rawStart, End = rawEnd }, cancellationToken: ct))).Select(MapRawLog).ToList();

        var deltas = (await lease.Connection.QueryAsync<HrisAttendanceDeltaAdjustment>(new CommandDefinition("""
            SELECT * FROM HrisAttendanceDeltaAdjustments
            WHERE EmployeeId = @EmpId AND WorkDate = @Date
            ORDER BY CreatedAtUtc DESC;
            """, new { EmpId = query.EmployeeId, Date = query.WorkDate }, cancellationToken: ct)))
            .Select(d => new AttendanceDeltaAdjustmentDto(
                d.Id, d.WorkDate, d.DeltaWorkedMinutes, d.DeltaLateMinutes, d.DeltaOvertimeIndexUnits,
                d.DeltaToilEarnedHours, d.PreviousStatus, d.NewStatus, d.Reason, d.CreatedAtUtc, d.CreatedBy))
            .ToList();

        return new DailyInspectorDto(summaryRow is null ? null : MapDaily(summaryRow), logs, deltas);
    }

    // =========================================================================
    // 7. Attendance Corrections (ApprovableEntity)
    // =========================================================================
    public async Task<PagedResponse<AttendanceCorrectionDto>> HandleAsync(GetAttendanceCorrectionsQuery query, CancellationToken ct = default)
    {
        await using var lease = await connectionFactory.OpenConnectionAsync(ct);
        var actor = await workflowService.GetCurrentActorAsync(lease.Connection, null, ct);
        var dataScope = await scopeService.ResolveScopeAsync(lease.Connection, null, ct);

        var rows = (await lease.Connection.QueryAsync<CorrectionRow>(new CommandDefinition("""
            SELECT c.*, e.EmployeeNumber, e.FullName AS EmployeeName,
                   a.LegalEntityId, o.HierarchyPath, a.DirectManagerEmployeeId, a.MatrixManagerEmployeeId
            FROM HrisAttendanceCorrections c
            INNER JOIN HrisEmployees e ON e.Id = c.EmployeeId
            LEFT JOIN HrisEmployeeAssignments a ON a.EmployeeId = e.Id AND a.EffectiveTo IS NULL AND a.IsDeleted = 0
            LEFT JOIN HrisOrgUnits o ON o.Id = a.OrgUnitId
            WHERE c.IsDeleted = 0
            ORDER BY c.CreatedAt DESC;
            """, cancellationToken: ct)))
            .Where(r => scopeService.CanAccessEmployee(dataScope, r.EmployeeId, r.LegalEntityId, r.HierarchyPath, r.DirectManagerEmployeeId, r.MatrixManagerEmployeeId))
            .Where(r => !query.Status.HasValue || r.ApprovalStatus == query.Status.Value)
            .ToList();

        var instIds = rows.Where(r => r.ApprovalInstanceId.HasValue).Select(r => r.ApprovalInstanceId!.Value).ToArray();
        var canMap = await workflowService.ComputeCanApproveMapAsync(lease.Connection, null, actor, instIds, ct);

        var page = query.Page < 1 ? 1 : query.Page;
        var pageSize = Math.Clamp(query.PageSize, 1, 100);
        return new PagedResponse<AttendanceCorrectionDto>
        {
            Items = rows.Skip((page - 1) * pageSize).Take(pageSize).Select(r => new AttendanceCorrectionDto(
                r.Id, r.DocumentNumber, r.EmployeeId, r.EmployeeNumber, r.EmployeeName, r.WorkDate,
                r.RequestedCheckInUtc, r.RequestedCheckOutUtc, r.Reason, r.ApprovalStatus,
                r.CurrentStepOrder, r.TotalSteps, r.ApprovalInstanceId, r.StatusRemarks,
                r.ApprovalStatus == ApprovalStatus.Pending && r.ApprovalInstanceId.HasValue && canMap.GetValueOrDefault(r.ApprovalInstanceId.Value))).ToList(),
            Page = page,
            PageSize = pageSize,
            TotalCount = rows.Count
        };
    }

    public async Task<AttendanceCorrectionDto> HandleAsync(CreateAttendanceCorrectionCommand cmd, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(cmd.Reason))
            throw new ValidationException("Correction reason is required.");

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var dataScope = await scopeService.ResolveScopeAsync(scope.Connection, scope.Transaction, ct);
        var empId = cmd.EmployeeId ?? dataScope.EmployeeId
            ?? throw new ValidationException("EmployeeId is required.");

        var emp = await scope.Connection.QueryFirstOrDefaultAsync<HrisEmployee>(new CommandDefinition(
            "SELECT * FROM HrisEmployees WHERE Id = @Id AND IsDeleted = 0;",
            new { Id = empId }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Employee not found.");

        var count = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM HrisAttendanceCorrections;", transaction: scope.Transaction, cancellationToken: ct));

        var corr = new HrisAttendanceCorrection
        {
            Id = Guid.NewGuid(),
            DocumentNumber = $"AC-{DateTime.UtcNow:yyyyMM}-{count + 1:D4}",
            EmployeeId = empId,
            WorkDate = cmd.WorkDate,
            RequestedCheckInUtc = cmd.RequestedCheckInUtc?.ToUniversalTime(),
            RequestedCheckOutUtc = cmd.RequestedCheckOutUtc?.ToUniversalTime(),
            Reason = cmd.Reason.Trim(),
            EvidenceUrl = cmd.EvidenceUrl?.Trim(),
            ApprovalStatus = ApprovalStatus.Draft,
            CreatedAt = DateTime.UtcNow,
            CreatedBy = auditService.CurrentActor
        };

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO HrisAttendanceCorrections
                (Id, DocumentNumber, EmployeeId, WorkDate, RequestedCheckInUtc, RequestedCheckOutUtc,
                 Reason, EvidenceUrl, ApprovalStatus, CurrentStepOrder, TotalSteps, CreatedAt, CreatedBy, IsDeleted)
            VALUES
                (@Id, @DocumentNumber, @EmployeeId, @WorkDate, @RequestedCheckInUtc, @RequestedCheckOutUtc,
                 @Reason, @EvidenceUrl, @ApprovalStatus, 0, 0, @CreatedAt, @CreatedBy, 0);
            """, corr, scope.Transaction, cancellationToken: ct));

        if (cmd.SubmitImmediately)
        {
            await SubmitCorrectionCoreAsync(scope.Connection, scope.Transaction, corr, emp.FullName, ct);
        }

        var canApprove = false;
        if (corr.ApprovalStatus == ApprovalStatus.Pending && corr.ApprovalInstanceId.HasValue)
        {
            var actor = await workflowService.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
            var map = await workflowService.ComputeCanApproveMapAsync(scope.Connection, scope.Transaction, actor, [corr.ApprovalInstanceId.Value], ct);
            canApprove = map.GetValueOrDefault(corr.ApprovalInstanceId.Value);
        }

        await scope.CommitAsync(ct);
        return new AttendanceCorrectionDto(
            corr.Id, corr.DocumentNumber, corr.EmployeeId, emp.EmployeeNumber, emp.FullName, corr.WorkDate,
            corr.RequestedCheckInUtc, corr.RequestedCheckOutUtc, corr.Reason, corr.ApprovalStatus,
            corr.CurrentStepOrder, corr.TotalSteps, corr.ApprovalInstanceId, corr.StatusRemarks, canApprove);
    }

    public async Task<AttendanceCorrectionDto> HandleAsync(SubmitAttendanceCorrectionCommand cmd, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var corr = await scope.Connection.QueryFirstOrDefaultAsync<HrisAttendanceCorrection>(new CommandDefinition(
            "SELECT * FROM HrisAttendanceCorrections WHERE Id = @Id AND IsDeleted = 0;",
            new { cmd.Id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Attendance correction not found.");

        var emp = await scope.Connection.QueryFirstAsync<HrisEmployee>(new CommandDefinition(
            "SELECT * FROM HrisEmployees WHERE Id = @Id;", new { Id = corr.EmployeeId }, scope.Transaction, cancellationToken: ct));

        await SubmitCorrectionCoreAsync(scope.Connection, scope.Transaction, corr, emp.FullName, ct);
        await scope.CommitAsync(ct);

        return new AttendanceCorrectionDto(
            corr.Id, corr.DocumentNumber, corr.EmployeeId, emp.EmployeeNumber, emp.FullName, corr.WorkDate,
            corr.RequestedCheckInUtc, corr.RequestedCheckOutUtc, corr.Reason, corr.ApprovalStatus,
            corr.CurrentStepOrder, corr.TotalSteps, corr.ApprovalInstanceId, corr.StatusRemarks, false);
    }

    public async Task<AttendanceCorrectionDto> HandleAsync(ActOnAttendanceCorrectionCommand cmd, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var corr = await scope.Connection.QueryFirstOrDefaultAsync<HrisAttendanceCorrection>(new CommandDefinition(
            "SELECT * FROM HrisAttendanceCorrections WHERE Id = @Id AND IsDeleted = 0;",
            new { cmd.Id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Attendance correction not found.");

        if (!corr.ApprovalInstanceId.HasValue)
            throw new ConflictException("Correction has not been submitted yet.");

        if (cmd.Decision.Equals("APPROVE", StringComparison.OrdinalIgnoreCase))
            await workflowService.ApproveAsync(scope.Connection, scope.Transaction, corr.ApprovalInstanceId.Value, corr, cmd.Comments, ct);
        else if (cmd.Decision.Equals("REJECT", StringComparison.OrdinalIgnoreCase))
            await workflowService.RejectAsync(scope.Connection, scope.Transaction, corr.ApprovalInstanceId.Value, corr, cmd.Comments ?? string.Empty, ct);
        else
            throw new ValidationException("Decision must be 'APPROVE' or 'REJECT'.");

        await UpdateCorrectionApprovalStateAsync(scope.Connection, scope.Transaction, corr, ct);

        if (corr.ApprovalStatus == ApprovalStatus.Approved)
            await ApplyApprovedCorrectionAsync(scope.Connection, scope.Transaction, corr, ct);

        var emp = await scope.Connection.QueryFirstAsync<HrisEmployee>(new CommandDefinition(
            "SELECT * FROM HrisEmployees WHERE Id = @Id;", new { Id = corr.EmployeeId }, scope.Transaction, cancellationToken: ct));
        await scope.CommitAsync(ct);

        return new AttendanceCorrectionDto(
            corr.Id, corr.DocumentNumber, corr.EmployeeId, emp.EmployeeNumber, emp.FullName, corr.WorkDate,
            corr.RequestedCheckInUtc, corr.RequestedCheckOutUtc, corr.Reason, corr.ApprovalStatus,
            corr.CurrentStepOrder, corr.TotalSteps, corr.ApprovalInstanceId, corr.StatusRemarks, false);
    }

    private async Task SubmitCorrectionCoreAsync(IDbConnection conn, IDbTransaction tx, HrisAttendanceCorrection corr, string empName, CancellationToken ct)
    {
        var summary = $"{empName} · {corr.WorkDate:yyyy-MM-dd} · {corr.Reason}";
        await workflowService.SubmitAsync(conn, tx, corr, CorrectionMenuCode, $"Attendance Correction ({corr.WorkDate:yyyy-MM-dd})", summary, corr.Reason, ct);
        await UpdateCorrectionApprovalStateAsync(conn, tx, corr, ct);
        if (corr.ApprovalStatus == ApprovalStatus.Approved)
            await ApplyApprovedCorrectionAsync(conn, tx, corr, ct);
    }

    private async Task ApplyApprovedCorrectionAsync(IDbConnection conn, IDbTransaction tx, HrisAttendanceCorrection corr, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        if (corr.RequestedCheckInUtc.HasValue)
        {
            await conn.ExecuteAsync(new CommandDefinition("""
                INSERT INTO HrisAttendanceRawLogs
                    (Id, ClientEventId, EmployeeId, Source, PunchTimeUtc, TimeZone, PunchDirection,
                     IsMockLocationSuspected, IsOfflineSynced, IngestedAtUtc, Notes)
                VALUES
                    (@Id, @EventId, @EmpId, 'ManualCorrection', @Time, 'Asia/Jakarta', 'In', 0, 0, @Now, @Notes);
                """,
                new { Id = Guid.NewGuid(), EventId = $"CORR-IN:{corr.Id:N}", EmpId = corr.EmployeeId, Time = corr.RequestedCheckInUtc.Value, Now = now, Notes = $"Approved correction {corr.DocumentNumber}" },
                tx, cancellationToken: ct));
        }
        if (corr.RequestedCheckOutUtc.HasValue)
        {
            await conn.ExecuteAsync(new CommandDefinition("""
                INSERT INTO HrisAttendanceRawLogs
                    (Id, ClientEventId, EmployeeId, Source, PunchTimeUtc, TimeZone, PunchDirection,
                     IsMockLocationSuspected, IsOfflineSynced, IngestedAtUtc, Notes)
                VALUES
                    (@Id, @EventId, @EmpId, 'ManualCorrection', @Time, 'Asia/Jakarta', 'Out', 0, 0, @Now, @Notes);
                """,
                new { Id = Guid.NewGuid(), EventId = $"CORR-OUT:{corr.Id:N}", EmpId = corr.EmployeeId, Time = corr.RequestedCheckOutUtc.Value, Now = now, Notes = $"Approved correction {corr.DocumentNumber}" },
                tx, cancellationToken: ct));
        }

        await recalcService.RecalculateDayAsync(conn, tx, corr.EmployeeId, corr.WorkDate,
            $"Approved correction {corr.DocumentNumber}", auditService.CurrentActor, ct);
    }

    private static Task UpdateCorrectionApprovalStateAsync(IDbConnection conn, IDbTransaction tx, HrisAttendanceCorrection corr, CancellationToken ct) =>
        conn.ExecuteAsync(new CommandDefinition("""
            UPDATE HrisAttendanceCorrections
            SET ApprovalStatus = @ApprovalStatus, CurrentStepOrder = @CurrentStepOrder, TotalSteps = @TotalSteps,
                ApprovalInstanceId = @ApprovalInstanceId, SubmittedAt = @SubmittedAt, SubmittedBy = @SubmittedBy,
                FinalizedAt = @FinalizedAt, FinalizedBy = @FinalizedBy, StatusRemarks = @StatusRemarks
            WHERE Id = @Id;
            """, corr, tx, cancellationToken: ct));

    // =========================================================================
    // Helpers
    // =========================================================================
    private static async Task<IReadOnlyList<WorkScheduleDto>> LoadWorkSchedulesAsync(IDbConnection conn, IDbTransaction? tx, CancellationToken ct)
    {
        var scheds = (await conn.QueryAsync<SchedRow>(new CommandDefinition("""
            SELECT s.*, p.Name AS OvertimePolicyName
            FROM HrisWorkSchedules s
            LEFT JOIN HrisOvertimePolicies p ON p.Id = s.OvertimePolicyId AND p.IsDeleted = 0
            WHERE s.IsDeleted = 0
            ORDER BY s.Name ASC;
            """, transaction: tx, cancellationToken: ct))).ToList();

        var days = (await conn.QueryAsync<SchedDayRow>(new CommandDefinition("""
            SELECT d.WorkScheduleId, d.DayIndex, d.DayType, d.ShiftDefinitionId,
                   sh.Code AS ShiftCode, sh.Name AS ShiftName, sh.ColorHex
            FROM HrisWorkScheduleDays d
            LEFT JOIN HrisShiftDefinitions sh ON sh.Id = d.ShiftDefinitionId
            ORDER BY d.DayIndex ASC;
            """, transaction: tx, cancellationToken: ct)))
            .GroupBy(x => x.WorkScheduleId)
            .ToDictionary(g => g.Key, g => g.Select(d => new WorkScheduleDayDto(d.DayIndex, d.DayType, d.ShiftDefinitionId, d.ShiftCode, d.ShiftName, d.ColorHex)).ToList());

        return scheds.Select(s => new WorkScheduleDto(
            s.Id, s.Code, s.Name, s.WorkWeekType, s.CycleLengthDays, s.ReferenceAnchorDate,
            s.OvertimePolicyId, s.OvertimePolicyName, s.IsActive,
            days.GetValueOrDefault(s.Id) ?? [])).ToList();
    }

    private static ShiftDefinitionDto MapShift(HrisShiftDefinition s) => new(
        s.Id, s.Code, s.Name, s.ShiftMode, s.StartTime, s.EndTime, s.IsCrossMidnight,
        s.CoreStartTime, s.CoreEndTime, s.RequiredWorkMinutes, s.BreakMinutes,
        s.AutoDeductBreakAfterMinutes, s.CheckInWindowBeforeMinutes, s.CheckOutWindowAfterMinutes,
        s.LateGraceMinutes, s.EarlyLeaveGraceMinutes, s.HalfDayThresholdMinutes,
        s.IsNightShift, s.ColorHex, s.IsActive);

    private static RawLogItemDto MapRawLog(RawLogJoinedRow r) => new(
        r.Id, r.ClientEventId, r.EmployeeId, r.EmployeeNumber, r.EmployeeName, r.DeviceName,
        r.Source, r.PunchTimeUtc, r.TimeZone, r.PunchDirection, r.Latitude, r.Longitude,
        r.DistanceMeters, r.IsWithinGeofence, r.IsMockLocationSuspected, r.LivenessScore,
        r.IsOfflineSynced, r.IngestedAtUtc, r.Notes);

    private static DailySummaryDto MapDaily(DailyJoinedRow r)
    {
        IReadOnlyList<string> flags = [];
        if (!string.IsNullOrWhiteSpace(r.AnomalyFlagsJson))
        {
            try { flags = JsonSerializer.Deserialize<List<string>>(r.AnomalyFlagsJson) ?? []; } catch { }
        }
        return new DailySummaryDto(
            r.Id, r.EmployeeId, r.EmployeeNumber, r.EmployeeName, r.OrgUnitName, r.WorkDate,
            r.ShiftCode, r.ShiftName, r.DayType, r.PlannedStartUtc, r.PlannedEndUtc,
            r.ActualCheckInUtc, r.ActualCheckOutUtc, r.LateMinutes, r.EarlyLeaveMinutes,
            r.WorkedMinutes, r.BreakMinutes, r.ApprovedOvertimeMinutes, r.OvertimeIndexUnits,
            r.OvertimeMealAllowanceEligible, r.ToilEarnedHours, r.AttendanceStatus, flags, r.IsLockedForPayroll);
    }

    private sealed class SchedRow
    {
        public Guid Id { get; init; }
        public string Code { get; init; } = string.Empty;
        public string Name { get; init; } = string.Empty;
        public string WorkWeekType { get; init; } = "FiveDay40h";
        public int CycleLengthDays { get; init; }
        public DateOnly ReferenceAnchorDate { get; init; }
        public Guid? OvertimePolicyId { get; init; }
        public string? OvertimePolicyName { get; init; }
        public bool IsActive { get; init; }
    }

    private sealed class SchedDayRow
    {
        public Guid WorkScheduleId { get; init; }
        public int DayIndex { get; init; }
        public string DayType { get; init; } = string.Empty;
        public Guid? ShiftDefinitionId { get; init; }
        public string? ShiftCode { get; init; }
        public string? ShiftName { get; init; }
        public string? ColorHex { get; init; }
    }

    private sealed class ScopedEmpRow
    {
        public Guid Id { get; init; }
        public string EmployeeNumber { get; init; } = string.Empty;
        public string FullName { get; init; } = string.Empty;
        public Guid? LegalEntityId { get; init; }
        public Guid? OrgUnitId { get; init; }
        public string? OrgUnitName { get; init; }
        public string? HierarchyPath { get; init; }
        public Guid? DirectManagerEmployeeId { get; init; }
        public Guid? MatrixManagerEmployeeId { get; init; }
    }

    private sealed class HolidayRow
    {
        public Guid Id { get; init; }
        public DateOnly HolidayDate { get; init; }
        public string Name { get; init; } = string.Empty;
        public string HolidayType { get; init; } = string.Empty;
        public Guid? LegalEntityId { get; init; }
        public string? LegalEntityName { get; init; }
        public Guid? WorkLocationId { get; init; }
        public string? WorkLocationName { get; init; }
        public bool ReducesAnnualLeave { get; init; }
    }

    private sealed class DeviceRow
    {
        public Guid Id { get; init; }
        public string SerialNumber { get; init; } = string.Empty;
        public string Name { get; init; } = string.Empty;
        public Guid WorkLocationId { get; init; }
        public string WorkLocationName { get; init; } = string.Empty;
        public string VendorType { get; init; } = string.Empty;
        public string ApiKeyPrefix { get; init; } = string.Empty;
        public int DebounceSeconds { get; init; }
        public DateTime? LastHeartbeatAtUtc { get; init; }
        public DateTime? LastSyncAtUtc { get; init; }
        public bool IsActive { get; init; }
    }

    private sealed class RawLogJoinedRow
    {
        public Guid Id { get; init; }
        public string ClientEventId { get; init; } = string.Empty;
        public Guid EmployeeId { get; init; }
        public string EmployeeNumber { get; init; } = string.Empty;
        public string EmployeeName { get; init; } = string.Empty;
        public string? DeviceName { get; init; }
        public string Source { get; init; } = string.Empty;
        public DateTime PunchTimeUtc { get; init; }
        public string TimeZone { get; init; } = string.Empty;
        public string PunchDirection { get; init; } = string.Empty;
        public decimal? Latitude { get; init; }
        public decimal? Longitude { get; init; }
        public decimal? DistanceMeters { get; init; }
        public bool? IsWithinGeofence { get; init; }
        public bool IsMockLocationSuspected { get; init; }
        public decimal? LivenessScore { get; init; }
        public bool IsOfflineSynced { get; init; }
        public DateTime IngestedAtUtc { get; init; }
        public string? Notes { get; init; }
        public Guid? LegalEntityId { get; init; }
        public string? HierarchyPath { get; init; }
        public Guid? DirectManagerEmployeeId { get; init; }
        public Guid? MatrixManagerEmployeeId { get; init; }
    }

    private sealed class DailyJoinedRow
    {
        public Guid Id { get; init; }
        public Guid EmployeeId { get; init; }
        public string EmployeeNumber { get; init; } = string.Empty;
        public string EmployeeName { get; init; } = string.Empty;
        public string? OrgUnitName { get; init; }
        public DateOnly WorkDate { get; init; }
        public string? ShiftCode { get; init; }
        public string? ShiftName { get; init; }
        public string DayType { get; init; } = string.Empty;
        public DateTime? PlannedStartUtc { get; init; }
        public DateTime? PlannedEndUtc { get; init; }
        public DateTime? ActualCheckInUtc { get; init; }
        public DateTime? ActualCheckOutUtc { get; init; }
        public int LateMinutes { get; init; }
        public int EarlyLeaveMinutes { get; init; }
        public int WorkedMinutes { get; init; }
        public int BreakMinutes { get; init; }
        public int ApprovedOvertimeMinutes { get; init; }
        public decimal OvertimeIndexUnits { get; init; }
        public bool OvertimeMealAllowanceEligible { get; init; }
        public decimal ToilEarnedHours { get; init; }
        public string AttendanceStatus { get; init; } = string.Empty;
        public string? AnomalyFlagsJson { get; init; }
        public bool IsLockedForPayroll { get; init; }
        public Guid? LegalEntityId { get; init; }
        public Guid? OrgUnitId { get; init; }
        public Guid? WorkLocationId { get; init; }
        public string? HierarchyPath { get; init; }
        public Guid? DirectManagerEmployeeId { get; init; }
        public Guid? MatrixManagerEmployeeId { get; init; }
    }

    private sealed class CorrectionRow : HrisAttendanceCorrection
    {
        public string EmployeeNumber { get; init; } = string.Empty;
        public string EmployeeName { get; init; } = string.Empty;
        public Guid? LegalEntityId { get; init; }
        public string? HierarchyPath { get; init; }
        public Guid? DirectManagerEmployeeId { get; init; }
        public Guid? MatrixManagerEmployeeId { get; init; }
    }
}
