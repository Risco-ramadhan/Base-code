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
    public const string HrisCore = "HrisCore";
    public const string HrisTime = "HrisTime";
    public const string HrisPayroll = "HrisPayroll";
    public const string HrisReimbursement = "HrisReimbursement";
    public const string HrisLoans = "HrisLoans";
}

public static class RoleDataScopes
{
    public const string All = "All";
    public const string LegalEntity = "LegalEntity";
    public const string OrgUnitSubtree = "OrgUnitSubtree";
    public const string DirectReports = "DirectReports";
    public const string SelfOnly = "SelfOnly";

    public static readonly HashSet<string> Valid = new(StringComparer.OrdinalIgnoreCase)
    {
        All, LegalEntity, OrgUnitSubtree, DirectReports, SelfOnly
    };
}

public static class ApprovalApproverTypes
{
    public const string Role = "Role";
    public const string User = "User";
    public const string DirectManager = "DirectManager";
    public const string ManagerLevel = "ManagerLevel";
    public const string OrgUnitHead = "OrgUnitHead";

    public static readonly HashSet<string> Valid = new(StringComparer.OrdinalIgnoreCase)
    {
        Role, User, DirectManager, ManagerLevel, OrgUnitHead
    };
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

    public static class Hris
    {
        public const string OrgView = "Hris.Organization.View";
        public const string OrgManage = "Hris.Organization.Manage";
        public const string EmployeesView = "Hris.Employees.View";
        public const string EmployeesCreate = "Hris.Employees.Create";
        public const string EmployeesEdit = "Hris.Employees.Edit";
        public const string EmployeesDelete = "Hris.Employees.Delete";
        public const string EmployeesViewSensitive = "Hris.Employees.ViewSensitive";
        public const string EmployeesManageAssignments = "Hris.Employees.ManageAssignments";
        public const string CustomFieldsManage = "Hris.CustomFields.Manage";
        public const string DelegationsManage = "Hris.Delegations.Manage";
    }

    public static class HrisTime
    {
        public const string TimeView = "Hris.Time.View";
        public const string ManageShifts = "Hris.Time.ManageShifts";
        public const string ManageAttendance = "Hris.Time.ManageAttendance";
        public const string LockAttendance = "Hris.Time.LockAttendance";
        public const string ManageDevices = "Hris.Time.ManageDevices";
        public const string LeaveView = "Hris.Leave.View";
        public const string LeaveRequest = "Hris.Leave.Request";
        public const string LeaveManagePolicies = "Hris.Leave.ManagePolicies";
        public const string LeaveAdjustBalance = "Hris.Leave.AdjustBalance";
        public const string OvertimeView = "Hris.Overtime.View";
        public const string OvertimeRequest = "Hris.Overtime.Request";
        public const string OvertimeManagePolicies = "Hris.Overtime.ManagePolicies";
    }

    public static class HrisPayroll
    {
        public const string View = "Hris.Payroll.View";
        public const string ManageComponents = "Hris.Payroll.ManageComponents";
        public const string ManageStatutory = "Hris.Payroll.ManageStatutory";
        public const string ManageCompensation = "Hris.Payroll.ManageCompensation";
        public const string ProcessRun = "Hris.Payroll.ProcessRun";
        public const string SubmitRun = "Hris.Payroll.SubmitRun";
        public const string LockRun = "Hris.Payroll.LockRun";
        public const string VoidRun = "Hris.Payroll.VoidRun";
        public const string ExportDisbursement = "Hris.Payroll.ExportDisbursement";
        public const string ViewOwnPayslip = "Hris.Payroll.ViewOwnPayslip";
    }

    public static class HrisReimbursement
    {
        public const string View = "Hris.Reimbursement.View";
        public const string Submit = "Hris.Reimbursement.Submit";
        public const string ManagePolicies = "Hris.Reimbursement.ManagePolicies";
        public const string Disburse = "Hris.Reimbursement.Disburse";
    }

    public static class HrisLoans
    {
        public const string View = "Hris.Loans.View";
        public const string Request = "Hris.Loans.Request";
        public const string ManagePolicies = "Hris.Loans.ManagePolicies";
        public const string Disburse = "Hris.Loans.Disburse";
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
        new(Roles.Edit, "Role & Permission", "Edit Roles", "Update role details and data scope", ClientModules.RolePermissionManagement),
        new(Roles.Delete, "Role & Permission", "Delete Roles", "Delete non-system roles", ClientModules.RolePermissionManagement),
        new(Roles.ManagePermissions, "Role & Permission", "Manage Permissions & Menus", "Configure granular permission matrix and menu access per role", ClientModules.RolePermissionManagement),

        new(Menus.View, "Menu Management", "View Menus", "View dynamic navigation menu tree", ClientModules.MenuManagement),
        new(Menus.Create, "Menu Management", "Create Menus", "Add new sidebar navigation items", ClientModules.MenuManagement),
        new(Menus.Edit, "Menu Management", "Edit Menus", "Modify menu title, icon, route, order, and visibility", ClientModules.MenuManagement),
        new(Menus.Delete, "Menu Management", "Delete Menus", "Remove custom navigation menus", ClientModules.MenuManagement),
        new(Menus.ManageApprovalRules, "Menu Management", "Configure Approval Rules", "Enable and configure multi-level approval steps per menu", ClientModules.MenuManagement),

        new(Approvals.ViewInbox, "Approval Workflow", "View Approval Center", "View pending approval inbox and workflow history", ClientModules.ApprovalWorkflow),
        new(Approvals.Act, "Approval Workflow", "Approve / Reject Documents", "Approve or reject pending documents assigned to your role, user, or delegation", ClientModules.ApprovalWorkflow),

        new(PurchaseRequests.View, "Purchase Requests", "View Purchase Requests", "View purchase request documents and approval status", ClientModules.PurchaseRequests),
        new(PurchaseRequests.Create, "Purchase Requests", "Create Purchase Requests", "Create new draft purchase requests", ClientModules.PurchaseRequests),
        new(PurchaseRequests.Edit, "Purchase Requests", "Edit Draft Requests", "Modify purchase requests while in Draft status", ClientModules.PurchaseRequests),
        new(PurchaseRequests.Delete, "Purchase Requests", "Delete Draft Requests", "Delete purchase requests while in Draft status", ClientModules.PurchaseRequests),
        new(PurchaseRequests.Submit, "Purchase Requests", "Submit Requests", "Submit draft purchase requests into the approval workflow", ClientModules.PurchaseRequests),
        new(PurchaseRequests.Void, "Purchase Requests", "Void Approved Requests", "Void approved purchase requests with mandatory reason", ClientModules.PurchaseRequests),

        new(Hris.OrgView, "HRIS Organization", "View Organization Structure", "View legal entities, work locations, org units, grades, and positions", ClientModules.HrisCore),
        new(Hris.OrgManage, "HRIS Organization", "Manage Organization Structure", "Create and maintain legal entities, work locations, org tree, grades, and positions", ClientModules.HrisCore),
        new(Hris.EmployeesView, "HRIS Employees", "View Employees", "View employee directory and profiles within role data scope", ClientModules.HrisCore),
        new(Hris.EmployeesCreate, "HRIS Employees", "Create Employees", "Onboard and register new employee master records", ClientModules.HrisCore),
        new(Hris.EmployeesEdit, "HRIS Employees", "Edit Employees", "Update employee master profile and custom attributes", ClientModules.HrisCore),
        new(Hris.EmployeesDelete, "HRIS Employees", "Delete Employees", "Soft delete employee master records", ClientModules.HrisCore),
        new(Hris.EmployeesViewSensitive, "HRIS Employees", "View Sensitive Employee Data", "View unmasked national ID (KTP), tax ID (NPWP), and bank account numbers", ClientModules.HrisCore),
        new(Hris.EmployeesManageAssignments, "HRIS Employees", "Manage Assignments & Contracts", "Record effective-dated promotions, mutations, reporting lines, and PKWT/PKWTT contracts", ClientModules.HrisCore),
        new(Hris.CustomFieldsManage, "HRIS Configuration", "Manage Custom Fields", "Define custom employee/entity attributes without code changes", ClientModules.HrisCore),
        new(Hris.DelegationsManage, "HRIS Configuration", "Manage Approval Delegations", "Assign temporary out-of-office approval delegates", ClientModules.HrisCore),

        new(HrisTime.TimeView, "HRIS Time & Attendance", "View Attendance & Schedules", "View shift definitions, rosters, holidays, and daily attendance summaries", ClientModules.HrisTime),
        new(HrisTime.ManageShifts, "HRIS Time & Attendance", "Manage Shifts & Rosters", "Configure shifts, cyclic work schedules, rosters, and holidays", ClientModules.HrisTime),
        new(HrisTime.ManageAttendance, "HRIS Time & Attendance", "Manage Attendance & Recalculate", "Recalculate daily attendance summaries and manage raw punches", ClientModules.HrisTime),
        new(HrisTime.LockAttendance, "HRIS Time & Attendance", "Lock Attendance for Payroll", "Lock attendance periods so later edits produce delta adjustments", ClientModules.HrisTime),
        new(HrisTime.ManageDevices, "HRIS Time & Attendance", "Manage Attendance Devices", "Register biometric devices and rotate API sync keys", ClientModules.HrisTime),
        new(HrisTime.LeaveView, "HRIS Leave & TOIL", "View Leave & Balances", "View leave balances, ledger entries, and requests", ClientModules.HrisTime),
        new(HrisTime.LeaveRequest, "HRIS Leave & TOIL", "Submit Leave Requests", "Create and submit leave/TOIL requests for approval", ClientModules.HrisTime),
        new(HrisTime.LeaveManagePolicies, "HRIS Leave & TOIL", "Manage Leave Policies", "Configure leave types, accruals, carry-over rules, and run accruals", ClientModules.HrisTime),
        new(HrisTime.LeaveAdjustBalance, "HRIS Leave & TOIL", "Adjust Leave Balances", "Post manual credit/debit adjustments to employee leave ledgers", ClientModules.HrisTime),
        new(HrisTime.OvertimeView, "HRIS Overtime", "View Overtime Requests", "View SPL overtime requests and calculated PP 35/2021 index units", ClientModules.HrisTime),
        new(HrisTime.OvertimeRequest, "HRIS Overtime", "Submit Overtime Requests", "Create and submit overtime (SPL) requests for approval", ClientModules.HrisTime),
        new(HrisTime.OvertimeManagePolicies, "HRIS Overtime", "Manage Overtime Policies", "Configure PP 35/2021 or custom overtime multiplier policies", ClientModules.HrisTime),

        new(HrisPayroll.View, "HRIS Payroll", "View Payroll Runs", "View payroll periods, run summaries, and totals within role data scope", ClientModules.HrisPayroll),
        new(HrisPayroll.ManageComponents, "HRIS Payroll", "Manage Salary Components", "Configure earnings, deductions, safe formulas, and GL COA account mappings", ClientModules.HrisPayroll),
        new(HrisPayroll.ManageStatutory, "HRIS Payroll", "Manage Statutory Tax & BPJS Rules", "Maintain effective-dated PPh 21 TER, Pasal 17, PTKP, and BPJS rate tables", ClientModules.HrisPayroll),
        new(HrisPayroll.ManageCompensation, "HRIS Payroll", "Manage Employee Compensation", "View and update effective-dated employee salary structures and recurring adjustments", ClientModules.HrisPayroll),
        new(HrisPayroll.ProcessRun, "HRIS Payroll", "Calculate Payroll Runs", "Create payroll runs, execute calculations, and add ad-hoc payroll adjustments", ClientModules.HrisPayroll),
        new(HrisPayroll.SubmitRun, "HRIS Payroll", "Submit Payroll for Approval", "Submit calculated payroll runs into the approval workflow", ClientModules.HrisPayroll),
        new(HrisPayroll.LockRun, "HRIS Payroll", "Lock & Mark Paid", "Finalize and immutably lock approved payroll runs and consume attendance deltas", ClientModules.HrisPayroll),
        new(HrisPayroll.VoidRun, "HRIS Payroll", "Void Payroll Runs", "Void payroll runs with reason and release consumed attendance deltas", ClientModules.HrisPayroll),
        new(HrisPayroll.ExportDisbursement, "HRIS Payroll", "Export Bank, Tax & GL Files", "Export bank mass-transfer CSV, GL journal CSV, and Coretax/e-Bupot files", ClientModules.HrisPayroll),
        new(HrisPayroll.ViewOwnPayslip, "HRIS Payroll", "View Own Payslips (ESS)", "View and print own locked/paid monthly payslips", ClientModules.HrisPayroll),

        new(HrisReimbursement.View, "HRIS Reimbursement", "View Reimbursements", "View reimbursement quotas and claims within role data scope", ClientModules.HrisReimbursement),
        new(HrisReimbursement.Submit, "HRIS Reimbursement", "Submit Reimbursements", "Submit expense claims and upload supporting receipts", ClientModules.HrisReimbursement),
        new(HrisReimbursement.ManagePolicies, "HRIS Reimbursement", "Manage Reimbursement Policies", "Configure claim types and grade/employment-type quota caps", ClientModules.HrisReimbursement),
        new(HrisReimbursement.Disburse, "HRIS Reimbursement", "Disburse Reimbursements", "Queue claims to payroll, export bank CSV, and mark paid", ClientModules.HrisReimbursement),

        new(HrisLoans.View, "HRIS Loans", "View Employee Loans", "View loan requests, DSR checks, and amortization schedules", ClientModules.HrisLoans),
        new(HrisLoans.Request, "HRIS Loans", "Request Loans / Kasbon", "Simulate and submit employee loan or kasbon requests", ClientModules.HrisLoans),
        new(HrisLoans.ManagePolicies, "HRIS Loans", "Manage Loan Policies", "Configure loan caps, interest modes, tenors, and DSR limits", ClientModules.HrisLoans),
        new(HrisLoans.Disburse, "HRIS Loans", "Disburse & Service Loans", "Disburse loans into payroll deductions, skip months, and settle early", ClientModules.HrisLoans),

        new(AuditLogs.View, "Audit Trail", "View Audit Logs", "Inspect entity change history and diffs", ClientModules.AuditTrail),

        new(ClientConfig.View, "Client Setup", "View Client Setup", "Inspect server client configuration, active modules, and branding", ClientModules.SystemSettings)
    ];
}
