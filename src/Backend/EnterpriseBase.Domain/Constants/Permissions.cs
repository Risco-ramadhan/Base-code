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
    public const string MiCoreMaster = "MiCoreMaster";
    public const string MiBankCounterparty = "MiBankCounterparty";
    public const string MiInstrumentMarket = "MiInstrumentMarket";
    public const string MiFundAgent = "MiFundAgent";
    public const string MiClientCompliance = "MiClientCompliance";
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

    public static class MiCoreMaster
    {
        public const string View = "MI.CoreMaster.View";
        public const string Create = "MI.CoreMaster.Create";
        public const string Edit = "MI.CoreMaster.Edit";
        public const string Delete = "MI.CoreMaster.Delete";
        public const string Submit = "MI.CoreMaster.Submit";
        public const string Void = "MI.CoreMaster.Void";
        public const string Manage = "MI.CoreMaster.Manage";
    }

    public static class MiBankCounterparty
    {
        public const string View = "MI.BankCounterparty.View";
        public const string Create = "MI.BankCounterparty.Create";
        public const string Edit = "MI.BankCounterparty.Edit";
        public const string Delete = "MI.BankCounterparty.Delete";
        public const string Submit = "MI.BankCounterparty.Submit";
        public const string Void = "MI.BankCounterparty.Void";
    }

    public static class MiInstrumentMarket
    {
        public const string View = "MI.InstrumentMarket.View";
        public const string Create = "MI.InstrumentMarket.Create";
        public const string Edit = "MI.InstrumentMarket.Edit";
        public const string Delete = "MI.InstrumentMarket.Delete";
        public const string Submit = "MI.InstrumentMarket.Submit";
        public const string Void = "MI.InstrumentMarket.Void";
        public const string Manage = "MI.InstrumentMarket.Manage";
    }

    public static class MiFundAgent
    {
        public const string View = "MI.FundAgent.View";
        public const string Create = "MI.FundAgent.Create";
        public const string Edit = "MI.FundAgent.Edit";
        public const string Delete = "MI.FundAgent.Delete";
        public const string Submit = "MI.FundAgent.Submit";
        public const string Void = "MI.FundAgent.Void";
        public const string Manage = "MI.FundAgent.Manage";
    }

    public static class MiClientCompliance
    {
        public const string View = "MI.ClientCompliance.View";
        public const string Create = "MI.ClientCompliance.Create";
        public const string Edit = "MI.ClientCompliance.Edit";
        public const string Delete = "MI.ClientCompliance.Delete";
        public const string Submit = "MI.ClientCompliance.Submit";
        public const string Void = "MI.ClientCompliance.Void";
        public const string Manage = "MI.ClientCompliance.Manage";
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

        new(ClientConfig.View, "Client Setup", "View Client Setup", "Inspect server client configuration, active modules, and branding", ClientModules.SystemSettings),

        new(MiCoreMaster.View, "MI Core Master", "View Core Master Data", "View Company, Department, Master Value, Currency, Currency Rate, Market, Market Holiday, and S-INVEST Setup", ClientModules.MiCoreMaster),
        new(MiCoreMaster.Create, "MI Core Master", "Create Core Master Drafts", "Create new draft records across Core & Organization master menus", ClientModules.MiCoreMaster),
        new(MiCoreMaster.Edit, "MI Core Master", "Edit Core Master Drafts", "Modify draft records in Core & Organization master menus", ClientModules.MiCoreMaster),
        new(MiCoreMaster.Delete, "MI Core Master", "Delete Core Master Drafts", "Delete draft records in Core & Organization master menus", ClientModules.MiCoreMaster),
        new(MiCoreMaster.Submit, "MI Core Master", "Submit Core Master Data", "Submit draft records into the full approval workflow", ClientModules.MiCoreMaster),
        new(MiCoreMaster.Void, "MI Core Master", "Void Core Master Data", "Void approved records with mandatory reason", ClientModules.MiCoreMaster),
        new(MiCoreMaster.Manage, "MI Core Master", "Run Core Master Utilities", "Run Department Restructure, Import Currency Rates, and Generate Working Days", ClientModules.MiCoreMaster),

        new(MiBankCounterparty.View, "MI Bank & Counterparty", "View Bank & Counterparty Master", "View Holding, Issuer, Bank, Bank Branch, Bank Interest Setup, Counterpart, Counterpart Commission, and Consignee", ClientModules.MiBankCounterparty),
        new(MiBankCounterparty.Create, "MI Bank & Counterparty", "Create Bank & Counterparty Drafts", "Create new draft records across Bank & Counterparty master menus", ClientModules.MiBankCounterparty),
        new(MiBankCounterparty.Edit, "MI Bank & Counterparty", "Edit Bank & Counterparty Drafts", "Modify draft records in Bank & Counterparty master menus", ClientModules.MiBankCounterparty),
        new(MiBankCounterparty.Delete, "MI Bank & Counterparty", "Delete Bank & Counterparty Drafts", "Delete draft records in Bank & Counterparty master menus", ClientModules.MiBankCounterparty),
        new(MiBankCounterparty.Submit, "MI Bank & Counterparty", "Submit Bank & Counterparty Data", "Submit draft records into the full approval workflow", ClientModules.MiBankCounterparty),
        new(MiBankCounterparty.Void, "MI Bank & Counterparty", "Void Bank & Counterparty Data", "Void approved records with mandatory reason", ClientModules.MiBankCounterparty),

        new(MiInstrumentMarket.View, "MI Instruments & Market", "View Instruments & Market Data", "View Sectors, Instrument Types, Instruments, Universe, Syariah, Ratings, Indices, Close Prices & AUM", ClientModules.MiInstrumentMarket),
        new(MiInstrumentMarket.Create, "MI Instruments & Market", "Create Instruments & Market Drafts", "Create new draft records across Instruments & Market Data menus", ClientModules.MiInstrumentMarket),
        new(MiInstrumentMarket.Edit, "MI Instruments & Market", "Edit Instruments & Market Drafts", "Modify draft records in Instruments & Market Data menus", ClientModules.MiInstrumentMarket),
        new(MiInstrumentMarket.Delete, "MI Instruments & Market", "Delete Instruments & Market Drafts", "Delete draft records in Instruments & Market Data menus", ClientModules.MiInstrumentMarket),
        new(MiInstrumentMarket.Submit, "MI Instruments & Market", "Submit Instruments & Market Data", "Submit draft records into the full approval workflow", ClientModules.MiInstrumentMarket),
        new(MiInstrumentMarket.Void, "MI Instruments & Market", "Void Instruments & Market Data", "Void approved records with mandatory reason", ClientModules.MiInstrumentMarket),
        new(MiInstrumentMarket.Manage, "MI Instruments & Market", "Import & Run Market Utilities", "Import Close Prices, Benchmark Indices, Bond Ratings, Syariah DES, AUM, and Copy Instruments", ClientModules.MiInstrumentMarket),

        new(MiFundAgent.View, "MI Fund & Agent", "View Fund & Selling Agent Master", "View Funds, Fund Fees, BackLoad, Fund Indices, Cash Refs, Switching, Cut-Off, Selling Agents & Agent Movements", ClientModules.MiFundAgent),
        new(MiFundAgent.Create, "MI Fund & Agent", "Create Fund & Agent Drafts", "Create new draft records across Fund & Selling Agent master menus", ClientModules.MiFundAgent),
        new(MiFundAgent.Edit, "MI Fund & Agent", "Edit Fund & Agent Drafts", "Modify draft records in Fund & Selling Agent master menus", ClientModules.MiFundAgent),
        new(MiFundAgent.Delete, "MI Fund & Agent", "Delete Fund & Agent Drafts", "Delete draft records in Fund & Selling Agent master menus", ClientModules.MiFundAgent),
        new(MiFundAgent.Submit, "MI Fund & Agent", "Submit Fund & Agent Data", "Submit draft records into the full approval workflow", ClientModules.MiFundAgent),
        new(MiFundAgent.Void, "MI Fund & Agent", "Void Fund & Agent Data", "Void approved records with mandatory reason", ClientModules.MiFundAgent),
        new(MiFundAgent.Manage, "MI Fund & Agent", "Run Fund & Agent Utilities", "Copy Funds, Restructure Agent Hierarchy, and run Benchmark Weight / Maturity checks", ClientModules.MiFundAgent),

        new(MiClientCompliance.View, "MI Investor, Org & AML", "View Investor, Org & AML Master", "View Offices, Employees, Signatures, Direct/APERD Investors, KYC Docs, Risk Profiles, Questionnaires & AML Watchlist", ClientModules.MiClientCompliance),
        new(MiClientCompliance.Create, "MI Investor, Org & AML", "Create Investor, Org & AML Drafts", "Create new draft records across Investor, Org & AML master menus", ClientModules.MiClientCompliance),
        new(MiClientCompliance.Edit, "MI Investor, Org & AML", "Edit Investor, Org & AML Drafts", "Modify draft records in Investor, Org & AML master menus", ClientModules.MiClientCompliance),
        new(MiClientCompliance.Delete, "MI Investor, Org & AML", "Delete Investor, Org & AML Drafts", "Delete draft records in Investor, Org & AML master menus", ClientModules.MiClientCompliance),
        new(MiClientCompliance.Submit, "MI Investor, Org & AML", "Submit Investor, Org & AML Data", "Submit draft records into the full approval workflow", ClientModules.MiClientCompliance),
        new(MiClientCompliance.Void, "MI Investor, Org & AML", "Void Investor, Org & AML Data", "Void approved records with mandatory reason", ClientModules.MiClientCompliance),
        new(MiClientCompliance.Manage, "MI Investor, Org & AML", "Run KYC & AML Engines", "Run Fuzzy Watchlist Screening, AML CDD Risk Calculator, Blacklist Import, and SK Expiry checks", ClientModules.MiClientCompliance)
    ];
}
