using System.Data;
using Dapper;
using EnterpriseBase.Application.Common.CQRS;
using EnterpriseBase.Application.Common.Models;
using EnterpriseBase.Application.Features.HrisTime;
using EnterpriseBase.Domain.Entities;
using EnterpriseBase.Domain.Exceptions;
using EnterpriseBase.Infrastructure.Persistence.Dapper;
using EnterpriseBase.Infrastructure.Services;

namespace EnterpriseBase.Infrastructure.Handlers;

public sealed class HrisLeaveOvertimeHandlers(
    ISqlConnectionFactory connectionFactory,
    IDapperUnitOfWork unitOfWork,
    IDapperAuditService auditService,
    HrisScopeService scopeService,
    ShiftRosterEngine rosterEngine,
    LeaveLedgerService leaveLedger,
    OvertimeCalculationService otCalc,
    AttendanceRecalculationService recalcService,
    ApprovalWorkflowService workflowService) :
    IQueryHandler<GetLeaveTypesQuery, IReadOnlyList<LeaveTypeDto>>,
    ICommandHandler<SaveLeaveTypeCommand, LeaveTypeDto>,
    IQueryHandler<GetLeavePoliciesQuery, IReadOnlyList<LeavePolicyDto>>,
    ICommandHandler<SaveLeavePolicyCommand, LeavePolicyDto>,
    IQueryHandler<GetLeaveBalancesQuery, IReadOnlyList<LeaveBalanceDto>>,
    IQueryHandler<GetLeaveLedgerQuery, IReadOnlyList<LeaveLedgerEntryDto>>,
    ICommandHandler<PostLeaveAdjustmentCommand, LeaveLedgerEntryDto>,
    ICommandHandler<RunLeaveAccrualCommand, int>,
    IQueryHandler<GetLeaveRequestsQuery, PagedResponse<LeaveRequestDto>>,
    ICommandHandler<CreateLeaveRequestCommand, LeaveRequestDto>,
    ICommandHandler<SubmitLeaveRequestCommand, LeaveRequestDto>,
    ICommandHandler<ActOnLeaveRequestCommand, LeaveRequestDto>,
    ICommandHandler<VoidLeaveRequestCommand, LeaveRequestDto>,
    IQueryHandler<GetOvertimePoliciesQuery, IReadOnlyList<OvertimePolicyDto>>,
    ICommandHandler<SaveOvertimePolicyCommand, OvertimePolicyDto>,
    IQueryHandler<GetOvertimeRequestsQuery, PagedResponse<OvertimeRequestDto>>,
    ICommandHandler<CreateOvertimeRequestCommand, OvertimeRequestDto>,
    ICommandHandler<SubmitOvertimeRequestCommand, OvertimeRequestDto>,
    ICommandHandler<ActOnOvertimeRequestCommand, OvertimeRequestDto>,
    ICommandHandler<VoidOvertimeRequestCommand, OvertimeRequestDto>
{
    public const string LeaveMenuCode = "HRIS_LEAVE_REQUESTS";
    public const string OvertimeMenuCode = "HRIS_OVERTIME_REQUESTS";

    // =========================================================================
    // 1. Leave Types & Policies
    // =========================================================================
    public async Task<IReadOnlyList<LeaveTypeDto>> HandleAsync(GetLeaveTypesQuery query, CancellationToken ct = default)
    {
        await using var lease = await connectionFactory.OpenConnectionAsync(ct);
        var rows = await lease.Connection.QueryAsync<HrisLeaveType>(new CommandDefinition(
            "SELECT * FROM HrisLeaveTypes WHERE IsDeleted = 0 ORDER BY Name ASC;", cancellationToken: ct));
        return rows.Select(MapLeaveType).ToList();
    }

    public async Task<LeaveTypeDto> HandleAsync(SaveLeaveTypeCommand cmd, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(cmd.Code) || string.IsNullOrWhiteSpace(cmd.Name))
            throw new ValidationException("Leave type Code and Name are required.");

        var code = cmd.Code.Trim().ToUpperInvariant();
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var now = DateTime.UtcNow;
        var actor = auditService.CurrentActor;

        if (!cmd.Id.HasValue)
        {
            var lt = new HrisLeaveType
            {
                Id = Guid.NewGuid(), Code = code, Name = cmd.Name.Trim(), IsPaid = cmd.IsPaid,
                DeductsBalance = cmd.DeductsBalance, AllowHalfDay = cmd.AllowHalfDay,
                RequiresAttachment = cmd.RequiresAttachment, AttachmentRequiredAfterDays = cmd.AttachmentRequiredAfterDays,
                IncludeRestDaysInCount = cmd.IncludeRestDaysInCount, MaxConsecutiveDays = cmd.MaxConsecutiveDays,
                ColorHex = string.IsNullOrWhiteSpace(cmd.ColorHex) ? "#0369A1" : cmd.ColorHex,
                IsActive = cmd.IsActive, CreatedAt = now, CreatedBy = actor
            };

            await scope.Connection.ExecuteAsync(new CommandDefinition("""
                INSERT INTO HrisLeaveTypes
                    (Id, Code, Name, IsPaid, DeductsBalance, AllowHalfDay, RequiresAttachment,
                     AttachmentRequiredAfterDays, IncludeRestDaysInCount, MaxConsecutiveDays,
                     ColorHex, IsActive, CreatedAt, CreatedBy, IsDeleted)
                VALUES
                    (@Id, @Code, @Name, @IsPaid, @DeductsBalance, @AllowHalfDay, @RequiresAttachment,
                     @AttachmentRequiredAfterDays, @IncludeRestDaysInCount, @MaxConsecutiveDays,
                     @ColorHex, @IsActive, @CreatedAt, @CreatedBy, 0);
                """, lt, scope.Transaction, cancellationToken: ct));
            await scope.CommitAsync(ct);
            return MapLeaveType(lt);
        }

        var old = await scope.Connection.QueryFirstOrDefaultAsync<HrisLeaveType>(new CommandDefinition(
            "SELECT * FROM HrisLeaveTypes WHERE Id = @Id AND IsDeleted = 0;", new { Id = cmd.Id.Value }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Leave type not found.");

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            UPDATE HrisLeaveTypes
            SET Name = @Name, IsPaid = @IsPaid, DeductsBalance = @DeductsBalance, AllowHalfDay = @AllowHalfDay,
                RequiresAttachment = @RequiresAttachment, AttachmentRequiredAfterDays = @AttachmentRequiredAfterDays,
                IncludeRestDaysInCount = @IncludeRestDaysInCount, MaxConsecutiveDays = @MaxConsecutiveDays,
                ColorHex = @ColorHex, IsActive = @IsActive, UpdatedAt = @Now, UpdatedBy = @Actor
            WHERE Id = @Id;
            """,
            new
            {
                old.Id, Name = cmd.Name.Trim(), cmd.IsPaid, cmd.DeductsBalance, cmd.AllowHalfDay,
                cmd.RequiresAttachment, cmd.AttachmentRequiredAfterDays, cmd.IncludeRestDaysInCount,
                cmd.MaxConsecutiveDays, ColorHex = cmd.ColorHex ?? old.ColorHex, cmd.IsActive, Now = now, Actor = actor
            }, scope.Transaction, cancellationToken: ct));

        old.Name = cmd.Name.Trim();
        old.IsPaid = cmd.IsPaid;
        old.DeductsBalance = cmd.DeductsBalance;
        old.AllowHalfDay = cmd.AllowHalfDay;
        old.RequiresAttachment = cmd.RequiresAttachment;
        old.AttachmentRequiredAfterDays = cmd.AttachmentRequiredAfterDays;
        old.IncludeRestDaysInCount = cmd.IncludeRestDaysInCount;
        old.MaxConsecutiveDays = cmd.MaxConsecutiveDays;
        old.ColorHex = cmd.ColorHex ?? old.ColorHex;
        old.IsActive = cmd.IsActive;
        await scope.CommitAsync(ct);
        return MapLeaveType(old);
    }

    public async Task<IReadOnlyList<LeavePolicyDto>> HandleAsync(GetLeavePoliciesQuery query, CancellationToken ct = default)
    {
        await using var lease = await connectionFactory.OpenConnectionAsync(ct);
        var rows = await lease.Connection.QueryAsync<LeavePolicyRow>(new CommandDefinition("""
            SELECT p.*, t.Name AS LeaveTypeName
            FROM HrisLeavePolicies p
            INNER JOIN HrisLeaveTypes t ON t.Id = p.LeaveTypeId
            WHERE p.IsDeleted = 0
            ORDER BY t.Name ASC, p.Name ASC;
            """, cancellationToken: ct));

        return rows.Select(r => new LeavePolicyDto(
            r.Id, r.LeaveTypeId, r.LeaveTypeName, r.Code, r.Name, r.AccrualMethod,
            r.EntitlementDaysPerYear, r.MinTenureMonths, r.MaxCarryOverDays, r.CarryOverExpiryMonths,
            r.AllowNegativeBalance, r.MaxNegativeDays, r.IsDefault, r.IsActive)).ToList();
    }

    public async Task<LeavePolicyDto> HandleAsync(SaveLeavePolicyCommand cmd, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var typeName = await scope.Connection.QueryFirstOrDefaultAsync<string>(new CommandDefinition(
            "SELECT Name FROM HrisLeaveTypes WHERE Id = @Id AND IsDeleted = 0;",
            new { Id = cmd.LeaveTypeId }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Leave type not found.");

        var now = DateTime.UtcNow;
        var actor = auditService.CurrentActor;
        Guid id;

        if (!cmd.Id.HasValue)
        {
            id = Guid.NewGuid();
            await scope.Connection.ExecuteAsync(new CommandDefinition("""
                INSERT INTO HrisLeavePolicies
                    (Id, LeaveTypeId, Code, Name, AccrualMethod, EntitlementDaysPerYear, MinTenureMonths,
                     MaxCarryOverDays, CarryOverExpiryMonths, AllowNegativeBalance, MaxNegativeDays,
                     IsDefault, IsActive, CreatedAt, CreatedBy, IsDeleted)
                VALUES
                    (@Id, @LeaveTypeId, @Code, @Name, @AccrualMethod, @EntitlementDaysPerYear, @MinTenureMonths,
                     @MaxCarryOverDays, @CarryOverExpiryMonths, @AllowNegativeBalance, @MaxNegativeDays,
                     @IsDefault, @IsActive, @Now, @Actor, 0);
                """,
                new
                {
                    Id = id, cmd.LeaveTypeId, Code = cmd.Code.Trim().ToUpperInvariant(), Name = cmd.Name.Trim(),
                    cmd.AccrualMethod, cmd.EntitlementDaysPerYear, cmd.MinTenureMonths, cmd.MaxCarryOverDays,
                    cmd.CarryOverExpiryMonths, cmd.AllowNegativeBalance, cmd.MaxNegativeDays, cmd.IsDefault,
                    cmd.IsActive, Now = now, Actor = actor
                }, scope.Transaction, cancellationToken: ct));
        }
        else
        {
            id = cmd.Id.Value;
            await scope.Connection.ExecuteAsync(new CommandDefinition("""
                UPDATE HrisLeavePolicies
                SET Name = @Name, AccrualMethod = @AccrualMethod, EntitlementDaysPerYear = @EntitlementDaysPerYear,
                    MinTenureMonths = @MinTenureMonths, MaxCarryOverDays = @MaxCarryOverDays,
                    CarryOverExpiryMonths = @CarryOverExpiryMonths, AllowNegativeBalance = @AllowNegativeBalance,
                    MaxNegativeDays = @MaxNegativeDays, IsDefault = @IsDefault, IsActive = @IsActive,
                    UpdatedAt = @Now, UpdatedBy = @Actor
                WHERE Id = @Id AND IsDeleted = 0;
                """,
                new
                {
                    Id = id, Name = cmd.Name.Trim(), cmd.AccrualMethod, cmd.EntitlementDaysPerYear,
                    cmd.MinTenureMonths, cmd.MaxCarryOverDays, cmd.CarryOverExpiryMonths,
                    cmd.AllowNegativeBalance, cmd.MaxNegativeDays, cmd.IsDefault, cmd.IsActive, Now = now, Actor = actor
                }, scope.Transaction, cancellationToken: ct));
        }

        await scope.CommitAsync(ct);
        return new LeavePolicyDto(
            id, cmd.LeaveTypeId, typeName, cmd.Code.Trim().ToUpperInvariant(), cmd.Name.Trim(),
            cmd.AccrualMethod, cmd.EntitlementDaysPerYear, cmd.MinTenureMonths, cmd.MaxCarryOverDays,
            cmd.CarryOverExpiryMonths, cmd.AllowNegativeBalance, cmd.MaxNegativeDays, cmd.IsDefault, cmd.IsActive);
    }

    // =========================================================================
    // 2. Leave Balances & Double-Entry Ledger
    // =========================================================================
    public async Task<IReadOnlyList<LeaveBalanceDto>> HandleAsync(GetLeaveBalancesQuery query, CancellationToken ct = default)
    {
        await using var lease = await connectionFactory.OpenConnectionAsync(ct);
        var dataScope = await scopeService.ResolveScopeAsync(lease.Connection, null, ct);
        var empId = query.EmployeeId ?? dataScope.EmployeeId;
        if (!empId.HasValue) return [];

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var types = (await lease.Connection.QueryAsync<HrisLeaveType>(new CommandDefinition(
            "SELECT * FROM HrisLeaveTypes WHERE IsActive = 1 AND IsDeleted = 0 ORDER BY Name ASC;", cancellationToken: ct))).ToList();

        var ledger = (await lease.Connection.QueryAsync<HrisLeaveLedgerEntry>(new CommandDefinition("""
            SELECT * FROM HrisLeaveLedgerEntries
            WHERE EmployeeId = @EmpId
              AND (ExpiryDate IS NULL OR ExpiryDate >= @Today OR DaysDelta < 0);
            """, new { EmpId = empId.Value, Today = today }, cancellationToken: ct))).ToList();

        var pending = (await lease.Connection.QueryAsync<(Guid LeaveTypeId, decimal TotalDays)>(new CommandDefinition("""
            SELECT LeaveTypeId, SUM(TotalDays) AS TotalDays
            FROM HrisLeaveRequests
            WHERE EmployeeId = @EmpId AND ApprovalStatus = @Pending AND IsDeleted = 0
            GROUP BY LeaveTypeId;
            """, new { EmpId = empId.Value, Pending = (int)ApprovalStatus.Pending }, cancellationToken: ct)))
            .ToDictionary(x => x.LeaveTypeId, x => x.TotalDays);

        return types.Select(t =>
        {
            var entries = ledger.Where(l => l.LeaveTypeId == t.Id).ToList();
            var credited = entries.Where(e => e.DaysDelta > 0).Sum(e => e.DaysDelta);
            var used = Math.Abs(entries.Where(e => e.DaysDelta < 0).Sum(e => e.DaysDelta));
            var reserved = pending.GetValueOrDefault(t.Id);
            return new LeaveBalanceDto(empId.Value, t.Id, t.Code, t.Name, t.ColorHex, t.DeductsBalance,
                Math.Round(credited, 2), Math.Round(used, 2), Math.Round(reserved, 2),
                Math.Round(credited - used - reserved, 2));
        }).ToList();
    }

    public async Task<IReadOnlyList<LeaveLedgerEntryDto>> HandleAsync(GetLeaveLedgerQuery query, CancellationToken ct = default)
    {
        await using var lease = await connectionFactory.OpenConnectionAsync(ct);
        var where = "l.EmployeeId = @EmpId";
        if (query.LeaveTypeId.HasValue) where += " AND l.LeaveTypeId = @TypeId";

        var rows = await lease.Connection.QueryAsync<LedgerRow>(new CommandDefinition($"""
            SELECT l.*, t.Name AS LeaveTypeName
            FROM HrisLeaveLedgerEntries l
            INNER JOIN HrisLeaveTypes t ON t.Id = l.LeaveTypeId
            WHERE {where}
            ORDER BY l.CreatedAtUtc DESC;
            """, new { EmpId = query.EmployeeId, TypeId = query.LeaveTypeId }, cancellationToken: ct));

        return rows.Select(r => new LeaveLedgerEntryDto(
            r.Id, r.EmployeeId, r.LeaveTypeId, r.LeaveTypeName, r.TransactionType, r.DaysDelta,
            r.EffectiveDate, r.ExpiryDate, r.ReferenceKey, r.Notes, r.CreatedAtUtc, r.CreatedBy)).ToList();
    }

    public async Task<LeaveLedgerEntryDto> HandleAsync(PostLeaveAdjustmentCommand cmd, CancellationToken ct = default)
    {
        if (cmd.DaysDelta == 0)
            throw new ValidationException("Adjustment DaysDelta cannot be zero.");

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var lt = await scope.Connection.QueryFirstOrDefaultAsync<HrisLeaveType>(new CommandDefinition(
            "SELECT * FROM HrisLeaveTypes WHERE Id = @Id AND IsDeleted = 0;",
            new { Id = cmd.LeaveTypeId }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Leave type not found.");

        var refKey = $"MANUAL:{Guid.NewGuid():N}";
        var effDate = DateOnly.FromDateTime(DateTime.UtcNow);
        await leaveLedger.PostEntryAsync(scope.Connection, scope.Transaction, cmd.EmployeeId, cmd.LeaveTypeId,
            "ManualAdjustment", cmd.DaysDelta, effDate, cmd.ExpiryDate, refKey, "ManualAdjustment", null,
            cmd.Notes?.Trim(), auditService.CurrentActor, ct);

        await scope.CommitAsync(ct);
        return new LeaveLedgerEntryDto(Guid.NewGuid(), cmd.EmployeeId, cmd.LeaveTypeId, lt.Name,
            "ManualAdjustment", cmd.DaysDelta, effDate, cmd.ExpiryDate, refKey, cmd.Notes, DateTime.UtcNow, auditService.CurrentActor);
    }

    public async Task<int> HandleAsync(RunLeaveAccrualCommand cmd, CancellationToken ct = default)
    {
        if (cmd.Month is < 1 or > 12)
            throw new ValidationException("Month must be between 1 and 12.");

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var count = await leaveLedger.RunMonthlyAccrualAsync(scope.Connection, scope.Transaction, cmd.Year, cmd.Month, auditService.CurrentActor, ct);
        await scope.CommitAsync(ct);
        return count;
    }

    // =========================================================================
    // 3. Leave Requests (Approvable + Ledger Debit + Auto-Delegation + Reversal)
    // =========================================================================
    public async Task<PagedResponse<LeaveRequestDto>> HandleAsync(GetLeaveRequestsQuery query, CancellationToken ct = default)
    {
        await using var lease = await connectionFactory.OpenConnectionAsync(ct);
        var actor = await workflowService.GetCurrentActorAsync(lease.Connection, null, ct);
        var dataScope = await scopeService.ResolveScopeAsync(lease.Connection, null, ct);

        var rows = (await lease.Connection.QueryAsync<LeaveRequestRow>(new CommandDefinition("""
            SELECT r.*, e.EmployeeNumber, e.FullName AS EmployeeName,
                   t.Code AS LeaveTypeCode, t.Name AS LeaveTypeName, t.ColorHex,
                   de.FullName AS DelegateEmployeeName,
                   a.LegalEntityId, o.HierarchyPath, a.DirectManagerEmployeeId, a.MatrixManagerEmployeeId
            FROM HrisLeaveRequests r
            INNER JOIN HrisEmployees e ON e.Id = r.EmployeeId
            INNER JOIN HrisLeaveTypes t ON t.Id = r.LeaveTypeId
            LEFT JOIN HrisEmployees de ON de.Id = r.DelegateEmployeeId
            LEFT JOIN HrisEmployeeAssignments a ON a.EmployeeId = e.Id AND a.EffectiveTo IS NULL AND a.IsDeleted = 0
            LEFT JOIN HrisOrgUnits o ON o.Id = a.OrgUnitId
            WHERE r.IsDeleted = 0
            ORDER BY r.CreatedAt DESC;
            """, cancellationToken: ct)))
            .Where(r => scopeService.CanAccessEmployee(dataScope, r.EmployeeId, r.LegalEntityId, r.HierarchyPath, r.DirectManagerEmployeeId, r.MatrixManagerEmployeeId))
            .Where(r => !query.Status.HasValue || r.ApprovalStatus == query.Status.Value)
            .Where(r => !query.EmployeeId.HasValue || r.EmployeeId == query.EmployeeId)
            .ToList();

        var instIds = rows.Where(r => r.ApprovalInstanceId.HasValue).Select(r => r.ApprovalInstanceId!.Value).ToArray();
        var canMap = await workflowService.ComputeCanApproveMapAsync(lease.Connection, null, actor, instIds, ct);

        var page = query.Page < 1 ? 1 : query.Page;
        var pageSize = Math.Clamp(query.PageSize, 1, 100);
        return new PagedResponse<LeaveRequestDto>
        {
            Items = rows.Skip((page - 1) * pageSize).Take(pageSize).Select(r => new LeaveRequestDto(
                r.Id, r.DocumentNumber, r.EmployeeId, r.EmployeeNumber, r.EmployeeName,
                r.LeaveTypeId, r.LeaveTypeCode, r.LeaveTypeName, r.ColorHex,
                r.StartDate, r.EndDate, r.IsHalfDay, r.HalfDaySession, r.TotalDays, r.Reason,
                r.DelegateEmployeeId, r.DelegateEmployeeName, r.ApprovalStatus, r.CurrentStepOrder,
                r.TotalSteps, r.ApprovalInstanceId, r.StatusRemarks,
                r.ApprovalStatus == ApprovalStatus.Pending && r.ApprovalInstanceId.HasValue && canMap.GetValueOrDefault(r.ApprovalInstanceId.Value))).ToList(),
            Page = page,
            PageSize = pageSize,
            TotalCount = rows.Count
        };
    }

    public async Task<LeaveRequestDto> HandleAsync(CreateLeaveRequestCommand cmd, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(cmd.Reason))
            throw new ValidationException("Leave reason is required.");

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var dataScope = await scopeService.ResolveScopeAsync(scope.Connection, scope.Transaction, ct);
        var empId = cmd.EmployeeId ?? dataScope.EmployeeId
            ?? throw new ValidationException("EmployeeId is required.");

        var emp = await scope.Connection.QueryFirstOrDefaultAsync<HrisEmployee>(new CommandDefinition(
            "SELECT * FROM HrisEmployees WHERE Id = @Id AND IsDeleted = 0;", new { Id = empId }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Employee not found.");

        var lt = await scope.Connection.QueryFirstOrDefaultAsync<HrisLeaveType>(new CommandDefinition(
            "SELECT * FROM HrisLeaveTypes WHERE Id = @Id AND IsActive = 1 AND IsDeleted = 0;",
            new { Id = cmd.LeaveTypeId }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Leave type not found.");

        var totalDays = await leaveLedger.CalculateLeaveDaysAsync(
            scope.Connection, scope.Transaction, empId, lt, cmd.StartDate, cmd.EndDate, cmd.IsHalfDay, ct);
        if (totalDays <= 0)
            throw new ValidationException("Selected date range contains no working days.");

        if (lt.DeductsBalance)
        {
            var available = await leaveLedger.GetAvailableBalanceAsync(scope.Connection, scope.Transaction, empId, lt.Id, ct);
            if (available < totalDays)
                throw new ValidationException($"Insufficient {lt.Name} balance. Available: {available} day(s), requested: {totalDays} day(s).");
        }

        var count = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM HrisLeaveRequests;", transaction: scope.Transaction, cancellationToken: ct));

        var req = new HrisLeaveRequest
        {
            Id = Guid.NewGuid(),
            DocumentNumber = $"LV-{DateTime.UtcNow:yyyyMM}-{count + 1:D4}",
            EmployeeId = empId,
            LeaveTypeId = lt.Id,
            StartDate = cmd.StartDate,
            EndDate = cmd.EndDate,
            IsHalfDay = cmd.IsHalfDay,
            HalfDaySession = cmd.IsHalfDay ? (cmd.HalfDaySession ?? "AM") : null,
            TotalDays = totalDays,
            Reason = cmd.Reason.Trim(),
            AttachmentUrl = cmd.AttachmentUrl?.Trim(),
            DelegateEmployeeId = cmd.DelegateEmployeeId,
            ApprovalStatus = ApprovalStatus.Draft,
            CreatedAt = DateTime.UtcNow,
            CreatedBy = auditService.CurrentActor
        };

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO HrisLeaveRequests
                (Id, DocumentNumber, EmployeeId, LeaveTypeId, StartDate, EndDate, IsHalfDay, HalfDaySession,
                 TotalDays, Reason, AttachmentUrl, DelegateEmployeeId, ApprovalStatus, CurrentStepOrder, TotalSteps,
                 CreatedAt, CreatedBy, IsDeleted)
            VALUES
                (@Id, @DocumentNumber, @EmployeeId, @LeaveTypeId, @StartDate, @EndDate, @IsHalfDay, @HalfDaySession,
                 @TotalDays, @Reason, @AttachmentUrl, @DelegateEmployeeId, @ApprovalStatus, 0, 0,
                 @CreatedAt, @CreatedBy, 0);
            """, req, scope.Transaction, cancellationToken: ct));

        if (cmd.SubmitImmediately)
            await SubmitLeaveCoreAsync(scope.Connection, scope.Transaction, req, emp, lt, ct);

        await scope.CommitAsync(ct);
        return new LeaveRequestDto(
            req.Id, req.DocumentNumber, req.EmployeeId, emp.EmployeeNumber, emp.FullName,
            lt.Id, lt.Code, lt.Name, lt.ColorHex, req.StartDate, req.EndDate, req.IsHalfDay,
            req.HalfDaySession, req.TotalDays, req.Reason, req.DelegateEmployeeId, null,
            req.ApprovalStatus, req.CurrentStepOrder, req.TotalSteps, req.ApprovalInstanceId, req.StatusRemarks, false);
    }

    public async Task<LeaveRequestDto> HandleAsync(SubmitLeaveRequestCommand cmd, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var req = await scope.Connection.QueryFirstOrDefaultAsync<HrisLeaveRequest>(new CommandDefinition(
            "SELECT * FROM HrisLeaveRequests WHERE Id = @Id AND IsDeleted = 0;", new { cmd.Id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Leave request not found.");
        var emp = await scope.Connection.QueryFirstAsync<HrisEmployee>(new CommandDefinition(
            "SELECT * FROM HrisEmployees WHERE Id = @Id;", new { Id = req.EmployeeId }, scope.Transaction, cancellationToken: ct));
        var lt = await scope.Connection.QueryFirstAsync<HrisLeaveType>(new CommandDefinition(
            "SELECT * FROM HrisLeaveTypes WHERE Id = @Id;", new { Id = req.LeaveTypeId }, scope.Transaction, cancellationToken: ct));

        await SubmitLeaveCoreAsync(scope.Connection, scope.Transaction, req, emp, lt, ct);
        await scope.CommitAsync(ct);

        return new LeaveRequestDto(
            req.Id, req.DocumentNumber, req.EmployeeId, emp.EmployeeNumber, emp.FullName,
            lt.Id, lt.Code, lt.Name, lt.ColorHex, req.StartDate, req.EndDate, req.IsHalfDay,
            req.HalfDaySession, req.TotalDays, req.Reason, req.DelegateEmployeeId, null,
            req.ApprovalStatus, req.CurrentStepOrder, req.TotalSteps, req.ApprovalInstanceId, req.StatusRemarks, false);
    }

    public async Task<LeaveRequestDto> HandleAsync(ActOnLeaveRequestCommand cmd, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var req = await scope.Connection.QueryFirstOrDefaultAsync<HrisLeaveRequest>(new CommandDefinition(
            "SELECT * FROM HrisLeaveRequests WHERE Id = @Id AND IsDeleted = 0;", new { cmd.Id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Leave request not found.");
        if (!req.ApprovalInstanceId.HasValue)
            throw new ConflictException("Leave request has not been submitted.");

        if (cmd.Decision.Equals("APPROVE", StringComparison.OrdinalIgnoreCase))
            await workflowService.ApproveAsync(scope.Connection, scope.Transaction, req.ApprovalInstanceId.Value, req, cmd.Comments, ct);
        else if (cmd.Decision.Equals("REJECT", StringComparison.OrdinalIgnoreCase))
            await workflowService.RejectAsync(scope.Connection, scope.Transaction, req.ApprovalInstanceId.Value, req, cmd.Comments ?? string.Empty, ct);
        else
            throw new ValidationException("Decision must be 'APPROVE' or 'REJECT'.");

        await UpdateLeaveApprovalStateAsync(scope.Connection, scope.Transaction, req, ct);
        var emp = await scope.Connection.QueryFirstAsync<HrisEmployee>(new CommandDefinition(
            "SELECT * FROM HrisEmployees WHERE Id = @Id;", new { Id = req.EmployeeId }, scope.Transaction, cancellationToken: ct));
        var lt = await scope.Connection.QueryFirstAsync<HrisLeaveType>(new CommandDefinition(
            "SELECT * FROM HrisLeaveTypes WHERE Id = @Id;", new { Id = req.LeaveTypeId }, scope.Transaction, cancellationToken: ct));

        if (req.ApprovalStatus == ApprovalStatus.Approved)
            await OnLeaveApprovedAsync(scope.Connection, scope.Transaction, req, emp, lt, ct);

        await scope.CommitAsync(ct);
        return new LeaveRequestDto(
            req.Id, req.DocumentNumber, req.EmployeeId, emp.EmployeeNumber, emp.FullName,
            lt.Id, lt.Code, lt.Name, lt.ColorHex, req.StartDate, req.EndDate, req.IsHalfDay,
            req.HalfDaySession, req.TotalDays, req.Reason, req.DelegateEmployeeId, null,
            req.ApprovalStatus, req.CurrentStepOrder, req.TotalSteps, req.ApprovalInstanceId, req.StatusRemarks, false);
    }

    public async Task<LeaveRequestDto> HandleAsync(VoidLeaveRequestCommand cmd, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var req = await scope.Connection.QueryFirstOrDefaultAsync<HrisLeaveRequest>(new CommandDefinition(
            "SELECT * FROM HrisLeaveRequests WHERE Id = @Id AND IsDeleted = 0;", new { cmd.Id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Leave request not found.");

        await workflowService.VoidAsync(scope.Connection, scope.Transaction, req, cmd.Reason, ct);
        await UpdateLeaveApprovalStateAsync(scope.Connection, scope.Transaction, req, ct);

        var emp = await scope.Connection.QueryFirstAsync<HrisEmployee>(new CommandDefinition(
            "SELECT * FROM HrisEmployees WHERE Id = @Id;", new { Id = req.EmployeeId }, scope.Transaction, cancellationToken: ct));
        var lt = await scope.Connection.QueryFirstAsync<HrisLeaveType>(new CommandDefinition(
            "SELECT * FROM HrisLeaveTypes WHERE Id = @Id;", new { Id = req.LeaveTypeId }, scope.Transaction, cancellationToken: ct));

        // Reverse ledger debit
        if (lt.DeductsBalance)
        {
            await leaveLedger.PostEntryAsync(scope.Connection, scope.Transaction, req.EmployeeId, lt.Id,
                "ReversalCredit", req.TotalDays, DateOnly.FromDateTime(DateTime.UtcNow), null,
                $"LEAVE-REV:{req.Id:N}", nameof(HrisLeaveRequest), req.Id, $"Voided {req.DocumentNumber}: {cmd.Reason}",
                auditService.CurrentActor, ct);
        }

        // Revoke auto-created out-of-office approval delegation
        if (req.CreatedDelegationId.HasValue)
        {
            await scope.Connection.ExecuteAsync(new CommandDefinition(
                "UPDATE HrisApprovalDelegations SET IsActive = 0, IsDeleted = 1, DeletedAt = @Now, DeletedBy = @Actor WHERE Id = @Id;",
                new { Now = DateTime.UtcNow, Actor = auditService.CurrentActor, Id = req.CreatedDelegationId.Value },
                scope.Transaction, cancellationToken: ct));
        }

        for (var d = req.StartDate; d <= req.EndDate; d = d.AddDays(1))
        {
            await recalcService.RecalculateDayAsync(scope.Connection, scope.Transaction, req.EmployeeId, d,
                $"Leave voided ({req.DocumentNumber})", auditService.CurrentActor, ct);
        }

        await scope.CommitAsync(ct);
        return new LeaveRequestDto(
            req.Id, req.DocumentNumber, req.EmployeeId, emp.EmployeeNumber, emp.FullName,
            lt.Id, lt.Code, lt.Name, lt.ColorHex, req.StartDate, req.EndDate, req.IsHalfDay,
            req.HalfDaySession, req.TotalDays, req.Reason, req.DelegateEmployeeId, null,
            req.ApprovalStatus, req.CurrentStepOrder, req.TotalSteps, req.ApprovalInstanceId, req.StatusRemarks, false);
    }

    private async Task SubmitLeaveCoreAsync(IDbConnection conn, IDbTransaction tx, HrisLeaveRequest req, HrisEmployee emp, HrisLeaveType lt, CancellationToken ct)
    {
        var summary = $"{emp.FullName} · {lt.Name} · {req.StartDate:yyyy-MM-dd} to {req.EndDate:yyyy-MM-dd} ({req.TotalDays}d)";
        await workflowService.SubmitAsync(conn, tx, req, LeaveMenuCode, $"{lt.Name} ({req.TotalDays} day(s))", summary, req.Reason, ct);
        await UpdateLeaveApprovalStateAsync(conn, tx, req, ct);
        if (req.ApprovalStatus == ApprovalStatus.Approved)
            await OnLeaveApprovedAsync(conn, tx, req, emp, lt, ct);
    }

    private async Task OnLeaveApprovedAsync(IDbConnection conn, IDbTransaction tx, HrisLeaveRequest req, HrisEmployee emp, HrisLeaveType lt, CancellationToken ct)
    {
        if (lt.DeductsBalance)
        {
            await leaveLedger.PostEntryAsync(conn, tx, req.EmployeeId, lt.Id,
                "UsageDebit", -req.TotalDays, req.StartDate, null,
                $"LEAVE-USE:{req.Id:N}", nameof(HrisLeaveRequest), req.Id, $"Approved {req.DocumentNumber}",
                auditService.CurrentActor, ct);
        }

        // Auto-create out-of-office approval delegation if delegate employee has a login user
        if (req.DelegateEmployeeId.HasValue && emp.UserId.HasValue)
        {
            var delegateUserId = await conn.QueryFirstOrDefaultAsync<Guid?>(new CommandDefinition(
                "SELECT UserId FROM HrisEmployees WHERE Id = @Id AND IsDeleted = 0;",
                new { Id = req.DelegateEmployeeId.Value }, tx, cancellationToken: ct));

            if (delegateUserId.HasValue && delegateUserId.Value != emp.UserId.Value)
            {
                var delId = Guid.NewGuid();
                await conn.ExecuteAsync(new CommandDefinition("""
                    INSERT INTO HrisApprovalDelegations
                        (Id, DelegatorUserId, DelegateUserId, StartDate, EndDate, MenuCode, Reason, IsActive, CreatedAt, CreatedBy, IsDeleted)
                    VALUES
                        (@Id, @Delegator, @Delegate, @Start, @End, NULL, @Reason, 1, @Now, @Actor, 0);
                    """,
                    new
                    {
                        Id = delId, Delegator = emp.UserId.Value, Delegate = delegateUserId.Value,
                        Start = req.StartDate, End = req.EndDate,
                        Reason = $"Auto-delegated during leave {req.DocumentNumber}",
                        Now = DateTime.UtcNow, Actor = auditService.CurrentActor
                    }, tx, cancellationToken: ct));

                req.CreatedDelegationId = delId;
                await conn.ExecuteAsync(new CommandDefinition(
                    "UPDATE HrisLeaveRequests SET CreatedDelegationId = @DelId WHERE Id = @Id;",
                    new { DelId = delId, req.Id }, tx, cancellationToken: ct));
            }
        }

        for (var d = req.StartDate; d <= req.EndDate; d = d.AddDays(1))
        {
            await recalcService.RecalculateDayAsync(conn, tx, req.EmployeeId, d,
                $"Approved leave {req.DocumentNumber}", auditService.CurrentActor, ct);
        }
    }

    private static Task UpdateLeaveApprovalStateAsync(IDbConnection conn, IDbTransaction tx, HrisLeaveRequest req, CancellationToken ct) =>
        conn.ExecuteAsync(new CommandDefinition("""
            UPDATE HrisLeaveRequests
            SET ApprovalStatus = @ApprovalStatus, CurrentStepOrder = @CurrentStepOrder, TotalSteps = @TotalSteps,
                ApprovalInstanceId = @ApprovalInstanceId, SubmittedAt = @SubmittedAt, SubmittedBy = @SubmittedBy,
                FinalizedAt = @FinalizedAt, FinalizedBy = @FinalizedBy, StatusRemarks = @StatusRemarks
            WHERE Id = @Id;
            """, req, tx, cancellationToken: ct));

    // =========================================================================
    // 4. Overtime Policies & PP 35/2021 Requests (with TOIL Conversion)
    // =========================================================================
    public async Task<IReadOnlyList<OvertimePolicyDto>> HandleAsync(GetOvertimePoliciesQuery query, CancellationToken ct = default)
    {
        await using var lease = await connectionFactory.OpenConnectionAsync(ct);
        var rows = await lease.Connection.QueryAsync<HrisOvertimePolicy>(new CommandDefinition(
            "SELECT * FROM HrisOvertimePolicies WHERE IsDeleted = 0 ORDER BY IsDefault DESC, Name ASC;", cancellationToken: ct));
        return rows.Select(MapOtPolicy).ToList();
    }

    public async Task<OvertimePolicyDto> HandleAsync(SaveOvertimePolicyCommand cmd, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var now = DateTime.UtcNow;
        var actor = auditService.CurrentActor;
        Guid id;

        if (!cmd.Id.HasValue)
        {
            id = Guid.NewGuid();
            await scope.Connection.ExecuteAsync(new CommandDefinition("""
                INSERT INTO HrisOvertimePolicies
                    (Id, Code, Name, CalculationMode, TierRulesJson, DailyCapHours, WeeklyCapHours,
                     MealAllowanceThresholdHours, MinOvertimeMinutes, RoundingMinutes, AllowToilConversion,
                     ToilConversionRatio, ToilExpiryDays, RequireActualPunchMatch, IsDefault, IsActive,
                     CreatedAt, CreatedBy, IsDeleted)
                VALUES
                    (@Id, @Code, @Name, @CalculationMode, @TierRulesJson, @DailyCapHours, @WeeklyCapHours,
                     @MealAllowanceThresholdHours, @MinOvertimeMinutes, @RoundingMinutes, @AllowToilConversion,
                     @ToilConversionRatio, @ToilExpiryDays, @RequireActualPunchMatch, @IsDefault, @IsActive,
                     @Now, @Actor, 0);
                """,
                new
                {
                    Id = id, Code = cmd.Code.Trim().ToUpperInvariant(), Name = cmd.Name.Trim(),
                    cmd.CalculationMode, cmd.TierRulesJson, cmd.DailyCapHours, cmd.WeeklyCapHours,
                    cmd.MealAllowanceThresholdHours, cmd.MinOvertimeMinutes, cmd.RoundingMinutes,
                    cmd.AllowToilConversion, cmd.ToilConversionRatio, cmd.ToilExpiryDays,
                    cmd.RequireActualPunchMatch, cmd.IsDefault, cmd.IsActive, Now = now, Actor = actor
                }, scope.Transaction, cancellationToken: ct));
        }
        else
        {
            id = cmd.Id.Value;
            await scope.Connection.ExecuteAsync(new CommandDefinition("""
                UPDATE HrisOvertimePolicies
                SET Name = @Name, CalculationMode = @CalculationMode, TierRulesJson = @TierRulesJson,
                    DailyCapHours = @DailyCapHours, WeeklyCapHours = @WeeklyCapHours,
                    MealAllowanceThresholdHours = @MealAllowanceThresholdHours, MinOvertimeMinutes = @MinOvertimeMinutes,
                    RoundingMinutes = @RoundingMinutes, AllowToilConversion = @AllowToilConversion,
                    ToilConversionRatio = @ToilConversionRatio, ToilExpiryDays = @ToilExpiryDays,
                    RequireActualPunchMatch = @RequireActualPunchMatch, IsDefault = @IsDefault, IsActive = @IsActive,
                    UpdatedAt = @Now, UpdatedBy = @Actor
                WHERE Id = @Id AND IsDeleted = 0;
                """,
                new
                {
                    Id = id, Name = cmd.Name.Trim(), cmd.CalculationMode, cmd.TierRulesJson, cmd.DailyCapHours,
                    cmd.WeeklyCapHours, cmd.MealAllowanceThresholdHours, cmd.MinOvertimeMinutes, cmd.RoundingMinutes,
                    cmd.AllowToilConversion, cmd.ToilConversionRatio, cmd.ToilExpiryDays,
                    cmd.RequireActualPunchMatch, cmd.IsDefault, cmd.IsActive, Now = now, Actor = actor
                }, scope.Transaction, cancellationToken: ct));
        }

        var loaded = await scope.Connection.QueryFirstAsync<HrisOvertimePolicy>(new CommandDefinition(
            "SELECT * FROM HrisOvertimePolicies WHERE Id = @Id;", new { Id = id }, scope.Transaction, cancellationToken: ct));
        await scope.CommitAsync(ct);
        return MapOtPolicy(loaded);
    }

    public async Task<PagedResponse<OvertimeRequestDto>> HandleAsync(GetOvertimeRequestsQuery query, CancellationToken ct = default)
    {
        await using var lease = await connectionFactory.OpenConnectionAsync(ct);
        var actor = await workflowService.GetCurrentActorAsync(lease.Connection, null, ct);
        var dataScope = await scopeService.ResolveScopeAsync(lease.Connection, null, ct);

        var rows = (await lease.Connection.QueryAsync<OvertimeRequestRow>(new CommandDefinition("""
            SELECT r.*, e.EmployeeNumber, e.FullName AS EmployeeName, p.Name AS OvertimePolicyName,
                   a.LegalEntityId, o.HierarchyPath, a.DirectManagerEmployeeId, a.MatrixManagerEmployeeId
            FROM HrisOvertimeRequests r
            INNER JOIN HrisEmployees e ON e.Id = r.EmployeeId
            INNER JOIN HrisOvertimePolicies p ON p.Id = r.OvertimePolicyId
            LEFT JOIN HrisEmployeeAssignments a ON a.EmployeeId = e.Id AND a.EffectiveTo IS NULL AND a.IsDeleted = 0
            LEFT JOIN HrisOrgUnits o ON o.Id = a.OrgUnitId
            WHERE r.IsDeleted = 0
            ORDER BY r.CreatedAt DESC;
            """, cancellationToken: ct)))
            .Where(r => scopeService.CanAccessEmployee(dataScope, r.EmployeeId, r.LegalEntityId, r.HierarchyPath, r.DirectManagerEmployeeId, r.MatrixManagerEmployeeId))
            .Where(r => !query.Status.HasValue || r.ApprovalStatus == query.Status.Value)
            .Where(r => !query.EmployeeId.HasValue || r.EmployeeId == query.EmployeeId)
            .ToList();

        var instIds = rows.Where(r => r.ApprovalInstanceId.HasValue).Select(r => r.ApprovalInstanceId!.Value).ToArray();
        var canMap = await workflowService.ComputeCanApproveMapAsync(lease.Connection, null, actor, instIds, ct);

        var page = query.Page < 1 ? 1 : query.Page;
        var pageSize = Math.Clamp(query.PageSize, 1, 100);
        return new PagedResponse<OvertimeRequestDto>
        {
            Items = rows.Skip((page - 1) * pageSize).Take(pageSize).Select(r => new OvertimeRequestDto(
                r.Id, r.DocumentNumber, r.EmployeeId, r.EmployeeNumber, r.EmployeeName,
                r.OvertimePolicyId, r.OvertimePolicyName, r.WorkDate, r.StartTimeUtc, r.EndTimeUtc,
                r.PlannedMinutes, r.ActualMatchedMinutes, r.ApprovedMinutes, r.DayType,
                r.CalculatedIndexUnits, r.CompensationMode, r.ToilHoursCredited,
                r.MealAllowanceEligible, r.ExceedsRegulatoryCap, r.CapWarningMessage, r.Reason,
                r.ApprovalStatus, r.CurrentStepOrder, r.TotalSteps, r.ApprovalInstanceId, r.StatusRemarks,
                r.ApprovalStatus == ApprovalStatus.Pending && r.ApprovalInstanceId.HasValue && canMap.GetValueOrDefault(r.ApprovalInstanceId.Value))).ToList(),
            Page = page,
            PageSize = pageSize,
            TotalCount = rows.Count
        };
    }

    public async Task<OvertimeRequestDto> HandleAsync(CreateOvertimeRequestCommand cmd, CancellationToken ct = default)
    {
        if (cmd.EndTimeUtc <= cmd.StartTimeUtc)
            throw new ValidationException("EndTimeUtc must be after StartTimeUtc.");
        if (string.IsNullOrWhiteSpace(cmd.Reason))
            throw new ValidationException("Overtime reason is required.");

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var dataScope = await scopeService.ResolveScopeAsync(scope.Connection, scope.Transaction, ct);
        var empId = cmd.EmployeeId ?? dataScope.EmployeeId
            ?? throw new ValidationException("EmployeeId is required.");

        var emp = await scope.Connection.QueryFirstOrDefaultAsync<HrisEmployee>(new CommandDefinition(
            "SELECT * FROM HrisEmployees WHERE Id = @Id AND IsDeleted = 0;", new { Id = empId }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Employee not found.");

        var shiftCtx = await rosterEngine.ResolveForEmployeeDateAsync(scope.Connection, scope.Transaction, empId, cmd.WorkDate, ct);
        var policyId = cmd.OvertimePolicyId ?? shiftCtx.OvertimePolicyId;
        var policy = policyId.HasValue
            ? await scope.Connection.QueryFirstOrDefaultAsync<HrisOvertimePolicy>(new CommandDefinition(
                "SELECT * FROM HrisOvertimePolicies WHERE Id = @Id AND IsDeleted = 0;", new { Id = policyId.Value }, scope.Transaction, cancellationToken: ct))
            : null;
        policy ??= await scope.Connection.QueryFirstOrDefaultAsync<HrisOvertimePolicy>(new CommandDefinition(
            "SELECT * FROM HrisOvertimePolicies WHERE IsActive = 1 AND IsDeleted = 0 ORDER BY IsDefault DESC;", transaction: scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("No active overtime policy configured.");

        var plannedMinutes = (int)Math.Round((cmd.EndTimeUtc - cmd.StartTimeUtc).TotalMinutes);

        // Weekly existing workday OT hours (Monday..Sunday)
        var weekStart = cmd.WorkDate.AddDays(-(((int)cmd.WorkDate.DayOfWeek + 6) % 7));
        var weekEnd = weekStart.AddDays(6);
        var existingWeekMin = await scope.Connection.ExecuteScalarAsync<int?>(new CommandDefinition("""
            SELECT SUM(ApprovedMinutes)
            FROM HrisOvertimeRequests
            WHERE EmployeeId = @EmpId AND DayType = 'Workday'
              AND WorkDate >= @Start AND WorkDate <= @End
              AND ApprovalStatus IN (@Pending, @Approved)
              AND IsDeleted = 0;
            """,
            new { EmpId = empId, Start = weekStart, End = weekEnd, Pending = (int)ApprovalStatus.Pending, Approved = (int)ApprovalStatus.Approved },
            scope.Transaction, cancellationToken: ct)) ?? 0;

        var calc = otCalc.Calculate(policy, shiftCtx.DayType, plannedMinutes, existingWeekMin / 60m, cmd.CompensationMode);

        var count = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM HrisOvertimeRequests;", transaction: scope.Transaction, cancellationToken: ct));

        var req = new HrisOvertimeRequest
        {
            Id = Guid.NewGuid(),
            DocumentNumber = $"OT-{DateTime.UtcNow:yyyyMM}-{count + 1:D4}",
            EmployeeId = empId,
            OvertimePolicyId = policy.Id,
            WorkDate = cmd.WorkDate,
            StartTimeUtc = cmd.StartTimeUtc.ToUniversalTime(),
            EndTimeUtc = cmd.EndTimeUtc.ToUniversalTime(),
            PlannedMinutes = plannedMinutes,
            ActualMatchedMinutes = 0,
            ApprovedMinutes = calc.RoundedMinutes,
            DayType = shiftCtx.DayType,
            CalculatedIndexUnits = calc.IndexUnits,
            CompensationMode = string.IsNullOrWhiteSpace(cmd.CompensationMode) ? "CashPayroll" : cmd.CompensationMode,
            ToilHoursCredited = calc.ToilHours,
            MealAllowanceEligible = calc.MealAllowanceEligible,
            ExceedsRegulatoryCap = calc.ExceedsCap,
            CapWarningMessage = calc.CapWarning,
            Reason = cmd.Reason.Trim(),
            ApprovalStatus = ApprovalStatus.Draft,
            CreatedAt = DateTime.UtcNow,
            CreatedBy = auditService.CurrentActor
        };

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO HrisOvertimeRequests
                (Id, DocumentNumber, EmployeeId, OvertimePolicyId, WorkDate, StartTimeUtc, EndTimeUtc,
                 PlannedMinutes, ActualMatchedMinutes, ApprovedMinutes, DayType, CalculatedIndexUnits,
                 CompensationMode, ToilHoursCredited, MealAllowanceEligible, ExceedsRegulatoryCap,
                 CapWarningMessage, Reason, ApprovalStatus, CurrentStepOrder, TotalSteps,
                 CreatedAt, CreatedBy, IsDeleted)
            VALUES
                (@Id, @DocumentNumber, @EmployeeId, @OvertimePolicyId, @WorkDate, @StartTimeUtc, @EndTimeUtc,
                 @PlannedMinutes, @ActualMatchedMinutes, @ApprovedMinutes, @DayType, @CalculatedIndexUnits,
                 @CompensationMode, @ToilHoursCredited, @MealAllowanceEligible, @ExceedsRegulatoryCap,
                 @CapWarningMessage, @Reason, @ApprovalStatus, 0, 0,
                 @CreatedAt, @CreatedBy, 0);
            """, req, scope.Transaction, cancellationToken: ct));

        if (cmd.SubmitImmediately)
            await SubmitOtCoreAsync(scope.Connection, scope.Transaction, req, emp, policy, ct);

        await scope.CommitAsync(ct);
        return MapOtDto(req, emp.EmployeeNumber, emp.FullName, policy.Name, false);
    }

    public async Task<OvertimeRequestDto> HandleAsync(SubmitOvertimeRequestCommand cmd, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var req = await scope.Connection.QueryFirstOrDefaultAsync<HrisOvertimeRequest>(new CommandDefinition(
            "SELECT * FROM HrisOvertimeRequests WHERE Id = @Id AND IsDeleted = 0;", new { cmd.Id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Overtime request not found.");
        var emp = await scope.Connection.QueryFirstAsync<HrisEmployee>(new CommandDefinition(
            "SELECT * FROM HrisEmployees WHERE Id = @Id;", new { Id = req.EmployeeId }, scope.Transaction, cancellationToken: ct));
        var policy = await scope.Connection.QueryFirstAsync<HrisOvertimePolicy>(new CommandDefinition(
            "SELECT * FROM HrisOvertimePolicies WHERE Id = @Id;", new { Id = req.OvertimePolicyId }, scope.Transaction, cancellationToken: ct));

        await SubmitOtCoreAsync(scope.Connection, scope.Transaction, req, emp, policy, ct);
        await scope.CommitAsync(ct);
        return MapOtDto(req, emp.EmployeeNumber, emp.FullName, policy.Name, false);
    }

    public async Task<OvertimeRequestDto> HandleAsync(ActOnOvertimeRequestCommand cmd, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var req = await scope.Connection.QueryFirstOrDefaultAsync<HrisOvertimeRequest>(new CommandDefinition(
            "SELECT * FROM HrisOvertimeRequests WHERE Id = @Id AND IsDeleted = 0;", new { cmd.Id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Overtime request not found.");
        if (!req.ApprovalInstanceId.HasValue)
            throw new ConflictException("Overtime request has not been submitted.");

        if (cmd.Decision.Equals("APPROVE", StringComparison.OrdinalIgnoreCase))
            await workflowService.ApproveAsync(scope.Connection, scope.Transaction, req.ApprovalInstanceId.Value, req, cmd.Comments, ct);
        else if (cmd.Decision.Equals("REJECT", StringComparison.OrdinalIgnoreCase))
            await workflowService.RejectAsync(scope.Connection, scope.Transaction, req.ApprovalInstanceId.Value, req, cmd.Comments ?? string.Empty, ct);
        else
            throw new ValidationException("Decision must be 'APPROVE' or 'REJECT'.");

        await UpdateOtApprovalStateAsync(scope.Connection, scope.Transaction, req, ct);

        var emp = await scope.Connection.QueryFirstAsync<HrisEmployee>(new CommandDefinition(
            "SELECT * FROM HrisEmployees WHERE Id = @Id;", new { Id = req.EmployeeId }, scope.Transaction, cancellationToken: ct));
        var policy = await scope.Connection.QueryFirstAsync<HrisOvertimePolicy>(new CommandDefinition(
            "SELECT * FROM HrisOvertimePolicies WHERE Id = @Id;", new { Id = req.OvertimePolicyId }, scope.Transaction, cancellationToken: ct));

        if (req.ApprovalStatus == ApprovalStatus.Approved)
            await OnOvertimeApprovedAsync(scope.Connection, scope.Transaction, req, policy, ct);

        await scope.CommitAsync(ct);
        return MapOtDto(req, emp.EmployeeNumber, emp.FullName, policy.Name, false);
    }

    public async Task<OvertimeRequestDto> HandleAsync(VoidOvertimeRequestCommand cmd, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var req = await scope.Connection.QueryFirstOrDefaultAsync<HrisOvertimeRequest>(new CommandDefinition(
            "SELECT * FROM HrisOvertimeRequests WHERE Id = @Id AND IsDeleted = 0;", new { cmd.Id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Overtime request not found.");

        await workflowService.VoidAsync(scope.Connection, scope.Transaction, req, cmd.Reason, ct);
        await UpdateOtApprovalStateAsync(scope.Connection, scope.Transaction, req, ct);

        if (req.ToilHoursCredited > 0)
        {
            var toilTypeId = await scope.Connection.QueryFirstOrDefaultAsync<Guid?>(new CommandDefinition(
                "SELECT Id FROM HrisLeaveTypes WHERE Code = 'TOIL' AND IsDeleted = 0;", transaction: scope.Transaction, cancellationToken: ct));
            if (toilTypeId.HasValue)
            {
                await leaveLedger.PostEntryAsync(scope.Connection, scope.Transaction, req.EmployeeId, toilTypeId.Value,
                    "ReversalCredit", -Math.Round(req.ToilHoursCredited / 8m, 2), DateOnly.FromDateTime(DateTime.UtcNow), null,
                    $"OT-TOIL-REV:{req.Id:N}", nameof(HrisOvertimeRequest), req.Id, $"Voided OT {req.DocumentNumber}",
                    auditService.CurrentActor, ct);
            }
        }

        await recalcService.RecalculateDayAsync(scope.Connection, scope.Transaction, req.EmployeeId, req.WorkDate,
            $"Overtime voided ({req.DocumentNumber})", auditService.CurrentActor, ct);

        var emp = await scope.Connection.QueryFirstAsync<HrisEmployee>(new CommandDefinition(
            "SELECT * FROM HrisEmployees WHERE Id = @Id;", new { Id = req.EmployeeId }, scope.Transaction, cancellationToken: ct));
        var policy = await scope.Connection.QueryFirstAsync<HrisOvertimePolicy>(new CommandDefinition(
            "SELECT * FROM HrisOvertimePolicies WHERE Id = @Id;", new { Id = req.OvertimePolicyId }, scope.Transaction, cancellationToken: ct));
        await scope.CommitAsync(ct);

        return MapOtDto(req, emp.EmployeeNumber, emp.FullName, policy.Name, false);
    }

    private async Task SubmitOtCoreAsync(IDbConnection conn, IDbTransaction tx, HrisOvertimeRequest req, HrisEmployee emp, HrisOvertimePolicy policy, CancellationToken ct)
    {
        var summary = $"{emp.FullName} · {req.WorkDate:yyyy-MM-dd} ({req.DayType}) · {req.ApprovedMinutes / 60m:0.##}h · Idx {req.CalculatedIndexUnits}";
        await workflowService.SubmitAsync(conn, tx, req, OvertimeMenuCode, $"Overtime SPL ({req.WorkDate:yyyy-MM-dd})", summary, req.Reason, ct);
        await UpdateOtApprovalStateAsync(conn, tx, req, ct);
        if (req.ApprovalStatus == ApprovalStatus.Approved)
            await OnOvertimeApprovedAsync(conn, tx, req, policy, ct);
    }

    private async Task OnOvertimeApprovedAsync(IDbConnection conn, IDbTransaction tx, HrisOvertimeRequest req, HrisOvertimePolicy policy, CancellationToken ct)
    {
        if (req.CompensationMode.Equals("ToilConversion", StringComparison.OrdinalIgnoreCase) && req.ToilHoursCredited > 0)
        {
            var toilTypeId = await conn.QueryFirstOrDefaultAsync<Guid?>(new CommandDefinition(
                "SELECT Id FROM HrisLeaveTypes WHERE Code = 'TOIL' AND IsDeleted = 0;", transaction: tx, cancellationToken: ct));
            if (toilTypeId.HasValue)
            {
                var days = Math.Round(req.ToilHoursCredited / 8m, 2);
                var expiry = req.WorkDate.AddDays(Math.Max(1, policy.ToilExpiryDays));
                await leaveLedger.PostEntryAsync(conn, tx, req.EmployeeId, toilTypeId.Value,
                    "ToilCredit", days, req.WorkDate, expiry,
                    $"OT-TOIL:{req.Id:N}", nameof(HrisOvertimeRequest), req.Id,
                    $"Converted from OT {req.DocumentNumber} ({req.ToilHoursCredited:0.##}h)",
                    auditService.CurrentActor, ct);
            }
        }

        await recalcService.RecalculateDayAsync(conn, tx, req.EmployeeId, req.WorkDate,
            $"Approved overtime {req.DocumentNumber}", auditService.CurrentActor, ct);
    }

    private static Task UpdateOtApprovalStateAsync(IDbConnection conn, IDbTransaction tx, HrisOvertimeRequest req, CancellationToken ct) =>
        conn.ExecuteAsync(new CommandDefinition("""
            UPDATE HrisOvertimeRequests
            SET ApprovalStatus = @ApprovalStatus, CurrentStepOrder = @CurrentStepOrder, TotalSteps = @TotalSteps,
                ApprovalInstanceId = @ApprovalInstanceId, SubmittedAt = @SubmittedAt, SubmittedBy = @SubmittedBy,
                FinalizedAt = @FinalizedAt, FinalizedBy = @FinalizedBy, StatusRemarks = @StatusRemarks
            WHERE Id = @Id;
            """, req, tx, cancellationToken: ct));

    private static LeaveTypeDto MapLeaveType(HrisLeaveType t) => new(
        t.Id, t.Code, t.Name, t.IsPaid, t.DeductsBalance, t.AllowHalfDay, t.RequiresAttachment,
        t.AttachmentRequiredAfterDays, t.IncludeRestDaysInCount, t.MaxConsecutiveDays, t.ColorHex, t.IsActive);

    private static OvertimePolicyDto MapOtPolicy(HrisOvertimePolicy p) => new(
        p.Id, p.Code, p.Name, p.CalculationMode, p.TierRulesJson, p.DailyCapHours, p.WeeklyCapHours,
        p.MealAllowanceThresholdHours, p.MinOvertimeMinutes, p.RoundingMinutes, p.AllowToilConversion,
        p.ToilConversionRatio, p.ToilExpiryDays, p.RequireActualPunchMatch, p.IsDefault, p.IsActive);

    private static OvertimeRequestDto MapOtDto(HrisOvertimeRequest r, string empNo, string empName, string policyName, bool canApprove) => new(
        r.Id, r.DocumentNumber, r.EmployeeId, empNo, empName, r.OvertimePolicyId, policyName,
        r.WorkDate, r.StartTimeUtc, r.EndTimeUtc, r.PlannedMinutes, r.ActualMatchedMinutes, r.ApprovedMinutes,
        r.DayType, r.CalculatedIndexUnits, r.CompensationMode, r.ToilHoursCredited,
        r.MealAllowanceEligible, r.ExceedsRegulatoryCap, r.CapWarningMessage, r.Reason,
        r.ApprovalStatus, r.CurrentStepOrder, r.TotalSteps, r.ApprovalInstanceId, r.StatusRemarks, canApprove);

    private sealed class LeavePolicyRow : HrisLeavePolicy
    {
        public string LeaveTypeName { get; init; } = string.Empty;
    }

    private sealed class LedgerRow : HrisLeaveLedgerEntry
    {
        public string LeaveTypeName { get; init; } = string.Empty;
    }

    private sealed class LeaveRequestRow : HrisLeaveRequest
    {
        public string EmployeeNumber { get; init; } = string.Empty;
        public string EmployeeName { get; init; } = string.Empty;
        public string LeaveTypeCode { get; init; } = string.Empty;
        public string LeaveTypeName { get; init; } = string.Empty;
        public string ColorHex { get; init; } = "#0369A1";
        public string? DelegateEmployeeName { get; init; }
        public Guid? LegalEntityId { get; init; }
        public string? HierarchyPath { get; init; }
        public Guid? DirectManagerEmployeeId { get; init; }
        public Guid? MatrixManagerEmployeeId { get; init; }
    }

    private sealed class OvertimeRequestRow : HrisOvertimeRequest
    {
        public string EmployeeNumber { get; init; } = string.Empty;
        public string EmployeeName { get; init; } = string.Empty;
        public string OvertimePolicyName { get; init; } = string.Empty;
        public Guid? LegalEntityId { get; init; }
        public string? HierarchyPath { get; init; }
        public Guid? DirectManagerEmployeeId { get; init; }
        public Guid? MatrixManagerEmployeeId { get; init; }
    }
}
