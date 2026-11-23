using EnterpriseBase.Application.Common.CQRS;

namespace EnterpriseBase.Application.Features.Auth;

public sealed record LoginCommand(string UsernameOrEmail, string Password) : ICommand<AuthResponse>;
public sealed record RefreshTokenCommand(string RefreshToken) : ICommand<AuthResponse>;
public sealed record LogoutCommand(Guid UserId) : ICommand<bool>;
public sealed record GetCurrentUserQuery(Guid UserId) : IQuery<CurrentUserSessionDto>;

public sealed record AuthResponse(
    string AccessToken,
    string RefreshToken,
    DateTime AccessTokenExpiresAt,
    CurrentUserSessionDto User);

public sealed record CurrentUserSessionDto(
    Guid Id,
    string Username,
    string Email,
    string FullName,
    string? JobTitle,
    string? AvatarUrl,
    IReadOnlyList<string> Roles,
    IReadOnlyList<string> Permissions,
    IReadOnlyList<NavigationMenuItemDto> Menus);

public sealed record NavigationMenuItemDto(
    Guid Id,
    Guid? ParentId,
    string Code,
    string Title,
    string? SectionTitle,
    string? Icon,
    string? RoutePath,
    string? PermissionCode,
    string? RequiredModule,
    string? BadgeText,
    string? BadgeColor,
    int SortOrder,
    IReadOnlyList<NavigationMenuItemDto> Children);
