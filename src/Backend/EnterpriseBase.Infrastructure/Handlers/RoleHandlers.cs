using System.Data;
using Dapper;
using EnterpriseBase.Application.Common.CQRS;
using EnterpriseBase.Application.Common.Interfaces;
using EnterpriseBase.Application.Features.Roles;
using EnterpriseBase.Domain.Constants;
using EnterpriseBase.Domain.Entities;
using EnterpriseBase.Domain.Exceptions;
using EnterpriseBase.Infrastructure.Persistence.Dapper;

namespace EnterpriseBase.Infrastructure.Handlers;

public sealed class RoleHandlers(
    ISqlConnectionFactory connectionFactory,
    IDapperUnitOfWork unitOfWork,
    IDapperAuditService auditService,
    IClientContext clientContext) :
    IQueryHandler<GetRolesQuery, IReadOnlyList<RoleSummaryDto>>,
    IQueryHandler<GetRoleDetailQuery, RoleDetailDto>,
    IQueryHandler<GetPermissionCatalogQuery, IReadOnlyList<PermissionGroupDto>>,
    ICommandHandler<CreateRoleCommand, RoleDetailDto>,
    ICommandHandler<UpdateRoleCommand, RoleDetailDto>,
    ICommandHandler<UpdateRoleAccessCommand, RoleDetailDto>,
    ICommandHandler<DeleteRoleCommand, bool>
{
    public async Task<IReadOnlyList<RoleSummaryDto>> HandleAsync(GetRolesQuery query, CancellationToken cancellationToken = default)
    {
        await using var lease = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var where = "r.IsDeleted = 0";
        var param = new DynamicParameters();
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            where += " AND (LOWER(r.Name) LIKE @Term OR LOWER(r.Code) LIKE @Term OR LOWER(COALESCE(r.Description, '')) LIKE @Term)";
            param.Add("Term", $"%{query.Search.Trim().ToLowerInvariant()}%");
        }

        var roles = (await lease.Connection.QueryAsync<AppRole>(new CommandDefinition(
            $"SELECT r.* FROM AppRoles r WHERE {where} ORDER BY r.IsSystemRole DESC, r.Name ASC;",
            param, cancellationToken: cancellationToken))).ToList();

        if (roles.Count == 0)
            return [];

        var roleIds = roles.Select(r => r.Id).ToArray();

        var permCounts = (await lease.Connection.QueryAsync<(Guid RoleId, int Cnt)>(new CommandDefinition(
            "SELECT RoleId, COUNT(1) AS Cnt FROM AppRolePermissions WHERE RoleId IN @Ids GROUP BY RoleId;",
            new { Ids = roleIds }, cancellationToken: cancellationToken)))
            .ToDictionary(x => x.RoleId, x => x.Cnt);

        var menuCounts = (await lease.Connection.QueryAsync<(Guid RoleId, int Cnt)>(new CommandDefinition(
            "SELECT RoleId, COUNT(1) AS Cnt FROM AppRoleMenus WHERE RoleId IN @Ids GROUP BY RoleId;",
            new { Ids = roleIds }, cancellationToken: cancellationToken)))
            .ToDictionary(x => x.RoleId, x => x.Cnt);

        var userLinks = (await lease.Connection.QueryAsync<(Guid RoleId, string FullName)>(new CommandDefinition("""
            SELECT ur.RoleId, u.FullName
            FROM AppUserRoles ur
            INNER JOIN AppUsers u ON u.Id = ur.UserId
            WHERE ur.RoleId IN @Ids AND u.IsDeleted = 0;
            """,
            new { Ids = roleIds }, cancellationToken: cancellationToken)))
            .GroupBy(x => x.RoleId)
            .ToDictionary(g => g.Key, g => g.Select(x => x.FullName).ToList());

        return roles.Select(r =>
        {
            var members = userLinks.GetValueOrDefault(r.Id) ?? [];
            return new RoleSummaryDto(
                r.Id, r.Code, r.Name, r.Description, r.AccentColor, r.IsSystemRole, r.IsDefault,
                members.Count,
                permCounts.GetValueOrDefault(r.Id),
                menuCounts.GetValueOrDefault(r.Id),
                members.Take(4).ToList(),
                string.IsNullOrWhiteSpace(r.DataScope) ? RoleDataScopes.All : r.DataScope);
        }).ToList();
    }

    public async Task<RoleDetailDto> HandleAsync(GetRoleDetailQuery query, CancellationToken cancellationToken = default)
    {
        await using var lease = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return await LoadDetailAsync(lease.Connection, null, query.Id, cancellationToken);
    }

    public async Task<IReadOnlyList<PermissionGroupDto>> HandleAsync(GetPermissionCatalogQuery query, CancellationToken cancellationToken = default)
    {
        await using var lease = await connectionFactory.OpenConnectionAsync(cancellationToken);
        var perms = (await lease.Connection.QueryAsync<AppPermission>(new CommandDefinition(
            "SELECT * FROM AppPermissions ORDER BY [Group] ASC, Code ASC;",
            cancellationToken: cancellationToken))).ToList();

        return perms
            .GroupBy(p => p.Group)
            .Select(g => new PermissionGroupDto(
                g.Key,
                g.Select(p => new PermissionItemDto(
                    p.Id, p.Code, p.Group, p.Name, p.Description,
                    p.RequiredModule, clientContext.IsModuleEnabled(p.RequiredModule))).ToList()))
            .ToList();
    }

    public async Task<RoleDetailDto> HandleAsync(CreateRoleCommand command, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(command.Code) || string.IsNullOrWhiteSpace(command.Name))
            throw new ValidationException("Role Code and Name are required.");

        var normalizedCode = command.Code.Trim().ToUpperInvariant().Replace(' ', '_');

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: cancellationToken);

        var dup = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM AppRoles WHERE UPPER(Code) = @Code;",
            new { Code = normalizedCode }, scope.Transaction, cancellationToken: cancellationToken));
        if (dup > 0)
            throw new ConflictException($"Role code '{normalizedCode}' already exists.");

        var dataScope = NormalizeDataScope(command.DataScope);
        var now = DateTime.UtcNow;
        var actor = auditService.CurrentActor;
        var role = new AppRole
        {
            Id = Guid.NewGuid(),
            Code = normalizedCode,
            Name = command.Name.Trim(),
            Description = command.Description?.Trim(),
            AccentColor = string.IsNullOrWhiteSpace(command.AccentColor) ? "#1E3A5F" : command.AccentColor.Trim(),
            DataScope = dataScope,
            IsDefault = command.IsDefault,
            IsSystemRole = false,
            CreatedAt = now,
            CreatedBy = actor
        };

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO AppRoles
                (Id, Code, Name, Description, AccentColor, DataScope, IsSystemRole, IsDefault, CreatedAt, CreatedBy, IsDeleted)
            VALUES
                (@Id, @Code, @Name, @Description, @AccentColor, @DataScope, 0, @IsDefault, @CreatedAt, @CreatedBy, 0);
            """, role, scope.Transaction, cancellationToken: cancellationToken));

        var permIds = command.PermissionIds.Distinct().ToList();
        var menuIds = command.MenuIds.Distinct().ToList();

        foreach (var pid in permIds)
            await scope.Connection.ExecuteAsync(new CommandDefinition(
                "INSERT INTO AppRolePermissions (RoleId, PermissionId) VALUES (@RoleId, @PermId);",
                new { RoleId = role.Id, PermId = pid }, scope.Transaction, cancellationToken: cancellationToken));

        foreach (var mid in menuIds)
            await scope.Connection.ExecuteAsync(new CommandDefinition(
                "INSERT INTO AppRoleMenus (RoleId, MenuId) VALUES (@RoleId, @MenuId);",
                new { RoleId = role.Id, MenuId = mid }, scope.Transaction, cancellationToken: cancellationToken));

        await auditService.WriteCreateAsync(scope.Connection, scope.Transaction, nameof(AppRole), role.Id, role, cancellationToken);
        await scope.CommitAsync(cancellationToken);

        return new RoleDetailDto(
            role.Id, role.Code, role.Name, role.Description, role.AccentColor,
            role.IsSystemRole, role.IsDefault, permIds, menuIds, role.DataScope);
    }

    public async Task<RoleDetailDto> HandleAsync(UpdateRoleCommand command, CancellationToken cancellationToken = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: cancellationToken);

        var oldRole = await scope.Connection.QueryFirstOrDefaultAsync<AppRole>(new CommandDefinition(
            "SELECT * FROM AppRoles WHERE Id = @Id AND IsDeleted = 0;",
            new { command.Id }, scope.Transaction, cancellationToken: cancellationToken))
            ?? throw new NotFoundException("Role not found.");

        var dataScope = oldRole.Code.Equals("SUPER_ADMIN", StringComparison.OrdinalIgnoreCase)
            ? RoleDataScopes.All
            : NormalizeDataScope(command.DataScope);

        var now = DateTime.UtcNow;
        var actor = auditService.CurrentActor;
        var newRole = new AppRole
        {
            Id = oldRole.Id,
            Code = oldRole.Code,
            Name = command.Name.Trim(),
            Description = command.Description?.Trim(),
            AccentColor = string.IsNullOrWhiteSpace(command.AccentColor) ? oldRole.AccentColor : command.AccentColor.Trim(),
            DataScope = dataScope,
            IsDefault = command.IsDefault,
            IsSystemRole = oldRole.IsSystemRole,
            CreatedAt = oldRole.CreatedAt,
            CreatedBy = oldRole.CreatedBy,
            UpdatedAt = now,
            UpdatedBy = actor
        };

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            UPDATE AppRoles
            SET Name = @Name, Description = @Description, AccentColor = @AccentColor, DataScope = @DataScope,
                IsDefault = @IsDefault, UpdatedAt = @UpdatedAt, UpdatedBy = @UpdatedBy
            WHERE Id = @Id;
            """, newRole, scope.Transaction, cancellationToken: cancellationToken));

        await auditService.WriteUpdateAsync(scope.Connection, scope.Transaction, nameof(AppRole), oldRole.Id, oldRole, newRole, cancellationToken);
        var detail = await LoadDetailAsync(scope.Connection, scope.Transaction, oldRole.Id, cancellationToken);
        await scope.CommitAsync(cancellationToken);
        return detail;
    }

    public async Task<RoleDetailDto> HandleAsync(UpdateRoleAccessCommand command, CancellationToken cancellationToken = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: cancellationToken);

        var role = await scope.Connection.QueryFirstOrDefaultAsync<AppRole>(new CommandDefinition(
            "SELECT * FROM AppRoles WHERE Id = @RoleId AND IsDeleted = 0;",
            new { command.RoleId }, scope.Transaction, cancellationToken: cancellationToken))
            ?? throw new NotFoundException("Role not found.");

        if (role.Code.Equals("SUPER_ADMIN", StringComparison.OrdinalIgnoreCase))
            throw new ForbiddenException("Super Administrator role always retains full platform permissions.");

        var oldPerms = (await scope.Connection.QueryAsync<Guid>(new CommandDefinition(
            "SELECT PermissionId FROM AppRolePermissions WHERE RoleId = @RoleId;",
            new { roleId = role.Id }, scope.Transaction, cancellationToken: cancellationToken))).OrderBy(x => x).ToList();
        var oldMenus = (await scope.Connection.QueryAsync<Guid>(new CommandDefinition(
            "SELECT MenuId FROM AppRoleMenus WHERE RoleId = @RoleId;",
            new { roleId = role.Id }, scope.Transaction, cancellationToken: cancellationToken))).OrderBy(x => x).ToList();

        var newPerms = command.PermissionIds.Distinct().OrderBy(x => x).ToList();
        var newMenus = command.MenuIds.Distinct().OrderBy(x => x).ToList();

        await scope.Connection.ExecuteAsync(new CommandDefinition(
            "DELETE FROM AppRolePermissions WHERE RoleId = @RoleId;",
            new { RoleId = role.Id }, scope.Transaction, cancellationToken: cancellationToken));
        await scope.Connection.ExecuteAsync(new CommandDefinition(
            "DELETE FROM AppRoleMenus WHERE RoleId = @RoleId;",
            new { RoleId = role.Id }, scope.Transaction, cancellationToken: cancellationToken));

        foreach (var pid in newPerms)
            await scope.Connection.ExecuteAsync(new CommandDefinition(
                "INSERT INTO AppRolePermissions (RoleId, PermissionId) VALUES (@RoleId, @PermId);",
                new { RoleId = role.Id, PermId = pid }, scope.Transaction, cancellationToken: cancellationToken));

        foreach (var mid in newMenus)
            await scope.Connection.ExecuteAsync(new CommandDefinition(
                "INSERT INTO AppRoleMenus (RoleId, MenuId) VALUES (@RoleId, @MenuId);",
                new { RoleId = role.Id, MenuId = mid }, scope.Transaction, cancellationToken: cancellationToken));

        await auditService.WriteUpdateAsync(scope.Connection, scope.Transaction, nameof(AppRole), role.Id,
            new { PermissionIds = string.Join(",", oldPerms), MenuIds = string.Join(",", oldMenus) },
            new { PermissionIds = string.Join(",", newPerms), MenuIds = string.Join(",", newMenus) },
            cancellationToken);

        var detail = await LoadDetailAsync(scope.Connection, scope.Transaction, role.Id, cancellationToken);
        await scope.CommitAsync(cancellationToken);
        return detail;
    }

    public async Task<bool> HandleAsync(DeleteRoleCommand command, CancellationToken cancellationToken = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: cancellationToken);

        var role = await scope.Connection.QueryFirstOrDefaultAsync<AppRole>(new CommandDefinition(
            "SELECT * FROM AppRoles WHERE Id = @Id AND IsDeleted = 0;",
            new { command.Id }, scope.Transaction, cancellationToken: cancellationToken))
            ?? throw new NotFoundException("Role not found.");

        if (role.IsSystemRole)
            throw new ForbiddenException("System roles cannot be deleted.");

        var assignedUsers = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition("""
            SELECT COUNT(1)
            FROM AppUserRoles ur
            INNER JOIN AppUsers u ON u.Id = ur.UserId
            WHERE ur.RoleId = @RoleId AND u.IsDeleted = 0;
            """,
            new { RoleId = role.Id }, scope.Transaction, cancellationToken: cancellationToken));

        if (assignedUsers > 0)
            throw new ConflictException("Cannot delete a role that is still assigned to users. Reassign those users first.");

        await scope.Connection.ExecuteAsync(new CommandDefinition(
            "UPDATE AppRoles SET IsDeleted = 1, DeletedAt = @Now, DeletedBy = @Actor WHERE Id = @Id;",
            new { Now = DateTime.UtcNow, Actor = auditService.CurrentActor, command.Id },
            scope.Transaction, cancellationToken: cancellationToken));

        await auditService.WriteSoftDeleteAsync(scope.Connection, scope.Transaction, nameof(AppRole), role.Id, role, cancellationToken);
        await scope.CommitAsync(cancellationToken);
        return true;
    }

    private static async Task<RoleDetailDto> LoadDetailAsync(IDbConnection conn, IDbTransaction? tx, Guid id, CancellationToken ct)
    {
        var role = await conn.QueryFirstOrDefaultAsync<AppRole>(new CommandDefinition(
            "SELECT * FROM AppRoles WHERE Id = @Id AND IsDeleted = 0;",
            new { Id = id }, tx, cancellationToken: ct))
            ?? throw new NotFoundException("Role not found.");

        var permIds = (await conn.QueryAsync<Guid>(new CommandDefinition(
            "SELECT PermissionId FROM AppRolePermissions WHERE RoleId = @Id;",
            new { Id = id }, tx, cancellationToken: ct))).ToList();

        var menuIds = (await conn.QueryAsync<Guid>(new CommandDefinition(
            "SELECT MenuId FROM AppRoleMenus WHERE RoleId = @Id;",
            new { Id = id }, tx, cancellationToken: ct))).ToList();

        return new RoleDetailDto(
            role.Id, role.Code, role.Name, role.Description, role.AccentColor,
            role.IsSystemRole, role.IsDefault, permIds, menuIds,
            string.IsNullOrWhiteSpace(role.DataScope) ? RoleDataScopes.All : role.DataScope);
    }

    private static string NormalizeDataScope(string? scope)
    {
        if (string.IsNullOrWhiteSpace(scope))
            return RoleDataScopes.All;
        var match = RoleDataScopes.Valid.FirstOrDefault(v => v.Equals(scope.Trim(), StringComparison.OrdinalIgnoreCase));
        return match ?? throw new ValidationException($"Invalid DataScope '{scope}'. Allowed: {string.Join(", ", RoleDataScopes.Valid)}.");
    }
}
