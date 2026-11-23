using EnterpriseBase.Application.Common.CQRS;
using EnterpriseBase.Application.Common.Interfaces;
using EnterpriseBase.Application.Common.Models;
using EnterpriseBase.Application.Features.Users;
using EnterpriseBase.Domain.Entities;
using EnterpriseBase.Domain.Exceptions;
using EnterpriseBase.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EnterpriseBase.Infrastructure.Handlers;

public sealed class UserHandlers(
    AppDbContext dbContext,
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

        var usersQuery = dbContext.Users
            .AsNoTracking()
            .Include(u => u.UserRoles)
                .ThenInclude(ur => ur.Role)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLowerInvariant();
            usersQuery = usersQuery.Where(u =>
                u.Username.ToLower().Contains(term) ||
                u.Email.ToLower().Contains(term) ||
                u.FullName.ToLower().Contains(term) ||
                (u.JobTitle != null && u.JobTitle.ToLower().Contains(term)));
        }

        if (query.RoleId.HasValue)
        {
            usersQuery = usersQuery.Where(u => u.UserRoles.Any(ur => ur.RoleId == query.RoleId.Value));
        }

        if (query.IsActive.HasValue)
        {
            usersQuery = usersQuery.Where(u => u.IsActive == query.IsActive.Value);
        }

        var totalCount = await usersQuery.CountAsync(cancellationToken);
        var items = await usersQuery
            .OrderByDescending(u => u.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return new PagedResponse<UserListItemDto>
        {
            Items = items.Select(MapToDto).ToList(),
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount
        };
    }

    public async Task<UserListItemDto> HandleAsync(GetUserByIdQuery query, CancellationToken cancellationToken = default)
    {
        var user = await dbContext.Users
            .AsNoTracking()
            .Include(u => u.UserRoles)
                .ThenInclude(ur => ur.Role)
            .FirstOrDefaultAsync(u => u.Id == query.Id, cancellationToken)
            ?? throw new NotFoundException("User not found.");

        return MapToDto(user);
    }

    public async Task<UserListItemDto> HandleAsync(CreateUserCommand command, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(command.Username) || string.IsNullOrWhiteSpace(command.Email) || string.IsNullOrWhiteSpace(command.FullName))
            throw new ValidationException("Username, Email, and FullName are required.");

        if (string.IsNullOrWhiteSpace(command.Password) || command.Password.Length < 6)
            throw new ValidationException("Password must be at least 6 characters.");

        var normalizedUsername = command.Username.Trim().ToLowerInvariant();
        var normalizedEmail = command.Email.Trim().ToLowerInvariant();

        if (await dbContext.Users.IgnoreQueryFilters().AnyAsync(u => u.Username.ToLower() == normalizedUsername, cancellationToken))
            throw new ConflictException($"Username '{command.Username}' is already taken.");

        if (await dbContext.Users.IgnoreQueryFilters().AnyAsync(u => u.Email.ToLower() == normalizedEmail, cancellationToken))
            throw new ConflictException($"Email '{command.Email}' is already registered.");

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
            IsSystemUser = false
        };

        var roleIds = command.RoleIds.Distinct().ToList();
        if (roleIds.Count == 0)
        {
            var defaultRole = await dbContext.Roles.FirstOrDefaultAsync(r => r.IsDefault, cancellationToken);
            if (defaultRole is not null) roleIds.Add(defaultRole.Id);
        }

        foreach (var roleId in roleIds)
        {
            user.UserRoles.Add(new UserRole { UserId = user.Id, RoleId = roleId });
        }

        dbContext.Users.Add(user);
        await dbContext.SaveChangesAsync(cancellationToken);

        return await HandleAsync(new GetUserByIdQuery(user.Id), cancellationToken);
    }

    public async Task<UserListItemDto> HandleAsync(UpdateUserCommand command, CancellationToken cancellationToken = default)
    {
        var user = await dbContext.Users
            .Include(u => u.UserRoles)
            .FirstOrDefaultAsync(u => u.Id == command.Id, cancellationToken)
            ?? throw new NotFoundException("User not found.");

        var normalizedEmail = command.Email.Trim().ToLowerInvariant();
        if (await dbContext.Users.IgnoreQueryFilters().AnyAsync(u => u.Id != user.Id && u.Email.ToLower() == normalizedEmail, cancellationToken))
            throw new ConflictException($"Email '{command.Email}' is already used by another account.");

        user.Email = command.Email.Trim();
        user.FullName = command.FullName.Trim();
        user.JobTitle = command.JobTitle?.Trim();
        user.PhoneNumber = command.PhoneNumber?.Trim();

        if (!user.IsSystemUser)
        {
            user.IsActive = command.IsActive;
        }

        if (!string.IsNullOrWhiteSpace(command.NewPassword))
        {
            if (command.NewPassword.Length < 6)
                throw new ValidationException("New password must be at least 6 characters.");
            user.PasswordHash = passwordHasher.HashPassword(command.NewPassword);
        }

        // Sync roles
        var desiredRoleIds = command.RoleIds.Distinct().ToHashSet();
        if (desiredRoleIds.Count > 0)
        {
            var toRemove = user.UserRoles.Where(ur => !desiredRoleIds.Contains(ur.RoleId)).ToList();
            foreach (var r in toRemove) user.UserRoles.Remove(r);

            var existingIds = user.UserRoles.Select(ur => ur.RoleId).ToHashSet();
            foreach (var roleId in desiredRoleIds.Where(id => !existingIds.Contains(id)))
            {
                user.UserRoles.Add(new UserRole { UserId = user.Id, RoleId = roleId });
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return await HandleAsync(new GetUserByIdQuery(user.Id), cancellationToken);
    }

    public async Task<UserListItemDto> HandleAsync(ToggleUserStatusCommand command, CancellationToken cancellationToken = default)
    {
        var user = await dbContext.Users.FirstOrDefaultAsync(u => u.Id == command.Id, cancellationToken)
            ?? throw new NotFoundException("User not found.");

        if (user.IsSystemUser && !command.IsActive)
            throw new ForbiddenException("System SuperAdmin account cannot be deactivated.");

        user.IsActive = command.IsActive;
        await dbContext.SaveChangesAsync(cancellationToken);

        return await HandleAsync(new GetUserByIdQuery(user.Id), cancellationToken);
    }

    public async Task<bool> HandleAsync(DeleteUserCommand command, CancellationToken cancellationToken = default)
    {
        var user = await dbContext.Users.FirstOrDefaultAsync(u => u.Id == command.Id, cancellationToken)
            ?? throw new NotFoundException("User not found.");

        if (user.IsSystemUser)
            throw new ForbiddenException("System SuperAdmin account cannot be deleted.");

        dbContext.Users.Remove(user); // Interceptor converts to Soft Delete + AuditLog
        await dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }

    private static UserListItemDto MapToDto(AppUser user) => new(
        user.Id,
        user.Username,
        user.Email,
        user.FullName,
        user.JobTitle,
        user.PhoneNumber,
        user.AvatarUrl,
        user.IsActive,
        user.IsSystemUser,
        user.LastLoginAt,
        user.CreatedAt,
        user.UserRoles
            .Where(ur => ur.Role is not null && !ur.Role.IsDeleted)
            .Select(ur => new UserRoleBadgeDto(ur.Role.Id, ur.Role.Code, ur.Role.Name, ur.Role.AccentColor))
            .ToList());
}
