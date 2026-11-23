using EnterpriseBase.Application.Common.CQRS;
using EnterpriseBase.Application.Common.Interfaces;
using EnterpriseBase.Application.Features.Menus;
using EnterpriseBase.Domain.Entities;
using EnterpriseBase.Domain.Exceptions;
using EnterpriseBase.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EnterpriseBase.Infrastructure.Handlers;

public sealed class MenuHandlers(
    AppDbContext dbContext,
    IClientContext clientContext) :
    IQueryHandler<GetAllMenusQuery, IReadOnlyList<MenuManageDto>>,
    ICommandHandler<CreateMenuCommand, MenuManageDto>,
    ICommandHandler<UpdateMenuCommand, MenuManageDto>,
    ICommandHandler<DeleteMenuCommand, bool>
{
    public async Task<IReadOnlyList<MenuManageDto>> HandleAsync(GetAllMenusQuery query, CancellationToken cancellationToken = default)
    {
        var allMenus = await dbContext.Menus
            .AsNoTracking()
            .Include(m => m.ApprovalSteps)
            .OrderBy(m => m.SortOrder)
            .ThenBy(m => m.Title)
            .ToListAsync(cancellationToken);

        return BuildTree(allMenus, null);
    }

    public async Task<MenuManageDto> HandleAsync(CreateMenuCommand command, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(command.Code) || string.IsNullOrWhiteSpace(command.Title))
            throw new ValidationException("Menu Code and Title are required.");

        var normalizedCode = command.Code.Trim().ToUpperInvariant().Replace(' ', '_');
        if (await dbContext.Menus.IgnoreQueryFilters().AnyAsync(m => m.Code.ToUpper() == normalizedCode, cancellationToken))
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
            IsSystemMenu = false
        };

        dbContext.Menus.Add(menu);

        // Automatically grant visibility to SuperAdmin
        var superAdmin = await dbContext.Roles.FirstOrDefaultAsync(r => r.Code == "SUPER_ADMIN", cancellationToken);
        if (superAdmin is not null)
        {
            dbContext.RoleMenus.Add(new RoleMenu { RoleId = superAdmin.Id, MenuId = menu.Id });
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return MapSingle(menu);
    }

    public async Task<MenuManageDto> HandleAsync(UpdateMenuCommand command, CancellationToken cancellationToken = default)
    {
        var menu = await dbContext.Menus.FirstOrDefaultAsync(m => m.Id == command.Id, cancellationToken)
            ?? throw new NotFoundException("Menu not found.");

        if (command.ParentId == menu.Id)
            throw new ValidationException("A menu cannot be its own parent.");

        menu.ParentId = command.ParentId;
        menu.Title = command.Title.Trim();
        menu.SectionTitle = command.SectionTitle?.Trim();
        menu.Icon = string.IsNullOrWhiteSpace(command.Icon) ? menu.Icon : command.Icon.Trim();
        menu.RoutePath = command.RoutePath?.Trim();
        menu.PermissionCode = command.PermissionCode?.Trim();
        menu.RequiredModule = command.RequiredModule?.Trim();
        menu.BadgeText = command.BadgeText?.Trim();
        menu.BadgeColor = command.BadgeColor?.Trim();
        menu.SortOrder = command.SortOrder;
        menu.IsVisible = command.IsVisible;

        await dbContext.SaveChangesAsync(cancellationToken);
        return MapSingle(menu);
    }

    public async Task<bool> HandleAsync(DeleteMenuCommand command, CancellationToken cancellationToken = default)
    {
        var menu = await dbContext.Menus
            .Include(m => m.Children)
            .FirstOrDefaultAsync(m => m.Id == command.Id, cancellationToken)
            ?? throw new NotFoundException("Menu not found.");

        if (menu.IsSystemMenu)
            throw new ForbiddenException("System core menus cannot be deleted; hide them via visibility toggle instead.");

        if (menu.Children.Any(c => !c.IsDeleted))
            throw new ConflictException("Remove or move child menus before deleting this menu.");

        dbContext.Menus.Remove(menu);
        await dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }

    private List<MenuManageDto> BuildTree(List<AppMenu> allMenus, Guid? parentId) =>
        allMenus
            .Where(m => m.ParentId == parentId)
            .OrderBy(m => m.SortOrder)
            .ThenBy(m => m.Title)
            .Select(m => new MenuManageDto(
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
                m.IsVisible,
                m.IsSystemMenu,
                clientContext.IsModuleEnabled(m.RequiredModule),
                m.RequiresApproval,
                m.ApprovalSteps.Count,
                BuildTree(allMenus, m.Id)))
            .ToList();

    private MenuManageDto MapSingle(AppMenu m) => new(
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
        m.IsVisible,
        m.IsSystemMenu,
        clientContext.IsModuleEnabled(m.RequiredModule),
        m.RequiresApproval,
        m.ApprovalSteps.Count,
        []);
}
