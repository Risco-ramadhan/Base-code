using EnterpriseBase.Application.Common.CQRS;

namespace EnterpriseBase.Application.Features.Menus;

public sealed record GetAllMenusQuery : IQuery<IReadOnlyList<MenuManageDto>>;

public sealed record CreateMenuCommand(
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
    bool IsVisible) : ICommand<MenuManageDto>;

public sealed record UpdateMenuCommand(
    Guid Id,
    Guid? ParentId,
    string Title,
    string? SectionTitle,
    string? Icon,
    string? RoutePath,
    string? PermissionCode,
    string? RequiredModule,
    string? BadgeText,
    string? BadgeColor,
    int SortOrder,
    bool IsVisible) : ICommand<MenuManageDto>;

public sealed record DeleteMenuCommand(Guid Id) : ICommand<bool>;

public sealed record MenuManageDto(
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
    bool IsVisible,
    bool IsSystemMenu,
    bool IsModuleEnabled,
    bool RequiresApproval,
    int ApprovalStepCount,
    IReadOnlyList<MenuManageDto> Children);
