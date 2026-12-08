using System.Data;
using Dapper;
using EnterpriseBase.Application.Common.CQRS;
using EnterpriseBase.Application.Common.Interfaces;
using EnterpriseBase.Application.Common.Models;
using EnterpriseBase.Application.Features.Users;
using EnterpriseBase.Domain.Entities;
using EnterpriseBase.Domain.Exceptions;
using EnterpriseBase.Infrastructure.Persistence.Dapper;

namespace EnterpriseBase.Infrastructure.Handlers;

public sealed class UserHandlers(
    ISqlConnectionFactory connectionFactory,
    IDapperUnitOfWork unitOfWork,
    IDapperAuditService auditService,
    IPasswordHasher passwordHasher) :
    IQueryHandler<GetUsersQuery, PagedResponse<UserListItemDto>>,
    IQueryHandler<GetUserByIdQuery, UserListItemDto>,
    ICommandHandler<CreateUserCommand, UserListItemDto>,
    ICommandHandler<UpdateUserCommand, UserListItemDto>,
    ICommandHandler<ToggleUserStatusCommand, UserListItemDto>,
    ICommandHandler<DeleteUserCommand, bool>
{
    public async Task<PagedResponse<UserListItemDto>> HandleAsync(GetUsersQuery query, CancellationToken cancellationToken = default)
    {
        var page = query.Page < 1 ? 1 : query.Page;
        var pageSize = Math.Clamp(query.PageSize, 1, 100);
        var offset = (page - 1) * pageSize;

        await using var lease = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var where = "u.IsDeleted = 0";
        var param = new DynamicParameters();

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            where += " AND (LOWER(u.Username) LIKE @Term OR LOWER(u.Email) LIKE @Term OR LOWER(u.FullName) LIKE @Term OR LOWER(COALESCE(u.JobTitle, '')) LIKE @Term)";
            param.Add("Term", $"%{query.Search.Trim().ToLowerInvariant()}%");
        }

        if (query.RoleId.HasValue)
        {
            where += " AND EXISTS (SELECT 1 FROM AppUserRoles ur WHERE ur.UserId = u.Id AND ur.RoleId = @RoleId)";
            param.Add("RoleId", query.RoleId.Value);
        }

        if (query.IsActive.HasValue)
        {
            where += " AND u.IsActive = @IsActive";
            param.Add("IsActive", query.IsActive.Value);
        }

        param.Add("Offset", offset);
        param.Add("PageSize", pageSize);

        var totalCount = await lease.Connection.ExecuteScalarAsync<int>(new CommandDefinition(
            $"SELECT COUNT(1) FROM AppUsers u WHERE {where};", param, cancellationToken: cancellationToken));

        var users = (await lease.Connection.QueryAsync<AppUser>(new CommandDefinition(
            $"SELECT u.* FROM AppUsers u WHERE {where} {lease.Dialect.Paginate("ORDER BY u.CreatedAt DESC")};",
            param, cancellationToken: cancellationToken))).ToList();

        var rolesByUser = await LoadRolesByUserAsync(lease.Connection, null, users.Select(u => u.Id), cancellationToken);

        return new PagedResponse<UserListItemDto>
        {
            Items = users.Select(u => MapToDto(u, rolesByUser.GetValueOrDefault(u.Id) ?? [])).ToList(),
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount
        };
    }

    public async Task<UserListItemDto> HandleAsync(GetUserByIdQuery query, CancellationToken cancellationToken = default)
    {
        await using var lease = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return await LoadSingleDtoAsync(lease.Connection, null, query.Id, cancellationToken);
    }

    public async Task<UserListItemDto> HandleAsync(CreateUserCommand command, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(command.Username) || string.IsNullOrWhiteSpace(command.Email) || string.IsNullOrWhiteSpace(command.FullName))
            throw new ValidationException("Username, Email, and FullName are required.");

        if (string.IsNullOrWhiteSpace(command.Password) || command.Password.Length < 6)
            throw new ValidationException("Password must be at least 6 characters.");

        var normalizedUsername = command.Username.Trim().ToLowerInvariant();
        var normalizedEmail = command.Email.Trim().ToLowerInvariant();

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: cancellationToken);

        var usernameExists = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM AppUsers WHERE LOWER(Username) = @Username;",
            new { Username = normalizedUsername }, scope.Transaction, cancellationToken: cancellationToken));
        if (usernameExists > 0)
            throw new ConflictException($"Username '{command.Username}' is already taken.");

        var emailExists = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM AppUsers WHERE LOWER(Email) = @Email;",
            new { Email = normalizedEmail }, scope.Transaction, cancellationToken: cancellationToken));
        if (emailExists > 0)
            throw new ConflictException($"Email '{command.Email}' is already registered.");

        var now = DateTime.UtcNow;
        var actor = auditService.CurrentActor;
        var user = new AppUser
        {
            Id = Guid.NewGuid(),
            Username = command.Username.Trim(),
            Email = command.Email.Trim(),
            FullName = command.FullName.Trim(),
            JobTitle = command.JobTitle?.Trim(),
            PhoneNumber = command.PhoneNumber?.Trim(),
            PasswordHash = passwordHasher.HashPassword(command.Password),
            IsActive = command.IsActive,
            IsSystemUser = false,
            CreatedAt = now,
            CreatedBy = actor
        };

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO AppUsers
                (Id, Username, Email, PasswordHash, FullName, JobTitle, PhoneNumber,
                 IsActive, IsSystemUser, CreatedAt, CreatedBy, IsDeleted)
            VALUES
                (@Id, @Username, @Email, @PasswordHash, @FullName, @JobTitle, @PhoneNumber,
                 @IsActive, 0, @CreatedAt, @CreatedBy, 0);
            """, user, scope.Transaction, cancellationToken: cancellationToken));

        var roleIds = command.RoleIds.Distinct().ToList();
        if (roleIds.Count == 0)
        {
            var defaultRoleId = await scope.Connection.QueryFirstOrDefaultAsync<Guid?>(new CommandDefinition(
                "SELECT Id FROM AppRoles WHERE IsDeleted = 0 AND IsDefault = 1;",
                transaction: scope.Transaction, cancellationToken: cancellationToken));
            if (defaultRoleId.HasValue)
                roleIds.Add(defaultRoleId.Value);
        }

        foreach (var roleId in roleIds)
        {
            await scope.Connection.ExecuteAsync(new CommandDefinition(
                "INSERT INTO AppUserRoles (UserId, RoleId) VALUES (@UserId, @RoleId);",
                new { UserId = user.Id, RoleId = roleId }, scope.Transaction, cancellationToken: cancellationToken));
        }

        await auditService.WriteCreateAsync(scope.Connection, scope.Transaction, nameof(AppUser), user.Id, user, cancellationToken);
        var dto = await LoadSingleDtoAsync(scope.Connection, scope.Transaction, user.Id, cancellationToken);
        await scope.CommitAsync(cancellationToken);
        return dto;
    }

    public async Task<UserListItemDto> HandleAsync(UpdateUserCommand command, CancellationToken cancellationToken = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: cancellationToken);

        var oldUser = await scope.Connection.QueryFirstOrDefaultAsync<AppUser>(new CommandDefinition(
            "SELECT * FROM AppUsers WHERE Id = @Id AND IsDeleted = 0;",
            new { command.Id }, scope.Transaction, cancellationToken: cancellationToken))
            ?? throw new NotFoundException("User not found.");

        var normalizedEmail = command.Email.Trim().ToLowerInvariant();
        var emailConflict = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM AppUsers WHERE Id <> @Id AND LOWER(Email) = @Email;",
            new { command.Id, Email = normalizedEmail }, scope.Transaction, cancellationToken: cancellationToken));
        if (emailConflict > 0)
            throw new ConflictException($"Email '{command.Email}' is already used by another account.");

        var newPasswordHash = oldUser.PasswordHash;
        if (!string.IsNullOrWhiteSpace(command.NewPassword))
        {
            if (command.NewPassword.Length < 6)
                throw new ValidationException("New password must be at least 6 characters.");
            newPasswordHash = passwordHasher.HashPassword(command.NewPassword);
        }

        var now = DateTime.UtcNow;
        var actor = auditService.CurrentActor;
        var updatedUser = new AppUser
        {
            Id = oldUser.Id,
            Username = oldUser.Username,
            Email = command.Email.Trim(),
            FullName = command.FullName.Trim(),
            JobTitle = command.JobTitle?.Trim(),
            PhoneNumber = command.PhoneNumber?.Trim(),
            AvatarUrl = oldUser.AvatarUrl,
            IsActive = oldUser.IsSystemUser ? oldUser.IsActive : command.IsActive,
            IsSystemUser = oldUser.IsSystemUser,
            PasswordHash = newPasswordHash,
            LastLoginAt = oldUser.LastLoginAt,
            CreatedAt = oldUser.CreatedAt,
            CreatedBy = oldUser.CreatedBy,
            UpdatedAt = now,
            UpdatedBy = actor
        };

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            UPDATE AppUsers
            SET Email = @Email, FullName = @FullName, JobTitle = @JobTitle, PhoneNumber = @PhoneNumber,
                IsActive = @IsActive, PasswordHash = @PasswordHash, UpdatedAt = @UpdatedAt, UpdatedBy = @UpdatedBy
            WHERE Id = @Id;
            """, updatedUser, scope.Transaction, cancellationToken: cancellationToken));

        var desiredRoleIds = command.RoleIds.Distinct().ToHashSet();
        if (desiredRoleIds.Count > 0)
        {
            await scope.Connection.ExecuteAsync(new CommandDefinition(
                "DELETE FROM AppUserRoles WHERE UserId = @UserId;",
                new { UserId = oldUser.Id }, scope.Transaction, cancellationToken: cancellationToken));

            foreach (var roleId in desiredRoleIds)
            {
                await scope.Connection.ExecuteAsync(new CommandDefinition(
                    "INSERT INTO AppUserRoles (UserId, RoleId) VALUES (@UserId, @RoleId);",
                    new { UserId = oldUser.Id, RoleId = roleId }, scope.Transaction, cancellationToken: cancellationToken));
            }
        }

        await auditService.WriteUpdateAsync(scope.Connection, scope.Transaction, nameof(AppUser), oldUser.Id, oldUser, updatedUser, cancellationToken);
        var dto = await LoadSingleDtoAsync(scope.Connection, scope.Transaction, oldUser.Id, cancellationToken);
        await scope.CommitAsync(cancellationToken);
        return dto;
    }

    public async Task<UserListItemDto> HandleAsync(ToggleUserStatusCommand command, CancellationToken cancellationToken = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: cancellationToken);

        var oldUser = await scope.Connection.QueryFirstOrDefaultAsync<AppUser>(new CommandDefinition(
            "SELECT * FROM AppUsers WHERE Id = @Id AND IsDeleted = 0;",
            new { command.Id }, scope.Transaction, cancellationToken: cancellationToken))
            ?? throw new NotFoundException("User not found.");

        if (oldUser.IsSystemUser && !command.IsActive)
            throw new ForbiddenException("System SuperAdmin account cannot be deactivated.");

        var now = DateTime.UtcNow;
        var actor = auditService.CurrentActor;
        await scope.Connection.ExecuteAsync(new CommandDefinition(
            "UPDATE AppUsers SET IsActive = @IsActive, UpdatedAt = @Now, UpdatedBy = @Actor WHERE Id = @Id;",
            new { command.IsActive, Now = now, Actor = actor, command.Id }, scope.Transaction, cancellationToken: cancellationToken));

        var newUser = await scope.Connection.QueryFirstAsync<AppUser>(new CommandDefinition(
            "SELECT * FROM AppUsers WHERE Id = @Id;", new { command.Id }, scope.Transaction, cancellationToken: cancellationToken));

        await auditService.WriteUpdateAsync(scope.Connection, scope.Transaction, nameof(AppUser), oldUser.Id, oldUser, newUser, cancellationToken);
        var dto = await LoadSingleDtoAsync(scope.Connection, scope.Transaction, oldUser.Id, cancellationToken);
        await scope.CommitAsync(cancellationToken);
        return dto;
    }

    public async Task<bool> HandleAsync(DeleteUserCommand command, CancellationToken cancellationToken = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: cancellationToken);

        var user = await scope.Connection.QueryFirstOrDefaultAsync<AppUser>(new CommandDefinition(
            "SELECT * FROM AppUsers WHERE Id = @Id AND IsDeleted = 0;",
            new { command.Id }, scope.Transaction, cancellationToken: cancellationToken))
            ?? throw new NotFoundException("User not found.");

        if (user.IsSystemUser)
            throw new ForbiddenException("System SuperAdmin account cannot be deleted.");

        var now = DateTime.UtcNow;
        var actor = auditService.CurrentActor;
        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            UPDATE AppUsers
            SET IsDeleted = 1, DeletedAt = @Now, DeletedBy = @Actor
            WHERE Id = @Id;
            """,
            new { Now = now, Actor = actor, command.Id }, scope.Transaction, cancellationToken: cancellationToken));

        await auditService.WriteSoftDeleteAsync(scope.Connection, scope.Transaction, nameof(AppUser), user.Id, user, cancellationToken);
        await scope.CommitAsync(cancellationToken);
        return true;
    }

    private static async Task<UserListItemDto> LoadSingleDtoAsync(IDbConnection conn, IDbTransaction? tx, Guid id, CancellationToken ct)
    {
        var user = await conn.QueryFirstOrDefaultAsync<AppUser>(new CommandDefinition(
            "SELECT * FROM AppUsers WHERE Id = @Id AND IsDeleted = 0;",
            new { Id = id }, tx, cancellationToken: ct))
            ?? throw new NotFoundException("User not found.");

        var rolesByUser = await LoadRolesByUserAsync(conn, tx, [id], ct);
        return MapToDto(user, rolesByUser.GetValueOrDefault(id) ?? []);
    }

    private static async Task<Dictionary<Guid, List<UserRoleBadgeDto>>> LoadRolesByUserAsync(
        IDbConnection conn, IDbTransaction? tx, IEnumerable<Guid> userIds, CancellationToken ct)
    {
        var ids = userIds.Distinct().ToArray();
        if (ids.Length == 0)
            return new Dictionary<Guid, List<UserRoleBadgeDto>>();

        var rows = await conn.QueryAsync<(Guid UserId, Guid RoleId, string Code, string Name, string AccentColor)>(
            new CommandDefinition("""
                SELECT ur.UserId, r.Id AS RoleId, r.Code, r.Name, r.AccentColor
                FROM AppUserRoles ur
                INNER JOIN AppRoles r ON r.Id = ur.RoleId
                WHERE ur.UserId IN @Ids AND r.IsDeleted = 0
                ORDER BY r.IsSystemRole DESC, r.Name ASC;
                """,
                new { Ids = ids }, tx, cancellationToken: ct));

        return rows
            .GroupBy(x => x.UserId)
            .ToDictionary(g => g.Key, g => g.Select(x => new UserRoleBadgeDto(x.RoleId, x.Code, x.Name, x.AccentColor)).ToList());
    }

    private static UserListItemDto MapToDto(AppUser user, List<UserRoleBadgeDto> roles) => new(
        user.Id, user.Username, user.Email, user.FullName, user.JobTitle,
        user.PhoneNumber, user.AvatarUrl, user.IsActive, user.IsSystemUser,
        user.LastLoginAt, user.CreatedAt, roles);
}
