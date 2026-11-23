using EnterpriseBase.Application.Common.CQRS;
using EnterpriseBase.Application.Common.Interfaces;
using EnterpriseBase.Application.Features.Roles;
using EnterpriseBase.Domain.Entities;
using EnterpriseBase.Domain.Exceptions;
using EnterpriseBase.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EnterpriseBase.Infrastructure.Handlers;

public sealed class RoleHandlers(
    AppDbContext dbContext,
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
        var rolesQuery = dbContext.Roles
            .AsNoTracking()
            .Include(r => r.UserRoles).ThenInclude(ur => ur.User)
            .Include(r => r.RolePermissions)
            .Include(r => r.RoleMenus)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLowerInvariant();
            rolesQuery = rolesQuery.Where(r =>
                r.Name.ToLower().Contains(term) ||
                r.Code.ToLower().Contains(term) ||
                (r.Description != null && r.Description.ToLower().Contains(term)));
        }

        var roles = await rolesQuery
            .OrderByDescending(r => r.IsSystemRole)
            .ThenBy(r => r.Name)
            .ToListAsync(cancellationToken);

        return roles.Select(r => new RoleSummaryDto(
            r.Id,
            r.Code,
            r.Name,
            r.Description,
            r.AccentColor,
            r.IsSystemRole,
            r.IsDefault,
            r.UserRoles.Count(ur => ur.User is not null && !ur.User.IsDeleted),
            r.RolePermissions.Count,
            r.RoleMenus.Count,
            r.UserRoles
                .Where(ur => ur.User is not null && !ur.User.IsDeleted)
                .Select(ur => ur.User.FullName)
                .Take(4)
                .ToList()
        )).ToList();
    }

    public async Task<RoleDetailDto> HandleAsync(GetRoleDetailQuery query, CancellationToken cancellationToken = default)
    {
        var role = await dbContext.Roles
            .AsNoTracking()
            .Include(r => r.RolePermissions)
            .Include(r => r.RoleMenus)
            .FirstOrDefaultAsync(r => r.Id == query.Id, cancellationToken)
            ?? throw new NotFoundException("Role not found.");

        return MapDetail(role);
    }

    public async Task<IReadOnlyList<PermissionGroupDto>> HandleAsync(GetPermissionCatalogQuery query, CancellationToken cancellationToken = default)
    {
        var perms = await dbContext.Permissions
            .AsNoTracking()
            .OrderBy(p => p.Group)
            .ThenBy(p => p.Code)
            .ToListAsync(cancellationToken);

        return perms
            .GroupBy(p => p.Group)
            .Select(g => new PermissionGroupDto(
                g.Key,
                g.Select(p => new PermissionItemDto(
                    p.Id,
                    p.Code,
                    p.Group,
                    p.Name,
                    p.Description,
                    p.RequiredModule,
                    clientContext.IsModuleEnabled(p.RequiredModule))).ToList()))
            .ToList();
    }

    public async Task<RoleDetailDto> HandleAsync(CreateRoleCommand command, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(command.Code) || string.IsNullOrWhiteSpace(command.Name))
            throw new ValidationException("Role Code and Name are required.");

        var normalizedCode = command.Code.Trim().ToUpperInvariant().Replace(' ', '_');
        if (await dbContext.Roles.IgnoreQueryFilters().AnyAsync(r => r.Code.ToUpper() == normalizedCode, cancellationToken))
            throw new ConflictException($"Role code '{normalizedCode}' already exists.");

        var role = new AppRole
        {
            Id = Guid.NewGuid(),
            Code = normalizedCode,
            Name = command.Name.Trim(),
            Description = command.Description?.Trim(),
            AccentColor = string.IsNullOrWhiteSpace(command.AccentColor) ? "#8C57FF" : command.AccentColor.Trim(),
            IsDefault = command.IsDefault,
            IsSystemRole = false
        };

        foreach (var permId in command.PermissionIds.Distinct())
            role.RolePermissions.Add(new RolePermission { RoleId = role.Id, PermissionId = permId });

        foreach (var menuId in command.MenuIds.Distinct())
            role.RoleMenus.Add(new RoleMenu { RoleId = role.Id, MenuId = menuId });

        dbContext.Roles.Add(role);
        await dbContext.SaveChangesAsync(cancellationToken);

        return MapDetail(role);
    }

    public async Task<RoleDetailDto> HandleAsync(UpdateRoleCommand command, CancellationToken cancellationToken = default)
    {
        var role = await dbContext.Roles
            .Include(r => r.RolePermissions)
            .Include(r => r.RoleMenus)
            .FirstOrDefaultAsync(r => r.Id == command.Id, cancellationToken)
            ?? throw new NotFoundException("Role not found.");

        role.Name = command.Name.Trim();
        role.Description = command.Description?.Trim();
        role.AccentColor = string.IsNullOrWhiteSpace(command.AccentColor) ? role.AccentColor : command.AccentColor.Trim();
        role.IsDefault = command.IsDefault;

        await dbContext.SaveChangesAsync(cancellationToken);
        return MapDetail(role);
    }

    public async Task<RoleDetailDto> HandleAsync(UpdateRoleAccessCommand command, CancellationToken cancellationToken = default)
    {
        var role = await dbContext.Roles
            .Include(r => r.RolePermissions)
            .Include(r => r.RoleMenus)
            .FirstOrDefaultAsync(r => r.Id == command.RoleId, cancellationToken)
            ?? throw new NotFoundException("Role not found.");

        if (role.Code.Equals("SUPER_ADMIN", StringComparison.OrdinalIgnoreCase))
            throw new ForbiddenException("Super Administrator role always retains full platform permissions.");

        // Sync Permissions
        var desiredPermIds = command.PermissionIds.Distinct().ToHashSet();
        var permsToRemove = role.RolePermissions.Where(rp => !desiredPermIds.Contains(rp.PermissionId)).ToList();
        foreach (var rp in permsToRemove) role.RolePermissions.Remove(rp);

        var existingPermIds = role.RolePermissions.Select(rp => rp.PermissionId).ToHashSet();
        foreach (var permId in desiredPermIds.Where(id => !existingPermIds.Contains(id)))
        {
            role.RolePermissions.Add(new RolePermission { RoleId = role.Id, PermissionId = permId });
        }

        // Sync Menus
        var desiredMenuIds = command.MenuIds.Distinct().ToHashSet();
        var menusToRemove = role.RoleMenus.Where(rm => !desiredMenuIds.Contains(rm.MenuId)).ToList();
        foreach (var rm in menusToRemove) role.RoleMenus.Remove(rm);

        var existingMenuIds = role.RoleMenus.Select(rm => rm.MenuId).ToHashSet();
        foreach (var menuId in desiredMenuIds.Where(id => !existingMenuIds.Contains(id)))
        {
            role.RoleMenus.Add(new RoleMenu { RoleId = role.Id, MenuId = menuId });
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return MapDetail(role);
    }

    public async Task<bool> HandleAsync(DeleteRoleCommand command, CancellationToken cancellationToken = default)
    {
        var role = await dbContext.Roles
            .Include(r => r.UserRoles)
            .FirstOrDefaultAsync(r => r.Id == command.Id, cancellationToken)
            ?? throw new NotFoundException("Role not found.");

        if (role.IsSystemRole)
            throw new ForbiddenException("System roles cannot be deleted.");

        if (role.UserRoles.Count > 0)
            throw new ConflictException("Cannot delete a role that is still assigned to users. Reassign those users first.");

        dbContext.Roles.Remove(role);
        await dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }

    private static RoleDetailDto MapDetail(AppRole role) => new(
        role.Id,
        role.Code,
        role.Name,
        role.Description,
        role.AccentColor,
        role.IsSystemRole,
        role.IsDefault,
        role.RolePermissions.Select(rp => rp.PermissionId).ToList(),
        role.RoleMenus.Select(rm => rm.MenuId).ToList());
}
