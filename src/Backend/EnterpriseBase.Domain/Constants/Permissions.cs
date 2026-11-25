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

    // ProductMI Domain Modules
    public const string MiMasterData = "MiMasterData";
    public const string MiUnitRegistry = "MiUnitRegistry";
    public const string MiPortfolioOms = "MiPortfolioOms";
    public const string MiCompliance = "MiCompliance";
    public const string MiFundAccounting = "MiFundAccounting";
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

    // =========================================================================
    // ProductMI Domain Permissions (Fase 1)
    // =========================================================================
    public static class MiReference
    {
        public const string View = "MI.Reference.View";
        public const string Manage = "MI.Reference.Manage";
        public const string Approve = "MI.Reference.Approve";
        public const string Void = "MI.Reference.Void";
    }

    public static class MiInstruments
    {
        public const string View = "MI.Instruments.View";
        public const string Manage = "MI.Instruments.Manage";
        public const string Approve = "MI.Instruments.Approve";
        public const string Void = "MI.Instruments.Void";
    }

    public static class MiFunds
    {
        public const string View = "MI.Funds.View";
        public const string Manage = "MI.Funds.Manage";
        public const string Approve = "MI.Funds.Approve";
        public const string Void = "MI.Funds.Void";
    }

    public static class MiClients
    {
        public const string View = "MI.Clients.View";
        public const string Manage = "MI.Clients.Manage";
        public const string Submit = "MI.Clients.Submit";
        public const string Approve = "MI.Clients.Approve";
        public const string Void = "MI.Clients.Void";
        public const string AssessRisk = "MI.Clients.AssessRisk";
    }

    public static class MiCompliance
    {
        public const string View = "MI.Compliance.View";
        public const string Manage = "MI.Compliance.Manage";
        public const string Approve = "MI.Compliance.Approve";
        public const string Void = "MI.Compliance.Void";
    }

    // =========================================================================
    // ProductMI Domain Permissions (Fase 2 — Unit Registry Core & APERD)
    // =========================================================================
    public static class MiUnitTransactions
    {
        public const string View = "MI.UnitTransactions.View";
        public const string Manage = "MI.UnitTransactions.Manage";
        public const string Submit = "MI.UnitTransactions.Submit";
        public const string Approve = "MI.UnitTransactions.Approve";
        public const string Void = "MI.UnitTransactions.Void";
    }

    public static class MiAperd
    {
        public const string View = "MI.Aperd.View";
        public const string Import = "MI.Aperd.Import";
        public const string Promote = "MI.Aperd.Promote";
    }

    public static class MiDistributedIncome
    {
        public const string View = "MI.DistributedIncome.View";
        public const string Manage = "MI.DistributedIncome.Manage";
        public const string Approve = "MI.DistributedIncome.Approve";
        public const string Post = "MI.DistributedIncome.Post";
    }

    public static class MiPositions
    {
        public const string View = "MI.Positions.View";
        public const string Generate = "MI.Positions.Generate";
        public const string Reconcile = "MI.Positions.Reconcile";
    }

    public static class MiRegularInstructions
    {
        public const string View = "MI.RegularInstructions.View";
        public const string Manage = "MI.RegularInstructions.Manage";
        public const string Approve = "MI.RegularInstructions.Approve";
    }

    // =========================================================================
    // ProductMI Domain Permissions (Fase 3 — Front Office OMS, Dealing & Alerts)
    // =========================================================================
    public static class MiOms
    {
        public const string View = "MI.Oms.View";
        public const string Manage = "MI.Oms.Manage";
        public const string Submit = "MI.Oms.Submit";
        public const string Approve = "MI.Oms.Approve";
        public const string Void = "MI.Oms.Void";
    }

    public static class MiDealing
    {
        public const string View = "MI.Dealing.View";
        public const string Execute = "MI.Dealing.Execute";
        public const string Approve = "MI.Dealing.Approve";
        public const string Settle = "MI.Dealing.Settle";
    }

    public static class MiCorporateActions
    {
        public const string View = "MI.CorporateActions.View";
        public const string Manage = "MI.CorporateActions.Manage";
        public const string Approve = "MI.CorporateActions.Approve";
    }

    public static class MiRiskMonitoring
    {
        public const string View = "MI.RiskMonitoring.View";
        public const string Manage = "MI.RiskMonitoring.Manage";
        public const string Resolve = "MI.RiskMonitoring.Resolve";
    }

    // =========================================================================
    // ProductMI Domain Permissions (Fase 4 — Fund Accounting, EOD, NAV & TB)
    // =========================================================================
    public static class MiEodNav
    {
        public const string View = "MI.EodNav.View";
        public const string RunEod = "MI.EodNav.RunEod";
        public const string ReviseVoid = "MI.EodNav.ReviseVoid";
        public const string ApproveNav = "MI.EodNav.ApproveNav";
    }

    public static class MiFundJournal
    {
        public const string View = "MI.FundJournal.View";
        public const string ManageMapping = "MI.FundJournal.ManageMapping";
        public const string Generate = "MI.FundJournal.Generate";
        public const string Reverse = "MI.FundJournal.Reverse";
    }

    public static class MiTbReconcile
    {
        public const string View = "MI.TbReconcile.View";
        public const string Import = "MI.TbReconcile.Import";
        public const string Unlock = "MI.TbReconcile.Unlock";
    }

    public static class MiReports
    {
        public const string View = "MI.Reports.View";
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

        // ProductMI Fase 1 Permissions
        new(MiReference.View, "MI Master Reference", "View Reference & Banks", "View currencies, FX rates, holidays, banks, counterparts, and commissions", ClientModules.MiMasterData),
        new(MiReference.Manage, "MI Master Reference", "Manage Reference & Banks", "Create, edit, and submit reference master data", ClientModules.MiMasterData),
        new(MiReference.Approve, "MI Master Reference", "Approve Reference Data", "Approve or reject pending reference master data", ClientModules.MiMasterData),
        new(MiReference.Void, "MI Master Reference", "Void Reference Data", "Void approved reference master data", ClientModules.MiMasterData),

        new(MiInstruments.View, "MI Instruments & Market Data", "View Instruments & Prices", "View issuers, sectors, instruments, syariah lists, benchmarks, and close prices", ClientModules.MiMasterData),
        new(MiInstruments.Manage, "MI Instruments & Market Data", "Manage Instruments & Prices", "Create, edit, and submit instruments and market prices", ClientModules.MiMasterData),
        new(MiInstruments.Approve, "MI Instruments & Market Data", "Approve Instruments & Prices", "Approve or reject pending instruments and market prices", ClientModules.MiMasterData),
        new(MiInstruments.Void, "MI Instruments & Market Data", "Void Instruments & Prices", "Void approved instruments and market prices", ClientModules.MiMasterData),

        new(MiFunds.View, "MI Funds & Agents", "View Funds & Agents", "View mutual funds, cash accounts, multi-share mappings, and sales agents", ClientModules.MiMasterData),
        new(MiFunds.Manage, "MI Funds & Agents", "Manage Funds & Agents", "Create, edit, and submit fund setup and sales agents", ClientModules.MiMasterData),
        new(MiFunds.Approve, "MI Funds & Agents", "Approve Funds & Agents", "Approve or reject pending fund setup and agents", ClientModules.MiMasterData),
        new(MiFunds.Void, "MI Funds & Agents", "Void Funds & Agents", "Void approved funds and agents", ClientModules.MiMasterData),

        new(MiClients.View, "MI Unit Registry & KYC", "View Fund Clients", "View individual/institution investors, SID/IFUA, banks, BOs, and risk profile", ClientModules.MiUnitRegistry),
        new(MiClients.Manage, "MI Unit Registry & KYC", "Manage Fund Clients", "Register and amend investor profiles, banks, and beneficial owners", ClientModules.MiUnitRegistry),
        new(MiClients.Submit, "MI Unit Registry & KYC", "Submit Fund Clients", "Submit investor KYC records into maker-checker approval workflow", ClientModules.MiUnitRegistry),
        new(MiClients.Approve, "MI Unit Registry & KYC", "Approve Fund Clients", "Approve or reject pending investor KYC registrations", ClientModules.MiUnitRegistry),
        new(MiClients.Void, "MI Unit Registry & KYC", "Void / Suspend Fund Clients", "Void approved clients or toggle account suspension", ClientModules.MiUnitRegistry),
        new(MiClients.AssessRisk, "MI Unit Registry & KYC", "Assess KYC Risk Appetite", "Run investor KYC risk questionnaire scoring and sync risk appetite", ClientModules.MiUnitRegistry),

        new(MiCompliance.View, "MI Compliance & Risk", "View Blacklist & Risk Matrix", "View watchlist entries (DTTOT/OFAC/Judol) and risk scoring matrices", ClientModules.MiCompliance),
        new(MiCompliance.Manage, "MI Compliance & Risk", "Manage Blacklist & Risk Matrix", "Create, edit, screen watchlist entries and configure risk questionnaires", ClientModules.MiCompliance),
        new(MiCompliance.Approve, "MI Compliance & Risk", "Approve Compliance Master", "Approve or reject pending watchlist and risk matrix rules", ClientModules.MiCompliance),
        new(MiCompliance.Void, "MI Compliance & Risk", "Void Compliance Master", "Void approved watchlist and risk matrix entries", ClientModules.MiCompliance),

        // ProductMI Fase 2 Permissions (Unit Registry Core & APERD)
        new(MiUnitTransactions.View, "MI Unit Registry Transactions", "View Unit Transactions", "View Subscription, Redemption, Switching, and Unit Transfer transactions", ClientModules.MiUnitRegistry),
        new(MiUnitTransactions.Manage, "MI Unit Registry Transactions", "Manage Unit Transactions", "Create and edit draft investor unit transactions", ClientModules.MiUnitRegistry),
        new(MiUnitTransactions.Submit, "MI Unit Registry Transactions", "Submit Unit Transactions", "Submit unit transactions into maker-checker approval", ClientModules.MiUnitRegistry),
        new(MiUnitTransactions.Approve, "MI Unit Registry Transactions", "Approve Unit Transactions", "Approve or reject pending investor unit transactions", ClientModules.MiUnitRegistry),
        new(MiUnitTransactions.Void, "MI Unit Registry Transactions", "Void Unit Transactions", "Void approved investor unit transactions with reason", ClientModules.MiUnitRegistry),

        new(MiAperd.View, "MI APERD Staging", "View APERD Staging", "Inspect imported S-INVEST / APERD staging batches", ClientModules.MiUnitRegistry),
        new(MiAperd.Import, "MI APERD Staging", "Import & Validate APERD", "Stage and validate external APERD transaction batches", ClientModules.MiUnitRegistry),
        new(MiAperd.Promote, "MI APERD Staging", "Promote APERD Transactions", "Promote validated APERD staging rows into Unit Transactions", ClientModules.MiUnitRegistry),

        new(MiDistributedIncome.View, "MI Distributed Income", "View Distributed Income", "View fund income distributions and investor allocations", ClientModules.MiUnitRegistry),
        new(MiDistributedIncome.Manage, "MI Distributed Income", "Manage Distributed Income", "Create and revise fund income distribution schedules", ClientModules.MiUnitRegistry),
        new(MiDistributedIncome.Approve, "MI Distributed Income", "Approve Distributed Income", "Approve or void distributed income schedules", ClientModules.MiUnitRegistry),
        new(MiDistributedIncome.Post, "MI Distributed Income", "Post / Revise Allocations", "Post or revise investor dividend allocations", ClientModules.MiUnitRegistry),

        new(MiPositions.View, "MI FCP, Fees & Reconcile", "View FCP & Unit Reconcile", "View Fund Client Positions (Direct/APERD), Unit Fee Summaries, and Unit Reconcile", ClientModules.MiUnitRegistry),
        new(MiPositions.Generate, "MI FCP, Fees & Reconcile", "Generate FCP & Unit Fees", "Run daily FCP/Avg NAV and Unit Fee Summary calculations", ClientModules.MiUnitRegistry),
        new(MiPositions.Reconcile, "MI FCP, Fees & Reconcile", "Run Unit Reconcile", "Import external IFUA/SA unit balances and send unit adjustments", ClientModules.MiUnitRegistry),

        new(MiRegularInstructions.View, "MI Regular Instructions", "View Regular Instructions", "View recurring investment instruction projects and schedules", ClientModules.MiUnitRegistry),
        new(MiRegularInstructions.Manage, "MI Regular Instructions", "Manage Regular Instructions", "Create and edit recurring investment instructions", ClientModules.MiUnitRegistry),
        new(MiRegularInstructions.Approve, "MI Regular Instructions", "Approve Regular Instructions", "Approve or void regular instruction schedules", ClientModules.MiUnitRegistry),

        // ProductMI Fase 3 Permissions (Front Office OMS, Dealing, Settlement, Corporate Action & Risk Alerts)
        new(MiOms.View, "MI Front Office OMS", "View Investment Orders", "View Equity, Bond/SRBI, Time Deposit, and Mutual Fund OMS orders", ClientModules.MiPortfolioOms),
        new(MiOms.Manage, "MI Front Office OMS", "Create & Edit OMS Orders", "Create draft portfolio orders with pre-trade exposure checks", ClientModules.MiPortfolioOms),
        new(MiOms.Submit, "MI Front Office OMS", "Submit OMS Orders", "Submit investment orders into maker-checker approval", ClientModules.MiPortfolioOms),
        new(MiOms.Approve, "MI Front Office OMS", "Approve OMS Orders", "Approve or reject pending investment orders", ClientModules.MiPortfolioOms),
        new(MiOms.Void, "MI Front Office OMS", "Void OMS Orders", "Void approved investment orders with mandatory reason", ClientModules.MiPortfolioOms),

        new(MiDealing.View, "MI Dealing & Settlement", "View Dealing & Settlement", "View broker executions, acquisition tax data, and settlement instructions", ClientModules.MiPortfolioOms),
        new(MiDealing.Execute, "MI Dealing & Settlement", "Record Dealing Execution", "Record done price, done lot/volume, broker commission & tax acquisition", ClientModules.MiPortfolioOms),
        new(MiDealing.Approve, "MI Dealing & Settlement", "Approve Dealing & Settlement", "Approve or void broker executions and settlements", ClientModules.MiPortfolioOms),
        new(MiDealing.Settle, "MI Dealing & Settlement", "Confirm Settlement & PTP", "Settle trades and export PTP/mature deposit instructions", ClientModules.MiPortfolioOms),

        new(MiCorporateActions.View, "MI Corporate Actions", "View Corporate Actions & Movement", "View corporate actions, entitlements, exercises, and asset movements", ClientModules.MiPortfolioOms),
        new(MiCorporateActions.Manage, "MI Corporate Actions", "Manage Corporate Actions", "Create corporate action schedules, exercises, and partial asset movements", ClientModules.MiPortfolioOms),
        new(MiCorporateActions.Approve, "MI Corporate Actions", "Approve Corporate Actions", "Approve or void corporate actions, exercises, and asset movements", ClientModules.MiPortfolioOms),

        new(MiRiskMonitoring.View, "MI Exposure & Risk Alerts", "View Exposure & Risk Alerts", "View fund exposure limits, high-risk alerts, and AML transaction alerts", ClientModules.MiCompliance),
        new(MiRiskMonitoring.Manage, "MI Exposure & Risk Alerts", "Manage Exposure Limits", "Configure pre-trade fund exposure limit rules", ClientModules.MiCompliance),
        new(MiRiskMonitoring.Resolve, "MI Exposure & Risk Alerts", "Resolve High-Risk / AML Alerts", "Clear, suspend, or report high-risk and AML transaction alerts", ClientModules.MiCompliance),

        // ProductMI Fase 4 Permissions (Fund Accounting, EOD, Close NAV, Journals, TB Reconcile & Reports)
        new(MiEodNav.View, "MI EOD & Close NAV", "View EOD Trails & Close NAV", "View End Day Trails batches, portfolio valuations, and daily Close NAV", ClientModules.MiFundAccounting),
        new(MiEodNav.RunEod, "MI EOD & Close NAV", "Run End Day Trails", "Execute daily portfolio valuation, NAV calculation, and FCP/journal generation", ClientModules.MiFundAccounting),
        new(MiEodNav.ReviseVoid, "MI EOD & Close NAV", "Revise / Void EOD Batch", "Void or revise EOD batch runs with automated reversal journals", ClientModules.MiFundAccounting),
        new(MiEodNav.ApproveNav, "MI EOD & Close NAV", "Approve Close NAV", "Approve daily Close NAV and sync mutual fund price to ClosePrice", ClientModules.MiFundAccounting),

        new(MiFundJournal.View, "MI Fund Journal & COA", "View Fund Journals & COA", "View double-entry fund journals and TB account mappings", ClientModules.MiFundAccounting),
        new(MiFundJournal.ManageMapping, "MI Fund Journal & COA", "Manage TB Account Mapping", "Configure Custodian-to-Internal GL mappings and dynamic journal schemes", ClientModules.MiFundAccounting),
        new(MiFundJournal.Generate, "MI Fund Journal & COA", "Generate Fund Journals", "Trigger dynamic double-entry journal posting for UR and portfolio events", ClientModules.MiFundAccounting),
        new(MiFundJournal.Reverse, "MI Fund Journal & COA", "Reverse Fund Journals", "Post balanced reversal journals for audit corrections", ClientModules.MiFundAccounting),

        new(MiTbReconcile.View, "MI TB Reconcile with BK", "View TB Reconcile", "Inspect Multishare and Non-Multishare TB Reconcile vs Custodian Bank", ClientModules.MiFundAccounting),
        new(MiTbReconcile.Import, "MI TB Reconcile with BK", "Import & Run TB Reconcile", "Import Custodian TB balances and compare against internal GL with tolerance", ClientModules.MiFundAccounting),
        new(MiTbReconcile.Unlock, "MI TB Reconcile with BK", "Lock / Unlock TB Period", "Lock or unlock TB Reconcile status per fund and value date", ClientModules.MiFundAccounting),

        new(MiReports.View, "MI Reports & Monitoring", "View MI Reports", "Access Risk Profile Monitoring, Fund Admin PVR, and Accounting Trial Balance reports", ClientModules.MiFundAccounting)
    ];
}
