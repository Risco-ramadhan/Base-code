using EnterpriseBase.Application.Common.CQRS;
using EnterpriseBase.Application.Common.Interfaces;
using EnterpriseBase.Application.Features.Auth;
using EnterpriseBase.Domain.Entities;
using EnterpriseBase.Domain.Exceptions;
using EnterpriseBase.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EnterpriseBase.Infrastructure.Handlers;

public sealed class AuthHandlers(
    AppDbContext dbContext,
    IPasswordHasher passwordHasher,
    ITokenService tokenService,
    IClientContext clientContext) :
    ICommandHandler<LoginCommand, AuthResponse>,
    ICommandHandler<RefreshTokenCommand, AuthResponse>,
    ICommandHandler<LogoutCommand, bool>,
    IQueryHandler<GetCurrentUserQuery, CurrentUserSessionDto>
{
    public async Task<AuthResponse> HandleAsync(LoginCommand command, CancellationToken cancellationToken = default)
    {
        var identifier = command.UsernameOrEmail.Trim().ToLowerInvariant();
        var user = await dbContext.Users
            .Include(u => u.UserRoles)
                .ThenInclude(ur => ur.Role)
                    .ThenInclude(r => r.RolePermissions)
                        .ThenInclude(rp => rp.Permission)
            .Include(u => u.UserRoles)
                .ThenInclude(ur => ur.Role)
                    .ThenInclude(r => r.RoleMenus)
            .FirstOrDefaultAsync(
                u => u.Username.ToLower() == identifier || u.Email.ToLower() == identifier,
                cancellationToken);

        if (user is null || !passwordHasher.VerifyPassword(command.Password, user.PasswordHash))
        {
            throw new UnauthorizedException("Invalid username/email or password.");
        }

        if (!user.IsActive)
        {
            throw new ForbiddenException("Your account has been deactivated. Please contact your administrator.");
        }

        return await IssueTokensAndBuildSessionAsync(user, cancellationToken);
    }

    public async Task<AuthResponse> HandleAsync(RefreshTokenCommand command, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(command.RefreshToken))
        {
            throw new UnauthorizedException("Refresh token is required.");
        }

        var user = await dbContext.Users
            .Include(u => u.UserRoles)
                .ThenInclude(ur => ur.Role)
                    .ThenInclude(r => r.RolePermissions)
                        .ThenInclude(rp => rp.Permission)
            .Include(u => u.UserRoles)
                .ThenInclude(ur => ur.Role)
                    .ThenInclude(r => r.RoleMenus)
            .FirstOrDefaultAsync(u => u.RefreshToken == command.RefreshToken, cancellationToken);

        if (user is null || !user.IsActive || user.RefreshTokenExpiryTime <= DateTime.UtcNow)
        {
            throw new UnauthorizedException("Refresh token is invalid or expired.");
        }

        return await IssueTokensAndBuildSessionAsync(user, cancellationToken);
    }

    public async Task<bool> HandleAsync(LogoutCommand command, CancellationToken cancellationToken = default)
    {
        var user = await dbContext.Users.FirstOrDefaultAsync(u => u.Id == command.UserId, cancellationToken);
        if (user is null) return false;

        user.RefreshToken = null;
        user.RefreshTokenExpiryTime = null;
        await dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<CurrentUserSessionDto> HandleAsync(GetCurrentUserQuery query, CancellationToken cancellationToken = default)
    {
        var user = await dbContext.Users
            .AsNoTracking()
            .Include(u => u.UserRoles)
                .ThenInclude(ur => ur.Role)
                    .ThenInclude(r => r.RolePermissions)
                        .ThenInclude(rp => rp.Permission)
            .Include(u => u.UserRoles)
                .ThenInclude(ur => ur.Role)
                    .ThenInclude(r => r.RoleMenus)
            .FirstOrDefaultAsync(u => u.Id == query.UserId, cancellationToken)
            ?? throw new NotFoundException("User session not found.");

        return await BuildUserSessionAsync(user, cancellationToken);
    }

    private async Task<AuthResponse> IssueTokensAndBuildSessionAsync(AppUser user, CancellationToken ct)
    {
        var session = await BuildUserSessionAsync(user, ct);
        var accessToken = tokenService.GenerateAccessToken(user, session.Roles, session.Permissions);
        var refreshToken = tokenService.GenerateRefreshToken();

        user.RefreshToken = refreshToken;
        user.RefreshTokenExpiryTime = tokenService.GetRefreshTokenExpirationUtc();
        user.LastLoginAt = DateTime.UtcNow;

        await dbContext.SaveChangesAsync(ct);

        return new AuthResponse(
            accessToken,
            refreshToken,
            tokenService.GetAccessTokenExpirationUtc(),
            session);
    }

    private async Task<CurrentUserSessionDto> BuildUserSessionAsync(AppUser user, CancellationToken ct)
    {
        var roles = user.UserRoles
            .Select(ur => ur.Role)
            .Where(r => !r.IsDeleted)
            .ToList();

        var isSuperAdmin = roles.Any(r => r.Code.Equals("SUPER_ADMIN", StringComparison.OrdinalIgnoreCase));

        var permissions = roles
            .SelectMany(r => r.RolePermissions)
            .Select(rp => rp.Permission)
            .Where(p => clientContext.IsModuleEnabled(p.RequiredModule))
            .Select(p => p.Code)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(c => c)
            .ToList();

        var allowedMenuIds = roles
            .SelectMany(r => r.RoleMenus)
            .Select(rm => rm.MenuId)
            .ToHashSet();

        var allMenus = await dbContext.Menus
            .AsNoTracking()
            .Where(m => m.IsVisible)
            .OrderBy(m => m.SortOrder)
            .ThenBy(m => m.Title)
            .ToListAsync(ct);

        var permissionSet = permissions.ToHashSet(StringComparer.OrdinalIgnoreCase);

        var filteredMenus = allMenus
            .Where(m => clientContext.IsModuleEnabled(m.RequiredModule))
            .Where(m =>
                isSuperAdmin ||
                allowedMenuIds.Contains(m.Id) ||
                (!string.IsNullOrWhiteSpace(m.PermissionCode) && permissionSet.Contains(m.PermissionCode)))
            .ToList();

        var menuTree = BuildNavigationTree(filteredMenus, null);

        return new CurrentUserSessionDto(
            user.Id,
            user.Username,
            user.Email,
            user.FullName,
            user.JobTitle,
            user.AvatarUrl,
            roles.Select(r => r.Name).ToList(),
            permissions,
            menuTree);
    }

    private static List<NavigationMenuItemDto> BuildNavigationTree(List<AppMenu> flatMenus, Guid? parentId)
    {
        return flatMenus
            .Where(m => m.ParentId == parentId)
            .OrderBy(m => m.SortOrder)
            .ThenBy(m => m.Title)
            .Select(m => new NavigationMenuItemDto(
                m.Id,
                m.ParentId,
                m.Code,
                m.Title,
                m.SectionTitle,
                m.Icon,
                m.RoutePath,
                m.PermissionCode,
                m.RequiredModule,
                m.BadgeText,
                m.BadgeColor,
                m.SortOrder,
                BuildNavigationTree(flatMenus, m.Id)))
            .ToList();
    }
}
