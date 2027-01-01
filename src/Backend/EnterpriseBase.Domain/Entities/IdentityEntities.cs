using EnterpriseBase.Domain.Common;

namespace EnterpriseBase.Domain.Entities;

public class AppUser : AuditableEntity<Guid>
{
    public string Username { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string? JobTitle { get; set; }
    public string? PhoneNumber { get; set; }
    public string? AvatarUrl { get; set; }
    public bool IsActive { get; set; } = true;
    public bool IsSystemUser { get; set; }
    public DateTime? LastLoginAt { get; set; }
    public string? RefreshToken { get; set; }
    public DateTime? RefreshTokenExpiryTime { get; set; }

    public ICollection<UserRole> UserRoles { get; set; } = [];
}

public class AppRole : AuditableEntity<Guid>
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? AccentColor { get; set; }
    public string DataScope { get; set; } = "All";
    public bool IsSystemRole { get; set; }
    public bool IsDefault { get; set; }

    public ICollection<UserRole> UserRoles { get; set; } = [];
    public ICollection<RolePermission> RolePermissions { get; set; } = [];
    public ICollection<RoleMenu> RoleMenus { get; set; } = [];
}

public class AppPermission : BaseEntity<Guid>
{
    public string Code { get; set; } = string.Empty;
    public string Group { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? RequiredModule { get; set; }

    public ICollection<RolePermission> RolePermissions { get; set; } = [];
}

public class AppMenu : AuditableEntity<Guid>
{
    public Guid? ParentId { get; set; }
    public AppMenu? Parent { get; set; }
    public ICollection<AppMenu> Children { get; set; } = [];

    public string Code { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? SectionTitle { get; set; }
    public string? Icon { get; set; }
    public string? RoutePath { get; set; }
    public string? PermissionCode { get; set; }
    public string? RequiredModule { get; set; }
    public string? BadgeText { get; set; }
    public string? BadgeColor { get; set; }
    public int SortOrder { get; set; }
    public bool IsVisible { get; set; } = true;
    public bool IsSystemMenu { get; set; }
    public bool RequiresApproval { get; set; }

    public ICollection<RoleMenu> RoleMenus { get; set; } = [];
    public ICollection<MenuApprovalStep> ApprovalSteps { get; set; } = [];
}

public class UserRole
{
    public Guid UserId { get; set; }
    public AppUser User { get; set; } = null!;

    public Guid RoleId { get; set; }
    public AppRole Role { get; set; } = null!;
}

public class RolePermission
{
    public Guid RoleId { get; set; }
    public AppRole Role { get; set; } = null!;

    public Guid PermissionId { get; set; }
    public AppPermission Permission { get; set; } = null!;
}

public class RoleMenu
{
    public Guid RoleId { get; set; }
    public AppRole Role { get; set; } = null!;

    public Guid MenuId { get; set; }
    public AppMenu Menu { get; set; } = null!;
}

public class AuditLog : BaseEntity<Guid>
{
    public string ClientCode { get; set; } = string.Empty;
    public Guid? UserId { get; set; }
    public string? UserName { get; set; }
    public string Action { get; set; } = string.Empty;
    public string EntityName { get; set; } = string.Empty;
    public string EntityId { get; set; } = string.Empty;
    public string? OldValues { get; set; }
    public string? NewValues { get; set; }
    public string? AffectedColumns { get; set; }
    public string? IpAddress { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
