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
    public const string HrisTimeLeave = "HrisTimeLeave";
    public const string HrisPayroll = "HrisPayroll";
    public const string HrisTalent = "HrisTalent";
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
        public const string JobView = "Hris.JobPosition.View";
        public const string JobManage = "Hris.JobPosition.Manage";
        public const string EmployeesView = "Hris.Employees.View";
        public const string EmployeesCreate = "Hris.Employees.Create";
        public const string EmployeesEdit = "Hris.Employees.Edit";
        public const string EmployeesDelete = "Hris.Employees.Delete";
        public const string MovementsView = "Hris.Movements.View";
        public const string MovementsCreate = "Hris.Movements.Create";
        public const string MovementsEdit = "Hris.Movements.Edit";
        public const string MovementsSubmit = "Hris.Movements.Submit";
        public const string MovementsVoid = "Hris.Movements.Void";

        // Phase 2: Time, Attendance, Overtime & Leave
        public const string TimeSetupView = "Hris.TimeSetup.View";
        public const string TimeSetupManage = "Hris.TimeSetup.Manage";
        public const string AttendanceView = "Hris.Attendance.View";
        public const string AttendanceClock = "Hris.Attendance.Clock";
        public const string AttendanceCorrect = "Hris.Attendance.Correct";
        public const string OvertimeView = "Hris.Overtime.View";
        public const string OvertimeCreate = "Hris.Overtime.Create";
        public const string OvertimeSubmit = "Hris.Overtime.Submit";
        public const string OvertimeVoid = "Hris.Overtime.Void";
        public const string LeaveView = "Hris.Leave.View";
        public const string LeaveCreate = "Hris.Leave.Create";
        public const string LeaveSubmit = "Hris.Leave.Submit";
        public const string LeaveVoid = "Hris.Leave.Void";

        // Phase 3: Payroll Indonesia (PPh 21 TER & BPJS), Loans & Expenses
        public const string PayrollSetupView = "Hris.PayrollSetup.View";
        public const string PayrollSetupManage = "Hris.PayrollSetup.Manage";
        public const string PayrollRunsView = "Hris.PayrollRuns.View";
        public const string PayrollRunsGenerate = "Hris.PayrollRuns.Generate";
        public const string PayrollRunsSubmit = "Hris.PayrollRuns.Submit";
        public const string PayrollRunsVoid = "Hris.PayrollRuns.Void";
        public const string LoansView = "Hris.Loans.View";
        public const string LoansCreate = "Hris.Loans.Create";
        public const string LoansSubmit = "Hris.Loans.Submit";
        public const string LoansVoid = "Hris.Loans.Void";
        public const string ExpensesView = "Hris.Expenses.View";
        public const string ExpensesCreate = "Hris.Expenses.Create";
        public const string ExpensesSubmit = "Hris.Expenses.Submit";
        public const string ExpensesVoid = "Hris.Expenses.Void";

        // Phase 4: Recruitment (ATS), Performance & KPI, Training (LMS) & Document Vault
        public const string RecruitmentView = "Hris.Recruitment.View";
        public const string RecruitmentManage = "Hris.Recruitment.Manage";
        public const string RecruitmentSubmit = "Hris.Recruitment.Submit";
        public const string RecruitmentVoid = "Hris.Recruitment.Void";
        public const string RecruitmentHire = "Hris.Recruitment.Hire";
        public const string PerformanceView = "Hris.Performance.View";
        public const string PerformanceManage = "Hris.Performance.Manage";
        public const string PerformanceSubmit = "Hris.Performance.Submit";
        public const string PerformanceVoid = "Hris.Performance.Void";
        public const string TrainingView = "Hris.Training.View";
        public const string TrainingManage = "Hris.Training.Manage";
        public const string TrainingSubmit = "Hris.Training.Submit";
        public const string TrainingVoid = "Hris.Training.Void";
        public const string DocumentsView = "Hris.Documents.View";
        public const string DocumentsManage = "Hris.Documents.Manage";

        // Phase 5: Executive HRIS Analytics & Employee Benefits
        public const string AnalyticsView = "Hris.Analytics.View";
        public const string BenefitsView = "Hris.Benefits.View";
        public const string BenefitsManage = "Hris.Benefits.Manage";
        public const string BenefitsSubmit = "Hris.Benefits.Submit";
        public const string BenefitsVoid = "Hris.Benefits.Void";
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

        new(Hris.OrgView, "HRIS Organization", "View Organization Structure", "View multi-company hierarchy, divisions, departments, cost centers, and work locations", ClientModules.HrisCore),
        new(Hris.OrgManage, "HRIS Organization", "Manage Organization Structure", "Create and edit companies, org units, cost centers, and work locations", ClientModules.HrisCore),
        new(Hris.JobView, "HRIS Job & Position", "View Jobs, Grades & Positions", "View job families, salary grades/steps, and positions", ClientModules.HrisCore),
        new(Hris.JobManage, "HRIS Job & Position", "Manage Jobs, Grades & Positions", "Create and edit jobs, grades, salary steps, and positions", ClientModules.HrisCore),
        new(Hris.EmployeesView, "HRIS Employees", "View Employee Directory", "View employee 360 profiles, employment records, and family dependents", ClientModules.HrisCore),
        new(Hris.EmployeesCreate, "HRIS Employees", "Onboard / Create Employees", "Create new employee records and employment assignments", ClientModules.HrisCore),
        new(Hris.EmployeesEdit, "HRIS Employees", "Edit Employee Profiles", "Update employee personal details, BPJS/PTKP, contacts, dependents, education, and employment", ClientModules.HrisCore),
        new(Hris.EmployeesDelete, "HRIS Employees", "Delete Employees", "Soft delete employee records", ClientModules.HrisCore),
        new(Hris.MovementsView, "HRIS Career Movements", "View Career Movements", "View promotion, mutation, transfer, and contract renewal requests", ClientModules.HrisCore),
        new(Hris.MovementsCreate, "HRIS Career Movements", "Create Career Movements", "Create draft promotion/mutation requests", ClientModules.HrisCore),
        new(Hris.MovementsEdit, "HRIS Career Movements", "Edit Draft Movements", "Edit or delete draft career movements", ClientModules.HrisCore),
        new(Hris.MovementsSubmit, "HRIS Career Movements", "Submit Career Movements", "Submit draft career movements for multi-level approval", ClientModules.HrisCore),
        new(Hris.MovementsVoid, "HRIS Career Movements", "Void Approved Movements", "Void approved career movements with mandatory reason", ClientModules.HrisCore),

        new(Hris.TimeSetupView, "HRIS Time & Leave Setup", "View Time & Leave Setup", "View shifts, holiday calendars, and leave types/policies", ClientModules.HrisTimeLeave),
        new(Hris.TimeSetupManage, "HRIS Time & Leave Setup", "Manage Time & Leave Setup", "Create and edit shifts, holidays, and leave policies", ClientModules.HrisTimeLeave),
        new(Hris.AttendanceView, "HRIS Attendance", "View Daily Attendance", "View daily attendance records, clock logs, and correction requests", ClientModules.HrisTimeLeave),
        new(Hris.AttendanceClock, "HRIS Attendance", "Clock-In / Clock-Out", "Record live ESS attendance clock-in and clock-out", ClientModules.HrisTimeLeave),
        new(Hris.AttendanceCorrect, "HRIS Attendance", "Submit Attendance Corrections", "Create, submit, and void attendance correction requests", ClientModules.HrisTimeLeave),
        new(Hris.OvertimeView, "HRIS Overtime", "View Overtime Requests", "View overtime requests and hours", ClientModules.HrisTimeLeave),
        new(Hris.OvertimeCreate, "HRIS Overtime", "Create Overtime Requests", "Create and edit draft overtime requests", ClientModules.HrisTimeLeave),
        new(Hris.OvertimeSubmit, "HRIS Overtime", "Submit Overtime Requests", "Submit draft overtime requests for approval", ClientModules.HrisTimeLeave),
        new(Hris.OvertimeVoid, "HRIS Overtime", "Void Approved Overtime", "Void approved overtime requests and revert attendance hours", ClientModules.HrisTimeLeave),
        new(Hris.LeaveView, "HRIS Leave Management", "View Leave & Balances", "View leave balances, ledger history, and leave requests", ClientModules.HrisTimeLeave),
        new(Hris.LeaveCreate, "HRIS Leave Management", "Create Leave Requests", "Create and edit draft leave requests", ClientModules.HrisTimeLeave),
        new(Hris.LeaveSubmit, "HRIS Leave Management", "Submit Leave Requests", "Submit draft leave requests and reserve leave balance", ClientModules.HrisTimeLeave),
        new(Hris.LeaveVoid, "HRIS Leave Management", "Void Approved Leave", "Void approved leave requests and auto-refund leave balance", ClientModules.HrisTimeLeave),

        new(Hris.PayrollSetupView, "HRIS Payroll & Tax Setup", "View Payroll Setup", "View employee compensation, bank accounts, BPJS rates, and payroll periods", ClientModules.HrisPayroll),
        new(Hris.PayrollSetupManage, "HRIS Payroll & Tax Setup", "Manage Compensation & Periods", "Update employee salaries, BPJS config, and create payroll periods", ClientModules.HrisPayroll),
        new(Hris.PayrollRunsView, "HRIS Payroll Runs", "View Payroll Runs & Payslips", "View payroll batches and itemized PPh 21 TER / BPJS payslip breakdowns", ClientModules.HrisPayroll),
        new(Hris.PayrollRunsGenerate, "HRIS Payroll Runs", "Generate Payroll Batch", "Generate draft monthly payroll run for a company & period", ClientModules.HrisPayroll),
        new(Hris.PayrollRunsSubmit, "HRIS Payroll Runs", "Submit Payroll Run", "Submit draft payroll run for multi-level approval", ClientModules.HrisPayroll),
        new(Hris.PayrollRunsVoid, "HRIS Payroll Runs", "Void Approved Payroll Run", "Void approved payroll run and revert attendance locks & loan deductions", ClientModules.HrisPayroll),
        new(Hris.LoansView, "HRIS Employee Loans", "View Employee Loans", "View employee cash advances and installment balances", ClientModules.HrisPayroll),
        new(Hris.LoansCreate, "HRIS Employee Loans", "Create Employee Loans", "Create and edit draft loan requests", ClientModules.HrisPayroll),
        new(Hris.LoansSubmit, "HRIS Employee Loans", "Submit Employee Loans", "Submit draft loan requests for approval", ClientModules.HrisPayroll),
        new(Hris.LoansVoid, "HRIS Employee Loans", "Void Approved Loans", "Void approved employee loans", ClientModules.HrisPayroll),
        new(Hris.ExpensesView, "HRIS Travel & Expenses", "View Expense Claims", "View employee travel & expense reimbursement claims", ClientModules.HrisPayroll),
        new(Hris.ExpensesCreate, "HRIS Travel & Expenses", "Create Expense Claims", "Create draft expense claims", ClientModules.HrisPayroll),
        new(Hris.ExpensesSubmit, "HRIS Travel & Expenses", "Submit Expense Claims", "Submit draft expense claims for approval", ClientModules.HrisPayroll),
        new(Hris.ExpensesVoid, "HRIS Travel & Expenses", "Void Approved Expenses", "Void approved expense claims", ClientModules.HrisPayroll),

        new(Hris.RecruitmentView, "HRIS Recruitment & ATS", "View Recruitment & Candidates", "View job vacancies, hiring pipeline stages, and applicants", ClientModules.HrisTalent),
        new(Hris.RecruitmentManage, "HRIS Recruitment & ATS", "Manage Vacancies & Applicants", "Create job requisitions, add candidates, and move pipeline stages", ClientModules.HrisTalent),
        new(Hris.RecruitmentSubmit, "HRIS Recruitment & ATS", "Submit Job Vacancies", "Submit draft job vacancies for approval", ClientModules.HrisTalent),
        new(Hris.RecruitmentVoid, "HRIS Recruitment & ATS", "Void Approved Vacancies", "Void approved job vacancies and close hiring", ClientModules.HrisTalent),
        new(Hris.RecruitmentHire, "HRIS Recruitment & ATS", "Hire & Convert Candidate", "Convert a hired candidate directly into an active Employee profile", ClientModules.HrisTalent),
        new(Hris.PerformanceView, "HRIS Performance & KPI", "View Performance Appraisals", "View appraisal cycles, KPI goals, and weighted review scores", ClientModules.HrisTalent),
        new(Hris.PerformanceManage, "HRIS Performance & KPI", "Manage Appraisals & KPIs", "Create appraisal cycles, employee KPI plans, and scores", ClientModules.HrisTalent),
        new(Hris.PerformanceSubmit, "HRIS Performance & KPI", "Submit Appraisals", "Submit draft performance appraisals for multi-level calibration", ClientModules.HrisTalent),
        new(Hris.PerformanceVoid, "HRIS Performance & KPI", "Void Approved Appraisals", "Void finalized performance appraisals", ClientModules.HrisTalent),
        new(Hris.TrainingView, "HRIS Training & LMS", "View Training & Enrollments", "View courses, scheduled training sessions, and enrollments", ClientModules.HrisTalent),
        new(Hris.TrainingManage, "HRIS Training & LMS", "Manage Courses & Enrollments", "Create training sessions, enroll employees, and issue completion certificates", ClientModules.HrisTalent),
        new(Hris.TrainingSubmit, "HRIS Training & LMS", "Submit Training Requests", "Submit employee training enrollment requests for approval", ClientModules.HrisTalent),
        new(Hris.TrainingVoid, "HRIS Training & LMS", "Void Approved Training", "Void approved training enrollments", ClientModules.HrisTalent),
        new(Hris.DocumentsView, "HRIS Document Vault", "View Employee Documents", "View employee contracts, legal IDs, certifications, and expiry alerts", ClientModules.HrisTalent),
        new(Hris.DocumentsManage, "HRIS Document Vault", "Manage Employee Documents", "Upload, verify, and delete employee vault documents", ClientModules.HrisTalent),

        new(Hris.AnalyticsView, "HRIS Executive Analytics", "View HRIS Analytics Dashboard", "View multi-company HRIS headcount, payroll, attendance, talent, and compliance BI dashboard", ClientModules.HrisCore),
        new(Hris.BenefitsView, "HRIS Employee Benefits", "View Benefits Plans & Enrollments", "View medical, dental, wellness benefit plans and employee enrollments", ClientModules.HrisPayroll),
        new(Hris.BenefitsManage, "HRIS Employee Benefits", "Manage Benefit Plans & Enrollments", "Create benefit plans and enroll employees into coverage tiers", ClientModules.HrisPayroll),
        new(Hris.BenefitsSubmit, "HRIS Employee Benefits", "Submit Benefit Enrollments", "Submit draft benefit enrollments for approval", ClientModules.HrisPayroll),
        new(Hris.BenefitsVoid, "HRIS Employee Benefits", "Void Approved Benefits", "Void approved employee benefit enrollments", ClientModules.HrisPayroll),

        new(AuditLogs.View, "Audit Trail", "View Audit Logs", "Inspect automated entity change history and diffs", ClientModules.AuditTrail),

        new(ClientConfig.View, "Client Setup", "View Client Setup", "Inspect server client configuration, active modules, and branding", ClientModules.SystemSettings)
    ];
}
