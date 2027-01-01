using EnterpriseBase.Application.Common.CQRS;

namespace EnterpriseBase.Application.Features.Roles;

public sealed record GetRolesQuery(string? Search = null) : IQuery<IReadOnlyList<RoleSummaryDto>>;
public sealed record GetRoleDetailQuery(Guid Id) : IQuery<RoleDetailDto>;
public sealed record GetPermissionCatalogQuery : IQuery<IReadOnlyList<PermissionGroupDto>>;

public sealed record CreateRoleCommand(
    string Code,
    string Name,
    string? Description,
    string? AccentColor,
    bool IsDefault,
    IReadOnlyList<Guid> PermissionIds,
    IReadOnlyList<Guid> MenuIds,
    string DataScope = "All") : ICommand<RoleDetailDto>;

public sealed record UpdateRoleCommand(
    Guid Id,
    string Name,
    string? Description,
    string? AccentColor,
    bool IsDefault,
    string DataScope = "All") : ICommand<RoleDetailDto>;

public sealed record UpdateRoleAccessCommand(
    Guid RoleId,
    IReadOnlyList<Guid> PermissionIds,
    IReadOnlyList<Guid> MenuIds) : ICommand<RoleDetailDto>;

public sealed record DeleteRoleCommand(Guid Id) : ICommand<bool>;

public sealed record RoleSummaryDto(
    Guid Id,
    string Code,
    string Name,
    string? Description,
    string? AccentColor,
    bool IsSystemRole,
    bool IsDefault,
    int UserCount,
    int PermissionCount,
    int MenuCount,
    IReadOnlyList<string> SampleUsers,
    string DataScope = "All");

public sealed record RoleDetailDto(
    Guid Id,
    string Code,
    string Name,
    string? Description,
    string? AccentColor,
    bool IsSystemRole,
    bool IsDefault,
    IReadOnlyList<Guid> PermissionIds,
    IReadOnlyList<Guid> MenuIds,
    string DataScope = "All");

public sealed record PermissionItemDto(
    Guid Id,
    string Code,
    string Group,
    string Name,
    string? Description,
    string? RequiredModule,
    bool IsModuleEnabled);

public sealed record PermissionGroupDto(
    string Group,
    IReadOnlyList<PermissionItemDto> Permissions);
