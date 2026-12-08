using Dapper;
using EnterpriseBase.Application.Common.Interfaces;
using EnterpriseBase.Application.Common.Settings;
using EnterpriseBase.Domain.Constants;
using EnterpriseBase.Domain.Entities;
using EnterpriseBase.Infrastructure.Persistence.Dapper;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace EnterpriseBase.Infrastructure.Persistence;

public sealed class DatabaseInitializer(
    IDapperUnitOfWork unitOfWork,
    DatabaseMigrationRunner migrationRunner,
    IOptions<ClientConfigurationOptions> clientOptions,
    IPasswordHasher passwordHasher,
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

        async Task<AppRole> EnsureRoleAsync(string code, string name, string desc, string color, bool isSystem, bool isDefault)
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
                IsSystemRole = isSystem,
                IsDefault = isDefault,
                CreatedAt = now,
                CreatedBy = "SYSTEM"
            };

            await scope.Connection.ExecuteAsync(new CommandDefinition("""
                INSERT INTO AppRoles
                    (Id, Code, Name, Description, AccentColor, IsSystemRole, IsDefault, CreatedAt, CreatedBy, IsDeleted)
                VALUES
                    (@Id, @Code, @Name, @Description, @AccentColor, @IsSystemRole, @IsDefault, @CreatedAt, @CreatedBy, 0);
                """, role, scope.Transaction, cancellationToken: ct));

            existingRoles[code] = role;
            return role;
        }

        var superAdminRole = await EnsureRoleAsync("SUPER_ADMIN", "Super Administrator",
            "Unrestricted platform administrator with full RBAC, menu, approval, audit, and system access.",
            "#8C57FF", true, false);

        var adminRole = await EnsureRoleAsync("ADMIN", "Tenant Admin",
            "Operational administrator managing users, roles, Step-1 approvals, and inspecting activity logs.",
            "#16B1FF", true, false);

        var staffRole = await EnsureRoleAsync("STAFF", "Standard Staff",
            "Standard user able to create & submit draft documents and track submission progress.",
            "#56CA00", false, true);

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
            Permissions.AuditLogs.View,
            Permissions.ClientConfig.View
        };
        foreach (var p in allPermissions.Where(x => adminPermCodes.Contains(x.Code)))
            await GrantPermissionAsync(adminRole.Id, p.Id);

        var adminMenuCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "DASHBOARD", "APPROVAL_INBOX", "PURCHASE_REQUESTS", "USERS", "ROLES", "AUDIT_LOGS", "CLIENT_PROFILE"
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
            Permissions.PurchaseRequests.Edit, Permissions.PurchaseRequests.Delete, Permissions.PurchaseRequests.Submit
        };
        foreach (var p in allPermissions.Where(x => staffPermCodes.Contains(x.Code)))
            await GrantPermissionAsync(staffRole.Id, p.Id);

        var staffMenuCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "DASHBOARD", "APPROVAL_INBOX", "PURCHASE_REQUESTS", "USERS"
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
}
