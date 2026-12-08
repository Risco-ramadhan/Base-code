using Dapper;
using EnterpriseBase.Application.Common.CQRS;
using EnterpriseBase.Application.Common.Interfaces;
using EnterpriseBase.Application.Features.Menus;
using EnterpriseBase.Domain.Entities;
using EnterpriseBase.Domain.Exceptions;
using EnterpriseBase.Infrastructure.Persistence.Dapper;

namespace EnterpriseBase.Infrastructure.Handlers;

public sealed class MenuHandlers(
    ISqlConnectionFactory connectionFactory,
    IDapperUnitOfWork unitOfWork,
    IDapperAuditService auditService,
    IClientContext clientContext) :
    IQueryHandler<GetAllMenusQuery, IReadOnlyList<MenuManageDto>>,
    ICommandHandler<CreateMenuCommand, MenuManageDto>,
    ICommandHandler<UpdateMenuCommand, MenuManageDto>,
    ICommandHandler<DeleteMenuCommand, bool>
{
    public async Task<IReadOnlyList<MenuManageDto>> HandleAsync(GetAllMenusQuery query, CancellationToken cancellationToken = default)
    {
        await using var lease = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var allMenus = (await lease.Connection.QueryAsync<AppMenu>(new CommandDefinition(
            "SELECT * FROM AppMenus WHERE IsDeleted = 0 ORDER BY SortOrder ASC, Title ASC;",
            cancellationToken: cancellationToken))).ToList();

        var stepCounts = (await lease.Connection.QueryAsync<(Guid MenuId, int Cnt)>(new CommandDefinition(
            "SELECT MenuId, COUNT(1) AS Cnt FROM MenuApprovalSteps GROUP BY MenuId;",
            cancellationToken: cancellationToken)))
            .ToDictionary(x => x.MenuId, x => x.Cnt);

        return BuildTree(allMenus, stepCounts, null);
    }

    public async Task<MenuManageDto> HandleAsync(CreateMenuCommand command, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(command.Code) || string.IsNullOrWhiteSpace(command.Title))
            throw new ValidationException("Menu Code and Title are required.");

        var normalizedCode = command.Code.Trim().ToUpperInvariant().Replace(' ', '_');

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: cancellationToken);

        var dup = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM AppMenus WHERE UPPER(Code) = @Code;",
            new { Code = normalizedCode }, scope.Transaction, cancellationToken: cancellationToken));
        if (dup > 0)
            throw new ConflictException($"Menu code '{normalizedCode}' already exists.");

        var menu = new AppMenu
        {
            Id = Guid.NewGuid(),
            ParentId = command.ParentId,
            Code = normalizedCode,
            Title = command.Title.Trim(),
            SectionTitle = command.SectionTitle?.Trim(),
            Icon = string.IsNullOrWhiteSpace(command.Icon) ? "mdi-circle-small" : command.Icon.Trim(),
            RoutePath = command.RoutePath?.Trim(),
            PermissionCode = command.PermissionCode?.Trim(),
            RequiredModule = command.RequiredModule?.Trim(),
            BadgeText = command.BadgeText?.Trim(),
            BadgeColor = command.BadgeColor?.Trim(),
            SortOrder = command.SortOrder,
            IsVisible = command.IsVisible,
            IsSystemMenu = false,
            CreatedAt = DateTime.UtcNow,
            CreatedBy = auditService.CurrentActor
        };

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO AppMenus
                (Id, ParentId, Code, Title, SectionTitle, Icon, RoutePath, PermissionCode, RequiredModule,
                 BadgeText, BadgeColor, SortOrder, IsVisible, IsSystemMenu, RequiresApproval, CreatedAt, CreatedBy, IsDeleted)
            VALUES
                (@Id, @ParentId, @Code, @Title, @SectionTitle, @Icon, @RoutePath, @PermissionCode, @RequiredModule,
                 @BadgeText, @BadgeColor, @SortOrder, @IsVisible, 0, 0, @CreatedAt, @CreatedBy, 0);
            """, menu, scope.Transaction, cancellationToken: cancellationToken));

        var superAdminId = await scope.Connection.QueryFirstOrDefaultAsync<Guid?>(new CommandDefinition(
            "SELECT Id FROM AppRoles WHERE IsDeleted = 0 AND Code = 'SUPER_ADMIN';",
            transaction: scope.Transaction, cancellationToken: cancellationToken));

        if (superAdminId.HasValue)
        {
            await scope.Connection.ExecuteAsync(new CommandDefinition(
                "INSERT INTO AppRoleMenus (RoleId, MenuId) VALUES (@RoleId, @MenuId);",
                new { RoleId = superAdminId.Value, MenuId = menu.Id },
                scope.Transaction, cancellationToken: cancellationToken));
        }

        await auditService.WriteCreateAsync(scope.Connection, scope.Transaction, nameof(AppMenu), menu.Id, menu, cancellationToken);
        await scope.CommitAsync(cancellationToken);
        return MapSingle(menu, 0);
    }

    public async Task<MenuManageDto> HandleAsync(UpdateMenuCommand command, CancellationToken cancellationToken = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: cancellationToken);

        var oldMenu = await scope.Connection.QueryFirstOrDefaultAsync<AppMenu>(new CommandDefinition(
            "SELECT * FROM AppMenus WHERE Id = @Id AND IsDeleted = 0;",
            new { command.Id }, scope.Transaction, cancellationToken: cancellationToken))
            ?? throw new NotFoundException("Menu not found.");

        if (command.ParentId == oldMenu.Id)
            throw new ValidationException("A menu cannot be its own parent.");

        var updatedMenu = new AppMenu
        {
            Id = oldMenu.Id,
            ParentId = command.ParentId,
            Code = oldMenu.Code,
            Title = command.Title.Trim(),
            SectionTitle = command.SectionTitle?.Trim(),
            Icon = string.IsNullOrWhiteSpace(command.Icon) ? oldMenu.Icon : command.Icon.Trim(),
            RoutePath = command.RoutePath?.Trim(),
            PermissionCode = command.PermissionCode?.Trim(),
            RequiredModule = command.RequiredModule?.Trim(),
            BadgeText = command.BadgeText?.Trim(),
            BadgeColor = command.BadgeColor?.Trim(),
            SortOrder = command.SortOrder,
            IsVisible = command.IsVisible,
            IsSystemMenu = oldMenu.IsSystemMenu,
            RequiresApproval = oldMenu.RequiresApproval,
            CreatedAt = oldMenu.CreatedAt,
            CreatedBy = oldMenu.CreatedBy,
            UpdatedAt = DateTime.UtcNow,
            UpdatedBy = auditService.CurrentActor
        };

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            UPDATE AppMenus
            SET ParentId = @ParentId, Title = @Title, SectionTitle = @SectionTitle, Icon = @Icon,
                RoutePath = @RoutePath, PermissionCode = @PermissionCode, RequiredModule = @RequiredModule,
                BadgeText = @BadgeText, BadgeColor = @BadgeColor, SortOrder = @SortOrder, IsVisible = @IsVisible,
                UpdatedAt = @UpdatedAt, UpdatedBy = @UpdatedBy
            WHERE Id = @Id;
            """, updatedMenu, scope.Transaction, cancellationToken: cancellationToken));

        var stepCount = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM MenuApprovalSteps WHERE MenuId = @Id;",
            new { updatedMenu.Id }, scope.Transaction, cancellationToken: cancellationToken));

        await auditService.WriteUpdateAsync(scope.Connection, scope.Transaction, nameof(AppMenu), oldMenu.Id, oldMenu, updatedMenu, cancellationToken);
        await scope.CommitAsync(cancellationToken);
        return MapSingle(updatedMenu, stepCount);
    }

    public async Task<bool> HandleAsync(DeleteMenuCommand command, CancellationToken cancellationToken = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: cancellationToken);

        var menu = await scope.Connection.QueryFirstOrDefaultAsync<AppMenu>(new CommandDefinition(
            "SELECT * FROM AppMenus WHERE Id = @Id AND IsDeleted = 0;",
            new { command.Id }, scope.Transaction, cancellationToken: cancellationToken))
            ?? throw new NotFoundException("Menu not found.");

        if (menu.IsSystemMenu)
            throw new ForbiddenException("System core menus cannot be deleted; hide them via visibility toggle instead.");

        var childCount = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM AppMenus WHERE ParentId = @Id AND IsDeleted = 0;",
            new { menu.Id }, scope.Transaction, cancellationToken: cancellationToken));

        if (childCount > 0)
            throw new ConflictException("Remove or move child menus before deleting this menu.");

        await scope.Connection.ExecuteAsync(new CommandDefinition(
            "UPDATE AppMenus SET IsDeleted = 1, DeletedAt = @Now, DeletedBy = @Actor WHERE Id = @Id;",
            new { Now = DateTime.UtcNow, Actor = auditService.CurrentActor, menu.Id },
            scope.Transaction, cancellationToken: cancellationToken));

        await auditService.WriteSoftDeleteAsync(scope.Connection, scope.Transaction, nameof(AppMenu), menu.Id, menu, cancellationToken);
        await scope.CommitAsync(cancellationToken);
        return true;
    }

    private List<MenuManageDto> BuildTree(List<AppMenu> allMenus, Dictionary<Guid, int> stepCounts, Guid? parentId) =>
        allMenus
            .Where(m => m.ParentId == parentId)
            .OrderBy(m => m.SortOrder)
            .ThenBy(m => m.Title)
            .Select(m => new MenuManageDto(
                m.Id, m.ParentId, m.Code, m.Title, m.SectionTitle, m.Icon, m.RoutePath,
                m.PermissionCode, m.RequiredModule, m.BadgeText, m.BadgeColor, m.SortOrder,
                m.IsVisible, m.IsSystemMenu,
                clientContext.IsModuleEnabled(m.RequiredModule),
                m.RequiresApproval,
                stepCounts.GetValueOrDefault(m.Id),
                BuildTree(allMenus, stepCounts, m.Id)))
            .ToList();

    private MenuManageDto MapSingle(AppMenu m, int stepCount) => new(
        m.Id, m.ParentId, m.Code, m.Title, m.SectionTitle, m.Icon, m.RoutePath,
        m.PermissionCode, m.RequiredModule, m.BadgeText, m.BadgeColor, m.SortOrder,
        m.IsVisible, m.IsSystemMenu,
        clientContext.IsModuleEnabled(m.RequiredModule),
        m.RequiresApproval,
        stepCount,
        []);
}
