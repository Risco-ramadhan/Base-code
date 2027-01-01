using Dapper;
using EnterpriseBase.Application.Common.Interfaces;
using EnterpriseBase.Application.Common.Settings;
using EnterpriseBase.Domain.Constants;
using EnterpriseBase.Domain.Entities;
using EnterpriseBase.Infrastructure.Persistence.Dapper;
using EnterpriseBase.Infrastructure.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace EnterpriseBase.Infrastructure.Persistence;

public sealed class DatabaseInitializer(
    IDapperUnitOfWork unitOfWork,
    DatabaseMigrationRunner migrationRunner,
    IOptions<ClientConfigurationOptions> clientOptions,
    IPasswordHasher passwordHasher,
    AttendanceRecalculationService recalcService,
    ILogger<DatabaseInitializer> logger)
{
    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        var config = clientOptions.Value;

        if (config.Database.AutoMigrateOnStartup)
        {
            logger.LogInformation("Initializing Dapper database for client [{ClientCode}] using provider [{Provider}]...",
                config.ClientCode, config.Database.Provider);
            await migrationRunner.RunMigrationsAsync(cancellationToken);
        }

        if (config.Database.AutoSeedOnStartup)
        {
            await SeedPermissionsAsync(cancellationToken);
            var menus = await SeedMenusAsync(cancellationToken);
            var roles = await SeedRolesAsync(menus, cancellationToken);
            await SeedInitialUsersAsync(config, roles, cancellationToken);
            await SeedDefaultApprovalRulesAndSamplesAsync(menus, roles, cancellationToken);
            await SeedHrisCoreAsync(config, cancellationToken);
            await SeedHrisTimeAsync(menus, roles, cancellationToken);
            await SeedHrisPayrollAsync(menus, roles, cancellationToken);
            await SeedHrisFinanceModulesAsync(menus, roles, cancellationToken);
        }
    }

    private async Task SeedPermissionsAsync(CancellationToken ct)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);

        var existingCodes = (await scope.Connection.QueryAsync<string>(
            new CommandDefinition("SELECT Code FROM AppPermissions;", transaction: scope.Transaction, cancellationToken: ct)))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        int inserted = 0;
        foreach (var def in Permissions.All)
        {
            if (existingCodes.Contains(def.Code))
                continue;

            await scope.Connection.ExecuteAsync(new CommandDefinition("""
                INSERT INTO AppPermissions (Id, Code, [Group], Name, Description, RequiredModule)
                VALUES (@Id, @Code, @Group, @Name, @Description, @RequiredModule);
                """,
                new
                {
                    Id = Guid.NewGuid(),
                    def.Code,
                    def.Group,
                    def.Name,
                    def.Description,
                    def.RequiredModule
                },
                scope.Transaction,
                cancellationToken: ct));
            inserted++;
        }

        await scope.CommitAsync(ct);
        if (inserted > 0)
            logger.LogInformation("Seeded {Count} permissions.", inserted);
    }

    private async Task<List<AppMenu>> SeedMenusAsync(CancellationToken ct)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var now = DateTime.UtcNow;

        var existingCodes = (await scope.Connection.QueryAsync<string>(
            new CommandDefinition("SELECT Code FROM AppMenus;", transaction: scope.Transaction, cancellationToken: ct)))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var defaultMenus = new List<AppMenu>
        {
            new()
            {
                Id = Guid.NewGuid(), Code = "DASHBOARD", Title = "Dashboard", SectionTitle = "OVERVIEW",
                Icon = "mdi-view-dashboard-outline", RoutePath = "/dashboard", PermissionCode = Permissions.Dashboard.View,
                SortOrder = 1, IsVisible = true, IsSystemMenu = true
            },
            new()
            {
                Id = Guid.NewGuid(), Code = "APPROVAL_INBOX", Title = "Approval Center", SectionTitle = "WORKFLOW & TRANSACTIONS",
                Icon = "mdi-checkbox-marked-circle-auto-outline", RoutePath = "/approvals",
                PermissionCode = Permissions.Approvals.ViewInbox, RequiredModule = ClientModules.ApprovalWorkflow,
                BadgeText = "INBOX", BadgeColor = "warning", SortOrder = 5, IsVisible = true, IsSystemMenu = true
            },
            new()
            {
                Id = Guid.NewGuid(), Code = "PURCHASE_REQUESTS", Title = "Purchase Requests", SectionTitle = "WORKFLOW & TRANSACTIONS",
                Icon = "mdi-file-document-check-outline", RoutePath = "/purchase-requests",
                PermissionCode = Permissions.PurchaseRequests.View, RequiredModule = ClientModules.PurchaseRequests,
                BadgeText = "2-STEP", BadgeColor = "success", SortOrder = 6, IsVisible = true, IsSystemMenu = true,
                RequiresApproval = true
            },
            new()
            {
                Id = Guid.NewGuid(), Code = "HRIS_EMPLOYEES", Title = "Employees", SectionTitle = "HRIS & ORGANIZATION",
                Icon = "mdi-badge-account-horizontal-outline", RoutePath = "/hris/employees",
                PermissionCode = Permissions.Hris.EmployeesView, RequiredModule = ClientModules.HrisCore,
                SortOrder = 7, IsVisible = true, IsSystemMenu = true
            },
            new()
            {
                Id = Guid.NewGuid(), Code = "HRIS_ORGANIZATION", Title = "Organization", SectionTitle = "HRIS & ORGANIZATION",
                Icon = "mdi-sitemap-outline", RoutePath = "/hris/organization",
                PermissionCode = Permissions.Hris.OrgView, RequiredModule = ClientModules.HrisCore,
                SortOrder = 8, IsVisible = true, IsSystemMenu = true
            },
            new()
            {
                Id = Guid.NewGuid(), Code = "HRIS_CUSTOM_FIELDS", Title = "Custom Fields", SectionTitle = "HRIS & ORGANIZATION",
                Icon = "mdi-form-textbox", RoutePath = "/hris/custom-fields",
                PermissionCode = Permissions.Hris.CustomFieldsManage, RequiredModule = ClientModules.HrisCore,
                SortOrder = 9, IsVisible = true, IsSystemMenu = true
            },
            new()
            {
                Id = Guid.NewGuid(), Code = "HRIS_DELEGATIONS", Title = "Delegations", SectionTitle = "HRIS & ORGANIZATION",
                Icon = "mdi-account-switch-outline", RoutePath = "/hris/delegations",
                PermissionCode = Permissions.Hris.DelegationsManage, RequiredModule = ClientModules.HrisCore,
                SortOrder = 9, IsVisible = true, IsSystemMenu = true
            },
            new()
            {
                Id = Guid.NewGuid(), Code = "HRIS_ATTENDANCE", Title = "Attendance", SectionTitle = "TIME & ATTENDANCE",
                Icon = "mdi-clock-check-outline", RoutePath = "/hris/attendance",
                PermissionCode = Permissions.HrisTime.TimeView, RequiredModule = ClientModules.HrisTime,
                SortOrder = 10, IsVisible = true, IsSystemMenu = true
            },
            new()
            {
                Id = Guid.NewGuid(), Code = "HRIS_SHIFTS", Title = "Shifts & Roster", SectionTitle = "TIME & ATTENDANCE",
                Icon = "mdi-calendar-clock-outline", RoutePath = "/hris/shifts",
                PermissionCode = Permissions.HrisTime.TimeView, RequiredModule = ClientModules.HrisTime,
                SortOrder = 11, IsVisible = true, IsSystemMenu = true
            },
            new()
            {
                Id = Guid.NewGuid(), Code = "HRIS_LEAVE", Title = "Leave & TOIL", SectionTitle = "TIME & ATTENDANCE",
                Icon = "mdi-calendar-account-outline", RoutePath = "/hris/leave",
                PermissionCode = Permissions.HrisTime.LeaveView, RequiredModule = ClientModules.HrisTime,
                SortOrder = 12, IsVisible = true, IsSystemMenu = true
            },
            new()
            {
                Id = Guid.NewGuid(), Code = "HRIS_OVERTIME", Title = "Overtime (SPL)", SectionTitle = "TIME & ATTENDANCE",
                Icon = "mdi-timer-plus-outline", RoutePath = "/hris/overtime",
                PermissionCode = Permissions.HrisTime.OvertimeView, RequiredModule = ClientModules.HrisTime,
                SortOrder = 13, IsVisible = true, IsSystemMenu = true
            },
            new()
            {
                Id = Guid.NewGuid(), Code = "HRIS_DEVICES", Title = "Devices & Sync", SectionTitle = "TIME & ATTENDANCE",
                Icon = "mdi-fingerprint", RoutePath = "/hris/devices",
                PermissionCode = Permissions.HrisTime.ManageDevices, RequiredModule = ClientModules.HrisTime,
                SortOrder = 14, IsVisible = true, IsSystemMenu = true
            },
            new()
            {
                Id = Guid.NewGuid(), Code = "HRIS_ATTENDANCE_CORRECTIONS", Title = "Attendance Corrections", SectionTitle = "TIME & ATTENDANCE",
                Icon = "mdi-clock-edit-outline", RoutePath = "/hris/attendance",
                PermissionCode = Permissions.HrisTime.TimeView, RequiredModule = ClientModules.HrisTime,
                SortOrder = 15, IsVisible = false, IsSystemMenu = true, RequiresApproval = true
            },
            new()
            {
                Id = Guid.NewGuid(), Code = "HRIS_LEAVE_REQUESTS", Title = "Leave Requests", SectionTitle = "TIME & ATTENDANCE",
                Icon = "mdi-calendar-check-outline", RoutePath = "/hris/leave",
                PermissionCode = Permissions.HrisTime.LeaveView, RequiredModule = ClientModules.HrisTime,
                SortOrder = 16, IsVisible = false, IsSystemMenu = true, RequiresApproval = true
            },
            new()
            {
                Id = Guid.NewGuid(), Code = "HRIS_OVERTIME_REQUESTS", Title = "Overtime Requests", SectionTitle = "TIME & ATTENDANCE",
                Icon = "mdi-timer-check-outline", RoutePath = "/hris/overtime",
                PermissionCode = Permissions.HrisTime.OvertimeView, RequiredModule = ClientModules.HrisTime,
                SortOrder = 17, IsVisible = false, IsSystemMenu = true, RequiresApproval = true
            },
            new()
            {
                Id = Guid.NewGuid(), Code = "HRIS_PAYROLL_RUNS", Title = "Payroll Runs", SectionTitle = "PAYROLL",
                Icon = "mdi-cash-multiple", RoutePath = "/hris/payroll/runs",
                PermissionCode = Permissions.HrisPayroll.View, RequiredModule = ClientModules.HrisPayroll,
                SortOrder = 18, IsVisible = true, IsSystemMenu = true, RequiresApproval = true
            },
            new()
            {
                Id = Guid.NewGuid(), Code = "HRIS_PAYROLL_COMP", Title = "Compensation", SectionTitle = "PAYROLL",
                Icon = "mdi-wallet-outline", RoutePath = "/hris/payroll/compensation",
                PermissionCode = Permissions.HrisPayroll.ManageCompensation, RequiredModule = ClientModules.HrisPayroll,
                SortOrder = 19, IsVisible = true, IsSystemMenu = true
            },
            new()
            {
                Id = Guid.NewGuid(), Code = "HRIS_PAYROLL_SETUP", Title = "Payroll Setup", SectionTitle = "PAYROLL",
                Icon = "mdi-calculator-variant-outline", RoutePath = "/hris/payroll/setup",
                PermissionCode = Permissions.HrisPayroll.View, RequiredModule = ClientModules.HrisPayroll,
                SortOrder = 20, IsVisible = true, IsSystemMenu = true
            },
            new()
            {
                Id = Guid.NewGuid(), Code = "HRIS_MY_PAYSLIPS", Title = "My Payslips", SectionTitle = "PAYROLL",
                Icon = "mdi-file-account-outline", RoutePath = "/hris/payroll/my-payslips",
                PermissionCode = Permissions.HrisPayroll.ViewOwnPayslip, RequiredModule = ClientModules.HrisPayroll,
                SortOrder = 21, IsVisible = true, IsSystemMenu = true
            },
            new()
            {
                Id = Guid.NewGuid(), Code = "HRIS_REIMBURSEMENTS", Title = "Reimbursements", SectionTitle = "FINANCE & BENEFITS",
                Icon = "mdi-receipt-text-outline", RoutePath = "/hris/reimbursements",
                PermissionCode = Permissions.HrisReimbursement.View, RequiredModule = ClientModules.HrisReimbursement,
                SortOrder = 22, IsVisible = true, IsSystemMenu = true
            },
            new()
            {
                Id = Guid.NewGuid(), Code = "HRIS_LOANS", Title = "Loans & Kasbon", SectionTitle = "FINANCE & BENEFITS",
                Icon = "mdi-bank-transfer", RoutePath = "/hris/loans",
                PermissionCode = Permissions.HrisLoans.View, RequiredModule = ClientModules.HrisLoans,
                SortOrder = 23, IsVisible = true, IsSystemMenu = true
            },
            new()
            {
                Id = Guid.NewGuid(), Code = "HRIS_REIMBURSEMENT_CLAIMS", Title = "Reimbursement Claims", SectionTitle = "FINANCE & BENEFITS",
                Icon = "mdi-receipt-text-check-outline", RoutePath = "/hris/reimbursements",
                PermissionCode = Permissions.HrisReimbursement.View, RequiredModule = ClientModules.HrisReimbursement,
                SortOrder = 24, IsVisible = false, IsSystemMenu = true, RequiresApproval = true
            },
            new()
            {
                Id = Guid.NewGuid(), Code = "HRIS_LOAN_REQUESTS", Title = "Loan Requests", SectionTitle = "FINANCE & BENEFITS",
                Icon = "mdi-cash-fast", RoutePath = "/hris/loans",
                PermissionCode = Permissions.HrisLoans.View, RequiredModule = ClientModules.HrisLoans,
                SortOrder = 25, IsVisible = false, IsSystemMenu = true, RequiresApproval = true
            },
            new()
            {
                Id = Guid.NewGuid(), Code = "USERS", Title = "Users", SectionTitle = "IDENTITY & ACCESS",
                Icon = "mdi-account-group-outline", RoutePath = "/users", PermissionCode = Permissions.Users.View,
                RequiredModule = ClientModules.UserManagement, SortOrder = 10, IsVisible = true, IsSystemMenu = true
            },
            new()
            {
                Id = Guid.NewGuid(), Code = "ROLES", Title = "Roles & Permissions", SectionTitle = "IDENTITY & ACCESS",
                Icon = "mdi-shield-account-outline", RoutePath = "/roles", PermissionCode = Permissions.Roles.View,
                RequiredModule = ClientModules.RolePermissionManagement, BadgeText = "RBAC", BadgeColor = "primary",
                SortOrder = 20, IsVisible = true, IsSystemMenu = true
            },
            new()
            {
                Id = Guid.NewGuid(), Code = "MENUS", Title = "Menu Management", SectionTitle = "SYSTEM & PLATFORM",
                Icon = "mdi-file-tree-outline", RoutePath = "/menus", PermissionCode = Permissions.Menus.View,
                RequiredModule = ClientModules.MenuManagement, SortOrder = 30, IsVisible = true, IsSystemMenu = true
            },
            new()
            {
                Id = Guid.NewGuid(), Code = "AUDIT_LOGS", Title = "Audit Trail", SectionTitle = "SYSTEM & PLATFORM",
                Icon = "mdi-history", RoutePath = "/audit-logs", PermissionCode = Permissions.AuditLogs.View,
                RequiredModule = ClientModules.AuditTrail, SortOrder = 40, IsVisible = true, IsSystemMenu = true
            },
            new()
            {
                Id = Guid.NewGuid(), Code = "CLIENT_PROFILE", Title = "Client Server Setup", SectionTitle = "SYSTEM & PLATFORM",
                Icon = "mdi-server-security", RoutePath = "/client-profile", PermissionCode = Permissions.ClientConfig.View,
                RequiredModule = ClientModules.SystemSettings, BadgeText = "CONFIG", BadgeColor = "info",
                SortOrder = 50, IsVisible = true, IsSystemMenu = true
            }
        };

        int inserted = 0;
        foreach (var menu in defaultMenus)
        {
            if (existingCodes.Contains(menu.Code))
                continue;

            await scope.Connection.ExecuteAsync(new CommandDefinition("""
                INSERT INTO AppMenus
                    (Id, ParentId, Code, Title, SectionTitle, Icon, RoutePath, PermissionCode, RequiredModule,
                     BadgeText, BadgeColor, SortOrder, IsVisible, IsSystemMenu, RequiresApproval,
                     CreatedAt, CreatedBy, IsDeleted)
                VALUES
                    (@Id, @ParentId, @Code, @Title, @SectionTitle, @Icon, @RoutePath, @PermissionCode, @RequiredModule,
                     @BadgeText, @BadgeColor, @SortOrder, @IsVisible, @IsSystemMenu, @RequiresApproval,
                     @Now, 'SYSTEM', 0);
                """,
                new
                {
                    menu.Id,
                    menu.ParentId,
                    menu.Code,
                    menu.Title,
                    menu.SectionTitle,
                    menu.Icon,
                    menu.RoutePath,
                    menu.PermissionCode,
                    menu.RequiredModule,
                    menu.BadgeText,
                    menu.BadgeColor,
                    menu.SortOrder,
                    menu.IsVisible,
                    menu.IsSystemMenu,
                    menu.RequiresApproval,
                    Now = now
                },
                scope.Transaction,
                cancellationToken: ct));
            inserted++;
        }

        var activeMenus = (await scope.Connection.QueryAsync<AppMenu>(
            new CommandDefinition("SELECT * FROM AppMenus WHERE IsDeleted = 0 ORDER BY SortOrder ASC;",
                transaction: scope.Transaction, cancellationToken: ct))).ToList();

        await scope.CommitAsync(ct);
        if (inserted > 0)
            logger.LogInformation("Seeded {Count} navigation menus.", inserted);

        return activeMenus;
    }

    private async Task<Dictionary<string, AppRole>> SeedRolesAsync(List<AppMenu> menus, CancellationToken ct)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var now = DateTime.UtcNow;

        var allPermissions = (await scope.Connection.QueryAsync<AppPermission>(
            new CommandDefinition("SELECT * FROM AppPermissions;", transaction: scope.Transaction, cancellationToken: ct))).ToList();

        var existingRoles = (await scope.Connection.QueryAsync<AppRole>(
            new CommandDefinition("SELECT * FROM AppRoles WHERE IsDeleted = 0;", transaction: scope.Transaction, cancellationToken: ct)))
            .ToDictionary(r => r.Code, StringComparer.OrdinalIgnoreCase);

        async Task<AppRole> EnsureRoleAsync(string code, string name, string desc, string color, bool isSystem, bool isDefault, string dataScope)
        {
            if (existingRoles.TryGetValue(code, out var found))
                return found;

            var role = new AppRole
            {
                Id = Guid.NewGuid(),
                Code = code,
                Name = name,
                Description = desc,
                AccentColor = color,
                DataScope = dataScope,
                IsSystemRole = isSystem,
                IsDefault = isDefault,
                CreatedAt = now,
                CreatedBy = "SYSTEM"
            };

            await scope.Connection.ExecuteAsync(new CommandDefinition("""
                INSERT INTO AppRoles
                    (Id, Code, Name, Description, AccentColor, DataScope, IsSystemRole, IsDefault, CreatedAt, CreatedBy, IsDeleted)
                VALUES
                    (@Id, @Code, @Name, @Description, @AccentColor, @DataScope, @IsSystemRole, @IsDefault, @CreatedAt, @CreatedBy, 0);
                """, role, scope.Transaction, cancellationToken: ct));

            existingRoles[code] = role;
            return role;
        }

        var superAdminRole = await EnsureRoleAsync("SUPER_ADMIN", "Super Administrator",
            "Unrestricted platform administrator with full RBAC, menu, approval, audit, and system access.",
            "#1E3A5F", true, false, RoleDataScopes.All);

        var adminRole = await EnsureRoleAsync("ADMIN", "Tenant Admin",
            "Operational administrator managing users, HR records, Step-1 approvals, and activity logs.",
            "#0369A1", true, false, RoleDataScopes.All);

        var staffRole = await EnsureRoleAsync("STAFF", "Standard Staff",
            "Standard employee with self-service profile visibility and document submission rights.",
            "#15803D", false, true, RoleDataScopes.SelfOnly);

        var existingRolePerms = (await scope.Connection.QueryAsync<(Guid RoleId, Guid PermissionId)>(
            new CommandDefinition("SELECT RoleId, PermissionId FROM AppRolePermissions;", transaction: scope.Transaction, cancellationToken: ct)))
            .ToHashSet();

        var existingRoleMenus = (await scope.Connection.QueryAsync<(Guid RoleId, Guid MenuId)>(
            new CommandDefinition("SELECT RoleId, MenuId FROM AppRoleMenus;", transaction: scope.Transaction, cancellationToken: ct)))
            .ToHashSet();

        async Task GrantPermissionAsync(Guid roleId, Guid permId)
        {
            if (!existingRolePerms.Add((roleId, permId)))
                return;
            await scope.Connection.ExecuteAsync(new CommandDefinition(
                "INSERT INTO AppRolePermissions (RoleId, PermissionId) VALUES (@RoleId, @PermId);",
                new { RoleId = roleId, PermId = permId }, scope.Transaction, cancellationToken: ct));
        }

        async Task GrantMenuAsync(Guid roleId, Guid menuId)
        {
            if (!existingRoleMenus.Add((roleId, menuId)))
                return;
            await scope.Connection.ExecuteAsync(new CommandDefinition(
                "INSERT INTO AppRoleMenus (RoleId, MenuId) VALUES (@RoleId, @MenuId);",
                new { RoleId = roleId, MenuId = menuId }, scope.Transaction, cancellationToken: ct));
        }

        // SUPER_ADMIN receives everything
        foreach (var p in allPermissions) await GrantPermissionAsync(superAdminRole.Id, p.Id);
        foreach (var m in menus) await GrantMenuAsync(superAdminRole.Id, m.Id);

        // ADMIN core + workflow access
        var adminPermCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            Permissions.Dashboard.View,
            Permissions.Users.View, Permissions.Users.Create, Permissions.Users.Edit, Permissions.Users.AssignRoles,
            Permissions.Roles.View,
            Permissions.Approvals.ViewInbox, Permissions.Approvals.Act,
            Permissions.PurchaseRequests.View, Permissions.PurchaseRequests.Create, Permissions.PurchaseRequests.Edit,
            Permissions.PurchaseRequests.Delete, Permissions.PurchaseRequests.Submit, Permissions.PurchaseRequests.Void,
            Permissions.Hris.OrgView, Permissions.Hris.OrgManage,
            Permissions.Hris.EmployeesView, Permissions.Hris.EmployeesCreate, Permissions.Hris.EmployeesEdit,
            Permissions.Hris.EmployeesManageAssignments, Permissions.Hris.DelegationsManage,
            Permissions.HrisTime.TimeView, Permissions.HrisTime.ManageShifts, Permissions.HrisTime.ManageAttendance,
            Permissions.HrisTime.LockAttendance, Permissions.HrisTime.ManageDevices,
            Permissions.HrisTime.LeaveView, Permissions.HrisTime.LeaveRequest, Permissions.HrisTime.LeaveManagePolicies, Permissions.HrisTime.LeaveAdjustBalance,
            Permissions.HrisTime.OvertimeView, Permissions.HrisTime.OvertimeRequest, Permissions.HrisTime.OvertimeManagePolicies,
            Permissions.HrisPayroll.View, Permissions.HrisPayroll.ManageComponents, Permissions.HrisPayroll.ManageStatutory,
            Permissions.HrisPayroll.ManageCompensation, Permissions.HrisPayroll.ProcessRun, Permissions.HrisPayroll.SubmitRun,
            Permissions.HrisPayroll.LockRun, Permissions.HrisPayroll.VoidRun, Permissions.HrisPayroll.ExportDisbursement,
            Permissions.HrisPayroll.ViewOwnPayslip,
            Permissions.HrisReimbursement.View, Permissions.HrisReimbursement.Submit, Permissions.HrisReimbursement.ManagePolicies, Permissions.HrisReimbursement.Disburse,
            Permissions.HrisLoans.View, Permissions.HrisLoans.Request, Permissions.HrisLoans.ManagePolicies, Permissions.HrisLoans.Disburse,
            Permissions.AuditLogs.View,
            Permissions.ClientConfig.View
        };
        foreach (var p in allPermissions.Where(x => adminPermCodes.Contains(x.Code)))
            await GrantPermissionAsync(adminRole.Id, p.Id);

        var adminMenuCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "DASHBOARD", "APPROVAL_INBOX", "PURCHASE_REQUESTS",
            "HRIS_EMPLOYEES", "HRIS_ORGANIZATION", "HRIS_DELEGATIONS",
            "HRIS_ATTENDANCE", "HRIS_SHIFTS", "HRIS_LEAVE", "HRIS_OVERTIME", "HRIS_DEVICES",
            "HRIS_PAYROLL_RUNS", "HRIS_PAYROLL_COMP", "HRIS_PAYROLL_SETUP", "HRIS_MY_PAYSLIPS",
            "HRIS_REIMBURSEMENTS", "HRIS_LOANS",
            "USERS", "ROLES", "AUDIT_LOGS", "CLIENT_PROFILE"
        };
        foreach (var m in menus.Where(x => adminMenuCodes.Contains(x.Code)))
            await GrantMenuAsync(adminRole.Id, m.Id);

        // STAFF standard access
        var staffPermCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            Permissions.Dashboard.View,
            Permissions.Users.View,
            Permissions.Approvals.ViewInbox,
            Permissions.PurchaseRequests.View, Permissions.PurchaseRequests.Create,
            Permissions.PurchaseRequests.Edit, Permissions.PurchaseRequests.Delete, Permissions.PurchaseRequests.Submit,
            Permissions.Hris.EmployeesView, Permissions.Hris.OrgView,
            Permissions.HrisTime.TimeView, Permissions.HrisTime.LeaveView, Permissions.HrisTime.LeaveRequest,
            Permissions.HrisTime.OvertimeView, Permissions.HrisTime.OvertimeRequest,
            Permissions.HrisPayroll.ViewOwnPayslip,
            Permissions.HrisReimbursement.View, Permissions.HrisReimbursement.Submit,
            Permissions.HrisLoans.View, Permissions.HrisLoans.Request
        };
        foreach (var p in allPermissions.Where(x => staffPermCodes.Contains(x.Code)))
            await GrantPermissionAsync(staffRole.Id, p.Id);

        var staffMenuCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "DASHBOARD", "APPROVAL_INBOX", "PURCHASE_REQUESTS",
            "HRIS_EMPLOYEES", "HRIS_ORGANIZATION",
            "HRIS_ATTENDANCE", "HRIS_SHIFTS", "HRIS_LEAVE", "HRIS_OVERTIME",
            "HRIS_MY_PAYSLIPS", "HRIS_REIMBURSEMENTS", "HRIS_LOANS",
            "USERS"
        };
        foreach (var m in menus.Where(x => staffMenuCodes.Contains(x.Code)))
            await GrantMenuAsync(staffRole.Id, m.Id);

        await scope.CommitAsync(ct);
        return existingRoles;
    }

    private async Task SeedInitialUsersAsync(
        ClientConfigurationOptions config,
        Dictionary<string, AppRole> roles,
        CancellationToken ct)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var now = DateTime.UtcNow;

        var existingCount = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM AppUsers WHERE Email = @Email OR Username = @Username;",
            new { config.InitialSuperAdmin.Email, config.InitialSuperAdmin.Username },
            scope.Transaction,
            cancellationToken: ct));

        if (existingCount > 0)
        {
            await scope.CommitAsync(ct);
            return;
        }

        async Task InsertUserAsync(string username, string email, string fullName, string jobTitle, string phone, string password, bool isSystem, Guid roleId)
        {
            var userId = Guid.NewGuid();
            await scope.Connection.ExecuteAsync(new CommandDefinition("""
                INSERT INTO AppUsers
                    (Id, Username, Email, PasswordHash, FullName, JobTitle, PhoneNumber,
                     IsActive, IsSystemUser, CreatedAt, CreatedBy, IsDeleted)
                VALUES
                    (@Id, @Username, @Email, @PasswordHash, @FullName, @JobTitle, @PhoneNumber,
                     1, @IsSystemUser, @Now, 'SYSTEM', 0);
                """,
                new
                {
                    Id = userId,
                    Username = username,
                    Email = email,
                    PasswordHash = passwordHasher.HashPassword(password),
                    FullName = fullName,
                    JobTitle = jobTitle,
                    PhoneNumber = phone,
                    IsSystemUser = isSystem,
                    Now = now
                },
                scope.Transaction,
                cancellationToken: ct));

            await scope.Connection.ExecuteAsync(new CommandDefinition(
                "INSERT INTO AppUserRoles (UserId, RoleId) VALUES (@UserId, @RoleId);",
                new { UserId = userId, RoleId = roleId },
                scope.Transaction,
                cancellationToken: ct));
        }

        await InsertUserAsync(
            config.InitialSuperAdmin.Username,
            config.InitialSuperAdmin.Email,
            config.InitialSuperAdmin.FullName,
            "Platform Architect",
            "+62 812-0000-0001",
            config.InitialSuperAdmin.Password,
            true,
            roles["SUPER_ADMIN"].Id);

        await InsertUserAsync(
            "ops.admin",
            "manager@materio.local",
            "Nadia Kusuma",
            "Operations Admin",
            "+62 812-0000-0002",
            "Manager123!",
            false,
            roles["ADMIN"].Id);

        await InsertUserAsync(
            "budi.staff",
            "staff@materio.local",
            "Budi Santoso",
            "Business Analyst",
            "+62 812-0000-0003",
            "Staff123!",
            false,
            roles["STAFF"].Id);

        await scope.CommitAsync(ct);
        logger.LogInformation("Seeded initial SuperAdmin [{Email}] and sample RBAC users.", config.InitialSuperAdmin.Email);
    }

    private async Task SeedDefaultApprovalRulesAndSamplesAsync(
        List<AppMenu> menus,
        Dictionary<string, AppRole> roles,
        CancellationToken ct)
    {
        var prMenu = menus.FirstOrDefault(m => m.Code == "PURCHASE_REQUESTS");
        if (prMenu is null)
            return;

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);

        var stepCount = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM MenuApprovalSteps WHERE MenuId = @MenuId;",
            new { MenuId = prMenu.Id },
            scope.Transaction,
            cancellationToken: ct));

        if (stepCount == 0)
        {
            await scope.Connection.ExecuteAsync(new CommandDefinition(
                "UPDATE AppMenus SET RequiresApproval = 1 WHERE Id = @MenuId;",
                new { MenuId = prMenu.Id },
                scope.Transaction,
                cancellationToken: ct));

            await scope.Connection.ExecuteAsync(new CommandDefinition("""
                INSERT INTO MenuApprovalSteps (Id, MenuId, StepOrder, StepName, ApproverRoleId, ApproverUserId, IsMandatory)
                VALUES
                    (@Id1, @MenuId, 1, 'Operational Admin Verification', @AdminRoleId, NULL, 1),
                    (@Id2, @MenuId, 2, 'Executive Final Approval', @SuperAdminRoleId, NULL, 1);
                """,
                new
                {
                    Id1 = Guid.NewGuid(),
                    Id2 = Guid.NewGuid(),
                    MenuId = prMenu.Id,
                    AdminRoleId = roles["ADMIN"].Id,
                    SuperAdminRoleId = roles["SUPER_ADMIN"].Id
                },
                scope.Transaction,
                cancellationToken: ct));

            logger.LogInformation("Seeded 2-step approval rule on PURCHASE_REQUESTS menu.");
        }

        var prExists = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM PurchaseRequests;", transaction: scope.Transaction, cancellationToken: ct));

        if (prExists > 0)
        {
            await scope.CommitAsync(ct);
            return;
        }

        var users = (await scope.Connection.QueryAsync<AppUser>(new CommandDefinition(
            "SELECT * FROM AppUsers WHERE IsDeleted = 0;", transaction: scope.Transaction, cancellationToken: ct))).ToList();
        var staffUser = users.FirstOrDefault(u => u.Username == "budi.staff") ?? users.First();
        var adminUser = users.FirstOrDefault(u => u.Username == "ops.admin") ?? staffUser;
        var superAdmin = users.FirstOrDefault(u => u.IsSystemUser) ?? staffUser;
        var now = DateTime.UtcNow;

        async Task InsertPrAsync(
            Guid prId, string docNo, string title, string dept, string vendor, decimal total, string ccy, string notes,
            ApprovalStatus status, int curStep, int totalSteps, Guid? instId, DateTime? submittedAt, string? submittedBy,
            DateTime? finalizedAt, string? finalizedBy, string? remarks, DateTime createdAt, string createdBy)
        {
            await scope.Connection.ExecuteAsync(new CommandDefinition("""
                INSERT INTO PurchaseRequests
                    (Id, DocumentNumber, Title, Department, VendorName, TotalAmount, Currency, Notes,
                     ApprovalStatus, CurrentStepOrder, TotalSteps, ApprovalInstanceId,
                     SubmittedAt, SubmittedBy, FinalizedAt, FinalizedBy, StatusRemarks,
                     CreatedAt, CreatedBy, IsDeleted)
                VALUES
                    (@Id, @DocumentNumber, @Title, @Department, @VendorName, @TotalAmount, @Currency, @Notes,
                     @Status, @CurrentStepOrder, @TotalSteps, @ApprovalInstanceId,
                     @SubmittedAt, @SubmittedBy, @FinalizedAt, @FinalizedBy, @StatusRemarks,
                     @CreatedAt, @CreatedBy, 0);
                """,
                new
                {
                    Id = prId, DocumentNumber = docNo, Title = title, Department = dept, VendorName = vendor,
                    TotalAmount = total, Currency = ccy, Notes = notes,
                    Status = (int)status, CurrentStepOrder = curStep, TotalSteps = totalSteps, ApprovalInstanceId = instId,
                    SubmittedAt = submittedAt, SubmittedBy = submittedBy, FinalizedAt = finalizedAt, FinalizedBy = finalizedBy,
                    StatusRemarks = remarks, CreatedAt = createdAt, CreatedBy = createdBy
                },
                scope.Transaction,
                cancellationToken: ct));
        }

        async Task InsertInstanceAsync(
            Guid instId, Guid prId, string docNo, string title, string dept, string vendor, decimal total,
            ApprovalStatus status, int curStep, int totalSteps, DateTime reqAt, DateTime? compAt, string? compBy, string? finalRemarks)
        {
            await scope.Connection.ExecuteAsync(new CommandDefinition("""
                INSERT INTO ApprovalInstances
                    (Id, MenuCode, MenuTitle, EntityName, EntityId, DocumentNumber, DocumentTitle, DocumentSummary, RoutePath,
                     Status, CurrentStepOrder, TotalSteps, RequestedByUserId, RequestedByName, RequestedAt,
                     CompletedAt, CompletedByName, FinalRemarks, CreatedAt, CreatedBy, IsDeleted)
                VALUES
                    (@Id, @MenuCode, @MenuTitle, 'PurchaseRequest', @EntityId, @DocumentNumber, @DocumentTitle, @Summary, @RoutePath,
                     @Status, @CurStep, @TotalSteps, @ReqById, @ReqByName, @ReqAt,
                     @CompAt, @CompBy, @FinalRemarks, @ReqAt, @ReqByName, 0);
                """,
                new
                {
                    Id = instId, MenuCode = prMenu.Code, MenuTitle = prMenu.Title, EntityId = prId,
                    DocumentNumber = docNo, DocumentTitle = title,
                    Summary = $"{dept} • Vendor: {vendor} • IDR {total:N0}",
                    prMenu.RoutePath, Status = (int)status, CurStep = curStep, TotalSteps = totalSteps,
                    ReqById = staffUser.Id, ReqByName = staffUser.FullName, ReqAt = reqAt,
                    CompAt = compAt, CompBy = compBy, FinalRemarks = finalRemarks
                },
                scope.Transaction,
                cancellationToken: ct));
        }

        async Task InsertStepAsync(Guid instId, int order, string stepName, string roleCode, ApprovalStatus stepStatus,
            Guid? actorId = null, string? actorName = null, DateTime? actionAt = null, string? comments = null)
        {
            var role = roles[roleCode];
            await scope.Connection.ExecuteAsync(new CommandDefinition("""
                INSERT INTO ApprovalInstanceSteps
                    (Id, ApprovalInstanceId, StepOrder, StepName, ApproverRoleId, ApproverRoleCode, ApproverRoleName,
                     ApproverUserId, ApproverUserName, StepStatus, ActionByUserId, ActionByName, ActionAt, Comments)
                VALUES
                    (@Id, @InstanceId, @StepOrder, @StepName, @RoleId, @RoleCode, @RoleName,
                     NULL, NULL, @StepStatus, @ActorId, @ActorName, @ActionAt, @Comments);
                """,
                new
                {
                    Id = Guid.NewGuid(), InstanceId = instId, StepOrder = order, StepName = stepName,
                    RoleId = role.Id, RoleCode = role.Code, RoleName = role.Name,
                    StepStatus = (int)stepStatus, ActorId = actorId, ActorName = actorName, ActionAt = actionAt, Comments = comments
                },
                scope.Transaction,
                cancellationToken: ct));
        }

        async Task InsertLogAsync(Guid instId, int? stepOrder, string actionType, ApprovalStatus fromStatus, ApprovalStatus toStatus,
            AppUser actor, string? comments, DateTime createdAt)
        {
            await scope.Connection.ExecuteAsync(new CommandDefinition("""
                INSERT INTO ApprovalActionLogs
                    (Id, ApprovalInstanceId, StepOrder, ActionType, FromStatus, ToStatus, ActorUserId, ActorName, Comments, CreatedAt)
                VALUES
                    (@Id, @InstanceId, @StepOrder, @ActionType, @FromStatus, @ToStatus, @ActorId, @ActorName, @Comments, @CreatedAt);
                """,
                new
                {
                    Id = Guid.NewGuid(), InstanceId = instId, StepOrder = stepOrder, ActionType = actionType,
                    FromStatus = (int)fromStatus, ToStatus = (int)toStatus,
                    ActorId = actor.Id, ActorName = actor.FullName, Comments = comments, CreatedAt = createdAt
                },
                scope.Transaction,
                cancellationToken: ct));
        }

        // 1. DRAFT
        await InsertPrAsync(Guid.NewGuid(), "PR-202611-0001", "Q4 Workstation Monitors (10 Units)",
            "Engineering", "PT Solusi Hardware Prima", 32500000m, "IDR",
            "Still verifying final quotation before submitting.", ApprovalStatus.Draft, 0, 0, null,
            null, null, null, null, null, now.AddHours(-5), staffUser.Username);

        // 2. PENDING (Step 1 of 2)
        var prPendingId = Guid.NewGuid();
        var instPendingId = Guid.NewGuid();
        await InsertPrAsync(prPendingId, "PR-202611-0002", "Annual Cloud Infrastructure Renewal",
            "IT Infrastructure", "CloudScale Indonesia", 148000000m, "IDR",
            "Production SQL & Kubernetes cluster renewal for 12 months.", ApprovalStatus.Pending, 1, 2, instPendingId,
            now.AddHours(-4), staffUser.FullName, null, null, null, now.AddHours(-4), staffUser.Username);
        await InsertInstanceAsync(instPendingId, prPendingId, "PR-202611-0002", "Annual Cloud Infrastructure Renewal",
            "IT Infrastructure", "CloudScale Indonesia", 148000000m, ApprovalStatus.Pending, 1, 2, now.AddHours(-4), null, null, null);
        await InsertStepAsync(instPendingId, 1, "Operational Admin Verification", "ADMIN", ApprovalStatus.Pending);
        await InsertStepAsync(instPendingId, 2, "Executive Final Approval", "SUPER_ADMIN", ApprovalStatus.Pending);
        await InsertLogAsync(instPendingId, 1, "SUBMIT", ApprovalStatus.Draft, ApprovalStatus.Pending, staffUser, "Submitted for 2-level approval.", now.AddHours(-4));

        // 3. APPROVED
        var prApprovedId = Guid.NewGuid();
        var instApprovedId = Guid.NewGuid();
        await InsertPrAsync(prApprovedId, "PR-202611-0003", "Enterprise Security Audit & Pentest",
            "Information Security", "CyberGuard Advisory", 75000000m, "IDR",
            "ISO 27001 pre-assessment scope.", ApprovalStatus.Approved, 2, 2, instApprovedId,
            now.AddDays(-2), staffUser.FullName, now.AddDays(-1), superAdmin.FullName, "Approved for Q4 security roadmap.",
            now.AddDays(-2), staffUser.Username);
        await InsertInstanceAsync(instApprovedId, prApprovedId, "PR-202611-0003", "Enterprise Security Audit & Pentest",
            "Information Security", "CyberGuard Advisory", 75000000m, ApprovalStatus.Approved, 2, 2, now.AddDays(-2),
            now.AddDays(-1), superAdmin.FullName, "Approved for Q4 security roadmap.");
        await InsertStepAsync(instApprovedId, 1, "Operational Admin Verification", "ADMIN", ApprovalStatus.Approved, adminUser.Id, adminUser.FullName, now.AddDays(-1).AddHours(-6), "Budget verified.");
        await InsertStepAsync(instApprovedId, 2, "Executive Final Approval", "SUPER_ADMIN", ApprovalStatus.Approved, superAdmin.Id, superAdmin.FullName, now.AddDays(-1), "Approved for Q4 security roadmap.");
        await InsertLogAsync(instApprovedId, 1, "SUBMIT", ApprovalStatus.Draft, ApprovalStatus.Pending, staffUser, "Submitted for approval.", now.AddDays(-2));
        await InsertLogAsync(instApprovedId, 1, "APPROVE_STEP", ApprovalStatus.Pending, ApprovalStatus.Pending, adminUser, "Budget verified.", now.AddDays(-1).AddHours(-6));
        await InsertLogAsync(instApprovedId, 2, "APPROVE_FINAL", ApprovalStatus.Pending, ApprovalStatus.Approved, superAdmin, "Approved for Q4 security roadmap.", now.AddDays(-1));

        // 4. REJECTED
        var prRejectedId = Guid.NewGuid();
        var instRejectedId = Guid.NewGuid();
        var rejectRemarks = "Exceeds Q4 GA budget cap; please propose in FY2027 budget.";
        await InsertPrAsync(prRejectedId, "PR-202611-0004", "Unbudgeted Office Espresso Machine Upgrade",
            "General Affairs", "Kopi Nusantara Tech", 42000000m, "IDR",
            "Pantry lounge upgrade request.", ApprovalStatus.Rejected, 1, 2, instRejectedId,
            now.AddDays(-3), staffUser.FullName, now.AddDays(-3).AddHours(3), adminUser.FullName, rejectRemarks,
            now.AddDays(-3), staffUser.Username);
        await InsertInstanceAsync(instRejectedId, prRejectedId, "PR-202611-0004", "Unbudgeted Office Espresso Machine Upgrade",
            "General Affairs", "Kopi Nusantara Tech", 42000000m, ApprovalStatus.Rejected, 1, 2, now.AddDays(-3),
            now.AddDays(-3).AddHours(3), adminUser.FullName, rejectRemarks);
        await InsertStepAsync(instRejectedId, 1, "Operational Admin Verification", "ADMIN", ApprovalStatus.Rejected, adminUser.Id, adminUser.FullName, now.AddDays(-3).AddHours(3), rejectRemarks);
        await InsertStepAsync(instRejectedId, 2, "Executive Final Approval", "SUPER_ADMIN", ApprovalStatus.Pending);
        await InsertLogAsync(instRejectedId, 1, "SUBMIT", ApprovalStatus.Draft, ApprovalStatus.Pending, staffUser, "Submitted for approval.", now.AddDays(-3));
        await InsertLogAsync(instRejectedId, 1, "REJECT", ApprovalStatus.Pending, ApprovalStatus.Rejected, adminUser, rejectRemarks, now.AddDays(-3).AddHours(3));

        // 5. VOID
        var prVoidId = Guid.NewGuid();
        var instVoidId = Guid.NewGuid();
        var voidRemarks = "Voided: vendor contract cancelled after internal migration.";
        await InsertPrAsync(prVoidId, "PR-202611-0005", "Legacy CRM Seat Licenses (25 Users)",
            "Sales Operations", "GlobalSoft Reseller", 55000000m, "IDR",
            "Voided because company migrated to internal ERP CRM.", ApprovalStatus.Void, 2, 2, instVoidId,
            now.AddDays(-5), staffUser.FullName, now.AddDays(-4), superAdmin.FullName, voidRemarks,
            now.AddDays(-5), staffUser.Username);
        await InsertInstanceAsync(instVoidId, prVoidId, "PR-202611-0005", "Legacy CRM Seat Licenses (25 Users)",
            "Sales Operations", "GlobalSoft Reseller", 55000000m, ApprovalStatus.Void, 2, 2, now.AddDays(-5),
            now.AddDays(-4), superAdmin.FullName, voidRemarks);
        await InsertStepAsync(instVoidId, 1, "Operational Admin Verification", "ADMIN", ApprovalStatus.Approved, adminUser.Id, adminUser.FullName, now.AddDays(-5).AddHours(2), "Verified.");
        await InsertStepAsync(instVoidId, 2, "Executive Final Approval", "SUPER_ADMIN", ApprovalStatus.Approved, superAdmin.Id, superAdmin.FullName, now.AddDays(-5).AddHours(4), "Approved.");
        await InsertLogAsync(instVoidId, 1, "SUBMIT", ApprovalStatus.Draft, ApprovalStatus.Pending, staffUser, "Submitted.", now.AddDays(-5));
        await InsertLogAsync(instVoidId, 2, "APPROVE_FINAL", ApprovalStatus.Pending, ApprovalStatus.Approved, superAdmin, "Approved.", now.AddDays(-5).AddHours(4));
        await InsertLogAsync(instVoidId, null, "VOID", ApprovalStatus.Approved, ApprovalStatus.Void, superAdmin, voidRemarks, now.AddDays(-4));

        await scope.CommitAsync(ct);
        logger.LogInformation("Seeded 5 sample Purchase Requests demonstrating Draft, Pending, Approved, Rejected, and Void lifecycles.");
    }

    private async Task SeedHrisCoreAsync(ClientConfigurationOptions config, CancellationToken ct)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);

        // Ensure existing STAFF role defaults to SelfOnly if migrated from 0001
        await scope.Connection.ExecuteAsync(new CommandDefinition(
            "UPDATE AppRoles SET DataScope = @Scope WHERE Code = 'STAFF' AND DataScope = 'All';",
            new { Scope = RoleDataScopes.SelfOnly }, scope.Transaction, cancellationToken: ct));

        var hasEntities = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM HrisLegalEntities WHERE IsDeleted = 0;",
            transaction: scope.Transaction, cancellationToken: ct));
        if (hasEntities > 0)
        {
            await scope.CommitAsync(ct);
            return;
        }

        var now = DateTime.UtcNow;
        var today = DateOnly.FromDateTime(now);

        // 1. Legal Entity
        var legalEntityId = Guid.NewGuid();
        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO HrisLegalEntities (Id, Code, Name, TaxId, Address, IsDefault, IsActive, CreatedAt, CreatedBy, IsDeleted)
            VALUES (@Id, @Code, @Name, @TaxId, @Address, 1, 1, @Now, 'SYSTEM', 0);
            """,
            new
            {
                Id = legalEntityId,
                Code = config.ClientCode,
                Name = config.ClientName,
                TaxId = "01.234.567.8-012.000",
                Address = "Jl. Jenderal Sudirman Kav. 52-53, Jakarta Selatan",
                Now = now
            }, scope.Transaction, cancellationToken: ct));

        // 2. Work Locations (Office + Plant with geofence & timezone)
        var hqLocId = Guid.NewGuid();
        var plantLocId = Guid.NewGuid();
        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO HrisWorkLocations
                (Id, LegalEntityId, Code, Name, Address, TimeZone, Latitude, Longitude, GeofenceRadiusMeters, IsActive, CreatedAt, CreatedBy, IsDeleted)
            VALUES
                (@Id1, @LeId, 'HO-JKT', 'Head Office Jakarta', 'SCBD Lot 10, Jakarta Selatan', 'Asia/Jakarta', -6.225014, 106.809120, 150, 1, @Now, 'SYSTEM', 0),
                (@Id2, @LeId, 'PLT-CKR', 'Manufacturing Plant Cikarang', 'Kawasan Industri Jababeka II, Bekasi', 'Asia/Jakarta', -6.298120, 107.152410, 300, 1, @Now, 'SYSTEM', 0);
            """, new { Id1 = hqLocId, Id2 = plantLocId, LeId = legalEntityId, Now = now }, scope.Transaction, cancellationToken: ct));

        // 3. Dynamic Org Unit Types
        var typeDirId = Guid.NewGuid();
        var typeDivId = Guid.NewGuid();
        var typeDeptId = Guid.NewGuid();
        var typeTeamId = Guid.NewGuid();
        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO HrisOrgUnitTypes (Id, Code, Name, LevelOrder, IsActive, CreatedAt, CreatedBy, IsDeleted)
            VALUES
                (@T1, 'DIRECTORATE', 'Directorate', 1, 1, @Now, 'SYSTEM', 0),
                (@T2, 'DIVISION', 'Division', 2, 1, @Now, 'SYSTEM', 0),
                (@T3, 'DEPARTMENT', 'Department', 3, 1, @Now, 'SYSTEM', 0),
                (@T4, 'TEAM', 'Team / Unit', 4, 1, @Now, 'SYSTEM', 0);
            """, new { T1 = typeDirId, T2 = typeDivId, T3 = typeDeptId, T4 = typeTeamId, Now = now }, scope.Transaction, cancellationToken: ct));

        // 4. Org Units Tree
        var ouExecId = Guid.NewGuid();
        var ouOpsId = Guid.NewGuid();
        var ouTechId = Guid.NewGuid();
        var ouEngId = Guid.NewGuid();
        var ouHrId = Guid.NewGuid();
        var effDate = new DateOnly(2024, 1, 1);

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO HrisOrgUnits
                (Id, ParentId, OrgUnitTypeId, LegalEntityId, Code, Name, CostCenterCode, HierarchyPath, EffectiveFrom, IsActive, CreatedAt, CreatedBy, IsDeleted)
            VALUES
                (@Exec, NULL, @TDir, @LeId, 'EXEC', 'Executive Office', 'CC-100', '/EXEC/', @Eff, 1, @Now, 'SYSTEM', 0),
                (@Ops, @Exec, @TDiv, @LeId, 'OPS', 'Operations & Corporate Services', 'CC-200', '/EXEC/OPS/', @Eff, 1, @Now, 'SYSTEM', 0),
                (@Tech, @Exec, @TDiv, @LeId, 'TECH', 'Technology & Engineering', 'CC-300', '/EXEC/TECH/', @Eff, 1, @Now, 'SYSTEM', 0),
                (@Eng, @Tech, @TDept, @LeId, 'ENG', 'Platform Engineering', 'CC-310', '/EXEC/TECH/ENG/', @Eff, 1, @Now, 'SYSTEM', 0),
                (@Hr, @Ops, @TDept, @LeId, 'HRGA', 'People & General Affairs', 'CC-210', '/EXEC/OPS/HRGA/', @Eff, 1, @Now, 'SYSTEM', 0);
            """,
            new
            {
                Exec = ouExecId, Ops = ouOpsId, Tech = ouTechId, Eng = ouEngId, Hr = ouHrId,
                TDir = typeDirId, TDiv = typeDivId, TDept = typeDeptId, LeId = legalEntityId, Eff = effDate, Now = now
            }, scope.Transaction, cancellationToken: ct));

        // 5. Job Grades
        var gStaffId = Guid.NewGuid();
        var gSrId = Guid.NewGuid();
        var gMgrId = Guid.NewGuid();
        var gExecId = Guid.NewGuid();
        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO HrisJobGrades (Id, Code, Name, LevelRank, MinSalary, MaxSalary, Description, IsActive, CreatedAt, CreatedBy, IsDeleted)
            VALUES
                (@G1, 'G1', 'Associate / Operator', 1, 5500000, 9000000, 'Entry & operational level', 1, @Now, 'SYSTEM', 0),
                (@G2, 'G2', 'Senior Specialist', 2, 9000000, 16000000, 'Experienced individual contributor', 1, @Now, 'SYSTEM', 0),
                (@G3, 'G3', 'Manager', 3, 16000000, 30000000, 'Department / operations manager', 1, @Now, 'SYSTEM', 0),
                (@G4, 'G4', 'Director / Executive', 4, 30000000, 65000000, 'Executive leadership', 1, @Now, 'SYSTEM', 0);
            """, new { G1 = gStaffId, G2 = gSrId, G3 = gMgrId, G4 = gExecId, Now = now }, scope.Transaction, cancellationToken: ct));

        // 6. Job Positions
        var posDirId = Guid.NewGuid();
        var posMgrId = Guid.NewGuid();
        var posEngId = Guid.NewGuid();
        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO HrisJobPositions (Id, Code, Title, DefaultOrgUnitId, DefaultJobGradeId, IsActive, CreatedAt, CreatedBy, IsDeleted)
            VALUES
                (@P1, 'DIR-EXEC', 'Managing Director', @OuExec, @G4, 1, @Now, 'SYSTEM', 0),
                (@P2, 'MGR-OPS', 'Operations Manager', @OuOps, @G3, 1, @Now, 'SYSTEM', 0),
                (@P3, 'SPEC-ENG', 'Platform Specialist', @OuEng, @G2, 1, @Now, 'SYSTEM', 0);
            """, new { P1 = posDirId, P2 = posMgrId, P3 = posEngId, OuExec = ouExecId, OuOps = ouOpsId, OuEng = ouEngId, G4 = gExecId, G3 = gMgrId, G2 = gSrId, Now = now },
            scope.Transaction, cancellationToken: ct));

        // 7. Sample Custom Field Definitions (Flexible per client)
        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO HrisCustomFieldDefinitions
                (Id, EntityType, FieldKey, Label, SectionName, DataType, OptionsJson, IsRequired, IsVisibleInList, SortOrder, IsActive, CreatedAt, CreatedBy, IsDeleted)
            VALUES
                (@C1, 'Employee', 'uniform_size', 'Uniform Size', 'Operations & Safety', 'Select', '["S","M","L","XL","XXL"]', 0, 0, 10, 1, @Now, 'SYSTEM', 0),
                (@C2, 'Employee', 'emergency_contact', 'Emergency Contact', 'Personal & Safety', 'Text', NULL, 0, 0, 20, 1, @Now, 'SYSTEM', 0),
                (@C3, 'Employee', 'k3_certified', 'HSE / K3 Certified', 'Operations & Safety', 'Boolean', NULL, 0, 1, 30, 1, @Now, 'SYSTEM', 0);
            """, new { C1 = Guid.NewGuid(), C2 = Guid.NewGuid(), C3 = Guid.NewGuid(), Now = now }, scope.Transaction, cancellationToken: ct));

        // 8. Link seeded users into Employee hierarchy (Budi -> Nadia -> SuperAdmin)
        var users = (await scope.Connection.QueryAsync<(Guid Id, string Username, string Email, string FullName)>(new CommandDefinition(
            "SELECT Id, Username, Email, FullName FROM AppUsers WHERE IsDeleted = 0;",
            transaction: scope.Transaction, cancellationToken: ct))).ToList();

        var superUser = users.FirstOrDefault(u => u.Email.Equals(config.InitialSuperAdmin.Email, StringComparison.OrdinalIgnoreCase));
        var mgrUser = users.FirstOrDefault(u => u.Username.Equals("ops.admin", StringComparison.OrdinalIgnoreCase));
        var staffUser = users.FirstOrDefault(u => u.Username.Equals("budi.staff", StringComparison.OrdinalIgnoreCase));

        Guid? empExecId = null;
        Guid? empMgrId = null;

        async Task<Guid> InsertEmpAsync(
            string empNo, string pin, Guid? userId, string fullName, string? email, string phone,
            string gender, string natId, string taxId, string ptkp, string bankAcc,
            DateOnly joinDate, string status, string empType, string customJson,
            Guid orgUnitId, Guid locId, Guid posId, Guid gradeId, Guid? directMgrId,
            string contractNo, DateOnly? contractEnd)
        {
            var empId = Guid.NewGuid();
            await scope.Connection.ExecuteAsync(new CommandDefinition("""
                INSERT INTO HrisEmployees
                    (Id, EmployeeNumber, AttendanceDevicePin, UserId, FullName, Email, Phone, Gender,
                     NationalId, TaxId, PtkpStatus, BankName, BankAccountNumber, BankAccountHolder,
                     JoinDate, EmploymentStatus, EmploymentType, CustomAttributesJson, CreatedAt, CreatedBy, IsDeleted)
                VALUES
                    (@Id, @EmpNo, @Pin, @UserId, @FullName, @Email, @Phone, @Gender,
                     @NatId, @TaxId, @Ptkp, 'Bank Mandiri', @BankAcc, @FullName,
                     @JoinDate, @Status, @EmpType, @CustomJson, @Now, 'SYSTEM', 0);
                """,
                new
                {
                    Id = empId, EmpNo = empNo, Pin = pin, UserId = userId, FullName = fullName, Email = email,
                    Phone = phone, Gender = gender, NatId = natId, TaxId = taxId, Ptkp = ptkp, BankAcc = bankAcc,
                    JoinDate = joinDate, Status = status, EmpType = empType, CustomJson = customJson, Now = now
                }, scope.Transaction, cancellationToken: ct));

            await scope.Connection.ExecuteAsync(new CommandDefinition("""
                INSERT INTO HrisEmployeeAssignments
                    (Id, EmployeeId, EffectiveFrom, EffectiveTo, ChangeReason, LegalEntityId, OrgUnitId,
                     WorkLocationId, JobPositionId, JobGradeId, DirectManagerEmployeeId, Notes, CreatedAt, CreatedBy, IsDeleted)
                VALUES
                    (@Id, @EmpId, @JoinDate, NULL, 'Hire', @LeId, @OrgId, @LocId, @PosId, @GradeId, @MgrId,
                     'Initial assignment', @Now, 'SYSTEM', 0);
                """,
                new
                {
                    Id = Guid.NewGuid(), EmpId = empId, JoinDate = joinDate, LeId = legalEntityId,
                    OrgId = orgUnitId, LocId = locId, PosId = posId, GradeId = gradeId, MgrId = directMgrId, Now = now
                }, scope.Transaction, cancellationToken: ct));

            await scope.Connection.ExecuteAsync(new CommandDefinition("""
                INSERT INTO HrisEmployeeContracts
                    (Id, EmployeeId, ContractNumber, ContractType, StartDate, EndDate, Status, CreatedAt, CreatedBy, IsDeleted)
                VALUES
                    (@Id, @EmpId, @No, @Type, @Start, @End, 'Active', @Now, 'SYSTEM', 0);
                """,
                new { Id = Guid.NewGuid(), EmpId = empId, No = contractNo, Type = empType, Start = joinDate, End = contractEnd, Now = now },
                scope.Transaction, cancellationToken: ct));

            return empId;
        }

        if (superUser.Id != Guid.Empty)
        {
            empExecId = await InsertEmpAsync(
                "EMP-0001", "1001", superUser.Id, superUser.FullName, superUser.Email, "+62-811-0000-001",
                "Male", "3171010101850001", "08.111.222.3-012.000", "K/2", "1240008812341",
                new DateOnly(2022, 1, 10), "Active", "PKWTT",
                "{\"uniform_size\":\"L\",\"emergency_contact\":\"+62-811-9900-001\",\"k3_certified\":true}",
                ouExecId, hqLocId, posDirId, gExecId, null, "PKWTT/2022/0001", null);

            await scope.Connection.ExecuteAsync(new CommandDefinition(
                "UPDATE HrisOrgUnits SET HeadEmployeeId = @HeadId WHERE Id IN (@Exec, @Tech);",
                new { HeadId = empExecId.Value, Exec = ouExecId, Tech = ouTechId }, scope.Transaction, cancellationToken: ct));
        }

        if (mgrUser.Id != Guid.Empty)
        {
            empMgrId = await InsertEmpAsync(
                "EMP-0002", "1002", mgrUser.Id, mgrUser.FullName, mgrUser.Email, "+62-812-3456-7890",
                "Female", "3171055204900002", "09.222.333.4-012.000", "K/1", "1240008856782",
                new DateOnly(2023, 3, 1), "Active", "PKWTT",
                "{\"uniform_size\":\"M\",\"emergency_contact\":\"+62-812-8800-002\",\"k3_certified\":true}",
                ouOpsId, hqLocId, posMgrId, gMgrId, empExecId, "PKWTT/2023/0012", null);

            await scope.Connection.ExecuteAsync(new CommandDefinition(
                "UPDATE HrisOrgUnits SET HeadEmployeeId = @HeadId WHERE Id IN (@Ops, @Hr, @Eng);",
                new { HeadId = empMgrId.Value, Ops = ouOpsId, Hr = ouHrId, Eng = ouEngId }, scope.Transaction, cancellationToken: ct));
        }

        if (staffUser.Id != Guid.Empty)
        {
            await InsertEmpAsync(
                "EMP-0003", "1003", staffUser.Id, staffUser.FullName, staffUser.Email, "+62-813-9876-5432",
                "Male", "3275021807960003", "10.333.444.5-012.000", "TK/0", "1240008890123",
                new DateOnly(2025, 6, 1), "Active", "PKWT",
                "{\"uniform_size\":\"L\",\"emergency_contact\":\"+62-813-7700-003\",\"k3_certified\":false}",
                ouEngId, plantLocId, posEngId, gSrId, empMgrId, "PKWT/2025/0045", today.AddDays(38));
        }

        await scope.CommitAsync(ct);
        logger.LogInformation("Seeded HRIS Phase 1 Core data (LegalEntity, WorkLocations, OrgTree, Grades, Positions, CustomFields, and linked Employees).");
    }

    private async Task SeedHrisTimeAsync(List<AppMenu> menus, Dictionary<string, AppRole> roles, CancellationToken ct)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var now = DateTime.UtcNow;
        var today = DateOnly.FromDateTime(now);

        // 1. Seed default DirectManager (fallback ADMIN) approval rules for Phase 2 workflows
        var workflowMenuCodes = new[] { "HRIS_ATTENDANCE_CORRECTIONS", "HRIS_LEAVE_REQUESTS", "HRIS_OVERTIME_REQUESTS" };
        var adminRoleId = roles.TryGetValue("ADMIN", out var admRole) ? admRole.Id : roles["SUPER_ADMIN"].Id;

        foreach (var code in workflowMenuCodes)
        {
            var menu = menus.FirstOrDefault(m => m.Code.Equals(code, StringComparison.OrdinalIgnoreCase));
            if (menu is null) continue;

            var existingSteps = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition(
                "SELECT COUNT(1) FROM MenuApprovalSteps WHERE MenuId = @MenuId;",
                new { MenuId = menu.Id }, scope.Transaction, cancellationToken: ct));

            if (existingSteps == 0)
            {
                await scope.Connection.ExecuteAsync(new CommandDefinition(
                    "UPDATE AppMenus SET RequiresApproval = 1 WHERE Id = @MenuId;",
                    new { MenuId = menu.Id }, scope.Transaction, cancellationToken: ct));

                await scope.Connection.ExecuteAsync(new CommandDefinition("""
                    INSERT INTO MenuApprovalSteps
                        (Id, MenuId, StepOrder, StepName, ApproverType, ApproverRoleId, ApproverUserId, IsMandatory)
                    VALUES
                        (@Id, @MenuId, 1, 'Direct Manager Approval', 'DirectManager', @FallbackRoleId, NULL, 1);
                    """,
                    new { Id = Guid.NewGuid(), MenuId = menu.Id, FallbackRoleId = adminRoleId },
                    scope.Transaction, cancellationToken: ct));
            }
        }

        // Guard idempotent Phase 2 master/sample seed
        var shiftCount = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM HrisShiftDefinitions WHERE IsDeleted = 0;",
            transaction: scope.Transaction, cancellationToken: ct));
        if (shiftCount > 0)
        {
            await scope.CommitAsync(ct);
            return;
        }

        // 2. Seed 4 Shifts (incl. Cross-Midnight)
        var regShiftId = Guid.NewGuid();
        var morningShiftId = Guid.NewGuid();
        var afternoonShiftId = Guid.NewGuid();
        var nightShiftId = Guid.NewGuid();

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO HrisShiftDefinitions
                (Id, Code, Name, ShiftMode, StartTime, EndTime, IsCrossMidnight, CoreStartTime, CoreEndTime,
                 RequiredWorkMinutes, BreakMinutes, AutoDeductBreakAfterMinutes, CheckInWindowBeforeMinutes,
                 CheckOutWindowAfterMinutes, LateGraceMinutes, EarlyLeaveGraceMinutes, HalfDayThresholdMinutes,
                 IsNightShift, ColorHex, IsActive, CreatedAt, CreatedBy, IsDeleted)
            VALUES
                (@S1, 'REG-5D', 'Regular Office (08:30-17:30)', 'Fixed', '08:30', '17:30', 0, NULL, NULL, 480, 60, 300, 180, 360, 10, 5, 240, 0, '#1E3A5F', 1, @Now, 'SYSTEM', 0),
                (@S2, 'SHIFT-PAGI', 'Shift Pagi (06:00-14:00)', 'Fixed', '06:00', '14:00', 0, NULL, NULL, 450, 30, 300, 120, 240, 5, 0, 225, 0, '#0369A1', 1, @Now, 'SYSTEM', 0),
                (@S3, 'SHIFT-SIANG', 'Shift Siang (14:00-22:00)', 'Fixed', '14:00', '22:00', 0, NULL, NULL, 450, 30, 300, 120, 240, 5, 0, 225, 0, '#B45309', 1, @Now, 'SYSTEM', 0),
                (@S4, 'SHIFT-MALAM', 'Shift Malam (22:00-06:00)', 'Fixed', '22:00', '06:00', 1, NULL, NULL, 450, 30, 300, 120, 300, 5, 0, 225, 1, '#475569', 1, @Now, 'SYSTEM', 0);
            """,
            new { S1 = regShiftId, S2 = morningShiftId, S3 = afternoonShiftId, S4 = nightShiftId, Now = now },
            scope.Transaction, cancellationToken: ct));

        // 3. Seed 2 Overtime Policies (PP 35/2021 5-day & 6-day)
        var ot5Id = Guid.NewGuid();
        var ot6Id = Guid.NewGuid();
        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO HrisOvertimePolicies
                (Id, Code, Name, CalculationMode, TierRulesJson, DailyCapHours, WeeklyCapHours,
                 MealAllowanceThresholdHours, MinOvertimeMinutes, RoundingMinutes, AllowToilConversion,
                 ToilConversionRatio, ToilExpiryDays, RequireActualPunchMatch, IsDefault, IsActive, CreatedAt, CreatedBy, IsDeleted)
            VALUES
                (@Id1, 'PP35_5DAY', 'PP 35/2021 — 5 Workdays', 'PP35_2021_Tiered', @Rules5, 4, 18, 4, 30, 15, 1, 1.0, 90, 0, 1, 1, @Now, 'SYSTEM', 0),
                (@Id2, 'PP35_6DAY', 'PP 35/2021 — 6 Workdays', 'PP35_2021_Tiered', @Rules6, 4, 18, 4, 30, 15, 1, 1.0, 90, 0, 0, 1, @Now, 'SYSTEM', 0);
            """,
            new
            {
                Id1 = ot5Id, Id2 = ot6Id,
                Rules5 = OvertimeCalculationService.DefaultFiveDayRulesJson,
                Rules6 = OvertimeCalculationService.DefaultSixDayRulesJson,
                Now = now
            }, scope.Transaction, cancellationToken: ct));

        // 4. Seed 2 Work Schedules (OFFICE-5D + PLANT-3SHIFT-8D)
        var officeSchedId = Guid.NewGuid();
        var plantSchedId = Guid.NewGuid();
        // Anchor Monday 2026-01-05 so DayIndex 0 = Monday for OFFICE-5D
        var anchor = new DateOnly(2026, 1, 5);
        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO HrisWorkSchedules
                (Id, Code, Name, WorkWeekType, CycleLengthDays, ReferenceAnchorDate, OvertimePolicyId, IsActive, CreatedAt, CreatedBy, IsDeleted)
            VALUES
                (@Id1, 'OFFICE-5D', 'Office 5-Day (Mon-Fri)', 'FiveDay', 7, @Anchor, @Ot5, 1, @Now, 'SYSTEM', 0),
                (@Id2, 'PLANT-3SHIFT-8D', 'Plant 3-Shift 4-Group (2P-2S-2M-2O)', 'Cyclic', 8, @Anchor, @Ot6, 1, @Now, 'SYSTEM', 0);
            """,
            new { Id1 = officeSchedId, Id2 = plantSchedId, Anchor = anchor, Ot5 = ot5Id, Ot6 = ot6Id, Now = now },
            scope.Transaction, cancellationToken: ct));

        // OFFICE-5D days (0..4 Workday, 5..6 RestDay)
        for (int i = 0; i < 7; i++)
        {
            await scope.Connection.ExecuteAsync(new CommandDefinition("""
                INSERT INTO HrisWorkScheduleDays (Id, WorkScheduleId, DayIndex, DayType, ShiftDefinitionId)
                VALUES (@Id, @SchedId, @Idx, @DayType, @ShiftId);
                """,
                new
                {
                    Id = Guid.NewGuid(),
                    SchedId = officeSchedId,
                    Idx = i,
                    DayType = i < 5 ? "Workday" : "RestDay",
                    ShiftId = i < 5 ? regShiftId : (Guid?)null
                }, scope.Transaction, cancellationToken: ct));
        }

        // PLANT-3SHIFT-8D days [P, P, S, S, M, M, O, O]
        var cyclicShifts = new (string DayType, Guid? ShiftId)[]
        {
            ("Workday", morningShiftId), ("Workday", morningShiftId),
            ("Workday", afternoonShiftId), ("Workday", afternoonShiftId),
            ("Workday", nightShiftId), ("Workday", nightShiftId),
            ("RestDay", null), ("RestDay", null)
        };
        for (int i = 0; i < cyclicShifts.Length; i++)
        {
            await scope.Connection.ExecuteAsync(new CommandDefinition("""
                INSERT INTO HrisWorkScheduleDays (Id, WorkScheduleId, DayIndex, DayType, ShiftDefinitionId)
                VALUES (@Id, @SchedId, @Idx, @DayType, @ShiftId);
                """,
                new { Id = Guid.NewGuid(), SchedId = plantSchedId, Idx = i, cyclicShifts[i].DayType, cyclicShifts[i].ShiftId },
                scope.Transaction, cancellationToken: ct));
        }

        // Assign schedules to seeded employees (provider-safe SQL)
        var employees = (await scope.Connection.QueryAsync<(Guid Id, string EmployeeNumber, Guid? WorkLocationId)>(new CommandDefinition("""
            SELECT e.Id, e.EmployeeNumber, a.WorkLocationId
            FROM HrisEmployees e
            LEFT JOIN HrisEmployeeAssignments a ON a.EmployeeId = e.Id AND a.IsDeleted = 0 AND a.EffectiveTo IS NULL
            WHERE e.IsDeleted = 0;
            """, transaction: scope.Transaction, cancellationToken: ct))).ToList();

        foreach (var emp in employees)
        {
            var isPlant = emp.EmployeeNumber == "EMP-0003";
            await scope.Connection.ExecuteAsync(new CommandDefinition("""
                INSERT INTO HrisEmployeeSchedules
                    (Id, EmployeeId, WorkScheduleId, CycleOffsetDays, EffectiveFrom, Notes, CreatedAt, CreatedBy, IsDeleted)
                VALUES
                    (@Id, @EmpId, @SchedId, 0, @Eff, @Notes, @Now, 'SYSTEM', 0);
                """,
                new
                {
                    Id = Guid.NewGuid(),
                    EmpId = emp.Id,
                    SchedId = isPlant ? plantSchedId : officeSchedId,
                    Eff = new DateOnly(2025, 1, 1),
                    Notes = isPlant ? "Assigned to Plant 3-Shift cyclic rotation" : "Assigned to HQ 5-day regular schedule",
                    Now = now
                }, scope.Transaction, cancellationToken: ct));
        }

        // 5. Seed Holidays (2027)
        var holidays = new (DateOnly Date, string Name, string Type)[]
        {
            (new DateOnly(2027, 1, 1), "New Year's Day", "National"),
            (new DateOnly(2027, 3, 10), "Eid al-Fitr (Est.)", "National"),
            (new DateOnly(2027, 5, 1), "International Labour Day", "National"),
            (new DateOnly(2027, 8, 17), "Indonesia Independence Day", "National"),
            (new DateOnly(2027, 12, 25), "Christmas Day", "National")
        };
        foreach (var h in holidays)
        {
            await scope.Connection.ExecuteAsync(new CommandDefinition("""
                INSERT INTO HrisHolidays (Id, HolidayDate, Name, HolidayType, ReducesAnnualLeave, CreatedAt, CreatedBy, IsDeleted)
                VALUES (@Id, @Date, @Name, @Type, 0, @Now, 'SYSTEM', 0);
                """, new { Id = Guid.NewGuid(), h.Date, h.Name, h.Type, Now = now }, scope.Transaction, cancellationToken: ct));
        }

        // 6. Seed 5 Leave Types + Policies + Opening 12-day Annual Balance
        var ltAnnual = Guid.NewGuid();
        var ltSick = Guid.NewGuid();
        var ltSpecial = Guid.NewGuid();
        var ltUnpaid = Guid.NewGuid();
        var ltToil = Guid.NewGuid();

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO HrisLeaveTypes
                (Id, Code, Name, IsPaid, DeductsBalance, AllowHalfDay, RequiresAttachment, AttachmentRequiredAfterDays,
                 IncludeRestDaysInCount, MaxConsecutiveDays, ColorHex, IsActive, CreatedAt, CreatedBy, IsDeleted)
            VALUES
                (@L1, 'ANNUAL', 'Annual Leave', 1, 1, 1, 0, NULL, 0, 12, '#1E3A5F', 1, @Now, 'SYSTEM', 0),
                (@L2, 'SICK', 'Sick Leave', 1, 0, 0, 1, 2, 0, 14, '#B45309', 1, @Now, 'SYSTEM', 0),
                (@L3, 'SPECIAL', 'Special Paid Leave', 1, 0, 0, 1, 1, 0, 5, '#0369A1', 1, @Now, 'SYSTEM', 0),
                (@L4, 'UNPAID', 'Unpaid Leave', 0, 0, 1, 0, NULL, 0, 30, '#64748B', 1, @Now, 'SYSTEM', 0),
                (@L5, 'TOIL', 'Time Off In Lieu (TOIL)', 1, 1, 1, 0, NULL, 0, 5, '#15803D', 1, @Now, 'SYSTEM', 0);
            """,
            new { L1 = ltAnnual, L2 = ltSick, L3 = ltSpecial, L4 = ltUnpaid, L5 = ltToil, Now = now },
            scope.Transaction, cancellationToken: ct));

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO HrisLeavePolicies
                (Id, LeaveTypeId, Code, Name, AccrualMethod, EntitlementDaysPerYear, MinTenureMonths,
                 MaxCarryOverDays, CarryOverExpiryMonths, AllowNegativeBalance, MaxNegativeDays, IsDefault, IsActive, CreatedAt, CreatedBy, IsDeleted)
            VALUES
                (@P1, @L1, 'ANNUAL-STD', 'Standard Annual Leave (12d/yr)', 'MonthlyProrata', 12, 0, 5, 3, 0, 0, 1, 1, @Now, 'SYSTEM', 0),
                (@P2, @L5, 'TOIL-STD', 'Overtime Conversion TOIL', 'None', 0, 0, 0, 3, 0, 0, 1, 1, @Now, 'SYSTEM', 0);
            """,
            new { P1 = Guid.NewGuid(), P2 = Guid.NewGuid(), L1 = ltAnnual, L5 = ltToil, Now = now },
            scope.Transaction, cancellationToken: ct));

        var yearStart = new DateOnly(today.Year, 1, 1);
        var yearExpiry = new DateOnly(today.Year + 1, 3, 31);
        foreach (var emp in employees)
        {
            await scope.Connection.ExecuteAsync(new CommandDefinition("""
                INSERT INTO HrisLeaveLedgerEntries
                    (Id, EmployeeId, LeaveTypeId, TransactionType, DaysDelta, EffectiveDate, ExpiryDate,
                     ReferenceKey, ReferenceEntity, Notes, CreatedAtUtc, CreatedBy)
                VALUES
                    (@Id, @EmpId, @TypeId, 'OpeningBalance', 12, @Eff, @Exp, @Key, 'Seed', 'Initial opening annual leave balance', @Now, 'SYSTEM');
                """,
                new
                {
                    Id = Guid.NewGuid(),
                    EmpId = emp.Id,
                    TypeId = ltAnnual,
                    Eff = yearStart,
                    Exp = yearExpiry,
                    Key = $"OPENING:{today.Year}:{emp.Id:N}:ANNUAL",
                    Now = now
                }, scope.Transaction, cancellationToken: ct));
        }

        // 7. Seed 1 Sample Biometric Device (ZK-CKR-01)
        var plantLocId = await scope.Connection.ExecuteScalarAsync<Guid?>(new CommandDefinition(
            "SELECT Id FROM HrisWorkLocations WHERE Code = 'PLT-CKR' AND IsDeleted = 0;",
            transaction: scope.Transaction, cancellationToken: ct));
        if (plantLocId.HasValue)
        {
            var devKey = "ebdev_seed_zk_ckr_01_demo_key";
            await scope.Connection.ExecuteAsync(new CommandDefinition("""
                INSERT INTO HrisAttendanceDevices
                    (Id, SerialNumber, Name, WorkLocationId, VendorType, ApiKeyHash, ApiKeyPrefix,
                     DebounceSeconds, LastHeartbeatAtUtc, LastSyncAtUtc, IsActive, CreatedAt, CreatedBy, IsDeleted)
                VALUES
                    (@Id, 'ZK-CKR-01', 'Cikarang Gate A Terminal', @LocId, 'ZKTeco', @Hash, @Prefix,
                     120, @Now, @Now, 1, @Now, 'SYSTEM', 0);
                """,
                new
                {
                    Id = Guid.NewGuid(),
                    LocId = plantLocId.Value,
                    Hash = AttendanceIngestionHelper.HashApiKey(devKey),
                    Prefix = devKey[..12],
                    Now = now
                }, scope.Transaction, cancellationToken: ct));
        }

        // 8. Seed Sample Raw Punches & Recalculated Summaries for last 4 days
        var startSample = today.AddDays(-4);
        foreach (var emp in employees)
        {
            for (var d = startSample; d < today; d = d.AddDays(1))
            {
                if (d.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) continue;
                var inUtc = ShiftRosterEngine.LocalToUtc(d, emp.EmployeeNumber == "EMP-0002" ? "08:48" : "08:22", "Asia/Jakarta");
                var outUtc = ShiftRosterEngine.LocalToUtc(d, "17:40", "Asia/Jakarta");

                await scope.Connection.ExecuteAsync(new CommandDefinition("""
                    INSERT INTO HrisAttendanceRawLogs
                        (Id, ClientEventId, EmployeeId, Source, PunchTimeUtc, TimeZone, PunchDirection,
                         IsWithinGeofence, DistanceMeters, IsMockLocationSuspected, IsOfflineSynced, IngestedAtUtc, Notes)
                    VALUES
                        (@Id1, @Evt1, @EmpId, 'MobileApp', @InUtc, 'Asia/Jakarta', 'In', 1, 24.5, 0, 0, @Now, 'Seeded check-in'),
                        (@Id2, @Evt2, @EmpId, 'MobileApp', @OutUtc, 'Asia/Jakarta', 'Out', 1, 28.0, 0, 0, @Now, 'Seeded check-out');
                    """,
                    new
                    {
                        Id1 = Guid.NewGuid(),
                        Evt1 = $"SEED-{emp.EmployeeNumber}-{d:yyyyMMdd}-IN",
                        Id2 = Guid.NewGuid(),
                        Evt2 = $"SEED-{emp.EmployeeNumber}-{d:yyyyMMdd}-OUT",
                        EmpId = emp.Id,
                        InUtc = inUtc,
                        OutUtc = outUtc,
                        Now = now
                    }, scope.Transaction, cancellationToken: ct));
            }
        }

        foreach (var emp in employees)
        {
            for (var d = startSample; d < today; d = d.AddDays(1))
            {
                await recalcService.RecalculateDayAsync(scope.Connection, scope.Transaction, emp.Id, d, "Initial attendance seed", "SYSTEM_SEED", ct);
            }
        }

        await scope.CommitAsync(ct);
        logger.LogInformation("Seeded HRIS Phase 2 Time & Attendance data (shifts, cyclic roster, PP 35/2021 OT policies, leave ledger, ZK-CKR-01 device, sample logs).");
    }

    private async Task SeedHrisPayrollAsync(List<AppMenu> menus, Dictionary<string, AppRole> roles, CancellationToken ct)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var now = DateTime.UtcNow;
        var today = DateOnly.FromDateTime(now);

        // 1. Ensure 2-step approval workflow rule on HRIS_PAYROLL_RUNS (ADMIN -> SUPER_ADMIN)
        var prMenu = menus.FirstOrDefault(m => m.Code.Equals("HRIS_PAYROLL_RUNS", StringComparison.OrdinalIgnoreCase));
        if (prMenu is not null)
        {
            var stepCount = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition(
                "SELECT COUNT(1) FROM MenuApprovalSteps WHERE MenuId = @MenuId;",
                new { MenuId = prMenu.Id }, scope.Transaction, cancellationToken: ct));
            if (stepCount == 0)
            {
                await scope.Connection.ExecuteAsync(new CommandDefinition(
                    "UPDATE AppMenus SET RequiresApproval = 1 WHERE Id = @MenuId;",
                    new { MenuId = prMenu.Id }, scope.Transaction, cancellationToken: ct));
                await scope.Connection.ExecuteAsync(new CommandDefinition("""
                    INSERT INTO MenuApprovalSteps (Id, MenuId, StepOrder, StepName, ApproverType, ApproverRoleId, ApproverUserId, IsMandatory)
                    VALUES
                        (@Id1, @MenuId, 1, 'HR / Finance Verification', 'Role', @AdminRoleId, NULL, 1),
                        (@Id2, @MenuId, 2, 'Director Final Payroll Approval', 'Role', @SuperAdminRoleId, NULL, 1);
                    """,
                    new
                    {
                        Id1 = Guid.NewGuid(), Id2 = Guid.NewGuid(), MenuId = prMenu.Id,
                        AdminRoleId = roles["ADMIN"].Id, SuperAdminRoleId = roles["SUPER_ADMIN"].Id
                    }, scope.Transaction, cancellationToken: ct));
            }
        }

        // Guard idempotent Phase 3 master/sample seed
        var compCount = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM HrisSalaryComponents WHERE IsDeleted = 0;",
            transaction: scope.Transaction, cancellationToken: ct));
        if (compCount > 0)
        {
            await scope.CommitAsync(ct);
            return;
        }

        // 2. Seed Standard Indonesian Salary Components
        var compDefs = new (Guid Id, string Code, string Name, string Type, string Calc, string? Expr, bool Fixed, bool Tax, string TaxCat, bool Bpjs, bool Prorate, string Dr, string Cr, int Sort, bool Sys)[]
        {
            (Guid.NewGuid(), "BASIC", "Basic Salary", "Earning", "FixedAmount", null, true, true, "Regular", true, true, "6100", "2110", 10, true),
            (Guid.NewGuid(), "ALW_POSITION", "Position Allowance", "Earning", "FixedAmount", null, true, true, "Regular", true, true, "6100", "2110", 20, false),
            (Guid.NewGuid(), "ALW_TRANSPORT", "Transport Allowance", "Earning", "FixedAmount", null, false, true, "Regular", false, true, "6100", "2110", 30, false),
            (Guid.NewGuid(), "OT_PAY", "Overtime Pay (PP 35/2021)", "Earning", "Formula", "ROUND(FIXED_WAGE / 173 * OT_INDEX_UNITS, 0)", false, true, "Regular", false, false, "6110", "2110", 40, true),
            (Guid.NewGuid(), "OT_MEAL", "Overtime Meal Allowance", "Earning", "Formula", "OT_MEAL_COUNT * 45000", false, true, "Regular", false, false, "6110", "2110", 45, false),
            (Guid.NewGuid(), "RETRO_DELTA", "Retroactive Attendance Adjustment", "Earning", "SystemAuto", null, false, true, "Regular", false, false, "6110", "2110", 50, true),
            (Guid.NewGuid(), "BONUS", "Performance Bonus", "Earning", "FixedAmount", null, false, true, "Irregular", false, false, "6130", "2110", 55, false),
            (Guid.NewGuid(), "THR", "Religious Holiday Allowance (THR)", "Earning", "SystemAuto", null, false, true, "Irregular", false, false, "6140", "2110", 60, true),
            (Guid.NewGuid(), "PKWT_COMP", "PKWT End-of-Contract Compensation", "Earning", "SystemAuto", null, false, true, "Irregular", false, false, "6150", "2110", 65, true),
            (Guid.NewGuid(), "TAX_ALW_GROSSUP", "PPh 21 Tax Allowance (Gross-Up)", "Earning", "SystemAuto", null, false, true, "Regular", false, false, "6160", "2110", 70, true),
            (Guid.NewGuid(), "DED_UNPAID", "Unpaid Leave Deduction", "Deduction", "SystemAuto", null, false, true, "Regular", false, false, "2110", "6100", 110, true),
            (Guid.NewGuid(), "LOAN_DED", "Employee Loan / Kasbon Deduction", "Deduction", "FixedAmount", null, false, false, "Regular", false, false, "2110", "1150", 120, false),
            (Guid.NewGuid(), "BPJS_KES_EMP", "BPJS Kesehatan (1% Employee)", "Deduction", "SystemAuto", null, false, false, "Regular", false, false, "2110", "2130", 130, true),
            (Guid.NewGuid(), "BPJS_JHT_EMP", "BPJS JHT (2% Employee)", "Deduction", "SystemAuto", null, false, false, "Regular", false, false, "2110", "2130", 131, true),
            (Guid.NewGuid(), "BPJS_JP_EMP", "BPJS JP (1% Employee)", "Deduction", "SystemAuto", null, false, false, "Regular", false, false, "2110", "2130", 132, true),
            (Guid.NewGuid(), "PPH21", "PPh 21 Income Tax", "Deduction", "SystemAuto", null, false, false, "Regular", false, false, "2110", "2120", 140, true),
            (Guid.NewGuid(), "BPJS_KES_ER", "BPJS Kesehatan (4% Employer)", "EmployerContribution", "SystemAuto", null, false, true, "Regular", false, false, "6120", "2130", 200, true),
            (Guid.NewGuid(), "BPJS_JKK_ER", "BPJS JKK (Employer)", "EmployerContribution", "SystemAuto", null, false, true, "Regular", false, false, "6120", "2130", 201, true),
            (Guid.NewGuid(), "BPJS_JKM_ER", "BPJS JKM (0.3% Employer)", "EmployerContribution", "SystemAuto", null, false, true, "Regular", false, false, "6120", "2130", 202, true),
            (Guid.NewGuid(), "BPJS_JHT_ER", "BPJS JHT (3.7% Employer)", "EmployerContribution", "SystemAuto", null, false, false, "Regular", false, false, "6120", "2130", 203, true),
            (Guid.NewGuid(), "BPJS_JP_ER", "BPJS JP (2% Employer)", "EmployerContribution", "SystemAuto", null, false, false, "Regular", false, false, "6120", "2130", 204, true)
        };

        foreach (var c in compDefs)
        {
            await scope.Connection.ExecuteAsync(new CommandDefinition("""
                INSERT INTO HrisSalaryComponents
                    (Id, Code, Name, ComponentType, CalculationType, FormulaExpression, IsFixedWage, IsTaxablePph21,
                     TaxIncomeCategory, IsBpjsBase, IsProrated, GlAccountDebit, GlAccountCredit, SortOrder,
                     IsSystemComponent, IsActive, CreatedAt, CreatedBy, IsDeleted)
                VALUES
                    (@Id, @Code, @Name, @Type, @Calc, @Expr, @Fixed, @Tax, @TaxCat, @Bpjs, @Prorate, @Dr, @Cr, @Sort, @Sys, 1, @Now, 'SYSTEM', 0);
                """,
                new { c.Id, c.Code, c.Name, c.Type, c.Calc, c.Expr, c.Fixed, c.Tax, c.TaxCat, c.Bpjs, c.Prorate, c.Dr, c.Cr, c.Sort, c.Sys, Now = now },
                scope.Transaction, cancellationToken: ct));
        }

        var basicId = compDefs.First(x => x.Code == "BASIC").Id;
        var posId = compDefs.First(x => x.Code == "ALW_POSITION").Id;
        var trpId = compDefs.First(x => x.Code == "ALW_TRANSPORT").Id;

        // 3. Seed Official Effective-Dated Indonesia Statutory Rules (2024+)
        var effStat = new DateOnly(2024, 1, 1);
        var rules = new (string Cat, string Ver, string Json, string Desc)[]
        {
            ("PPH21_TER", "ID-TER-2024-V1", IndonesiaStatutoryDefaults.TerJson, "PP 58/2023 & PMK 168/2023 Monthly TER A/B/C Brackets"),
            ("PPH21_PASAL17", "ID-P17-2024-V1", IndonesiaStatutoryDefaults.Pasal17Json, "UU HPP Progressive Pasal 17 (5%-35%) & Biaya Jabatan (max 6M/yr)"),
            ("PTKP_TABLE", "ID-PTKP-2024-V1", IndonesiaStatutoryDefaults.PtkpJson, "PTKP Annual Thresholds (TK/0 to K/3)"),
            ("BPJS_RATES", "ID-BPJS-2025-V1", IndonesiaStatutoryDefaults.BpjsJson, "BPJS Kesehatan (12M cap), JKK (5 risk levels), JKM, JHT & JP (10.547M cap)")
        };

        foreach (var r in rules)
        {
            await scope.Connection.ExecuteAsync(new CommandDefinition("""
                INSERT INTO HrisStatutoryRuleVersions
                    (Id, CountryCode, RuleCategory, VersionCode, EffectiveFrom, EffectiveTo, ConfigJson, Description, IsActive, CreatedAt, CreatedBy, IsDeleted)
                VALUES
                    (@Id, 'ID', @Cat, @Ver, @Eff, NULL, @Json, @Desc, 1, @Now, 'SYSTEM', 0);
                """,
                new { Id = Guid.NewGuid(), r.Cat, r.Ver, Eff = effStat, r.Json, r.Desc, Now = now },
                scope.Transaction, cancellationToken: ct));
        }

        // 4. Seed 3 Bank Export Templates
        var genericCols = "[{\"Field\":\"EmployeeNumber\",\"Header\":\"EMP_NO\"},{\"Field\":\"EmployeeName\",\"Header\":\"BENEFICIARY_NAME\"},{\"Field\":\"BankName\",\"Header\":\"BANK\"},{\"Field\":\"BankAccountNumber\",\"Header\":\"ACCOUNT_NO\"},{\"Field\":\"NetPay\",\"Header\":\"AMOUNT\"},{\"Field\":\"Currency\",\"Header\":\"CCY\"},{\"Field\":\"Reference\",\"Header\":\"REFERENCE\"}]";
        var bcaCols = "[{\"Field\":\"BankAccountNumber\",\"Header\":\"REKENING_TUJUAN\"},{\"Field\":\"BankAccountHolder\",\"Header\":\"NAMA_PENERIMA\"},{\"Field\":\"NetPay\",\"Header\":\"NOMINAL\"},{\"Field\":\"Reference\",\"Header\":\"BERITA\"}]";
        var mandiriCols = "[{\"Field\":\"BankAccountNumber\",\"Header\":\"CREDIT_ACCOUNT\"},{\"Field\":\"BankAccountHolder\",\"Header\":\"CREDIT_ACCOUNT_NAME\"},{\"Field\":\"Currency\",\"Header\":\"CURRENCY\"},{\"Field\":\"NetPay\",\"Header\":\"AMOUNT\"},{\"Field\":\"Reference\",\"Header\":\"REMARK\"}]";

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO HrisBankExportTemplates (Id, Code, BankName, Delimiter, IncludeHeader, ColumnsConfigJson, IsDefault, CreatedAt, CreatedBy, IsDeleted)
            VALUES
                (@Id1, 'GENERIC_CSV', 'Generic Bank Mass Transfer', ',', 1, @C1, 1, @Now, 'SYSTEM', 0),
                (@Id2, 'BCA_KLIKBISNIS', 'BCA KlikBisnis Payroll', ',', 1, @C2, 0, @Now, 'SYSTEM', 0),
                (@Id3, 'MANDIRI_KOPRA', 'Mandiri Kopra MCM', ',', 1, @C3, 0, @Now, 'SYSTEM', 0);
            """,
            new { Id1 = Guid.NewGuid(), Id2 = Guid.NewGuid(), Id3 = Guid.NewGuid(), C1 = genericCols, C2 = bcaCols, C3 = mandiriCols, Now = now },
            scope.Transaction, cancellationToken: ct));

        // 5. Seed Initial Effective-Dated Compensations for Seeded Employees
        var emps = (await scope.Connection.QueryAsync<(Guid Id, string EmployeeNumber, DateOnly JoinDate)>(new CommandDefinition(
            "SELECT Id, EmployeeNumber, JoinDate FROM HrisEmployees WHERE IsDeleted = 0;",
            transaction: scope.Transaction, cancellationToken: ct))).ToList();

        foreach (var emp in emps)
        {
            var (taxMode, basic, pos, trp, jkk) = emp.EmployeeNumber switch
            {
                "EMP-0001" => ("GrossUp", 30_000_000m, 5_000_000m, 2_000_000m, 1),
                "EMP-0002" => ("Gross", 15_000_000m, 3_000_000m, 1_000_000m, 1),
                _ => ("Gross", 7_500_000m, 1_500_000m, 750_000m, 2)
            };
            var compId = Guid.NewGuid();
            await scope.Connection.ExecuteAsync(new CommandDefinition("""
                INSERT INTO HrisEmployeeCompensations
                    (Id, EmployeeId, EffectiveFrom, EffectiveTo, ChangeReason, TaxCalculationMethod, IsNpwpRegistered,
                     JkkRiskGroup, ParticipatesBpjsKesehatan, ParticipatesBpjsJht, ParticipatesBpjsJp, Currency, Notes, CreatedAt, CreatedBy, IsDeleted)
                VALUES
                    (@Id, @EmpId, @Eff, NULL, 'Initial', @TaxMode, 1, @Jkk, 1, 1, 1, 'IDR', 'Seeded initial compensation package', @Now, 'SYSTEM', 0);
                """,
                new { Id = compId, EmpId = emp.Id, Eff = emp.JoinDate, TaxMode = taxMode, Jkk = jkk, Now = now },
                scope.Transaction, cancellationToken: ct));

            await scope.Connection.ExecuteAsync(new CommandDefinition("""
                INSERT INTO HrisEmployeeCompensationLines (Id, CompensationId, SalaryComponentId, Amount)
                VALUES
                    (@L1, @CompId, @BasicId, @Basic),
                    (@L2, @CompId, @PosId, @Pos),
                    (@L3, @CompId, @TrpId, @Trp);
                """,
                new { L1 = Guid.NewGuid(), L2 = Guid.NewGuid(), L3 = Guid.NewGuid(), CompId = compId, BasicId = basicId, Basic = basic, PosId = posId, Pos = pos, TrpId = trpId, Trp = trp },
                scope.Transaction, cancellationToken: ct));
        }

        // 6. Seed Current Month Payroll Period
        var pStart = new DateOnly(today.Year, today.Month, 1);
        var pEnd = pStart.AddMonths(1).AddDays(-1);
        var payDate = new DateOnly(today.Year, today.Month, Math.Min(25, pEnd.Day));
        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO HrisPayrollPeriods (Id, Code, Name, [Year], [Month], AttendanceStartDate, AttendanceEndDate, PayDate, IsClosed, CreatedAt, CreatedBy, IsDeleted)
            VALUES (@Id, @Code, @Name, @Year, @Month, @Start, @End, @PayDate, 0, @Now, 'SYSTEM', 0);
            """,
            new
            {
                Id = Guid.NewGuid(), Code = $"{today.Year:D4}-{today.Month:D2}",
                Name = today.ToString("MMMM yyyy", System.Globalization.CultureInfo.InvariantCulture),
                today.Year, today.Month, Start = pStart, End = pEnd, PayDate = payDate, Now = now
            }, scope.Transaction, cancellationToken: ct));

        await scope.CommitAsync(ct);
        logger.LogInformation("Seeded HRIS Phase 3 Payroll data (21 salary components, PP 58/2023 TER/Pasal 17/BPJS rules, 3 bank templates, employee compensations, current period).");
    }

    private async Task SeedHrisFinanceModulesAsync(List<AppMenu> menus, Dictionary<string, AppRole> roles, CancellationToken ct)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var now = DateTime.UtcNow;
        var adminRoleId = roles["ADMIN"].Id;

        // 1. Seed REIMB_CLAIM salary component (Non-Taxable Earning) for ViaPayroll settlement
        var reimbCompId = await scope.Connection.QueryFirstOrDefaultAsync<Guid?>(new CommandDefinition(
            "SELECT Id FROM HrisSalaryComponents WHERE Code = 'REIMB_CLAIM' AND IsDeleted = 0;",
            transaction: scope.Transaction, cancellationToken: ct));
        if (!reimbCompId.HasValue)
        {
            reimbCompId = Guid.NewGuid();
            await scope.Connection.ExecuteAsync(new CommandDefinition("""
                INSERT INTO HrisSalaryComponents
                    (Id, Code, Name, ComponentType, CalculationType, FormulaExpression, IsFixedWage, IsTaxablePph21,
                     TaxIncomeCategory, IsBpjsBase, IsProrated, GlAccountDebit, GlAccountCredit, SortOrder,
                     IsSystemComponent, IsActive, CreatedAt, CreatedBy, IsDeleted)
                VALUES
                    (@Id, 'REIMB_CLAIM', 'Reimbursement Settlement', 'Earning', 'FixedAmount', NULL, 0, 0,
                     'Regular', 0, 0, '6170', '2110', 85, 1, 1, @Now, 'SYSTEM', 0);
                """, new { Id = reimbCompId.Value, Now = now }, scope.Transaction, cancellationToken: ct));
        }

        // 2. Seed 2-step approval rules (DirectManager -> ADMIN Finance/HR) for Reimbursement & Loans
        foreach (var code in new[] { "HRIS_REIMBURSEMENT_CLAIMS", "HRIS_LOAN_REQUESTS" })
        {
            var menu = menus.FirstOrDefault(m => m.Code.Equals(code, StringComparison.OrdinalIgnoreCase));
            if (menu is null) continue;
            var cnt = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition(
                "SELECT COUNT(1) FROM MenuApprovalSteps WHERE MenuId = @MenuId;",
                new { MenuId = menu.Id }, scope.Transaction, cancellationToken: ct));
            if (cnt == 0)
            {
                await scope.Connection.ExecuteAsync(new CommandDefinition(
                    "UPDATE AppMenus SET RequiresApproval = 1 WHERE Id = @MenuId;",
                    new { MenuId = menu.Id }, scope.Transaction, cancellationToken: ct));
                await scope.Connection.ExecuteAsync(new CommandDefinition("""
                    INSERT INTO MenuApprovalSteps (Id, MenuId, StepOrder, StepName, ApproverType, ApproverRoleId, ApproverUserId, IsMandatory)
                    VALUES
                        (@Id1, @MenuId, 1, 'Direct Manager Review', 'DirectManager', @AdminRoleId, NULL, 1),
                        (@Id2, @MenuId, 2, 'HR / Finance Approval', 'Role', @AdminRoleId, NULL, 1);
                    """, new { Id1 = Guid.NewGuid(), Id2 = Guid.NewGuid(), MenuId = menu.Id, AdminRoleId = adminRoleId },
                    scope.Transaction, cancellationToken: ct));
            }
        }

        // 3. Seed Reimbursement Types & Grade Override Policy
        var rmbCount = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM HrisReimbursementTypes WHERE IsDeleted = 0;",
            transaction: scope.Transaction, cancellationToken: ct));
        if (rmbCount == 0)
        {
            var medId = Guid.NewGuid();
            var trvId = Guid.NewGuid();
            var opsId = Guid.NewGuid();
            await scope.Connection.ExecuteAsync(new CommandDefinition("""
                INSERT INTO HrisReimbursementTypes
                    (Id, Code, Name, LimitPeriod, DefaultLimitAmount, RequiresReceipt, MaxBackdateDays,
                     DisbursementMode, SalaryComponentId, IsTaxablePph21, IsActive, CreatedAt, CreatedBy, IsDeleted)
                VALUES
                    (@M, 'MEDICAL', 'Medical & Optical', 'Annual', 5000000, 1, 45, 'ViaPayroll', @CompId, 0, 1, @Now, 'SYSTEM', 0),
                    (@T, 'TRAVEL', 'Business Travel', 'PerClaim', 7500000, 1, 30, 'SeparateTransfer', @CompId, 0, 1, @Now, 'SYSTEM', 0),
                    (@O, 'OPS_WFH', 'Operational & WFH', 'Monthly', 500000, 1, 30, 'ViaPayroll', @CompId, 0, 1, @Now, 'SYSTEM', 0);
                """, new { M = medId, T = trvId, O = opsId, CompId = reimbCompId.Value, Now = now }, scope.Transaction, cancellationToken: ct));

            var g3Id = await scope.Connection.QueryFirstOrDefaultAsync<Guid?>(new CommandDefinition(
                "SELECT Id FROM HrisJobGrades WHERE Code = 'G3' AND IsDeleted = 0;",
                transaction: scope.Transaction, cancellationToken: ct));
            if (g3Id.HasValue)
            {
                await scope.Connection.ExecuteAsync(new CommandDefinition("""
                    INSERT INTO HrisReimbursementPolicies
                        (Id, ReimbursementTypeId, JobGradeId, EmploymentType, LimitAmount, MinTenureMonths, IsActive, CreatedAt, CreatedBy, IsDeleted)
                    VALUES (@Id, @TypeId, @GradeId, NULL, 10000000, 0, 1, @Now, 'SYSTEM', 0);
                    """, new { Id = Guid.NewGuid(), TypeId = medId, GradeId = g3Id.Value, Now = now }, scope.Transaction, cancellationToken: ct));
            }
        }

        // 4. Seed Loan Policies
        var loanCount = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM HrisLoanPolicies WHERE IsDeleted = 0;",
            transaction: scope.Transaction, cancellationToken: ct));
        if (loanCount == 0)
        {
            var loanDedId = await scope.Connection.QueryFirstOrDefaultAsync<Guid?>(new CommandDefinition(
                "SELECT Id FROM HrisSalaryComponents WHERE Code = 'LOAN_DED' AND IsDeleted = 0;",
                transaction: scope.Transaction, cancellationToken: ct));

            await scope.Connection.ExecuteAsync(new CommandDefinition("""
                INSERT INTO HrisLoanPolicies
                    (Id, Code, Name, MaxLoanAmount, MaxLoanMultiplierOfBasic, MaxTenorMonths, MinTenureMonths,
                     AllowedEmploymentTypes, InterestType, AnnualInterestRatePercent, MaxDsrPercent, DeductionComponentId,
                     IsActive, CreatedAt, CreatedBy, IsDeleted)
                VALUES
                    (@Id1, 'KASBON_0', 'Emergency Kasbon (0% Interest)', 10000000, 1.5, 3, 0, 'PKWTT,PKWT', 'ZeroInterest', 0, 30, @DedId, 1, @Now, 'SYSTEM', 0),
                    (@Id2, 'LOAN_FLAT', 'Employee Loan (Flat 6%/yr)', 50000000, 3.0, 12, 3, 'PKWTT,PKWT', 'FlatAnnual', 6.0, 35, @DedId, 1, @Now, 'SYSTEM', 0);
                """, new { Id1 = Guid.NewGuid(), Id2 = Guid.NewGuid(), DedId = loanDedId, Now = now }, scope.Transaction, cancellationToken: ct));
        }

        await scope.CommitAsync(ct);
        logger.LogInformation("Seeded HRIS Phase 4 Wave 4.1 data (REIMB_CLAIM component, approval rules, 3 reimbursement types, 2 loan policies).");
    }
}
