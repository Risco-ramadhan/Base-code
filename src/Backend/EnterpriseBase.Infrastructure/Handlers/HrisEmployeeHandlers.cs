using System.Data;
using Dapper;
using EnterpriseBase.Application.Common.CQRS;
using EnterpriseBase.Application.Common.Models;
using EnterpriseBase.Application.Features.Hris;
using EnterpriseBase.Domain.Entities;
using EnterpriseBase.Domain.Exceptions;
using EnterpriseBase.Infrastructure.Persistence.Dapper;
using EnterpriseBase.Infrastructure.Services;

namespace EnterpriseBase.Infrastructure.Handlers;

public sealed class HrisEmployeeHandlers(
    ISqlConnectionFactory connectionFactory,
    IDapperUnitOfWork unitOfWork,
    IDapperAuditService auditService,
    HrisScopeService scopeService) :
    IQueryHandler<GetEmployeesQuery, EmployeeListResultDto>,
    IQueryHandler<GetEmployeeDetailQuery, EmployeeDetailDto>,
    IQueryHandler<GetMyEmployeeProfileQuery, EmployeeDetailDto?>,
    ICommandHandler<CreateEmployeeCommand, EmployeeDetailDto>,
    ICommandHandler<UpdateEmployeeCommand, EmployeeDetailDto>,
    ICommandHandler<DeleteEmployeeCommand, bool>,
    ICommandHandler<RecordEmployeeAssignmentCommand, EmployeeAssignmentDto>,
    ICommandHandler<CreateEmployeeContractCommand, EmployeeContractDto>,
    ICommandHandler<UpdateEmployeeContractCommand, EmployeeContractDto>,
    IQueryHandler<GetExpiringContractsQuery, IReadOnlyList<ExpiringContractDto>>
{
    public async Task<EmployeeListResultDto> HandleAsync(GetEmployeesQuery query, CancellationToken ct = default)
    {
        await using var lease = await connectionFactory.OpenConnectionAsync(ct);
        var dataScope = await scopeService.ResolveScopeAsync(lease.Connection, null, ct);

        var rows = (await lease.Connection.QueryAsync<EmployeeJoinedRow>(new CommandDefinition("""
            SELECT e.Id, e.EmployeeNumber, e.AttendanceDevicePin, e.UserId, e.FullName, e.Email, e.Phone,
                   e.JoinDate, e.EmploymentStatus, e.EmploymentType, e.CustomAttributesJson,
                   a.LegalEntityId, le.Name AS LegalEntityName,
                   a.OrgUnitId, o.Name AS OrgUnitName, o.HierarchyPath AS OrgUnitHierarchyPath,
                   a.WorkLocationId, wl.Name AS WorkLocationName,
                   p.Title AS JobPositionTitle, g.Name AS JobGradeName,
                   a.DirectManagerEmployeeId, a.MatrixManagerEmployeeId,
                   mgr.FullName AS DirectManagerName
            FROM HrisEmployees e
            LEFT JOIN HrisEmployeeAssignments a ON a.EmployeeId = e.Id AND a.EffectiveTo IS NULL AND a.IsDeleted = 0
            LEFT JOIN HrisLegalEntities le ON le.Id = a.LegalEntityId AND le.IsDeleted = 0
            LEFT JOIN HrisOrgUnits o ON o.Id = a.OrgUnitId AND o.IsDeleted = 0
            LEFT JOIN HrisWorkLocations wl ON wl.Id = a.WorkLocationId AND wl.IsDeleted = 0
            LEFT JOIN HrisJobPositions p ON p.Id = a.JobPositionId AND p.IsDeleted = 0
            LEFT JOIN HrisJobGrades g ON g.Id = a.JobGradeId AND g.IsDeleted = 0
            LEFT JOIN HrisEmployees mgr ON mgr.Id = a.DirectManagerEmployeeId AND mgr.IsDeleted = 0
            WHERE e.IsDeleted = 0
            ORDER BY e.EmployeeNumber ASC;
            """, cancellationToken: ct))).ToList();

        // Enforce Row-Level DataScope
        var scoped = rows
            .Where(r => scopeService.CanAccessEmployee(
                dataScope, r.Id, r.LegalEntityId, r.OrgUnitHierarchyPath,
                r.DirectManagerEmployeeId, r.MatrixManagerEmployeeId))
            .ToList();

        var empIds = scoped.Select(r => r.Id).ToArray();
        var activeContractEnds = empIds.Length > 0
            ? (await lease.Connection.QueryAsync<(Guid EmployeeId, DateOnly? EndDate)>(new CommandDefinition("""
                SELECT EmployeeId, EndDate
                FROM HrisEmployeeContracts
                WHERE EmployeeId IN @Ids AND Status = 'Active' AND IsDeleted = 0
                ORDER BY StartDate DESC;
                """, new { Ids = empIds }, cancellationToken: ct)))
                .GroupBy(x => x.EmployeeId)
                .ToDictionary(g => g.Key, g => g.First().EndDate)
            : new Dictionary<Guid, DateOnly?>();

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var expiringThreshold = today.AddDays(60);

        var counts = new EmployeeStatusCountsDto(
            Total: scoped.Count,
            Active: scoped.Count(r => r.EmploymentStatus.Equals("Active", StringComparison.OrdinalIgnoreCase)),
            Probation: scoped.Count(r => r.EmploymentStatus.Equals("Probation", StringComparison.OrdinalIgnoreCase)),
            Resigned: scoped.Count(r => r.EmploymentStatus.Equals("Resigned", StringComparison.OrdinalIgnoreCase) ||
                                        r.EmploymentStatus.Equals("Terminated", StringComparison.OrdinalIgnoreCase)),
            ExpiringContracts: scoped.Count(r =>
                activeContractEnds.TryGetValue(r.Id, out var end) && end.HasValue && end.Value >= today && end.Value <= expiringThreshold));

        IEnumerable<EmployeeJoinedRow> filtered = scoped;
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLowerInvariant();
            filtered = filtered.Where(r =>
                r.EmployeeNumber.ToLowerInvariant().Contains(term) ||
                r.FullName.ToLowerInvariant().Contains(term) ||
                (r.Email?.ToLowerInvariant().Contains(term) ?? false) ||
                (r.AttendanceDevicePin?.ToLowerInvariant().Contains(term) ?? false) ||
                (r.JobPositionTitle?.ToLowerInvariant().Contains(term) ?? false));
        }
        if (query.LegalEntityId.HasValue)
            filtered = filtered.Where(r => r.LegalEntityId == query.LegalEntityId);
        if (query.OrgUnitId.HasValue)
            filtered = filtered.Where(r => r.OrgUnitId == query.OrgUnitId);
        if (query.WorkLocationId.HasValue)
            filtered = filtered.Where(r => r.WorkLocationId == query.WorkLocationId);
        if (!string.IsNullOrWhiteSpace(query.EmploymentStatus))
            filtered = filtered.Where(r => r.EmploymentStatus.Equals(query.EmploymentStatus.Trim(), StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(query.EmploymentType))
            filtered = filtered.Where(r => r.EmploymentType.Equals(query.EmploymentType.Trim(), StringComparison.OrdinalIgnoreCase));

        var materialized = filtered.ToList();
        var page = query.Page < 1 ? 1 : query.Page;
        var pageSize = Math.Clamp(query.PageSize, 1, 100);

        var items = materialized
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(r => new EmployeeListItemDto(
                r.Id, r.EmployeeNumber, r.AttendanceDevicePin, r.UserId, r.FullName, r.Email, r.Phone,
                r.JoinDate, r.EmploymentStatus, r.EmploymentType,
                r.LegalEntityName, r.OrgUnitName, r.WorkLocationName, r.JobPositionTitle, r.JobGradeName,
                r.DirectManagerName, activeContractEnds.GetValueOrDefault(r.Id),
                HrisScopeService.ParseCustomAttributes(r.CustomAttributesJson)))
            .ToList();

        return new EmployeeListResultDto(
            new PagedResponse<EmployeeListItemDto>
            {
                Items = items,
                Page = page,
                PageSize = pageSize,
                TotalCount = materialized.Count
            },
            counts,
            dataScope.EffectiveScope);
    }

    public async Task<EmployeeDetailDto> HandleAsync(GetEmployeeDetailQuery query, CancellationToken ct = default)
    {
        await using var lease = await connectionFactory.OpenConnectionAsync(ct);
        var dataScope = await scopeService.ResolveScopeAsync(lease.Connection, null, ct);
        return await LoadEmployeeDetailAsync(lease.Connection, null, query.Id, dataScope, enforceScope: true, ct);
    }

    public async Task<EmployeeDetailDto?> HandleAsync(GetMyEmployeeProfileQuery query, CancellationToken ct = default)
    {
        await using var lease = await connectionFactory.OpenConnectionAsync(ct);
        var dataScope = await scopeService.ResolveScopeAsync(lease.Connection, null, ct);
        if (!dataScope.EmployeeId.HasValue)
            return null;

        // Self ESS profile always sees own sensitive fields cleanly
        var selfScope = dataScope with { CanViewSensitive = true };
        return await LoadEmployeeDetailAsync(lease.Connection, null, dataScope.EmployeeId.Value, selfScope, enforceScope: false, ct);
    }

    public async Task<EmployeeDetailDto> HandleAsync(CreateEmployeeCommand cmd, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(cmd.EmployeeNumber) || string.IsNullOrWhiteSpace(cmd.FullName))
            throw new ValidationException("EmployeeNumber and FullName are required.");

        var empNo = cmd.EmployeeNumber.Trim().ToUpperInvariant();
        var pin = string.IsNullOrWhiteSpace(cmd.AttendanceDevicePin) ? null : cmd.AttendanceDevicePin.Trim();

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var dataScope = await scopeService.ResolveScopeAsync(scope.Connection, scope.Transaction, ct);

        await EnsureUniqueEmployeeKeysAsync(scope.Connection, scope.Transaction, null, empNo, pin, cmd.UserId, ct);
        var customJson = await scopeService.ValidateAndSerializeCustomAttributesAsync(
            scope.Connection, scope.Transaction, "Employee", cmd.CustomAttributes, ct);

        var now = DateTime.UtcNow;
        var actor = auditService.CurrentActor;
        var emp = new HrisEmployee
        {
            Id = Guid.NewGuid(),
            EmployeeNumber = empNo,
            AttendanceDevicePin = pin,
            UserId = cmd.UserId,
            FullName = cmd.FullName.Trim(),
            PreferredName = cmd.PreferredName?.Trim(),
            Email = cmd.Email?.Trim().ToLowerInvariant(),
            Phone = cmd.Phone?.Trim(),
            Gender = cmd.Gender?.Trim(),
            DateOfBirth = cmd.DateOfBirth,
            NationalId = cmd.NationalId?.Trim(),
            TaxId = cmd.TaxId?.Trim(),
            PtkpStatus = string.IsNullOrWhiteSpace(cmd.PtkpStatus) ? "TK/0" : cmd.PtkpStatus.Trim().ToUpperInvariant(),
            BankName = cmd.BankName?.Trim(),
            BankAccountNumber = cmd.BankAccountNumber?.Trim(),
            BankAccountHolder = cmd.BankAccountHolder?.Trim(),
            JoinDate = cmd.JoinDate,
            EmploymentStatus = string.IsNullOrWhiteSpace(cmd.EmploymentStatus) ? "Active" : cmd.EmploymentStatus.Trim(),
            EmploymentType = string.IsNullOrWhiteSpace(cmd.EmploymentType) ? "PKWTT" : cmd.EmploymentType.Trim(),
            CustomAttributesJson = customJson,
            CreatedAt = now,
            CreatedBy = actor
        };

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO HrisEmployees
                (Id, EmployeeNumber, AttendanceDevicePin, UserId, FullName, PreferredName, Email, Phone,
                 Gender, DateOfBirth, NationalId, TaxId, PtkpStatus, BankName, BankAccountNumber, BankAccountHolder,
                 JoinDate, ResignDate, EmploymentStatus, EmploymentType, CustomAttributesJson,
                 CreatedAt, CreatedBy, IsDeleted)
            VALUES
                (@Id, @EmployeeNumber, @AttendanceDevicePin, @UserId, @FullName, @PreferredName, @Email, @Phone,
                 @Gender, @DateOfBirth, @NationalId, @TaxId, @PtkpStatus, @BankName, @BankAccountNumber, @BankAccountHolder,
                 @JoinDate, @ResignDate, @EmploymentStatus, @EmploymentType, @CustomAttributesJson,
                 @CreatedAt, @CreatedBy, 0);
            """, emp, scope.Transaction, cancellationToken: ct));

        var initialAssign = new HrisEmployeeAssignment
        {
            Id = Guid.NewGuid(),
            EmployeeId = emp.Id,
            EffectiveFrom = cmd.JoinDate,
            EffectiveTo = null,
            ChangeReason = "Hire",
            LegalEntityId = cmd.LegalEntityId,
            OrgUnitId = cmd.OrgUnitId,
            WorkLocationId = cmd.WorkLocationId,
            JobPositionId = cmd.JobPositionId,
            JobGradeId = cmd.JobGradeId,
            DirectManagerEmployeeId = cmd.DirectManagerEmployeeId,
            MatrixManagerEmployeeId = cmd.MatrixManagerEmployeeId,
            Notes = "Initial onboarding assignment",
            CreatedAt = now,
            CreatedBy = actor
        };

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO HrisEmployeeAssignments
                (Id, EmployeeId, EffectiveFrom, EffectiveTo, ChangeReason, LegalEntityId, OrgUnitId,
                 WorkLocationId, JobPositionId, JobGradeId, DirectManagerEmployeeId, MatrixManagerEmployeeId,
                 Notes, CreatedAt, CreatedBy, IsDeleted)
            VALUES
                (@Id, @EmployeeId, @EffectiveFrom, @EffectiveTo, @ChangeReason, @LegalEntityId, @OrgUnitId,
                 @WorkLocationId, @JobPositionId, @JobGradeId, @DirectManagerEmployeeId, @MatrixManagerEmployeeId,
                 @Notes, @CreatedAt, @CreatedBy, 0);
            """, initialAssign, scope.Transaction, cancellationToken: ct));

        if (!string.IsNullOrWhiteSpace(cmd.InitialContractNumber))
        {
            var contract = new HrisEmployeeContract
            {
                Id = Guid.NewGuid(),
                EmployeeId = emp.Id,
                ContractNumber = cmd.InitialContractNumber.Trim(),
                ContractType = emp.EmploymentType,
                StartDate = cmd.JoinDate,
                EndDate = cmd.InitialContractEndDate,
                ProbationEndDate = cmd.ProbationEndDate,
                Status = "Active",
                CreatedAt = now,
                CreatedBy = actor
            };

            await scope.Connection.ExecuteAsync(new CommandDefinition("""
                INSERT INTO HrisEmployeeContracts
                    (Id, EmployeeId, ContractNumber, ContractType, StartDate, EndDate, ProbationEndDate,
                     Status, Notes, CreatedAt, CreatedBy, IsDeleted)
                VALUES
                    (@Id, @EmployeeId, @ContractNumber, @ContractType, @StartDate, @EndDate, @ProbationEndDate,
                     @Status, @Notes, @CreatedAt, @CreatedBy, 0);
                """, contract, scope.Transaction, cancellationToken: ct));
        }

        await auditService.WriteCreateAsync(scope.Connection, scope.Transaction, nameof(HrisEmployee), emp.Id, emp, ct);
        var detail = await LoadEmployeeDetailAsync(scope.Connection, scope.Transaction, emp.Id, dataScope, enforceScope: false, ct);
        await scope.CommitAsync(ct);
        return detail;
    }

    public async Task<EmployeeDetailDto> HandleAsync(UpdateEmployeeCommand cmd, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(cmd.FullName))
            throw new ValidationException("FullName is required.");

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var dataScope = await scopeService.ResolveScopeAsync(scope.Connection, scope.Transaction, ct);

        var old = await scope.Connection.QueryFirstOrDefaultAsync<HrisEmployee>(new CommandDefinition(
            "SELECT * FROM HrisEmployees WHERE Id = @Id AND IsDeleted = 0;",
            new { cmd.Id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Employee not found.");

        var pin = string.IsNullOrWhiteSpace(cmd.AttendanceDevicePin) ? null : cmd.AttendanceDevicePin.Trim();
        await EnsureUniqueEmployeeKeysAsync(scope.Connection, scope.Transaction, old.Id, old.EmployeeNumber, pin, cmd.UserId, ct);

        var customJson = await scopeService.ValidateAndSerializeCustomAttributesAsync(
            scope.Connection, scope.Transaction, "Employee", cmd.CustomAttributes, ct);

        // Preserve existing sensitive values if caller lacked ViewSensitive and passed masked placeholders
        var natId = !dataScope.CanViewSensitive && (cmd.NationalId?.Contains('•') ?? false) ? old.NationalId : cmd.NationalId?.Trim();
        var taxId = !dataScope.CanViewSensitive && (cmd.TaxId?.Contains('•') ?? false) ? old.TaxId : cmd.TaxId?.Trim();
        var bankAcc = !dataScope.CanViewSensitive && (cmd.BankAccountNumber?.Contains('•') ?? false) ? old.BankAccountNumber : cmd.BankAccountNumber?.Trim();

        var updated = new HrisEmployee
        {
            Id = old.Id,
            EmployeeNumber = old.EmployeeNumber,
            AttendanceDevicePin = pin,
            UserId = cmd.UserId,
            FullName = cmd.FullName.Trim(),
            PreferredName = cmd.PreferredName?.Trim(),
            Email = cmd.Email?.Trim().ToLowerInvariant(),
            Phone = cmd.Phone?.Trim(),
            Gender = cmd.Gender?.Trim(),
            DateOfBirth = cmd.DateOfBirth,
            NationalId = natId,
            TaxId = taxId,
            PtkpStatus = string.IsNullOrWhiteSpace(cmd.PtkpStatus) ? old.PtkpStatus : cmd.PtkpStatus.Trim().ToUpperInvariant(),
            BankName = cmd.BankName?.Trim(),
            BankAccountNumber = bankAcc,
            BankAccountHolder = cmd.BankAccountHolder?.Trim(),
            JoinDate = cmd.JoinDate,
            ResignDate = cmd.ResignDate,
            EmploymentStatus = string.IsNullOrWhiteSpace(cmd.EmploymentStatus) ? old.EmploymentStatus : cmd.EmploymentStatus.Trim(),
            EmploymentType = string.IsNullOrWhiteSpace(cmd.EmploymentType) ? old.EmploymentType : cmd.EmploymentType.Trim(),
            CustomAttributesJson = customJson,
            CreatedAt = old.CreatedAt,
            CreatedBy = old.CreatedBy,
            UpdatedAt = DateTime.UtcNow,
            UpdatedBy = auditService.CurrentActor
        };

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            UPDATE HrisEmployees
            SET AttendanceDevicePin = @AttendanceDevicePin, UserId = @UserId, FullName = @FullName,
                PreferredName = @PreferredName, Email = @Email, Phone = @Phone, Gender = @Gender,
                DateOfBirth = @DateOfBirth, NationalId = @NationalId, TaxId = @TaxId, PtkpStatus = @PtkpStatus,
                BankName = @BankName, BankAccountNumber = @BankAccountNumber, BankAccountHolder = @BankAccountHolder,
                JoinDate = @JoinDate, ResignDate = @ResignDate, EmploymentStatus = @EmploymentStatus,
                EmploymentType = @EmploymentType, CustomAttributesJson = @CustomAttributesJson,
                UpdatedAt = @UpdatedAt, UpdatedBy = @UpdatedBy
            WHERE Id = @Id;
            """, updated, scope.Transaction, cancellationToken: ct));

        await auditService.WriteUpdateAsync(scope.Connection, scope.Transaction, nameof(HrisEmployee), old.Id, old, updated, ct);
        var detail = await LoadEmployeeDetailAsync(scope.Connection, scope.Transaction, old.Id, dataScope, enforceScope: false, ct);
        await scope.CommitAsync(ct);
        return detail;
    }

    public async Task<bool> HandleAsync(DeleteEmployeeCommand cmd, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var old = await scope.Connection.QueryFirstOrDefaultAsync<HrisEmployee>(new CommandDefinition(
            "SELECT * FROM HrisEmployees WHERE Id = @Id AND IsDeleted = 0;",
            new { cmd.Id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Employee not found.");

        await scope.Connection.ExecuteAsync(new CommandDefinition(
            "UPDATE HrisEmployees SET IsDeleted = 1, DeletedAt = @Now, DeletedBy = @Actor WHERE Id = @Id;",
            new { Now = DateTime.UtcNow, Actor = auditService.CurrentActor, cmd.Id }, scope.Transaction, cancellationToken: ct));

        await auditService.WriteSoftDeleteAsync(scope.Connection, scope.Transaction, nameof(HrisEmployee), old.Id, old, ct);
        await scope.CommitAsync(ct);
        return true;
    }

    // =========================================================================
    // Effective-Dated Assignment Mutation / Promotion (SCD Type-2)
    // =========================================================================
    public async Task<EmployeeAssignmentDto> HandleAsync(RecordEmployeeAssignmentCommand cmd, CancellationToken ct = default)
    {
        if (cmd.DirectManagerEmployeeId == cmd.EmployeeId || cmd.MatrixManagerEmployeeId == cmd.EmployeeId)
            throw new ValidationException("An employee cannot be their own manager.");

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);

        var empExists = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM HrisEmployees WHERE Id = @Id AND IsDeleted = 0;",
            new { Id = cmd.EmployeeId }, scope.Transaction, cancellationToken: ct));
        if (empExists == 0)
            throw new NotFoundException("Employee not found.");

        var current = await scope.Connection.QueryFirstOrDefaultAsync<HrisEmployeeAssignment>(new CommandDefinition("""
            SELECT * FROM HrisEmployeeAssignments
            WHERE EmployeeId = @EmployeeId AND EffectiveTo IS NULL AND IsDeleted = 0
            ORDER BY EffectiveFrom DESC;
            """, new { cmd.EmployeeId }, scope.Transaction, cancellationToken: ct));

        var now = DateTime.UtcNow;
        var actor = auditService.CurrentActor;

        if (current is not null)
        {
            if (cmd.EffectiveFrom <= current.EffectiveFrom)
                throw new ValidationException($"New assignment EffectiveFrom ({cmd.EffectiveFrom:yyyy-MM-dd}) must be after the current assignment start date ({current.EffectiveFrom:yyyy-MM-dd}).");

            var closeDate = cmd.EffectiveFrom.AddDays(-1);
            await scope.Connection.ExecuteAsync(new CommandDefinition("""
                UPDATE HrisEmployeeAssignments
                SET EffectiveTo = @CloseDate, UpdatedAt = @Now, UpdatedBy = @Actor
                WHERE Id = @Id;
                """, new { CloseDate = closeDate, Now = now, Actor = actor, current.Id }, scope.Transaction, cancellationToken: ct));
        }

        var next = new HrisEmployeeAssignment
        {
            Id = Guid.NewGuid(),
            EmployeeId = cmd.EmployeeId,
            EffectiveFrom = cmd.EffectiveFrom,
            EffectiveTo = null,
            ChangeReason = string.IsNullOrWhiteSpace(cmd.ChangeReason) ? "Mutation" : cmd.ChangeReason.Trim(),
            LegalEntityId = cmd.LegalEntityId,
            OrgUnitId = cmd.OrgUnitId,
            WorkLocationId = cmd.WorkLocationId,
            JobPositionId = cmd.JobPositionId,
            JobGradeId = cmd.JobGradeId,
            DirectManagerEmployeeId = cmd.DirectManagerEmployeeId,
            MatrixManagerEmployeeId = cmd.MatrixManagerEmployeeId,
            Notes = cmd.Notes?.Trim(),
            CreatedAt = now,
            CreatedBy = actor
        };

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO HrisEmployeeAssignments
                (Id, EmployeeId, EffectiveFrom, EffectiveTo, ChangeReason, LegalEntityId, OrgUnitId,
                 WorkLocationId, JobPositionId, JobGradeId, DirectManagerEmployeeId, MatrixManagerEmployeeId,
                 Notes, CreatedAt, CreatedBy, IsDeleted)
            VALUES
                (@Id, @EmployeeId, @EffectiveFrom, @EffectiveTo, @ChangeReason, @LegalEntityId, @OrgUnitId,
                 @WorkLocationId, @JobPositionId, @JobGradeId, @DirectManagerEmployeeId, @MatrixManagerEmployeeId,
                 @Notes, @CreatedAt, @CreatedBy, 0);
            """, next, scope.Transaction, cancellationToken: ct));

        await auditService.WriteCreateAsync(scope.Connection, scope.Transaction, nameof(HrisEmployeeAssignment), next.Id, next, ct);
        var loaded = (await LoadAssignmentsAsync(scope.Connection, scope.Transaction, cmd.EmployeeId, ct)).First(a => a.Id == next.Id);
        await scope.CommitAsync(ct);
        return loaded;
    }

    // =========================================================================
    // Employee Contracts (PKWT / PKWTT) & Expiring Radar
    // =========================================================================
    public async Task<EmployeeContractDto> HandleAsync(CreateEmployeeContractCommand cmd, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(cmd.ContractNumber))
            throw new ValidationException("ContractNumber is required.");
        if (cmd.EndDate.HasValue && cmd.EndDate.Value < cmd.StartDate)
            throw new ValidationException("Contract EndDate cannot be earlier than StartDate.");

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);

        if (cmd.Status.Equals("Active", StringComparison.OrdinalIgnoreCase))
        {
            await scope.Connection.ExecuteAsync(new CommandDefinition("""
                UPDATE HrisEmployeeContracts
                SET Status = 'Completed', UpdatedAt = @Now, UpdatedBy = @Actor
                WHERE EmployeeId = @EmployeeId AND Status = 'Active' AND IsDeleted = 0;
                """, new { Now = DateTime.UtcNow, Actor = auditService.CurrentActor, cmd.EmployeeId },
                scope.Transaction, cancellationToken: ct));
        }

        var c = new HrisEmployeeContract
        {
            Id = Guid.NewGuid(),
            EmployeeId = cmd.EmployeeId,
            ContractNumber = cmd.ContractNumber.Trim(),
            ContractType = string.IsNullOrWhiteSpace(cmd.ContractType) ? "PKWT" : cmd.ContractType.Trim(),
            StartDate = cmd.StartDate,
            EndDate = cmd.EndDate,
            ProbationEndDate = cmd.ProbationEndDate,
            Status = string.IsNullOrWhiteSpace(cmd.Status) ? "Active" : cmd.Status.Trim(),
            Notes = cmd.Notes?.Trim(),
            CreatedAt = DateTime.UtcNow,
            CreatedBy = auditService.CurrentActor
        };

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO HrisEmployeeContracts
                (Id, EmployeeId, ContractNumber, ContractType, StartDate, EndDate, ProbationEndDate,
                 Status, Notes, CreatedAt, CreatedBy, IsDeleted)
            VALUES
                (@Id, @EmployeeId, @ContractNumber, @ContractType, @StartDate, @EndDate, @ProbationEndDate,
                 @Status, @Notes, @CreatedAt, @CreatedBy, 0);
            """, c, scope.Transaction, cancellationToken: ct));

        await auditService.WriteCreateAsync(scope.Connection, scope.Transaction, nameof(HrisEmployeeContract), c.Id, c, ct);
        await scope.CommitAsync(ct);
        return MapContract(c);
    }

    public async Task<EmployeeContractDto> HandleAsync(UpdateEmployeeContractCommand cmd, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var old = await scope.Connection.QueryFirstOrDefaultAsync<HrisEmployeeContract>(new CommandDefinition(
            "SELECT * FROM HrisEmployeeContracts WHERE Id = @Id AND IsDeleted = 0;",
            new { cmd.Id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Contract not found.");

        var updated = new HrisEmployeeContract
        {
            Id = old.Id,
            EmployeeId = old.EmployeeId,
            ContractNumber = cmd.ContractNumber.Trim(),
            ContractType = cmd.ContractType.Trim(),
            StartDate = cmd.StartDate,
            EndDate = cmd.EndDate,
            ProbationEndDate = cmd.ProbationEndDate,
            Status = cmd.Status.Trim(),
            Notes = cmd.Notes?.Trim(),
            CreatedAt = old.CreatedAt,
            CreatedBy = old.CreatedBy,
            UpdatedAt = DateTime.UtcNow,
            UpdatedBy = auditService.CurrentActor
        };

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            UPDATE HrisEmployeeContracts
            SET ContractNumber = @ContractNumber, ContractType = @ContractType, StartDate = @StartDate,
                EndDate = @EndDate, ProbationEndDate = @ProbationEndDate, Status = @Status, Notes = @Notes,
                UpdatedAt = @UpdatedAt, UpdatedBy = @UpdatedBy
            WHERE Id = @Id;
            """, updated, scope.Transaction, cancellationToken: ct));

        await auditService.WriteUpdateAsync(scope.Connection, scope.Transaction, nameof(HrisEmployeeContract), old.Id, old, updated, ct);
        await scope.CommitAsync(ct);
        return MapContract(updated);
    }

    public async Task<IReadOnlyList<ExpiringContractDto>> HandleAsync(GetExpiringContractsQuery query, CancellationToken ct = default)
    {
        await using var lease = await connectionFactory.OpenConnectionAsync(ct);
        var dataScope = await scopeService.ResolveScopeAsync(lease.Connection, null, ct);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var limitDate = today.AddDays(Math.Clamp(query.WithinDays, 1, 365));

        var rows = await lease.Connection.QueryAsync<ExpiringContractRow>(new CommandDefinition("""
            SELECT c.Id AS ContractId, c.EmployeeId, e.EmployeeNumber, e.FullName AS EmployeeName,
                   o.Name AS OrgUnitName, c.ContractNumber, c.ContractType, c.EndDate,
                   a.LegalEntityId, o.HierarchyPath AS OrgUnitHierarchyPath,
                   a.DirectManagerEmployeeId, a.MatrixManagerEmployeeId
            FROM HrisEmployeeContracts c
            INNER JOIN HrisEmployees e ON e.Id = c.EmployeeId AND e.IsDeleted = 0
            LEFT JOIN HrisEmployeeAssignments a ON a.EmployeeId = e.Id AND a.EffectiveTo IS NULL AND a.IsDeleted = 0
            LEFT JOIN HrisOrgUnits o ON o.Id = a.OrgUnitId AND o.IsDeleted = 0
            WHERE c.IsDeleted = 0
              AND c.Status = 'Active'
              AND c.EndDate IS NOT NULL
              AND c.EndDate <= @LimitDate
            ORDER BY c.EndDate ASC;
            """, new { LimitDate = limitDate }, cancellationToken: ct));

        return rows
            .Where(r => scopeService.CanAccessEmployee(
                dataScope, r.EmployeeId, r.LegalEntityId, r.OrgUnitHierarchyPath,
                r.DirectManagerEmployeeId, r.MatrixManagerEmployeeId))
            .Select(r => new ExpiringContractDto(
                r.ContractId, r.EmployeeId, r.EmployeeNumber, r.EmployeeName, r.OrgUnitName,
                r.ContractNumber, r.ContractType, r.EndDate, r.EndDate.DayNumber - today.DayNumber))
            .ToList();
    }

    // =========================================================================
    // Helpers
    // =========================================================================
    private async Task<EmployeeDetailDto> LoadEmployeeDetailAsync(
        IDbConnection conn, IDbTransaction? tx, Guid employeeId, HrisDataScopeContext dataScope, bool enforceScope, CancellationToken ct)
    {
        var emp = await conn.QueryFirstOrDefaultAsync<HrisEmployee>(new CommandDefinition(
            "SELECT * FROM HrisEmployees WHERE Id = @Id AND IsDeleted = 0;",
            new { Id = employeeId }, tx, cancellationToken: ct))
            ?? throw new NotFoundException("Employee not found.");

        var assignments = await LoadAssignmentsAsync(conn, tx, employeeId, ct);
        var current = assignments.FirstOrDefault(a => a.IsCurrent) ?? assignments.FirstOrDefault();

        if (enforceScope)
        {
            string? path = null;
            if (current is not null)
            {
                path = await conn.QueryFirstOrDefaultAsync<string>(new CommandDefinition(
                    "SELECT HierarchyPath FROM HrisOrgUnits WHERE Id = @Id;",
                    new { Id = current.OrgUnitId }, tx, cancellationToken: ct));
            }

            if (!scopeService.CanAccessEmployee(
                    dataScope, emp.Id, current?.LegalEntityId, path,
                    current?.DirectManagerEmployeeId, current?.MatrixManagerEmployeeId))
            {
                throw new ForbiddenException("You do not have data-scope access to view this employee profile.");
            }
        }

        string? linkedUsername = null;
        if (emp.UserId.HasValue)
        {
            linkedUsername = await conn.QueryFirstOrDefaultAsync<string>(new CommandDefinition(
                "SELECT Username FROM AppUsers WHERE Id = @Id AND IsDeleted = 0;",
                new { Id = emp.UserId.Value }, tx, cancellationToken: ct));
        }

        var contracts = (await conn.QueryAsync<HrisEmployeeContract>(new CommandDefinition(
            "SELECT * FROM HrisEmployeeContracts WHERE EmployeeId = @Id AND IsDeleted = 0 ORDER BY StartDate DESC;",
            new { Id = employeeId }, tx, cancellationToken: ct)))
            .Select(MapContract)
            .ToList();

        var canViewSensitive = dataScope.CanViewSensitive || (dataScope.EmployeeId.HasValue && dataScope.EmployeeId == emp.Id);

        return new EmployeeDetailDto(
            emp.Id, emp.EmployeeNumber, emp.AttendanceDevicePin, emp.UserId, linkedUsername,
            emp.FullName, emp.PreferredName, emp.Email, emp.Phone, emp.Gender, emp.DateOfBirth,
            HrisScopeService.MaskSensitive(emp.NationalId, canViewSensitive),
            HrisScopeService.MaskSensitive(emp.TaxId, canViewSensitive),
            emp.PtkpStatus, emp.BankName,
            HrisScopeService.MaskSensitive(emp.BankAccountNumber, canViewSensitive),
            emp.BankAccountHolder,
            SensitiveDataMasked: !canViewSensitive,
            emp.JoinDate, emp.ResignDate, emp.EmploymentStatus, emp.EmploymentType,
            HrisScopeService.ParseCustomAttributes(emp.CustomAttributesJson),
            current, assignments, contracts);
    }

    private static async Task<IReadOnlyList<EmployeeAssignmentDto>> LoadAssignmentsAsync(
        IDbConnection conn, IDbTransaction? tx, Guid employeeId, CancellationToken ct)
    {
        var rows = await conn.QueryAsync<AssignmentRow>(new CommandDefinition("""
            SELECT a.Id, a.EmployeeId, a.EffectiveFrom, a.EffectiveTo, a.ChangeReason,
                   a.LegalEntityId, le.Name AS LegalEntityName,
                   a.OrgUnitId, o.Name AS OrgUnitName,
                   a.WorkLocationId, wl.Name AS WorkLocationName,
                   a.JobPositionId, p.Title AS JobPositionTitle,
                   a.JobGradeId, g.Name AS JobGradeName,
                   a.DirectManagerEmployeeId, dm.FullName AS DirectManagerName,
                   a.MatrixManagerEmployeeId, mm.FullName AS MatrixManagerName,
                   a.Notes
            FROM HrisEmployeeAssignments a
            INNER JOIN HrisLegalEntities le ON le.Id = a.LegalEntityId
            INNER JOIN HrisOrgUnits o ON o.Id = a.OrgUnitId
            INNER JOIN HrisWorkLocations wl ON wl.Id = a.WorkLocationId
            INNER JOIN HrisJobPositions p ON p.Id = a.JobPositionId
            LEFT JOIN HrisJobGrades g ON g.Id = a.JobGradeId
            LEFT JOIN HrisEmployees dm ON dm.Id = a.DirectManagerEmployeeId AND dm.IsDeleted = 0
            LEFT JOIN HrisEmployees mm ON mm.Id = a.MatrixManagerEmployeeId AND mm.IsDeleted = 0
            WHERE a.EmployeeId = @EmployeeId AND a.IsDeleted = 0
            ORDER BY a.EffectiveFrom DESC;
            """, new { EmployeeId = employeeId }, tx, cancellationToken: ct));

        return rows.Select(r => new EmployeeAssignmentDto(
            r.Id, r.EmployeeId, r.EffectiveFrom, r.EffectiveTo, r.ChangeReason,
            r.LegalEntityId, r.LegalEntityName, r.OrgUnitId, r.OrgUnitName,
            r.WorkLocationId, r.WorkLocationName, r.JobPositionId, r.JobPositionTitle,
            r.JobGradeId, r.JobGradeName, r.DirectManagerEmployeeId, r.DirectManagerName,
            r.MatrixManagerEmployeeId, r.MatrixManagerName, r.Notes,
            IsCurrent: r.EffectiveTo is null)).ToList();
    }

    private static async Task EnsureUniqueEmployeeKeysAsync(
        IDbConnection conn, IDbTransaction tx, Guid? excludeId, string empNo, string? pin, Guid? userId, CancellationToken ct)
    {
        var dupNo = await conn.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM HrisEmployees WHERE UPPER(EmployeeNumber) = @No AND IsDeleted = 0 AND (@Exclude IS NULL OR Id <> @Exclude);",
            new { No = empNo, Exclude = excludeId }, tx, cancellationToken: ct));
        if (dupNo > 0) throw new ConflictException($"Employee number '{empNo}' already exists.");

        if (!string.IsNullOrWhiteSpace(pin))
        {
            var dupPin = await conn.ExecuteScalarAsync<int>(new CommandDefinition(
                "SELECT COUNT(1) FROM HrisEmployees WHERE AttendanceDevicePin = @Pin AND IsDeleted = 0 AND (@Exclude IS NULL OR Id <> @Exclude);",
                new { Pin = pin, Exclude = excludeId }, tx, cancellationToken: ct));
            if (dupPin > 0) throw new ConflictException($"Attendance device PIN '{pin}' is already assigned to another employee.");
        }

        if (userId.HasValue)
        {
            var dupUser = await conn.ExecuteScalarAsync<int>(new CommandDefinition(
                "SELECT COUNT(1) FROM HrisEmployees WHERE UserId = @UserId AND IsDeleted = 0 AND (@Exclude IS NULL OR Id <> @Exclude);",
                new { UserId = userId.Value, Exclude = excludeId }, tx, cancellationToken: ct));
            if (dupUser > 0) throw new ConflictException("This login user account is already linked to another employee.");
        }
    }

    private static EmployeeContractDto MapContract(HrisEmployeeContract c)
    {
        int? daysRemaining = c.EndDate.HasValue
            ? c.EndDate.Value.DayNumber - DateOnly.FromDateTime(DateTime.UtcNow).DayNumber
            : null;
        return new EmployeeContractDto(
            c.Id, c.EmployeeId, c.ContractNumber, c.ContractType,
            c.StartDate, c.EndDate, c.ProbationEndDate, c.Status, c.Notes, daysRemaining);
    }

    private sealed class EmployeeJoinedRow
    {
        public Guid Id { get; init; }
        public string EmployeeNumber { get; init; } = string.Empty;
        public string? AttendanceDevicePin { get; init; }
        public Guid? UserId { get; init; }
        public string FullName { get; init; } = string.Empty;
        public string? Email { get; init; }
        public string? Phone { get; init; }
        public DateOnly JoinDate { get; init; }
        public string EmploymentStatus { get; init; } = "Active";
        public string EmploymentType { get; init; } = "PKWTT";
        public string? CustomAttributesJson { get; init; }
        public Guid? LegalEntityId { get; init; }
        public string? LegalEntityName { get; init; }
        public Guid? OrgUnitId { get; init; }
        public string? OrgUnitName { get; init; }
        public string? OrgUnitHierarchyPath { get; init; }
        public Guid? WorkLocationId { get; init; }
        public string? WorkLocationName { get; init; }
        public string? JobPositionTitle { get; init; }
        public string? JobGradeName { get; init; }
        public Guid? DirectManagerEmployeeId { get; init; }
        public Guid? MatrixManagerEmployeeId { get; init; }
        public string? DirectManagerName { get; init; }
    }

    private sealed class AssignmentRow
    {
        public Guid Id { get; init; }
        public Guid EmployeeId { get; init; }
        public DateOnly EffectiveFrom { get; init; }
        public DateOnly? EffectiveTo { get; init; }
        public string ChangeReason { get; init; } = string.Empty;
        public Guid LegalEntityId { get; init; }
        public string LegalEntityName { get; init; } = string.Empty;
        public Guid OrgUnitId { get; init; }
        public string OrgUnitName { get; init; } = string.Empty;
        public Guid WorkLocationId { get; init; }
        public string WorkLocationName { get; init; } = string.Empty;
        public Guid JobPositionId { get; init; }
        public string JobPositionTitle { get; init; } = string.Empty;
        public Guid? JobGradeId { get; init; }
        public string? JobGradeName { get; init; }
        public Guid? DirectManagerEmployeeId { get; init; }
        public string? DirectManagerName { get; init; }
        public Guid? MatrixManagerEmployeeId { get; init; }
        public string? MatrixManagerName { get; init; }
        public string? Notes { get; init; }
    }

    private sealed class ExpiringContractRow
    {
        public Guid ContractId { get; init; }
        public Guid EmployeeId { get; init; }
        public string EmployeeNumber { get; init; } = string.Empty;
        public string EmployeeName { get; init; } = string.Empty;
        public string? OrgUnitName { get; init; }
        public string ContractNumber { get; init; } = string.Empty;
        public string ContractType { get; init; } = string.Empty;
        public DateOnly EndDate { get; init; }
        public Guid? LegalEntityId { get; init; }
        public string? OrgUnitHierarchyPath { get; init; }
        public Guid? DirectManagerEmployeeId { get; init; }
        public Guid? MatrixManagerEmployeeId { get; init; }
    }
}
