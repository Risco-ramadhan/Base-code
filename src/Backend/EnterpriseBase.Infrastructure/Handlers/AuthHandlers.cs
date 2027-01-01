using System.Data;
using Dapper;
using EnterpriseBase.Application.Common.CQRS;
using EnterpriseBase.Application.Common.Interfaces;
using EnterpriseBase.Application.Features.Auth;
using EnterpriseBase.Domain.Entities;
using EnterpriseBase.Domain.Exceptions;
using EnterpriseBase.Infrastructure.Persistence.Dapper;

namespace EnterpriseBase.Infrastructure.Handlers;

public sealed class AuthHandlers(
    ISqlConnectionFactory connectionFactory,
    IPasswordHasher passwordHasher,
    ITokenService tokenService,
    IClientContext clientContext,
    IDapperAuditService auditService) :
    ICommandHandler<LoginCommand, AuthResponse>,
    ICommandHandler<RefreshTokenCommand, AuthResponse>,
    ICommandHandler<LogoutCommand, bool>,
    IQueryHandler<GetCurrentUserQuery, CurrentUserSessionDto>
{
    public async Task<AuthResponse> HandleAsync(LoginCommand command, CancellationToken cancellationToken = default)
    {
        var identifier = command.UsernameOrEmail.Trim().ToLowerInvariant();
        await using var lease = await connectionFactory.OpenConnectionAsync(cancellationToken);

        const string sql = """
            SELECT * FROM AppUsers
            WHERE IsDeleted = 0
              AND (LOWER(Username) = @Identifier OR LOWER(Email) = @Identifier);
            """;

        var user = await lease.Connection.QueryFirstOrDefaultAsync<AppUser>(
            new CommandDefinition(sql, new { Identifier = identifier }, cancellationToken: cancellationToken));

        if (user is null || !passwordHasher.VerifyPassword(command.Password, user.PasswordHash))
        {
            await auditService.WriteEventAsync(
                lease.Connection,
                null,
                "LOGIN_FAILED",
                "Auth",
                identifier,
                identifier,
                new Dictionary<string, object?> { ["Reason"] = "Invalid credentials" },
                cancellationToken);
            throw new UnauthorizedException("Invalid username/email or password.");
        }

        if (!user.IsActive)
        {
            await auditService.WriteEventAsync(
                lease.Connection,
                null,
                "LOGIN_FAILED",
                "Auth",
                user.Id,
                user.Username,
                new Dictionary<string, object?> { ["Reason"] = "Account deactivated" },
                cancellationToken);
            throw new ForbiddenException("Your account has been deactivated. Please contact your administrator.");
        }

        var response = await IssueTokensAndBuildSessionAsync(lease.Connection, user, cancellationToken);
        await auditService.WriteEventAsync(
            lease.Connection,
            null,
            "LOGIN_SUCCESS",
            "Auth",
            user.Id,
            user.Username,
            new Dictionary<string, object?> { ["Roles"] = string.Join(", ", response.User.Roles) },
            cancellationToken);

        return response;
    }

    public async Task<AuthResponse> HandleAsync(RefreshTokenCommand command, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(command.RefreshToken))
            throw new UnauthorizedException("Refresh token is required.");

        await using var lease = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var user = await lease.Connection.QueryFirstOrDefaultAsync<AppUser>(new CommandDefinition(
            "SELECT * FROM AppUsers WHERE IsDeleted = 0 AND RefreshToken = @RefreshToken;",
            new { command.RefreshToken },
            cancellationToken: cancellationToken));

        if (user is null || !user.IsActive || user.RefreshTokenExpiryTime <= DateTime.UtcNow)
            throw new UnauthorizedException("Refresh token is invalid or expired.");

        return await IssueTokensAndBuildSessionAsync(lease.Connection, user, cancellationToken);
    }

    public async Task<bool> HandleAsync(LogoutCommand command, CancellationToken cancellationToken = default)
    {
        await using var lease = await connectionFactory.OpenConnectionAsync(cancellationToken);
        var affected = await lease.Connection.ExecuteAsync(new CommandDefinition("""
            UPDATE AppUsers
            SET RefreshToken = NULL,
                RefreshTokenExpiryTime = NULL,
                UpdatedAt = @Now
            WHERE Id = @UserId AND IsDeleted = 0;
            """,
            new { command.UserId, Now = DateTime.UtcNow },
            cancellationToken: cancellationToken));

        if (affected > 0)
        {
            await auditService.WriteEventAsync(
                lease.Connection,
                null,
                "LOGOUT",
                "Auth",
                command.UserId,
                auditService.CurrentActor,
                null,
                cancellationToken);
        }

        return affected > 0;
    }

    public async Task<CurrentUserSessionDto> HandleAsync(GetCurrentUserQuery query, CancellationToken cancellationToken = default)
    {
        await using var lease = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var user = await lease.Connection.QueryFirstOrDefaultAsync<AppUser>(new CommandDefinition(
            "SELECT * FROM AppUsers WHERE Id = @UserId AND IsDeleted = 0;",
            new { query.UserId },
            cancellationToken: cancellationToken))
            ?? throw new NotFoundException("User session not found.");

        return await BuildUserSessionAsync(lease.Connection, user, cancellationToken);
    }

    private async Task<AuthResponse> IssueTokensAndBuildSessionAsync(IDbConnection conn, AppUser user, CancellationToken ct)
    {
        var session = await BuildUserSessionAsync(conn, user, ct);
        var accessToken = tokenService.GenerateAccessToken(user, session.Roles, session.Permissions);
        var refreshToken = tokenService.GenerateRefreshToken();
        var expiry = tokenService.GetRefreshTokenExpirationUtc();
        var now = DateTime.UtcNow;

        await conn.ExecuteAsync(new CommandDefinition("""
            UPDATE AppUsers
            SET RefreshToken = @RefreshToken,
                RefreshTokenExpiryTime = @Expiry,
                LastLoginAt = @Now,
                UpdatedAt = @Now,
                UpdatedBy = @Username
            WHERE Id = @Id;
            """,
            new { RefreshToken = refreshToken, Expiry = expiry, Now = now, user.Username, user.Id },
            cancellationToken: ct));

        return new AuthResponse(
            accessToken,
            refreshToken,
            tokenService.GetAccessTokenExpirationUtc(),
            session);
    }

    private async Task<CurrentUserSessionDto> BuildUserSessionAsync(IDbConnection conn, AppUser user, CancellationToken ct)
    {
        var roles = (await conn.QueryAsync<AppRole>(new CommandDefinition("""
            SELECT r.*
            FROM AppRoles r
            INNER JOIN AppUserRoles ur ON ur.RoleId = r.Id
            WHERE ur.UserId = @UserId AND r.IsDeleted = 0;
            """,
            new { UserId = user.Id },
            cancellationToken: ct))).ToList();

        var isSuperAdmin = roles.Any(r => r.Code.Equals("SUPER_ADMIN", StringComparison.OrdinalIgnoreCase));
        var roleIds = roles.Select(r => r.Id).ToArray();

        List<string> permissions = [];
        HashSet<Guid> allowedMenuIds = [];

        if (roleIds.Length > 0)
        {
            var permRows = await conn.QueryAsync<(string Code, string? RequiredModule)>(new CommandDefinition("""
                SELECT DISTINCT p.Code, p.RequiredModule
                FROM AppPermissions p
                INNER JOIN AppRolePermissions rp ON rp.PermissionId = p.Id
                WHERE rp.RoleId IN @RoleIds;
                """,
                new { RoleIds = roleIds },
                cancellationToken: ct));

            permissions = permRows
                .Where(p => clientContext.IsModuleEnabled(p.RequiredModule))
                .Select(p => p.Code)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(c => c)
                .ToList();

            allowedMenuIds = (await conn.QueryAsync<Guid>(new CommandDefinition(
                "SELECT DISTINCT MenuId FROM AppRoleMenus WHERE RoleId IN @RoleIds;",
                new { RoleIds = roleIds },
                cancellationToken: ct))).ToHashSet();
        }

        var allMenus = (await conn.QueryAsync<AppMenu>(new CommandDefinition("""
            SELECT * FROM AppMenus
            WHERE IsDeleted = 0 AND IsVisible = 1
            ORDER BY SortOrder ASC, Title ASC;
            """,
            cancellationToken: ct))).ToList();

        var permissionSet = permissions.ToHashSet(StringComparer.OrdinalIgnoreCase);

        var filteredMenus = allMenus
            .Where(m => clientContext.IsModuleEnabled(m.RequiredModule))
            .Where(m =>
                isSuperAdmin ||
                allowedMenuIds.Contains(m.Id) ||
                (!string.IsNullOrWhiteSpace(m.PermissionCode) && permissionSet.Contains(m.PermissionCode)))
            .ToList();

        return new CurrentUserSessionDto(
            user.Id,
            user.Username,
            user.Email,
            user.FullName,
            user.JobTitle,
            user.AvatarUrl,
            roles.Select(r => r.Name).ToList(),
            permissions,
            BuildNavigationTree(filteredMenus, null));
    }

    private static List<NavigationMenuItemDto> BuildNavigationTree(List<AppMenu> flatMenus, Guid? parentId) =>
        flatMenus
            .Where(m => m.ParentId == parentId)
            .OrderBy(m => m.SortOrder)
            .ThenBy(m => m.Title)
            .Select(m => new NavigationMenuItemDto(
                m.Id, m.ParentId, m.Code, m.Title, m.SectionTitle, m.Icon,
                m.RoutePath, m.PermissionCode, m.RequiredModule, m.BadgeText, m.BadgeColor, m.SortOrder,
                BuildNavigationTree(flatMenus, m.Id)))
            .ToList();
}
