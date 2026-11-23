using EnterpriseBase.Application.Common.CQRS;
using EnterpriseBase.Application.Common.Models;

namespace EnterpriseBase.Application.Features.Users;

public sealed record GetUsersQuery(
    int Page = 1,
    int PageSize = 10,
    string? Search = null,
    Guid? RoleId = null,
    bool? IsActive = null) : IQuery<PagedResponse<UserListItemDto>>;

public sealed record GetUserByIdQuery(Guid Id) : IQuery<UserListItemDto>;

public sealed record CreateUserCommand(
    string Username,
    string Email,
    string FullName,
    string Password,
    string? JobTitle,
    string? PhoneNumber,
    bool IsActive,
    IReadOnlyList<Guid> RoleIds) : ICommand<UserListItemDto>;

public sealed record UpdateUserCommand(
    Guid Id,
    string Email,
    string FullName,
    string? JobTitle,
    string? PhoneNumber,
    bool IsActive,
    string? NewPassword,
    IReadOnlyList<Guid> RoleIds) : ICommand<UserListItemDto>;

public sealed record ToggleUserStatusCommand(Guid Id, bool IsActive) : ICommand<UserListItemDto>;
public sealed record DeleteUserCommand(Guid Id) : ICommand<bool>;

public sealed record UserListItemDto(
    Guid Id,
    string Username,
    string Email,
    string FullName,
    string? JobTitle,
    string? PhoneNumber,
    string? AvatarUrl,
    bool IsActive,
    bool IsSystemUser,
    DateTime? LastLoginAt,
    DateTime CreatedAt,
    IReadOnlyList<UserRoleBadgeDto> Roles);

public sealed record UserRoleBadgeDto(Guid Id, string Code, string Name, string? AccentColor);
