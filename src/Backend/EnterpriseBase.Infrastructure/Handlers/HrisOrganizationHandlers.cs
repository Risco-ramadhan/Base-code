using System.Data;
using System.Text.Json;
using Dapper;
using EnterpriseBase.Application.Common.CQRS;
using EnterpriseBase.Application.Features.Hris;
using EnterpriseBase.Domain.Entities;
using EnterpriseBase.Domain.Exceptions;
using EnterpriseBase.Infrastructure.Persistence.Dapper;
using EnterpriseBase.Infrastructure.Services;

namespace EnterpriseBase.Infrastructure.Handlers;

public sealed class HrisOrganizationHandlers(
    ISqlConnectionFactory connectionFactory,
    IDapperUnitOfWork unitOfWork,
    IDapperAuditService auditService) :
    IQueryHandler<GetLegalEntitiesQuery, IReadOnlyList<LegalEntityDto>>,
    ICommandHandler<CreateLegalEntityCommand, LegalEntityDto>,
    ICommandHandler<UpdateLegalEntityCommand, LegalEntityDto>,
    ICommandHandler<DeleteLegalEntityCommand, bool>,
    IQueryHandler<GetWorkLocationsQuery, IReadOnlyList<WorkLocationDto>>,
    ICommandHandler<CreateWorkLocationCommand, WorkLocationDto>,
    ICommandHandler<UpdateWorkLocationCommand, WorkLocationDto>,
    ICommandHandler<DeleteWorkLocationCommand, bool>,
    IQueryHandler<GetOrgUnitTypesQuery, IReadOnlyList<OrgUnitTypeDto>>,
    ICommandHandler<CreateOrgUnitTypeCommand, OrgUnitTypeDto>,
    ICommandHandler<UpdateOrgUnitTypeCommand, OrgUnitTypeDto>,
    ICommandHandler<DeleteOrgUnitTypeCommand, bool>,
    IQueryHandler<GetOrgUnitsQuery, IReadOnlyList<OrgUnitDto>>,
    ICommandHandler<CreateOrgUnitCommand, OrgUnitDto>,
    ICommandHandler<UpdateOrgUnitCommand, OrgUnitDto>,
    ICommandHandler<DeleteOrgUnitCommand, bool>,
    IQueryHandler<GetJobGradesQuery, IReadOnlyList<JobGradeDto>>,
    ICommandHandler<CreateJobGradeCommand, JobGradeDto>,
    ICommandHandler<UpdateJobGradeCommand, JobGradeDto>,
    ICommandHandler<DeleteJobGradeCommand, bool>,
    IQueryHandler<GetJobPositionsQuery, IReadOnlyList<JobPositionDto>>,
    ICommandHandler<CreateJobPositionCommand, JobPositionDto>,
    ICommandHandler<UpdateJobPositionCommand, JobPositionDto>,
    ICommandHandler<DeleteJobPositionCommand, bool>,
    IQueryHandler<GetCustomFieldDefinitionsQuery, IReadOnlyList<CustomFieldDefinitionDto>>,
    ICommandHandler<CreateCustomFieldDefinitionCommand, CustomFieldDefinitionDto>,
    ICommandHandler<UpdateCustomFieldDefinitionCommand, CustomFieldDefinitionDto>,
    ICommandHandler<DeleteCustomFieldDefinitionCommand, bool>,
    IQueryHandler<GetApprovalDelegationsQuery, IReadOnlyList<ApprovalDelegationDto>>,
    ICommandHandler<CreateApprovalDelegationCommand, ApprovalDelegationDto>,
    ICommandHandler<DeleteApprovalDelegationCommand, bool>
{
    private static readonly HashSet<string> ValidCustomFieldTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "Text", "Number", "Date", "Select", "Boolean"
    };

    // =========================================================================
    // 1. Legal Entities
    // =========================================================================
    public async Task<IReadOnlyList<LegalEntityDto>> HandleAsync(GetLegalEntitiesQuery query, CancellationToken ct = default)
    {
        await using var lease = await connectionFactory.OpenConnectionAsync(ct);
        var sql = query.IncludeInactive
            ? "SELECT * FROM HrisLegalEntities WHERE IsDeleted = 0 ORDER BY IsDefault DESC, Name ASC;"
            : "SELECT * FROM HrisLegalEntities WHERE IsDeleted = 0 AND IsActive = 1 ORDER BY IsDefault DESC, Name ASC;";

        var rows = await lease.Connection.QueryAsync<HrisLegalEntity>(new CommandDefinition(sql, cancellationToken: ct));
        return rows.Select(MapLegalEntity).ToList();
    }

    public async Task<LegalEntityDto> HandleAsync(CreateLegalEntityCommand cmd, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(cmd.Code) || string.IsNullOrWhiteSpace(cmd.Name))
            throw new ValidationException("Legal entity Code and Name are required.");

        var code = cmd.Code.Trim().ToUpperInvariant();
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);

        var dup = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM HrisLegalEntities WHERE UPPER(Code) = @Code AND IsDeleted = 0;",
            new { Code = code }, scope.Transaction, cancellationToken: ct));
        if (dup > 0) throw new ConflictException($"Legal entity code '{code}' already exists.");

        if (cmd.IsDefault)
        {
            await scope.Connection.ExecuteAsync(new CommandDefinition(
                "UPDATE HrisLegalEntities SET IsDefault = 0 WHERE IsDeleted = 0;",
                transaction: scope.Transaction, cancellationToken: ct));
        }

        var entity = new HrisLegalEntity
        {
            Id = Guid.NewGuid(),
            Code = code,
            Name = cmd.Name.Trim(),
            TaxId = cmd.TaxId?.Trim(),
            Address = cmd.Address?.Trim(),
            IsDefault = cmd.IsDefault,
            IsActive = cmd.IsActive,
            CreatedAt = DateTime.UtcNow,
            CreatedBy = auditService.CurrentActor
        };

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO HrisLegalEntities
                (Id, Code, Name, TaxId, Address, IsDefault, IsActive, CreatedAt, CreatedBy, IsDeleted)
            VALUES
                (@Id, @Code, @Name, @TaxId, @Address, @IsDefault, @IsActive, @CreatedAt, @CreatedBy, 0);
            """, entity, scope.Transaction, cancellationToken: ct));

        await auditService.WriteCreateAsync(scope.Connection, scope.Transaction, nameof(HrisLegalEntity), entity.Id, entity, ct);
        await scope.CommitAsync(ct);
        return MapLegalEntity(entity);
    }

    public async Task<LegalEntityDto> HandleAsync(UpdateLegalEntityCommand cmd, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(cmd.Name))
            throw new ValidationException("Legal entity Name is required.");

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var old = await scope.Connection.QueryFirstOrDefaultAsync<HrisLegalEntity>(new CommandDefinition(
            "SELECT * FROM HrisLegalEntities WHERE Id = @Id AND IsDeleted = 0;",
            new { cmd.Id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Legal entity not found.");

        if (cmd.IsDefault)
        {
            await scope.Connection.ExecuteAsync(new CommandDefinition(
                "UPDATE HrisLegalEntities SET IsDefault = 0 WHERE IsDeleted = 0 AND Id <> @Id;",
                new { cmd.Id }, scope.Transaction, cancellationToken: ct));
        }

        var updated = new HrisLegalEntity
        {
            Id = old.Id,
            Code = old.Code,
            Name = cmd.Name.Trim(),
            TaxId = cmd.TaxId?.Trim(),
            Address = cmd.Address?.Trim(),
            IsDefault = cmd.IsDefault,
            IsActive = cmd.IsActive,
            CreatedAt = old.CreatedAt,
            CreatedBy = old.CreatedBy,
            UpdatedAt = DateTime.UtcNow,
            UpdatedBy = auditService.CurrentActor
        };

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            UPDATE HrisLegalEntities
            SET Name = @Name, TaxId = @TaxId, Address = @Address, IsDefault = @IsDefault,
                IsActive = @IsActive, UpdatedAt = @UpdatedAt, UpdatedBy = @UpdatedBy
            WHERE Id = @Id;
            """, updated, scope.Transaction, cancellationToken: ct));

        await auditService.WriteUpdateAsync(scope.Connection, scope.Transaction, nameof(HrisLegalEntity), old.Id, old, updated, ct);
        await scope.CommitAsync(ct);
        return MapLegalEntity(updated);
    }

    public async Task<bool> HandleAsync(DeleteLegalEntityCommand cmd, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var entity = await scope.Connection.QueryFirstOrDefaultAsync<HrisLegalEntity>(new CommandDefinition(
            "SELECT * FROM HrisLegalEntities WHERE Id = @Id AND IsDeleted = 0;",
            new { cmd.Id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Legal entity not found.");

        var inUse = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM HrisOrgUnits WHERE LegalEntityId = @Id AND IsDeleted = 0;",
            new { cmd.Id }, scope.Transaction, cancellationToken: ct));
        if (inUse > 0) throw new ConflictException("Cannot delete legal entity while organization units are assigned to it.");

        await scope.Connection.ExecuteAsync(new CommandDefinition(
            "UPDATE HrisLegalEntities SET IsDeleted = 1, DeletedAt = @Now, DeletedBy = @Actor WHERE Id = @Id;",
            new { Now = DateTime.UtcNow, Actor = auditService.CurrentActor, cmd.Id }, scope.Transaction, cancellationToken: ct));

        await auditService.WriteSoftDeleteAsync(scope.Connection, scope.Transaction, nameof(HrisLegalEntity), entity.Id, entity, ct);
        await scope.CommitAsync(ct);
        return true;
    }

    // =========================================================================
    // 2. Work Locations
    // =========================================================================
    public async Task<IReadOnlyList<WorkLocationDto>> HandleAsync(GetWorkLocationsQuery query, CancellationToken ct = default)
    {
        await using var lease = await connectionFactory.OpenConnectionAsync(ct);
        var where = "l.IsDeleted = 0";
        if (query.LegalEntityId.HasValue) where += " AND l.LegalEntityId = @LegalEntityId";
        if (!query.IncludeInactive) where += " AND l.IsActive = 1";

        var rows = await lease.Connection.QueryAsync<WorkLocationRow>(new CommandDefinition($"""
            SELECT l.Id, l.LegalEntityId, le.Name AS LegalEntityName, l.Code, l.Name, l.Address,
                   l.TimeZone, l.Latitude, l.Longitude, l.GeofenceRadiusMeters, l.IsActive
            FROM HrisWorkLocations l
            INNER JOIN HrisLegalEntities le ON le.Id = l.LegalEntityId
            WHERE {where}
            ORDER BY l.Name ASC;
            """, new { query.LegalEntityId }, cancellationToken: ct));

        return rows.Select(r => new WorkLocationDto(
            r.Id, r.LegalEntityId, r.LegalEntityName, r.Code, r.Name, r.Address,
            r.TimeZone, r.Latitude, r.Longitude, r.GeofenceRadiusMeters, r.IsActive)).ToList();
    }

    public async Task<WorkLocationDto> HandleAsync(CreateWorkLocationCommand cmd, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(cmd.Code) || string.IsNullOrWhiteSpace(cmd.Name))
            throw new ValidationException("Work location Code and Name are required.");

        var code = cmd.Code.Trim().ToUpperInvariant();
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);

        var leName = await scope.Connection.QueryFirstOrDefaultAsync<string>(new CommandDefinition(
            "SELECT Name FROM HrisLegalEntities WHERE Id = @Id AND IsDeleted = 0;",
            new { Id = cmd.LegalEntityId }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Legal entity not found.");

        var dup = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM HrisWorkLocations WHERE UPPER(Code) = @Code AND IsDeleted = 0;",
            new { Code = code }, scope.Transaction, cancellationToken: ct));
        if (dup > 0) throw new ConflictException($"Work location code '{code}' already exists.");

        var loc = new HrisWorkLocation
        {
            Id = Guid.NewGuid(),
            LegalEntityId = cmd.LegalEntityId,
            Code = code,
            Name = cmd.Name.Trim(),
            Address = cmd.Address?.Trim(),
            TimeZone = string.IsNullOrWhiteSpace(cmd.TimeZone) ? "Asia/Jakarta" : cmd.TimeZone.Trim(),
            Latitude = cmd.Latitude,
            Longitude = cmd.Longitude,
            GeofenceRadiusMeters = Math.Clamp(cmd.GeofenceRadiusMeters, 10, 10000),
            IsActive = cmd.IsActive,
            CreatedAt = DateTime.UtcNow,
            CreatedBy = auditService.CurrentActor
        };

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO HrisWorkLocations
                (Id, LegalEntityId, Code, Name, Address, TimeZone, Latitude, Longitude, GeofenceRadiusMeters, IsActive,
                 CreatedAt, CreatedBy, IsDeleted)
            VALUES
                (@Id, @LegalEntityId, @Code, @Name, @Address, @TimeZone, @Latitude, @Longitude, @GeofenceRadiusMeters, @IsActive,
                 @CreatedAt, @CreatedBy, 0);
            """, loc, scope.Transaction, cancellationToken: ct));

        await auditService.WriteCreateAsync(scope.Connection, scope.Transaction, nameof(HrisWorkLocation), loc.Id, loc, ct);
        await scope.CommitAsync(ct);

        return new WorkLocationDto(
            loc.Id, loc.LegalEntityId, leName, loc.Code, loc.Name, loc.Address,
            loc.TimeZone, loc.Latitude, loc.Longitude, loc.GeofenceRadiusMeters, loc.IsActive);
    }

    public async Task<WorkLocationDto> HandleAsync(UpdateWorkLocationCommand cmd, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(cmd.Name))
            throw new ValidationException("Work location Name is required.");

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var old = await scope.Connection.QueryFirstOrDefaultAsync<HrisWorkLocation>(new CommandDefinition(
            "SELECT * FROM HrisWorkLocations WHERE Id = @Id AND IsDeleted = 0;",
            new { cmd.Id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Work location not found.");

        var leName = await scope.Connection.QueryFirstOrDefaultAsync<string>(new CommandDefinition(
            "SELECT Name FROM HrisLegalEntities WHERE Id = @Id AND IsDeleted = 0;",
            new { Id = cmd.LegalEntityId }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Legal entity not found.");

        var updated = new HrisWorkLocation
        {
            Id = old.Id,
            LegalEntityId = cmd.LegalEntityId,
            Code = old.Code,
            Name = cmd.Name.Trim(),
            Address = cmd.Address?.Trim(),
            TimeZone = string.IsNullOrWhiteSpace(cmd.TimeZone) ? old.TimeZone : cmd.TimeZone.Trim(),
            Latitude = cmd.Latitude,
            Longitude = cmd.Longitude,
            GeofenceRadiusMeters = Math.Clamp(cmd.GeofenceRadiusMeters, 10, 10000),
            IsActive = cmd.IsActive,
            CreatedAt = old.CreatedAt,
            CreatedBy = old.CreatedBy,
            UpdatedAt = DateTime.UtcNow,
            UpdatedBy = auditService.CurrentActor
        };

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            UPDATE HrisWorkLocations
            SET LegalEntityId = @LegalEntityId, Name = @Name, Address = @Address, TimeZone = @TimeZone,
                Latitude = @Latitude, Longitude = @Longitude, GeofenceRadiusMeters = @GeofenceRadiusMeters,
                IsActive = @IsActive, UpdatedAt = @UpdatedAt, UpdatedBy = @UpdatedBy
            WHERE Id = @Id;
            """, updated, scope.Transaction, cancellationToken: ct));

        await auditService.WriteUpdateAsync(scope.Connection, scope.Transaction, nameof(HrisWorkLocation), old.Id, old, updated, ct);
        await scope.CommitAsync(ct);

        return new WorkLocationDto(
            updated.Id, updated.LegalEntityId, leName, updated.Code, updated.Name, updated.Address,
            updated.TimeZone, updated.Latitude, updated.Longitude, updated.GeofenceRadiusMeters, updated.IsActive);
    }

    public async Task<bool> HandleAsync(DeleteWorkLocationCommand cmd, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var loc = await scope.Connection.QueryFirstOrDefaultAsync<HrisWorkLocation>(new CommandDefinition(
            "SELECT * FROM HrisWorkLocations WHERE Id = @Id AND IsDeleted = 0;",
            new { cmd.Id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Work location not found.");

        var inUse = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM HrisEmployeeAssignments WHERE WorkLocationId = @Id AND IsDeleted = 0;",
            new { cmd.Id }, scope.Transaction, cancellationToken: ct));
        if (inUse > 0) throw new ConflictException("Cannot delete work location while employees are assigned to it.");

        await scope.Connection.ExecuteAsync(new CommandDefinition(
            "UPDATE HrisWorkLocations SET IsDeleted = 1, DeletedAt = @Now, DeletedBy = @Actor WHERE Id = @Id;",
            new { Now = DateTime.UtcNow, Actor = auditService.CurrentActor, cmd.Id }, scope.Transaction, cancellationToken: ct));

        await auditService.WriteSoftDeleteAsync(scope.Connection, scope.Transaction, nameof(HrisWorkLocation), loc.Id, loc, ct);
        await scope.CommitAsync(ct);
        return true;
    }

    // =========================================================================
    // 3. Dynamic Org Unit Types & Org Units Tree
    // =========================================================================
    public async Task<IReadOnlyList<OrgUnitTypeDto>> HandleAsync(GetOrgUnitTypesQuery query, CancellationToken ct = default)
    {
        await using var lease = await connectionFactory.OpenConnectionAsync(ct);
        var rows = await lease.Connection.QueryAsync<HrisOrgUnitType>(new CommandDefinition(
            "SELECT * FROM HrisOrgUnitTypes WHERE IsDeleted = 0 ORDER BY LevelOrder ASC, Name ASC;", cancellationToken: ct));
        return rows.Select(t => new OrgUnitTypeDto(t.Id, t.Code, t.Name, t.LevelOrder, t.IsActive)).ToList();
    }

    public async Task<OrgUnitTypeDto> HandleAsync(CreateOrgUnitTypeCommand cmd, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(cmd.Code) || string.IsNullOrWhiteSpace(cmd.Name))
            throw new ValidationException("Org unit type Code and Name are required.");

        var code = cmd.Code.Trim().ToUpperInvariant().Replace(' ', '_');
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);

        var dup = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM HrisOrgUnitTypes WHERE UPPER(Code) = @Code AND IsDeleted = 0;",
            new { Code = code }, scope.Transaction, cancellationToken: ct));
        if (dup > 0) throw new ConflictException($"Org unit type code '{code}' already exists.");

        var entity = new HrisOrgUnitType
        {
            Id = Guid.NewGuid(),
            Code = code,
            Name = cmd.Name.Trim(),
            LevelOrder = cmd.LevelOrder,
            IsActive = cmd.IsActive,
            CreatedAt = DateTime.UtcNow,
            CreatedBy = auditService.CurrentActor
        };

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO HrisOrgUnitTypes (Id, Code, Name, LevelOrder, IsActive, CreatedAt, CreatedBy, IsDeleted)
            VALUES (@Id, @Code, @Name, @LevelOrder, @IsActive, @CreatedAt, @CreatedBy, 0);
            """, entity, scope.Transaction, cancellationToken: ct));

        await auditService.WriteCreateAsync(scope.Connection, scope.Transaction, nameof(HrisOrgUnitType), entity.Id, entity, ct);
        await scope.CommitAsync(ct);
        return new OrgUnitTypeDto(entity.Id, entity.Code, entity.Name, entity.LevelOrder, entity.IsActive);
    }

    public async Task<OrgUnitTypeDto> HandleAsync(UpdateOrgUnitTypeCommand cmd, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(cmd.Name))
            throw new ValidationException("Org unit type Name is required.");

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var old = await scope.Connection.QueryFirstOrDefaultAsync<HrisOrgUnitType>(new CommandDefinition(
            "SELECT * FROM HrisOrgUnitTypes WHERE Id = @Id AND IsDeleted = 0;",
            new { cmd.Id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Org unit type not found.");

        var updated = new HrisOrgUnitType
        {
            Id = old.Id,
            Code = old.Code,
            Name = cmd.Name.Trim(),
            LevelOrder = cmd.LevelOrder,
            IsActive = cmd.IsActive,
            CreatedAt = old.CreatedAt,
            CreatedBy = old.CreatedBy,
            UpdatedAt = DateTime.UtcNow,
            UpdatedBy = auditService.CurrentActor
        };

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            UPDATE HrisOrgUnitTypes
            SET Name = @Name, LevelOrder = @LevelOrder, IsActive = @IsActive, UpdatedAt = @UpdatedAt, UpdatedBy = @UpdatedBy
            WHERE Id = @Id;
            """, updated, scope.Transaction, cancellationToken: ct));

        await auditService.WriteUpdateAsync(scope.Connection, scope.Transaction, nameof(HrisOrgUnitType), old.Id, old, updated, ct);
        await scope.CommitAsync(ct);
        return new OrgUnitTypeDto(updated.Id, updated.Code, updated.Name, updated.LevelOrder, updated.IsActive);
    }

    public async Task<bool> HandleAsync(DeleteOrgUnitTypeCommand cmd, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var entity = await scope.Connection.QueryFirstOrDefaultAsync<HrisOrgUnitType>(new CommandDefinition(
            "SELECT * FROM HrisOrgUnitTypes WHERE Id = @Id AND IsDeleted = 0;",
            new { cmd.Id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Org unit type not found.");

        var inUse = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM HrisOrgUnits WHERE OrgUnitTypeId = @Id AND IsDeleted = 0;",
            new { cmd.Id }, scope.Transaction, cancellationToken: ct));
        if (inUse > 0) throw new ConflictException("Cannot delete org unit type while organization units use it.");

        await scope.Connection.ExecuteAsync(new CommandDefinition(
            "UPDATE HrisOrgUnitTypes SET IsDeleted = 1, DeletedAt = @Now, DeletedBy = @Actor WHERE Id = @Id;",
            new { Now = DateTime.UtcNow, Actor = auditService.CurrentActor, cmd.Id }, scope.Transaction, cancellationToken: ct));

        await auditService.WriteSoftDeleteAsync(scope.Connection, scope.Transaction, nameof(HrisOrgUnitType), entity.Id, entity, ct);
        await scope.CommitAsync(ct);
        return true;
    }

    public async Task<IReadOnlyList<OrgUnitDto>> HandleAsync(GetOrgUnitsQuery query, CancellationToken ct = default)
    {
        await using var lease = await connectionFactory.OpenConnectionAsync(ct);
        return await LoadOrgUnitsAsync(lease.Connection, null, query.LegalEntityId, query.IncludeInactive, ct);
    }

    public async Task<OrgUnitDto> HandleAsync(CreateOrgUnitCommand cmd, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(cmd.Code) || string.IsNullOrWhiteSpace(cmd.Name))
            throw new ValidationException("Org unit Code and Name are required.");

        var code = cmd.Code.Trim().ToUpperInvariant();
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);

        var dup = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM HrisOrgUnits WHERE UPPER(Code) = @Code AND IsDeleted = 0;",
            new { Code = code }, scope.Transaction, cancellationToken: ct));
        if (dup > 0) throw new ConflictException($"Org unit code '{code}' already exists.");

        string parentPath = "/";
        if (cmd.ParentId.HasValue)
        {
            parentPath = await scope.Connection.QueryFirstOrDefaultAsync<string>(new CommandDefinition(
                "SELECT HierarchyPath FROM HrisOrgUnits WHERE Id = @Id AND IsDeleted = 0;",
                new { Id = cmd.ParentId.Value }, scope.Transaction, cancellationToken: ct))
                ?? throw new NotFoundException("Parent org unit not found.");
        }

        var id = Guid.NewGuid();
        var hierarchyPath = $"{parentPath}{code}/";

        var unit = new HrisOrgUnit
        {
            Id = id,
            ParentId = cmd.ParentId,
            OrgUnitTypeId = cmd.OrgUnitTypeId,
            LegalEntityId = cmd.LegalEntityId,
            Code = code,
            Name = cmd.Name.Trim(),
            CostCenterCode = cmd.CostCenterCode?.Trim(),
            HeadEmployeeId = cmd.HeadEmployeeId,
            HierarchyPath = hierarchyPath,
            EffectiveFrom = cmd.EffectiveFrom ?? DateOnly.FromDateTime(DateTime.UtcNow),
            IsActive = cmd.IsActive,
            CreatedAt = DateTime.UtcNow,
            CreatedBy = auditService.CurrentActor
        };

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO HrisOrgUnits
                (Id, ParentId, OrgUnitTypeId, LegalEntityId, Code, Name, CostCenterCode, HeadEmployeeId,
                 HierarchyPath, EffectiveFrom, EffectiveTo, IsActive, CreatedAt, CreatedBy, IsDeleted)
            VALUES
                (@Id, @ParentId, @OrgUnitTypeId, @LegalEntityId, @Code, @Name, @CostCenterCode, @HeadEmployeeId,
                 @HierarchyPath, @EffectiveFrom, @EffectiveTo, @IsActive, @CreatedAt, @CreatedBy, 0);
            """, unit, scope.Transaction, cancellationToken: ct));

        await auditService.WriteCreateAsync(scope.Connection, scope.Transaction, nameof(HrisOrgUnit), unit.Id, unit, ct);
        var loaded = (await LoadOrgUnitsAsync(scope.Connection, scope.Transaction, null, true, ct)).First(x => x.Id == id);
        await scope.CommitAsync(ct);
        return loaded;
    }

    public async Task<OrgUnitDto> HandleAsync(UpdateOrgUnitCommand cmd, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(cmd.Name))
            throw new ValidationException("Org unit Name is required.");
        if (cmd.ParentId == cmd.Id)
            throw new ValidationException("An org unit cannot be its own parent.");

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var old = await scope.Connection.QueryFirstOrDefaultAsync<HrisOrgUnit>(new CommandDefinition(
            "SELECT * FROM HrisOrgUnits WHERE Id = @Id AND IsDeleted = 0;",
            new { cmd.Id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Org unit not found.");

        string newParentPath = "/";
        if (cmd.ParentId.HasValue)
        {
            newParentPath = await scope.Connection.QueryFirstOrDefaultAsync<string>(new CommandDefinition(
                "SELECT HierarchyPath FROM HrisOrgUnits WHERE Id = @Id AND IsDeleted = 0;",
                new { Id = cmd.ParentId.Value }, scope.Transaction, cancellationToken: ct))
                ?? throw new NotFoundException("Parent org unit not found.");

            if (newParentPath.StartsWith(old.HierarchyPath, StringComparison.OrdinalIgnoreCase))
                throw new ValidationException("Cannot move an org unit under one of its own descendants.");
        }

        var newPath = $"{newParentPath}{old.Code}/";
        var now = DateTime.UtcNow;
        var updated = new HrisOrgUnit
        {
            Id = old.Id,
            ParentId = cmd.ParentId,
            OrgUnitTypeId = cmd.OrgUnitTypeId,
            LegalEntityId = cmd.LegalEntityId,
            Code = old.Code,
            Name = cmd.Name.Trim(),
            CostCenterCode = cmd.CostCenterCode?.Trim(),
            HeadEmployeeId = cmd.HeadEmployeeId,
            HierarchyPath = newPath,
            EffectiveFrom = cmd.EffectiveFrom,
            EffectiveTo = cmd.EffectiveTo,
            IsActive = cmd.IsActive,
            CreatedAt = old.CreatedAt,
            CreatedBy = old.CreatedBy,
            UpdatedAt = now,
            UpdatedBy = auditService.CurrentActor
        };

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            UPDATE HrisOrgUnits
            SET ParentId = @ParentId, OrgUnitTypeId = @OrgUnitTypeId, LegalEntityId = @LegalEntityId,
                Name = @Name, CostCenterCode = @CostCenterCode, HeadEmployeeId = @HeadEmployeeId,
                HierarchyPath = @HierarchyPath, EffectiveFrom = @EffectiveFrom, EffectiveTo = @EffectiveTo,
                IsActive = @IsActive, UpdatedAt = @UpdatedAt, UpdatedBy = @UpdatedBy
            WHERE Id = @Id;
            """, updated, scope.Transaction, cancellationToken: ct));

        // Update descendant HierarchyPaths if reparented
        if (!old.HierarchyPath.Equals(newPath, StringComparison.OrdinalIgnoreCase))
        {
            var descendants = (await scope.Connection.QueryAsync<(Guid Id, string HierarchyPath)>(new CommandDefinition(
                "SELECT Id, HierarchyPath FROM HrisOrgUnits WHERE Id <> @Id AND HierarchyPath LIKE @Prefix AND IsDeleted = 0;",
                new { old.Id, Prefix = $"{old.HierarchyPath}%" }, scope.Transaction, cancellationToken: ct))).ToList();

            foreach (var d in descendants)
            {
                var rewritten = string.Concat(newPath, d.HierarchyPath.AsSpan(old.HierarchyPath.Length));
                await scope.Connection.ExecuteAsync(new CommandDefinition(
                    "UPDATE HrisOrgUnits SET HierarchyPath = @Path, UpdatedAt = @Now WHERE Id = @Id;",
                    new { Path = rewritten, Now = now, d.Id }, scope.Transaction, cancellationToken: ct));
            }
        }

        await auditService.WriteUpdateAsync(scope.Connection, scope.Transaction, nameof(HrisOrgUnit), old.Id, old, updated, ct);
        var loaded = (await LoadOrgUnitsAsync(scope.Connection, scope.Transaction, null, true, ct)).First(x => x.Id == old.Id);
        await scope.CommitAsync(ct);
        return loaded;
    }

    public async Task<bool> HandleAsync(DeleteOrgUnitCommand cmd, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var unit = await scope.Connection.QueryFirstOrDefaultAsync<HrisOrgUnit>(new CommandDefinition(
            "SELECT * FROM HrisOrgUnits WHERE Id = @Id AND IsDeleted = 0;",
            new { cmd.Id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Org unit not found.");

        var childCount = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM HrisOrgUnits WHERE ParentId = @Id AND IsDeleted = 0;",
            new { cmd.Id }, scope.Transaction, cancellationToken: ct));
        if (childCount > 0) throw new ConflictException("Cannot delete org unit with child units.");

        var empCount = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM HrisEmployeeAssignments WHERE OrgUnitId = @Id AND EffectiveTo IS NULL AND IsDeleted = 0;",
            new { cmd.Id }, scope.Transaction, cancellationToken: ct));
        if (empCount > 0) throw new ConflictException("Cannot delete org unit while employees are assigned to it.");

        await scope.Connection.ExecuteAsync(new CommandDefinition(
            "UPDATE HrisOrgUnits SET IsDeleted = 1, DeletedAt = @Now, DeletedBy = @Actor WHERE Id = @Id;",
            new { Now = DateTime.UtcNow, Actor = auditService.CurrentActor, cmd.Id }, scope.Transaction, cancellationToken: ct));

        await auditService.WriteSoftDeleteAsync(scope.Connection, scope.Transaction, nameof(HrisOrgUnit), unit.Id, unit, ct);
        await scope.CommitAsync(ct);
        return true;
    }

    // =========================================================================
    // 4. Job Grades & Job Positions
    // =========================================================================
    public async Task<IReadOnlyList<JobGradeDto>> HandleAsync(GetJobGradesQuery query, CancellationToken ct = default)
    {
        await using var lease = await connectionFactory.OpenConnectionAsync(ct);
        var rows = await lease.Connection.QueryAsync<HrisJobGrade>(new CommandDefinition(
            "SELECT * FROM HrisJobGrades WHERE IsDeleted = 0 ORDER BY LevelRank ASC, Code ASC;", cancellationToken: ct));
        return rows.Select(g => new JobGradeDto(g.Id, g.Code, g.Name, g.LevelRank, g.MinSalary, g.MaxSalary, g.Description, g.IsActive)).ToList();
    }

    public async Task<JobGradeDto> HandleAsync(CreateJobGradeCommand cmd, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(cmd.Code) || string.IsNullOrWhiteSpace(cmd.Name))
            throw new ValidationException("Job grade Code and Name are required.");

        var code = cmd.Code.Trim().ToUpperInvariant();
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);

        var dup = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM HrisJobGrades WHERE UPPER(Code) = @Code AND IsDeleted = 0;",
            new { Code = code }, scope.Transaction, cancellationToken: ct));
        if (dup > 0) throw new ConflictException($"Job grade code '{code}' already exists.");

        var g = new HrisJobGrade
        {
            Id = Guid.NewGuid(),
            Code = code,
            Name = cmd.Name.Trim(),
            LevelRank = cmd.LevelRank,
            MinSalary = cmd.MinSalary,
            MaxSalary = cmd.MaxSalary,
            Description = cmd.Description?.Trim(),
            IsActive = cmd.IsActive,
            CreatedAt = DateTime.UtcNow,
            CreatedBy = auditService.CurrentActor
        };

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO HrisJobGrades
                (Id, Code, Name, LevelRank, MinSalary, MaxSalary, Description, IsActive, CreatedAt, CreatedBy, IsDeleted)
            VALUES
                (@Id, @Code, @Name, @LevelRank, @MinSalary, @MaxSalary, @Description, @IsActive, @CreatedAt, @CreatedBy, 0);
            """, g, scope.Transaction, cancellationToken: ct));

        await auditService.WriteCreateAsync(scope.Connection, scope.Transaction, nameof(HrisJobGrade), g.Id, g, ct);
        await scope.CommitAsync(ct);
        return new JobGradeDto(g.Id, g.Code, g.Name, g.LevelRank, g.MinSalary, g.MaxSalary, g.Description, g.IsActive);
    }

    public async Task<JobGradeDto> HandleAsync(UpdateJobGradeCommand cmd, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var old = await scope.Connection.QueryFirstOrDefaultAsync<HrisJobGrade>(new CommandDefinition(
            "SELECT * FROM HrisJobGrades WHERE Id = @Id AND IsDeleted = 0;",
            new { cmd.Id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Job grade not found.");

        var updated = new HrisJobGrade
        {
            Id = old.Id,
            Code = old.Code,
            Name = cmd.Name.Trim(),
            LevelRank = cmd.LevelRank,
            MinSalary = cmd.MinSalary,
            MaxSalary = cmd.MaxSalary,
            Description = cmd.Description?.Trim(),
            IsActive = cmd.IsActive,
            CreatedAt = old.CreatedAt,
            CreatedBy = old.CreatedBy,
            UpdatedAt = DateTime.UtcNow,
            UpdatedBy = auditService.CurrentActor
        };

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            UPDATE HrisJobGrades
            SET Name = @Name, LevelRank = @LevelRank, MinSalary = @MinSalary, MaxSalary = @MaxSalary,
                Description = @Description, IsActive = @IsActive, UpdatedAt = @UpdatedAt, UpdatedBy = @UpdatedBy
            WHERE Id = @Id;
            """, updated, scope.Transaction, cancellationToken: ct));

        await auditService.WriteUpdateAsync(scope.Connection, scope.Transaction, nameof(HrisJobGrade), old.Id, old, updated, ct);
        await scope.CommitAsync(ct);
        return new JobGradeDto(updated.Id, updated.Code, updated.Name, updated.LevelRank, updated.MinSalary, updated.MaxSalary, updated.Description, updated.IsActive);
    }

    public async Task<bool> HandleAsync(DeleteJobGradeCommand cmd, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var old = await scope.Connection.QueryFirstOrDefaultAsync<HrisJobGrade>(new CommandDefinition(
            "SELECT * FROM HrisJobGrades WHERE Id = @Id AND IsDeleted = 0;",
            new { cmd.Id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Job grade not found.");

        await scope.Connection.ExecuteAsync(new CommandDefinition(
            "UPDATE HrisJobGrades SET IsDeleted = 1, DeletedAt = @Now, DeletedBy = @Actor WHERE Id = @Id;",
            new { Now = DateTime.UtcNow, Actor = auditService.CurrentActor, cmd.Id }, scope.Transaction, cancellationToken: ct));

        await auditService.WriteSoftDeleteAsync(scope.Connection, scope.Transaction, nameof(HrisJobGrade), old.Id, old, ct);
        await scope.CommitAsync(ct);
        return true;
    }

    public async Task<IReadOnlyList<JobPositionDto>> HandleAsync(GetJobPositionsQuery query, CancellationToken ct = default)
    {
        await using var lease = await connectionFactory.OpenConnectionAsync(ct);
        var rows = await lease.Connection.QueryAsync<JobPositionRow>(new CommandDefinition("""
            SELECT p.Id, p.Code, p.Title, p.DefaultOrgUnitId, o.Name AS DefaultOrgUnitName,
                   p.DefaultJobGradeId, g.Name AS DefaultJobGradeName, p.IsActive
            FROM HrisJobPositions p
            LEFT JOIN HrisOrgUnits o ON o.Id = p.DefaultOrgUnitId AND o.IsDeleted = 0
            LEFT JOIN HrisJobGrades g ON g.Id = p.DefaultJobGradeId AND g.IsDeleted = 0
            WHERE p.IsDeleted = 0
            ORDER BY p.Title ASC;
            """, cancellationToken: ct));

        return rows.Select(r => new JobPositionDto(
            r.Id, r.Code, r.Title, r.DefaultOrgUnitId, r.DefaultOrgUnitName,
            r.DefaultJobGradeId, r.DefaultJobGradeName, r.IsActive)).ToList();
    }

    public async Task<JobPositionDto> HandleAsync(CreateJobPositionCommand cmd, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(cmd.Code) || string.IsNullOrWhiteSpace(cmd.Title))
            throw new ValidationException("Job position Code and Title are required.");

        var code = cmd.Code.Trim().ToUpperInvariant();
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);

        var dup = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM HrisJobPositions WHERE UPPER(Code) = @Code AND IsDeleted = 0;",
            new { Code = code }, scope.Transaction, cancellationToken: ct));
        if (dup > 0) throw new ConflictException($"Job position code '{code}' already exists.");

        var p = new HrisJobPosition
        {
            Id = Guid.NewGuid(),
            Code = code,
            Title = cmd.Title.Trim(),
            DefaultOrgUnitId = cmd.DefaultOrgUnitId,
            DefaultJobGradeId = cmd.DefaultJobGradeId,
            IsActive = cmd.IsActive,
            CreatedAt = DateTime.UtcNow,
            CreatedBy = auditService.CurrentActor
        };

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO HrisJobPositions
                (Id, Code, Title, DefaultOrgUnitId, DefaultJobGradeId, IsActive, CreatedAt, CreatedBy, IsDeleted)
            VALUES
                (@Id, @Code, @Title, @DefaultOrgUnitId, @DefaultJobGradeId, @IsActive, @CreatedAt, @CreatedBy, 0);
            """, p, scope.Transaction, cancellationToken: ct));

        await auditService.WriteCreateAsync(scope.Connection, scope.Transaction, nameof(HrisJobPosition), p.Id, p, ct);
        var loaded = (await scope.Connection.QueryFirstAsync<JobPositionRow>(new CommandDefinition("""
            SELECT p.Id, p.Code, p.Title, p.DefaultOrgUnitId, o.Name AS DefaultOrgUnitName,
                   p.DefaultJobGradeId, g.Name AS DefaultJobGradeName, p.IsActive
            FROM HrisJobPositions p
            LEFT JOIN HrisOrgUnits o ON o.Id = p.DefaultOrgUnitId AND o.IsDeleted = 0
            LEFT JOIN HrisJobGrades g ON g.Id = p.DefaultJobGradeId AND g.IsDeleted = 0
            WHERE p.Id = @Id;
            """, new { p.Id }, scope.Transaction, cancellationToken: ct)));
        await scope.CommitAsync(ct);

        return new JobPositionDto(loaded.Id, loaded.Code, loaded.Title, loaded.DefaultOrgUnitId, loaded.DefaultOrgUnitName,
            loaded.DefaultJobGradeId, loaded.DefaultJobGradeName, loaded.IsActive);
    }

    public async Task<JobPositionDto> HandleAsync(UpdateJobPositionCommand cmd, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var old = await scope.Connection.QueryFirstOrDefaultAsync<HrisJobPosition>(new CommandDefinition(
            "SELECT * FROM HrisJobPositions WHERE Id = @Id AND IsDeleted = 0;",
            new { cmd.Id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Job position not found.");

        var updated = new HrisJobPosition
        {
            Id = old.Id,
            Code = old.Code,
            Title = cmd.Title.Trim(),
            DefaultOrgUnitId = cmd.DefaultOrgUnitId,
            DefaultJobGradeId = cmd.DefaultJobGradeId,
            IsActive = cmd.IsActive,
            CreatedAt = old.CreatedAt,
            CreatedBy = old.CreatedBy,
            UpdatedAt = DateTime.UtcNow,
            UpdatedBy = auditService.CurrentActor
        };

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            UPDATE HrisJobPositions
            SET Title = @Title, DefaultOrgUnitId = @DefaultOrgUnitId, DefaultJobGradeId = @DefaultJobGradeId,
                IsActive = @IsActive, UpdatedAt = @UpdatedAt, UpdatedBy = @UpdatedBy
            WHERE Id = @Id;
            """, updated, scope.Transaction, cancellationToken: ct));

        await auditService.WriteUpdateAsync(scope.Connection, scope.Transaction, nameof(HrisJobPosition), old.Id, old, updated, ct);
        var loaded = await scope.Connection.QueryFirstAsync<JobPositionRow>(new CommandDefinition("""
            SELECT p.Id, p.Code, p.Title, p.DefaultOrgUnitId, o.Name AS DefaultOrgUnitName,
                   p.DefaultJobGradeId, g.Name AS DefaultJobGradeName, p.IsActive
            FROM HrisJobPositions p
            LEFT JOIN HrisOrgUnits o ON o.Id = p.DefaultOrgUnitId AND o.IsDeleted = 0
            LEFT JOIN HrisJobGrades g ON g.Id = p.DefaultJobGradeId AND g.IsDeleted = 0
            WHERE p.Id = @Id;
            """, new { old.Id }, scope.Transaction, cancellationToken: ct));
        await scope.CommitAsync(ct);

        return new JobPositionDto(loaded.Id, loaded.Code, loaded.Title, loaded.DefaultOrgUnitId, loaded.DefaultOrgUnitName,
            loaded.DefaultJobGradeId, loaded.DefaultJobGradeName, loaded.IsActive);
    }

    public async Task<bool> HandleAsync(DeleteJobPositionCommand cmd, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var old = await scope.Connection.QueryFirstOrDefaultAsync<HrisJobPosition>(new CommandDefinition(
            "SELECT * FROM HrisJobPositions WHERE Id = @Id AND IsDeleted = 0;",
            new { cmd.Id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Job position not found.");

        var inUse = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM HrisEmployeeAssignments WHERE JobPositionId = @Id AND IsDeleted = 0;",
            new { cmd.Id }, scope.Transaction, cancellationToken: ct));
        if (inUse > 0) throw new ConflictException("Cannot delete job position while employees are assigned to it.");

        await scope.Connection.ExecuteAsync(new CommandDefinition(
            "UPDATE HrisJobPositions SET IsDeleted = 1, DeletedAt = @Now, DeletedBy = @Actor WHERE Id = @Id;",
            new { Now = DateTime.UtcNow, Actor = auditService.CurrentActor, cmd.Id }, scope.Transaction, cancellationToken: ct));

        await auditService.WriteSoftDeleteAsync(scope.Connection, scope.Transaction, nameof(HrisJobPosition), old.Id, old, ct);
        await scope.CommitAsync(ct);
        return true;
    }

    // =========================================================================
    // 5. Custom Field Definitions
    // =========================================================================
    public async Task<IReadOnlyList<CustomFieldDefinitionDto>> HandleAsync(GetCustomFieldDefinitionsQuery query, CancellationToken ct = default)
    {
        await using var lease = await connectionFactory.OpenConnectionAsync(ct);
        var where = "IsDeleted = 0 AND EntityType = @EntityType";
        if (!query.IncludeInactive) where += " AND IsActive = 1";

        var rows = await lease.Connection.QueryAsync<HrisCustomFieldDefinition>(new CommandDefinition(
            $"SELECT * FROM HrisCustomFieldDefinitions WHERE {where} ORDER BY SortOrder ASC, Label ASC;",
            new { EntityType = string.IsNullOrWhiteSpace(query.EntityType) ? "Employee" : query.EntityType.Trim() },
            cancellationToken: ct));

        return rows.Select(MapCustomField).ToList();
    }

    public async Task<CustomFieldDefinitionDto> HandleAsync(CreateCustomFieldDefinitionCommand cmd, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(cmd.FieldKey) || string.IsNullOrWhiteSpace(cmd.Label))
            throw new ValidationException("FieldKey and Label are required.");

        var dataType = ValidCustomFieldTypes.FirstOrDefault(t => t.Equals(cmd.DataType?.Trim(), StringComparison.OrdinalIgnoreCase))
            ?? throw new ValidationException($"Unsupported DataType '{cmd.DataType}'. Allowed: {string.Join(", ", ValidCustomFieldTypes)}.");

        var entityType = string.IsNullOrWhiteSpace(cmd.EntityType) ? "Employee" : cmd.EntityType.Trim();
        var fieldKey = cmd.FieldKey.Trim().ToLowerInvariant().Replace(' ', '_');

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);

        var dup = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM HrisCustomFieldDefinitions WHERE EntityType = @EntityType AND LOWER(FieldKey) = @FieldKey AND IsDeleted = 0;",
            new { EntityType = entityType, FieldKey = fieldKey }, scope.Transaction, cancellationToken: ct));
        if (dup > 0) throw new ConflictException($"Custom field key '{fieldKey}' already exists for '{entityType}'.");

        var options = cmd.Options?.Where(o => !string.IsNullOrWhiteSpace(o)).Select(o => o.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToList() ?? [];
        var def = new HrisCustomFieldDefinition
        {
            Id = Guid.NewGuid(),
            EntityType = entityType,
            FieldKey = fieldKey,
            Label = cmd.Label.Trim(),
            SectionName = string.IsNullOrWhiteSpace(cmd.SectionName) ? "Additional Information" : cmd.SectionName.Trim(),
            DataType = dataType,
            OptionsJson = options.Count > 0 ? JsonSerializer.Serialize(options) : null,
            IsRequired = cmd.IsRequired,
            IsVisibleInList = cmd.IsVisibleInList,
            SortOrder = cmd.SortOrder,
            IsActive = cmd.IsActive,
            CreatedAt = DateTime.UtcNow,
            CreatedBy = auditService.CurrentActor
        };

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO HrisCustomFieldDefinitions
                (Id, EntityType, FieldKey, Label, SectionName, DataType, OptionsJson,
                 IsRequired, IsVisibleInList, SortOrder, IsActive, CreatedAt, CreatedBy, IsDeleted)
            VALUES
                (@Id, @EntityType, @FieldKey, @Label, @SectionName, @DataType, @OptionsJson,
                 @IsRequired, @IsVisibleInList, @SortOrder, @IsActive, @CreatedAt, @CreatedBy, 0);
            """, def, scope.Transaction, cancellationToken: ct));

        await auditService.WriteCreateAsync(scope.Connection, scope.Transaction, nameof(HrisCustomFieldDefinition), def.Id, def, ct);
        await scope.CommitAsync(ct);
        return MapCustomField(def);
    }

    public async Task<CustomFieldDefinitionDto> HandleAsync(UpdateCustomFieldDefinitionCommand cmd, CancellationToken ct = default)
    {
        var dataType = ValidCustomFieldTypes.FirstOrDefault(t => t.Equals(cmd.DataType?.Trim(), StringComparison.OrdinalIgnoreCase))
            ?? throw new ValidationException($"Unsupported DataType '{cmd.DataType}'.");

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var old = await scope.Connection.QueryFirstOrDefaultAsync<HrisCustomFieldDefinition>(new CommandDefinition(
            "SELECT * FROM HrisCustomFieldDefinitions WHERE Id = @Id AND IsDeleted = 0;",
            new { cmd.Id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Custom field definition not found.");

        var options = cmd.Options?.Where(o => !string.IsNullOrWhiteSpace(o)).Select(o => o.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToList() ?? [];
        var updated = new HrisCustomFieldDefinition
        {
            Id = old.Id,
            EntityType = old.EntityType,
            FieldKey = old.FieldKey,
            Label = cmd.Label.Trim(),
            SectionName = string.IsNullOrWhiteSpace(cmd.SectionName) ? old.SectionName : cmd.SectionName.Trim(),
            DataType = dataType,
            OptionsJson = options.Count > 0 ? JsonSerializer.Serialize(options) : null,
            IsRequired = cmd.IsRequired,
            IsVisibleInList = cmd.IsVisibleInList,
            SortOrder = cmd.SortOrder,
            IsActive = cmd.IsActive,
            CreatedAt = old.CreatedAt,
            CreatedBy = old.CreatedBy,
            UpdatedAt = DateTime.UtcNow,
            UpdatedBy = auditService.CurrentActor
        };

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            UPDATE HrisCustomFieldDefinitions
            SET Label = @Label, SectionName = @SectionName, DataType = @DataType, OptionsJson = @OptionsJson,
                IsRequired = @IsRequired, IsVisibleInList = @IsVisibleInList, SortOrder = @SortOrder,
                IsActive = @IsActive, UpdatedAt = @UpdatedAt, UpdatedBy = @UpdatedBy
            WHERE Id = @Id;
            """, updated, scope.Transaction, cancellationToken: ct));

        await auditService.WriteUpdateAsync(scope.Connection, scope.Transaction, nameof(HrisCustomFieldDefinition), old.Id, old, updated, ct);
        await scope.CommitAsync(ct);
        return MapCustomField(updated);
    }

    public async Task<bool> HandleAsync(DeleteCustomFieldDefinitionCommand cmd, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var old = await scope.Connection.QueryFirstOrDefaultAsync<HrisCustomFieldDefinition>(new CommandDefinition(
            "SELECT * FROM HrisCustomFieldDefinitions WHERE Id = @Id AND IsDeleted = 0;",
            new { cmd.Id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Custom field definition not found.");

        await scope.Connection.ExecuteAsync(new CommandDefinition(
            "UPDATE HrisCustomFieldDefinitions SET IsDeleted = 1, DeletedAt = @Now, DeletedBy = @Actor WHERE Id = @Id;",
            new { Now = DateTime.UtcNow, Actor = auditService.CurrentActor, cmd.Id }, scope.Transaction, cancellationToken: ct));

        await auditService.WriteSoftDeleteAsync(scope.Connection, scope.Transaction, nameof(HrisCustomFieldDefinition), old.Id, old, ct);
        await scope.CommitAsync(ct);
        return true;
    }

    // =========================================================================
    // 6. Approval Delegations
    // =========================================================================
    public async Task<IReadOnlyList<ApprovalDelegationDto>> HandleAsync(GetApprovalDelegationsQuery query, CancellationToken ct = default)
    {
        await using var lease = await connectionFactory.OpenConnectionAsync(ct);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var where = "d.IsDeleted = 0";
        if (query.ActiveOnly)
            where += " AND d.IsActive = 1 AND d.StartDate <= @Today AND d.EndDate >= @Today";

        var rows = await lease.Connection.QueryAsync<DelegationRow>(new CommandDefinition($"""
            SELECT d.Id, d.DelegatorUserId, u1.FullName AS DelegatorName,
                   d.DelegateUserId, u2.FullName AS DelegateName,
                   d.StartDate, d.EndDate, d.MenuCode, d.Reason, d.IsActive
            FROM HrisApprovalDelegations d
            INNER JOIN AppUsers u1 ON u1.Id = d.DelegatorUserId
            INNER JOIN AppUsers u2 ON u2.Id = d.DelegateUserId
            WHERE {where}
            ORDER BY d.StartDate DESC;
            """, new { Today = today }, cancellationToken: ct));

        return rows.Select(r => new ApprovalDelegationDto(
            r.Id, r.DelegatorUserId, r.DelegatorName, r.DelegateUserId, r.DelegateName,
            r.StartDate, r.EndDate, r.MenuCode, r.Reason, r.IsActive,
            r.IsActive && r.StartDate <= today && r.EndDate >= today)).ToList();
    }

    public async Task<ApprovalDelegationDto> HandleAsync(CreateApprovalDelegationCommand cmd, CancellationToken ct = default)
    {
        if (cmd.DelegatorUserId == cmd.DelegateUserId)
            throw new ValidationException("Delegator and Delegate cannot be the same user.");
        if (cmd.EndDate < cmd.StartDate)
            throw new ValidationException("EndDate must be on or after StartDate.");

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);

        var delegatorName = await scope.Connection.QueryFirstOrDefaultAsync<string>(new CommandDefinition(
            "SELECT FullName FROM AppUsers WHERE Id = @Id AND IsDeleted = 0;",
            new { Id = cmd.DelegatorUserId }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Delegator user not found.");

        var delegateName = await scope.Connection.QueryFirstOrDefaultAsync<string>(new CommandDefinition(
            "SELECT FullName FROM AppUsers WHERE Id = @Id AND IsDeleted = 0;",
            new { Id = cmd.DelegateUserId }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Delegate user not found.");

        var entity = new HrisApprovalDelegation
        {
            Id = Guid.NewGuid(),
            DelegatorUserId = cmd.DelegatorUserId,
            DelegateUserId = cmd.DelegateUserId,
            StartDate = cmd.StartDate,
            EndDate = cmd.EndDate,
            MenuCode = string.IsNullOrWhiteSpace(cmd.MenuCode) ? null : cmd.MenuCode.Trim().ToUpperInvariant(),
            Reason = cmd.Reason?.Trim(),
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            CreatedBy = auditService.CurrentActor
        };

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO HrisApprovalDelegations
                (Id, DelegatorUserId, DelegateUserId, StartDate, EndDate, MenuCode, Reason, IsActive,
                 CreatedAt, CreatedBy, IsDeleted)
            VALUES
                (@Id, @DelegatorUserId, @DelegateUserId, @StartDate, @EndDate, @MenuCode, @Reason, 1,
                 @CreatedAt, @CreatedBy, 0);
            """, entity, scope.Transaction, cancellationToken: ct));

        await auditService.WriteCreateAsync(scope.Connection, scope.Transaction, nameof(HrisApprovalDelegation), entity.Id, entity, ct);
        await scope.CommitAsync(ct);

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        return new ApprovalDelegationDto(
            entity.Id, entity.DelegatorUserId, delegatorName, entity.DelegateUserId, delegateName,
            entity.StartDate, entity.EndDate, entity.MenuCode, entity.Reason, entity.IsActive,
            entity.StartDate <= today && entity.EndDate >= today);
    }

    public async Task<bool> HandleAsync(DeleteApprovalDelegationCommand cmd, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var old = await scope.Connection.QueryFirstOrDefaultAsync<HrisApprovalDelegation>(new CommandDefinition(
            "SELECT * FROM HrisApprovalDelegations WHERE Id = @Id AND IsDeleted = 0;",
            new { cmd.Id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Approval delegation not found.");

        await scope.Connection.ExecuteAsync(new CommandDefinition(
            "UPDATE HrisApprovalDelegations SET IsDeleted = 1, IsActive = 0, DeletedAt = @Now, DeletedBy = @Actor WHERE Id = @Id;",
            new { Now = DateTime.UtcNow, Actor = auditService.CurrentActor, cmd.Id }, scope.Transaction, cancellationToken: ct));

        await auditService.WriteSoftDeleteAsync(scope.Connection, scope.Transaction, nameof(HrisApprovalDelegation), old.Id, old, ct);
        await scope.CommitAsync(ct);
        return true;
    }

    // =========================================================================
    // Helpers
    // =========================================================================
    private static async Task<IReadOnlyList<OrgUnitDto>> LoadOrgUnitsAsync(
        IDbConnection conn, IDbTransaction? tx, Guid? legalEntityId, bool includeInactive, CancellationToken ct)
    {
        var where = "o.IsDeleted = 0";
        if (legalEntityId.HasValue) where += " AND o.LegalEntityId = @LegalEntityId";
        if (!includeInactive) where += " AND o.IsActive = 1";

        var rows = (await conn.QueryAsync<OrgUnitRow>(new CommandDefinition($"""
            SELECT o.Id, o.ParentId, o.OrgUnitTypeId, t.Code AS OrgUnitTypeCode, t.Name AS OrgUnitTypeName,
                   t.LevelOrder, o.LegalEntityId, le.Name AS LegalEntityName, o.Code, o.Name,
                   o.CostCenterCode, o.HeadEmployeeId, he.FullName AS HeadEmployeeName,
                   o.HierarchyPath, o.EffectiveFrom, o.EffectiveTo, o.IsActive
            FROM HrisOrgUnits o
            INNER JOIN HrisOrgUnitTypes t ON t.Id = o.OrgUnitTypeId
            INNER JOIN HrisLegalEntities le ON le.Id = o.LegalEntityId
            LEFT JOIN HrisEmployees he ON he.Id = o.HeadEmployeeId AND he.IsDeleted = 0
            WHERE {where}
            ORDER BY o.HierarchyPath ASC, t.LevelOrder ASC, o.Name ASC;
            """, new { LegalEntityId = legalEntityId }, tx, cancellationToken: ct))).ToList();

        var empCounts = (await conn.QueryAsync<(Guid OrgUnitId, int Cnt)>(new CommandDefinition("""
            SELECT a.OrgUnitId, COUNT(1) AS Cnt
            FROM HrisEmployeeAssignments a
            INNER JOIN HrisEmployees e ON e.Id = a.EmployeeId AND e.IsDeleted = 0
            WHERE a.EffectiveTo IS NULL AND a.IsDeleted = 0
            GROUP BY a.OrgUnitId;
            """, transaction: tx, cancellationToken: ct)))
            .ToDictionary(x => x.OrgUnitId, x => x.Cnt);

        return rows.Select(r => new OrgUnitDto(
            r.Id, r.ParentId, r.OrgUnitTypeId, r.OrgUnitTypeCode, r.OrgUnitTypeName, r.LevelOrder,
            r.LegalEntityId, r.LegalEntityName, r.Code, r.Name, r.CostCenterCode,
            r.HeadEmployeeId, r.HeadEmployeeName, r.HierarchyPath, r.EffectiveFrom, r.EffectiveTo,
            r.IsActive, empCounts.GetValueOrDefault(r.Id))).ToList();
    }

    private static LegalEntityDto MapLegalEntity(HrisLegalEntity e) =>
        new(e.Id, e.Code, e.Name, e.TaxId, e.Address, e.IsDefault, e.IsActive);

    private static CustomFieldDefinitionDto MapCustomField(HrisCustomFieldDefinition d) =>
        new(d.Id, d.EntityType, d.FieldKey, d.Label, d.SectionName, d.DataType,
            HrisScopeService.ParseOptions(d.OptionsJson), d.IsRequired, d.IsVisibleInList, d.SortOrder, d.IsActive);

    private sealed class WorkLocationRow
    {
        public Guid Id { get; init; }
        public Guid LegalEntityId { get; init; }
        public string LegalEntityName { get; init; } = string.Empty;
        public string Code { get; init; } = string.Empty;
        public string Name { get; init; } = string.Empty;
        public string? Address { get; init; }
        public string TimeZone { get; init; } = "Asia/Jakarta";
        public decimal? Latitude { get; init; }
        public decimal? Longitude { get; init; }
        public int GeofenceRadiusMeters { get; init; }
        public bool IsActive { get; init; }
    }

    private sealed class OrgUnitRow
    {
        public Guid Id { get; init; }
        public Guid? ParentId { get; init; }
        public Guid OrgUnitTypeId { get; init; }
        public string OrgUnitTypeCode { get; init; } = string.Empty;
        public string OrgUnitTypeName { get; init; } = string.Empty;
        public int LevelOrder { get; init; }
        public Guid LegalEntityId { get; init; }
        public string LegalEntityName { get; init; } = string.Empty;
        public string Code { get; init; } = string.Empty;
        public string Name { get; init; } = string.Empty;
        public string? CostCenterCode { get; init; }
        public Guid? HeadEmployeeId { get; init; }
        public string? HeadEmployeeName { get; init; }
        public string HierarchyPath { get; init; } = "/";
        public DateOnly EffectiveFrom { get; init; }
        public DateOnly? EffectiveTo { get; init; }
        public bool IsActive { get; init; }
    }

    private sealed class JobPositionRow
    {
        public Guid Id { get; init; }
        public string Code { get; init; } = string.Empty;
        public string Title { get; init; } = string.Empty;
        public Guid? DefaultOrgUnitId { get; init; }
        public string? DefaultOrgUnitName { get; init; }
        public Guid? DefaultJobGradeId { get; init; }
        public string? DefaultJobGradeName { get; init; }
        public bool IsActive { get; init; }
    }

    private sealed class DelegationRow
    {
        public Guid Id { get; init; }
        public Guid DelegatorUserId { get; init; }
        public string DelegatorName { get; init; } = string.Empty;
        public Guid DelegateUserId { get; init; }
        public string DelegateName { get; init; } = string.Empty;
        public DateOnly StartDate { get; init; }
        public DateOnly EndDate { get; init; }
        public string? MenuCode { get; init; }
        public string? Reason { get; init; }
        public bool IsActive { get; init; }
    }
}
