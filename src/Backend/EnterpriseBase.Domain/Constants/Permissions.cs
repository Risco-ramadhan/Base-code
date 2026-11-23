namespace EnterpriseBase.Domain.Constants;

public static class ClientModules
{
    public const string UserManagement = "UserManagement";
    public const string RolePermissionManagement = "RolePermissionManagement";
    public const string MenuManagement = "MenuManagement";
    public const string AuditTrail = "AuditTrail";
    public const string SystemSettings = "SystemSettings";
    public const string ApprovalWorkflow = "ApprovalWorkflow";
    public const string PurchaseRequests = "PurchaseRequests";
}

public sealed record PermissionDefinition(
    string Code,
    string Group,
    string Name,
    string Description,
    string? RequiredModule = null);

public static class Permissions
{
    public static class Dashboard
    {
        public const string View = "Dashboard.View";
    }

    public static class Users
    {
        public const string View = "Identity.Users.View";
        public const string Create = "Identity.Users.Create";
        public const string Edit = "Identity.Users.Edit";
        public const string Delete = "Identity.Users.Delete";
        public const string AssignRoles = "Identity.Users.AssignRoles";
    }

    public static class Roles
    {
        public const string View = "Identity.Roles.View";
        public const string Create = "Identity.Roles.Create";
        public const string Edit = "Identity.Roles.Edit";
        public const string Delete = "Identity.Roles.Delete";
        public const string ManagePermissions = "Identity.Roles.ManagePermissions";
    }

    public static class Menus
    {
        public const string View = "System.Menus.View";
        public const string Create = "System.Menus.Create";
        public const string Edit = "System.Menus.Edit";
        public const string Delete = "System.Menus.Delete";
        public const string ManageApprovalRules = "System.Menus.ManageApprovalRules";
    }

    public static class Approvals
    {
        public const string ViewInbox = "Workflow.Approvals.View";
        public const string Act = "Workflow.Approvals.Act";
    }

    public static class PurchaseRequests
    {
        public const string View = "Transactions.PurchaseRequests.View";
        public const string Create = "Transactions.PurchaseRequests.Create";
        public const string Edit = "Transactions.PurchaseRequests.Edit";
        public const string Delete = "Transactions.PurchaseRequests.Delete";
        public const string Submit = "Transactions.PurchaseRequests.Submit";
        public const string Void = "Transactions.PurchaseRequests.Void";
    }

    public static class AuditLogs
    {
        public const string View = "System.AuditLogs.View";
    }

    public static class ClientConfig
    {
        public const string View = "System.ClientConfig.View";
    }

    public static IReadOnlyList<PermissionDefinition> All { get; } =
    [
        new(Dashboard.View, "Dashboard", "View Dashboard", "Access main executive dashboard and analytics"),

        new(Users.View, "User Management", "View Users", "View user directory and details", ClientModules.UserManagement),
        new(Users.Create, "User Management", "Create Users", "Create new user accounts", ClientModules.UserManagement),
        new(Users.Edit, "User Management", "Edit Users", "Update user profile and status", ClientModules.UserManagement),
        new(Users.Delete, "User Management", "Delete Users", "Soft delete user accounts", ClientModules.UserManagement),
        new(Users.AssignRoles, "User Management", "Assign Roles", "Assign or revoke roles on user accounts", ClientModules.UserManagement),

        new(Roles.View, "Role & Permission", "View Roles", "View roles and permission assignments", ClientModules.RolePermissionManagement),
        new(Roles.Create, "Role & Permission", "Create Roles", "Create new custom roles", ClientModules.RolePermissionManagement),
        new(Roles.Edit, "Role & Permission", "Edit Roles", "Update role details", ClientModules.RolePermissionManagement),
        new(Roles.Delete, "Role & Permission", "Delete Roles", "Delete non-system roles", ClientModules.RolePermissionManagement),
        new(Roles.ManagePermissions, "Role & Permission", "Manage Permissions & Menus", "Configure granular permission matrix and menu access per role", ClientModules.RolePermissionManagement),

        new(Menus.View, "Menu Management", "View Menus", "View dynamic navigation menu tree", ClientModules.MenuManagement),
        new(Menus.Create, "Menu Management", "Create Menus", "Add new sidebar navigation items", ClientModules.MenuManagement),
        new(Menus.Edit, "Menu Management", "Edit Menus", "Modify menu title, icon, route, order, and visibility", ClientModules.MenuManagement),
        new(Menus.Delete, "Menu Management", "Delete Menus", "Remove custom navigation menus", ClientModules.MenuManagement),
        new(Menus.ManageApprovalRules, "Menu Management", "Configure Approval Rules", "Enable and configure multi-level approval steps per menu", ClientModules.MenuManagement),

        new(Approvals.ViewInbox, "Approval Workflow", "View Approval Center", "View pending approval inbox and workflow history", ClientModules.ApprovalWorkflow),
        new(Approvals.Act, "Approval Workflow", "Approve / Reject Documents", "Approve or reject pending documents assigned to your role or user", ClientModules.ApprovalWorkflow),

        new(PurchaseRequests.View, "Purchase Requests", "View Purchase Requests", "View purchase request documents and approval status", ClientModules.PurchaseRequests),
        new(PurchaseRequests.Create, "Purchase Requests", "Create Purchase Requests", "Create new draft purchase requests", ClientModules.PurchaseRequests),
        new(PurchaseRequests.Edit, "Purchase Requests", "Edit Draft Requests", "Modify purchase requests while in Draft status", ClientModules.PurchaseRequests),
        new(PurchaseRequests.Delete, "Purchase Requests", "Delete Draft Requests", "Delete purchase requests while in Draft status", ClientModules.PurchaseRequests),
        new(PurchaseRequests.Submit, "Purchase Requests", "Submit Requests", "Submit draft purchase requests into the approval workflow", ClientModules.PurchaseRequests),
        new(PurchaseRequests.Void, "Purchase Requests", "Void Approved Requests", "Void approved purchase requests with mandatory reason", ClientModules.PurchaseRequests),

        new(AuditLogs.View, "Audit Trail", "View Audit Logs", "Inspect automated entity change history and diffs", ClientModules.AuditTrail),

        new(ClientConfig.View, "Client Setup", "View Client Setup", "Inspect server client configuration, active modules, and branding", ClientModules.SystemSettings)
    ];
}
