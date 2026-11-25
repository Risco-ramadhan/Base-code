using EnterpriseBase.Application.Common.Interfaces;
using EnterpriseBase.Application.Common.Settings;
using EnterpriseBase.Domain.Constants;
using EnterpriseBase.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace EnterpriseBase.Infrastructure.Persistence;

public sealed class DatabaseInitializer(
    AppDbContext dbContext,
    IOptions<ClientConfigurationOptions> clientOptions,
    IPasswordHasher passwordHasher,
    ILogger<DatabaseInitializer> logger,
    ProductMiSeeder? productMiSeeder = null,
    ProductMiPhase2Seeder? productMiPhase2Seeder = null,
    ProductMiPhase3Seeder? productMiPhase3Seeder = null,
    ProductMiPhase4Seeder? productMiPhase4Seeder = null)
{
    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        var config = clientOptions.Value;

        if (config.Database.AutoMigrateOnStartup)
        {
            var provider = config.Database.Provider;
            logger.LogInformation("Initializing database for client [{ClientCode}] using provider [{Provider}]...",
                config.ClientCode, provider);

            if (provider.Equals("SqlServer", StringComparison.OrdinalIgnoreCase) &&
                dbContext.Database.GetMigrations().Any())
            {
                await dbContext.Database.MigrateAsync(cancellationToken);
            }
            else
            {
                await dbContext.Database.EnsureCreatedAsync(cancellationToken);
            }
        }

        if (config.Database.AutoSeedOnStartup)
        {
            await SeedPermissionsAsync(cancellationToken);
            var menus = await SeedMenusAsync(cancellationToken);
            var roles = await SeedRolesAsync(menus, cancellationToken);
            await SeedInitialUsersAsync(config, roles, cancellationToken);
            await SeedDefaultApprovalRulesAndSamplesAsync(menus, roles, cancellationToken);
            if (productMiSeeder is not null)
            {
                await productMiSeeder.SeedAsync(menus, roles, cancellationToken);
            }
            if (productMiPhase2Seeder is not null)
            {
                await productMiPhase2Seeder.SeedAsync(menus, roles, cancellationToken);
            }
            if (productMiPhase3Seeder is not null)
            {
                await productMiPhase3Seeder.SeedAsync(menus, roles, cancellationToken);
            }
            if (productMiPhase4Seeder is not null)
            {
                await productMiPhase4Seeder.SeedAsync(menus, roles, cancellationToken);
            }
        }
    }

    private async Task SeedPermissionsAsync(CancellationToken ct)
    {
        var existingCodes = await dbContext.Permissions
            .Select(p => p.Code)
            .ToListAsync(ct);

        var existingSet = existingCodes.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var toAdd = new List<AppPermission>();

        foreach (var def in Permissions.All)
        {
            if (!existingSet.Contains(def.Code))
            {
                toAdd.Add(new AppPermission
                {
                    Id = Guid.NewGuid(),
                    Code = def.Code,
                    Group = def.Group,
                    Name = def.Name,
                    Description = def.Description,
                    RequiredModule = def.RequiredModule
                });
            }
        }

        if (toAdd.Count > 0)
        {
            await dbContext.Permissions.AddRangeAsync(toAdd, ct);
            await dbContext.SaveChangesAsync(ct);
            logger.LogInformation("Seeded {Count} permissions.", toAdd.Count);
        }
    }

    private async Task<List<AppMenu>> SeedMenusAsync(CancellationToken ct)
    {
        var existingMenus = await dbContext.Menus.IgnoreQueryFilters().ToListAsync(ct);
        var existingCodes = existingMenus.Select(m => m.Code).ToHashSet(StringComparer.OrdinalIgnoreCase);

        var defaultMenus = new List<AppMenu>
        {
            new()
            {
                Id = Guid.NewGuid(),
                Code = "DASHBOARD",
                Title = "Dashboard",
                SectionTitle = "OVERVIEW",
                Icon = "mdi-view-dashboard-outline",
                RoutePath = "/dashboard",
                PermissionCode = Permissions.Dashboard.View,
                SortOrder = 1,
                IsVisible = true,
                IsSystemMenu = true
            },
            new()
            {
                Id = Guid.NewGuid(),
                Code = "APPROVAL_INBOX",
                Title = "Approval Center",
                SectionTitle = "WORKFLOW & TRANSACTIONS",
                Icon = "mdi-checkbox-marked-circle-auto-outline",
                RoutePath = "/approvals",
                PermissionCode = Permissions.Approvals.ViewInbox,
                RequiredModule = ClientModules.ApprovalWorkflow,
                BadgeText = "INBOX",
                BadgeColor = "warning",
                SortOrder = 5,
                IsVisible = true,
                IsSystemMenu = true
            },
            new()
            {
                Id = Guid.NewGuid(),
                Code = "PURCHASE_REQUESTS",
                Title = "Purchase Requests",
                SectionTitle = "WORKFLOW & TRANSACTIONS",
                Icon = "mdi-file-document-check-outline",
                RoutePath = "/purchase-requests",
                PermissionCode = Permissions.PurchaseRequests.View,
                RequiredModule = ClientModules.PurchaseRequests,
                BadgeText = "2-STEP",
                BadgeColor = "success",
                SortOrder = 6,
                IsVisible = true,
                IsSystemMenu = true,
                RequiresApproval = true
            },
            new()
            {
                Id = Guid.NewGuid(),
                Code = "USERS",
                Title = "Users",
                SectionTitle = "IDENTITY & ACCESS",
                Icon = "mdi-account-group-outline",
                RoutePath = "/users",
                PermissionCode = Permissions.Users.View,
                RequiredModule = ClientModules.UserManagement,
                SortOrder = 10,
                IsVisible = true,
                IsSystemMenu = true
            },
            new()
            {
                Id = Guid.NewGuid(),
                Code = "ROLES",
                Title = "Roles & Permissions",
                SectionTitle = "IDENTITY & ACCESS",
                Icon = "mdi-shield-account-outline",
                RoutePath = "/roles",
                PermissionCode = Permissions.Roles.View,
                RequiredModule = ClientModules.RolePermissionManagement,
                BadgeText = "RBAC",
                BadgeColor = "primary",
                SortOrder = 20,
                IsVisible = true,
                IsSystemMenu = true
            },
            new()
            {
                Id = Guid.NewGuid(),
                Code = "MENUS",
                Title = "Menu Management",
                SectionTitle = "SYSTEM & PLATFORM",
                Icon = "mdi-file-tree-outline",
                RoutePath = "/menus",
                PermissionCode = Permissions.Menus.View,
                RequiredModule = ClientModules.MenuManagement,
                SortOrder = 30,
                IsVisible = true,
                IsSystemMenu = true
            },
            new()
            {
                Id = Guid.NewGuid(),
                Code = "AUDIT_LOGS",
                Title = "Audit Trail",
                SectionTitle = "SYSTEM & PLATFORM",
                Icon = "mdi-history",
                RoutePath = "/audit-logs",
                PermissionCode = Permissions.AuditLogs.View,
                RequiredModule = ClientModules.AuditTrail,
                SortOrder = 40,
                IsVisible = true,
                IsSystemMenu = true
            },
            new()
            {
                Id = Guid.NewGuid(),
                Code = "CLIENT_PROFILE",
                Title = "Client Server Setup",
                SectionTitle = "SYSTEM & PLATFORM",
                Icon = "mdi-server-security",
                RoutePath = "/client-profile",
                PermissionCode = Permissions.ClientConfig.View,
                RequiredModule = ClientModules.SystemSettings,
                BadgeText = "CONFIG",
                BadgeColor = "info",
                SortOrder = 50,
                IsVisible = true,
                IsSystemMenu = true
            }
        };

        var newMenus = defaultMenus.Where(m => !existingCodes.Contains(m.Code)).ToList();
        if (newMenus.Count > 0)
        {
            await dbContext.Menus.AddRangeAsync(newMenus, ct);
            await dbContext.SaveChangesAsync(ct);
            logger.LogInformation("Seeded {Count} navigation menus.", newMenus.Count);
        }

        return await dbContext.Menus.Where(m => !m.IsDeleted).ToListAsync(ct);
    }

    private async Task<Dictionary<string, AppRole>> SeedRolesAsync(List<AppMenu> menus, CancellationToken ct)
    {
        var allPermissions = await dbContext.Permissions.ToListAsync(ct);
        var existingRoles = await dbContext.Roles
            .Include(r => r.RolePermissions)
            .Include(r => r.RoleMenus)
            .ToDictionaryAsync(r => r.Code, StringComparer.OrdinalIgnoreCase, ct);

        if (!existingRoles.TryGetValue("SUPER_ADMIN", out var superAdminRole))
        {
            superAdminRole = new AppRole
            {
                Id = Guid.NewGuid(),
                Code = "SUPER_ADMIN",
                Name = "Super Administrator",
                Description = "Unrestricted platform administrator with full RBAC, menu, approval, audit, and system access.",
                AccentColor = "#8C57FF",
                IsSystemRole = true,
                IsDefault = false
            };
            dbContext.Roles.Add(superAdminRole);
            existingRoles["SUPER_ADMIN"] = superAdminRole;
        }

        if (!existingRoles.TryGetValue("ADMIN", out var adminRole))
        {
            adminRole = new AppRole
            {
                Id = Guid.NewGuid(),
                Code = "ADMIN",
                Name = "Tenant Admin",
                Description = "Operational administrator managing users, roles, Step-1 approvals, and inspecting activity logs.",
                AccentColor = "#16B1FF",
                IsSystemRole = true,
                IsDefault = false
            };
            dbContext.Roles.Add(adminRole);
            existingRoles["ADMIN"] = adminRole;
        }

        if (!existingRoles.TryGetValue("STAFF", out var staffRole))
        {
            staffRole = new AppRole
            {
                Id = Guid.NewGuid(),
                Code = "STAFF",
                Name = "Standard Staff",
                Description = "Standard user able to create & submit draft documents and track submission progress.",
                AccentColor = "#56CA00",
                IsSystemRole = false,
                IsDefault = true
            };
            dbContext.Roles.Add(staffRole);
            existingRoles["STAFF"] = staffRole;
        }

        await dbContext.SaveChangesAsync(ct);

        // SuperAdmin always receives every permission and every menu
        var superAdminPermIds = superAdminRole.RolePermissions.Select(rp => rp.PermissionId).ToHashSet();
        foreach (var perm in allPermissions.Where(p => !superAdminPermIds.Contains(p.Id)))
            dbContext.RolePermissions.Add(new RolePermission { RoleId = superAdminRole.Id, PermissionId = perm.Id });

        var superAdminMenuIds = superAdminRole.RoleMenus.Select(rm => rm.MenuId).ToHashSet();
        foreach (var menu in menus.Where(m => !superAdminMenuIds.Contains(m.Id)))
            dbContext.RoleMenus.Add(new RoleMenu { RoleId = superAdminRole.Id, MenuId = menu.Id });

        // Ensure Admin has core + workflow permissions/menus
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
        var existingAdminPermIds = adminRole.RolePermissions.Select(rp => rp.PermissionId).ToHashSet();
        foreach (var perm in allPermissions.Where(p => adminPermCodes.Contains(p.Code) && !existingAdminPermIds.Contains(p.Id)))
            dbContext.RolePermissions.Add(new RolePermission { RoleId = adminRole.Id, PermissionId = perm.Id });

        var adminMenuCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "DASHBOARD", "APPROVAL_INBOX", "PURCHASE_REQUESTS", "USERS", "ROLES", "AUDIT_LOGS", "CLIENT_PROFILE"
        };
        var existingAdminMenuIds = adminRole.RoleMenus.Select(rm => rm.MenuId).ToHashSet();
        foreach (var menu in menus.Where(m => adminMenuCodes.Contains(m.Code) && !existingAdminMenuIds.Contains(m.Id)))
            dbContext.RoleMenus.Add(new RoleMenu { RoleId = adminRole.Id, MenuId = menu.Id });

        // Ensure Staff has dashboard + purchase request create/submit + inbox view
        var staffPermCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            Permissions.Dashboard.View,
            Permissions.Users.View,
            Permissions.Approvals.ViewInbox,
            Permissions.PurchaseRequests.View, Permissions.PurchaseRequests.Create,
            Permissions.PurchaseRequests.Edit, Permissions.PurchaseRequests.Delete, Permissions.PurchaseRequests.Submit
        };
        var existingStaffPermIds = staffRole.RolePermissions.Select(rp => rp.PermissionId).ToHashSet();
        foreach (var perm in allPermissions.Where(p => staffPermCodes.Contains(p.Code) && !existingStaffPermIds.Contains(p.Id)))
            dbContext.RolePermissions.Add(new RolePermission { RoleId = staffRole.Id, PermissionId = perm.Id });

        var staffMenuCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "DASHBOARD", "APPROVAL_INBOX", "PURCHASE_REQUESTS", "USERS"
        };
        var existingStaffMenuIds = staffRole.RoleMenus.Select(rm => rm.MenuId).ToHashSet();
        foreach (var menu in menus.Where(m => staffMenuCodes.Contains(m.Code) && !existingStaffMenuIds.Contains(m.Id)))
            dbContext.RoleMenus.Add(new RoleMenu { RoleId = staffRole.Id, MenuId = menu.Id });

        await dbContext.SaveChangesAsync(ct);
        return existingRoles;
    }

    private async Task SeedInitialUsersAsync(
        ClientConfigurationOptions config,
        Dictionary<string, AppRole> roles,
        CancellationToken ct)
    {
        var superAdminExists = await dbContext.Users
            .IgnoreQueryFilters()
            .AnyAsync(u => u.Email == config.InitialSuperAdmin.Email || u.Username == config.InitialSuperAdmin.Username, ct);

        if (!superAdminExists)
        {
            var superAdmin = new AppUser
            {
                Id = Guid.NewGuid(),
                Username = config.InitialSuperAdmin.Username,
                Email = config.InitialSuperAdmin.Email,
                FullName = config.InitialSuperAdmin.FullName,
                JobTitle = "Platform Architect",
                PhoneNumber = "+62 812-0000-0001",
                PasswordHash = passwordHasher.HashPassword(config.InitialSuperAdmin.Password),
                IsActive = true,
                IsSystemUser = true
            };

            dbContext.Users.Add(superAdmin);
            dbContext.UserRoles.Add(new UserRole { UserId = superAdmin.Id, RoleId = roles["SUPER_ADMIN"].Id });

            var managerUser = new AppUser
            {
                Id = Guid.NewGuid(),
                Username = "ops.admin",
                Email = "manager@materio.local",
                FullName = "Nadia Kusuma",
                JobTitle = "Operations Admin",
                PhoneNumber = "+62 812-0000-0002",
                PasswordHash = passwordHasher.HashPassword("Manager123!"),
                IsActive = true,
                IsSystemUser = false
            };

            var staffUser = new AppUser
            {
                Id = Guid.NewGuid(),
                Username = "budi.staff",
                Email = "staff@materio.local",
                FullName = "Budi Santoso",
                JobTitle = "Business Analyst",
                PhoneNumber = "+62 812-0000-0003",
                PasswordHash = passwordHasher.HashPassword("Staff123!"),
                IsActive = true,
                IsSystemUser = false
            };

            dbContext.Users.AddRange(managerUser, staffUser);
            dbContext.UserRoles.Add(new UserRole { UserId = managerUser.Id, RoleId = roles["ADMIN"].Id });
            dbContext.UserRoles.Add(new UserRole { UserId = staffUser.Id, RoleId = roles["STAFF"].Id });

            await dbContext.SaveChangesAsync(ct);
            logger.LogInformation("Seeded initial SuperAdmin [{Email}] and sample RBAC users.", superAdmin.Email);
        }
    }

    private async Task SeedDefaultApprovalRulesAndSamplesAsync(
        List<AppMenu> menus,
        Dictionary<string, AppRole> roles,
        CancellationToken ct)
    {
        var prMenu = menus.FirstOrDefault(m => m.Code == "PURCHASE_REQUESTS");
        if (prMenu is null) return;

        var hasSteps = await dbContext.MenuApprovalSteps.AnyAsync(s => s.MenuId == prMenu.Id, ct);
        if (!hasSteps)
        {
            prMenu.RequiresApproval = true;
            dbContext.MenuApprovalSteps.AddRange(
                new MenuApprovalStep
                {
                    Id = Guid.NewGuid(),
                    MenuId = prMenu.Id,
                    StepOrder = 1,
                    StepName = "Operational Admin Verification",
                    ApproverRoleId = roles["ADMIN"].Id,
                    IsMandatory = true
                },
                new MenuApprovalStep
                {
                    Id = Guid.NewGuid(),
                    MenuId = prMenu.Id,
                    StepOrder = 2,
                    StepName = "Executive Final Approval",
                    ApproverRoleId = roles["SUPER_ADMIN"].Id,
                    IsMandatory = true
                });
            await dbContext.SaveChangesAsync(ct);
            logger.LogInformation("Seeded 2-step approval rule on PURCHASE_REQUESTS menu.");
        }

        if (await dbContext.PurchaseRequests.IgnoreQueryFilters().AnyAsync(ct))
            return;

        var staffUser = await dbContext.Users.FirstOrDefaultAsync(u => u.Username == "budi.staff", ct)
            ?? await dbContext.Users.FirstAsync(ct);
        var adminUser = await dbContext.Users.FirstOrDefaultAsync(u => u.Username == "ops.admin", ct) ?? staffUser;
        var superAdmin = await dbContext.Users.FirstOrDefaultAsync(u => u.IsSystemUser, ct) ?? staffUser;
        var now = DateTime.UtcNow;

        // 1. DRAFT sample
        var prDraft = new PurchaseRequest
        {
            Id = Guid.NewGuid(),
            DocumentNumber = "PR-202611-0001",
            Title = "Q4 Workstation Monitors (10 Units)",
            Department = "Engineering",
            VendorName = "PT Solusi Hardware Prima",
            TotalAmount = 32500000m,
            Currency = "IDR",
            Notes = "Still verifying final quotation before submitting.",
            ApprovalStatus = ApprovalStatus.Draft,
            CreatedBy = staffUser.Username,
            CreatedAt = now.AddHours(-5)
        };

        // 2. PENDING (Step 1 of 2) sample
        var prPendingId = Guid.NewGuid();
        var instPendingId = Guid.NewGuid();
        var prPending = new PurchaseRequest
        {
            Id = prPendingId,
            DocumentNumber = "PR-202611-0002",
            Title = "Annual Cloud Infrastructure Renewal",
            Department = "IT Infrastructure",
            VendorName = "CloudScale Indonesia",
            TotalAmount = 148000000m,
            Currency = "IDR",
            Notes = "Production SQL & Kubernetes cluster renewal for 12 months.",
            ApprovalStatus = ApprovalStatus.Pending,
            CurrentStepOrder = 1,
            TotalSteps = 2,
            ApprovalInstanceId = instPendingId,
            SubmittedAt = now.AddHours(-4),
            SubmittedBy = staffUser.FullName,
            CreatedBy = staffUser.Username,
            CreatedAt = now.AddHours(-4)
        };

        var instPending = new ApprovalInstance
        {
            Id = instPendingId,
            MenuCode = prMenu.Code,
            MenuTitle = prMenu.Title,
            EntityName = nameof(PurchaseRequest),
            EntityId = prPendingId,
            DocumentNumber = prPending.DocumentNumber,
            DocumentTitle = prPending.Title,
            DocumentSummary = $"{prPending.Department} • Vendor: {prPending.VendorName} • IDR {prPending.TotalAmount:N0}",
            RoutePath = prMenu.RoutePath,
            Status = ApprovalStatus.Pending,
            CurrentStepOrder = 1,
            TotalSteps = 2,
            RequestedByUserId = staffUser.Id,
            RequestedByName = staffUser.FullName,
            RequestedAt = now.AddHours(-4),
            Steps =
            [
                new ApprovalInstanceStep
                {
                    Id = Guid.NewGuid(), ApprovalInstanceId = instPendingId, StepOrder = 1,
                    StepName = "Operational Admin Verification", ApproverRoleId = roles["ADMIN"].Id,
                    ApproverRoleCode = "ADMIN", ApproverRoleName = roles["ADMIN"].Name, StepStatus = ApprovalStatus.Pending
                },
                new ApprovalInstanceStep
                {
                    Id = Guid.NewGuid(), ApprovalInstanceId = instPendingId, StepOrder = 2,
                    StepName = "Executive Final Approval", ApproverRoleId = roles["SUPER_ADMIN"].Id,
                    ApproverRoleCode = "SUPER_ADMIN", ApproverRoleName = roles["SUPER_ADMIN"].Name, StepStatus = ApprovalStatus.Pending
                }
            ],
            ActionLogs =
            [
                new ApprovalActionLog
                {
                    Id = Guid.NewGuid(), ApprovalInstanceId = instPendingId, StepOrder = 1, ActionType = "SUBMIT",
                    FromStatus = ApprovalStatus.Draft, ToStatus = ApprovalStatus.Pending,
                    ActorUserId = staffUser.Id, ActorName = staffUser.FullName,
                    Comments = "Submitted for 2-level approval.", CreatedAt = now.AddHours(-4)
                }
            ]
        };

        // 3. APPROVED sample
        var prApprovedId = Guid.NewGuid();
        var instApprovedId = Guid.NewGuid();
        var prApproved = new PurchaseRequest
        {
            Id = prApprovedId,
            DocumentNumber = "PR-202611-0003",
            Title = "Enterprise Security Audit & Pentest",
            Department = "Information Security",
            VendorName = "CyberGuard Advisory",
            TotalAmount = 75000000m,
            Currency = "IDR",
            Notes = "ISO 27001 pre-assessment scope.",
            ApprovalStatus = ApprovalStatus.Approved,
            CurrentStepOrder = 2,
            TotalSteps = 2,
            ApprovalInstanceId = instApprovedId,
            SubmittedAt = now.AddDays(-2),
            SubmittedBy = staffUser.FullName,
            FinalizedAt = now.AddDays(-1),
            FinalizedBy = superAdmin.FullName,
            StatusRemarks = "Approved for Q4 security roadmap.",
            CreatedBy = staffUser.Username,
            CreatedAt = now.AddDays(-2)
        };

        var instApproved = new ApprovalInstance
        {
            Id = instApprovedId,
            MenuCode = prMenu.Code,
            MenuTitle = prMenu.Title,
            EntityName = nameof(PurchaseRequest),
            EntityId = prApprovedId,
            DocumentNumber = prApproved.DocumentNumber,
            DocumentTitle = prApproved.Title,
            DocumentSummary = $"{prApproved.Department} • Vendor: {prApproved.VendorName} • IDR {prApproved.TotalAmount:N0}",
            RoutePath = prMenu.RoutePath,
            Status = ApprovalStatus.Approved,
            CurrentStepOrder = 2,
            TotalSteps = 2,
            RequestedByUserId = staffUser.Id,
            RequestedByName = staffUser.FullName,
            RequestedAt = now.AddDays(-2),
            CompletedAt = now.AddDays(-1),
            CompletedByName = superAdmin.FullName,
            FinalRemarks = "Approved for Q4 security roadmap.",
            Steps =
            [
                new ApprovalInstanceStep
                {
                    Id = Guid.NewGuid(), ApprovalInstanceId = instApprovedId, StepOrder = 1,
                    StepName = "Operational Admin Verification", ApproverRoleId = roles["ADMIN"].Id,
                    ApproverRoleCode = "ADMIN", ApproverRoleName = roles["ADMIN"].Name,
                    StepStatus = ApprovalStatus.Approved, ActionByUserId = adminUser.Id,
                    ActionByName = adminUser.FullName, ActionAt = now.AddDays(-1).AddHours(-6), Comments = "Budget verified."
                },
                new ApprovalInstanceStep
                {
                    Id = Guid.NewGuid(), ApprovalInstanceId = instApprovedId, StepOrder = 2,
                    StepName = "Executive Final Approval", ApproverRoleId = roles["SUPER_ADMIN"].Id,
                    ApproverRoleCode = "SUPER_ADMIN", ApproverRoleName = roles["SUPER_ADMIN"].Name,
                    StepStatus = ApprovalStatus.Approved, ActionByUserId = superAdmin.Id,
                    ActionByName = superAdmin.FullName, ActionAt = now.AddDays(-1), Comments = "Approved for Q4 security roadmap."
                }
            ],
            ActionLogs =
            [
                new ApprovalActionLog { Id = Guid.NewGuid(), ApprovalInstanceId = instApprovedId, StepOrder = 1, ActionType = "SUBMIT", FromStatus = ApprovalStatus.Draft, ToStatus = ApprovalStatus.Pending, ActorUserId = staffUser.Id, ActorName = staffUser.FullName, Comments = "Submitted for approval.", CreatedAt = now.AddDays(-2) },
                new ApprovalActionLog { Id = Guid.NewGuid(), ApprovalInstanceId = instApprovedId, StepOrder = 1, ActionType = "APPROVE_STEP", FromStatus = ApprovalStatus.Pending, ToStatus = ApprovalStatus.Pending, ActorUserId = adminUser.Id, ActorName = adminUser.FullName, Comments = "Budget verified.", CreatedAt = now.AddDays(-1).AddHours(-6) },
                new ApprovalActionLog { Id = Guid.NewGuid(), ApprovalInstanceId = instApprovedId, StepOrder = 2, ActionType = "APPROVE_FINAL", FromStatus = ApprovalStatus.Pending, ToStatus = ApprovalStatus.Approved, ActorUserId = superAdmin.Id, ActorName = superAdmin.FullName, Comments = "Approved for Q4 security roadmap.", CreatedAt = now.AddDays(-1) }
            ]
        };

        // 4. REJECTED (Final) sample
        var prRejectedId = Guid.NewGuid();
        var instRejectedId = Guid.NewGuid();
        var prRejected = new PurchaseRequest
        {
            Id = prRejectedId,
            DocumentNumber = "PR-202611-0004",
            Title = "Unbudgeted Office Espresso Machine Upgrade",
            Department = "General Affairs",
            VendorName = "Kopi Nusantara Tech",
            TotalAmount = 42000000m,
            Currency = "IDR",
            Notes = "Pantry lounge upgrade request.",
            ApprovalStatus = ApprovalStatus.Rejected,
            CurrentStepOrder = 1,
            TotalSteps = 2,
            ApprovalInstanceId = instRejectedId,
            SubmittedAt = now.AddDays(-3),
            SubmittedBy = staffUser.FullName,
            FinalizedAt = now.AddDays(-3).AddHours(3),
            FinalizedBy = adminUser.FullName,
            StatusRemarks = "Exceeds Q4 GA budget cap; please propose in FY2027 budget.",
            CreatedBy = staffUser.Username,
            CreatedAt = now.AddDays(-3)
        };

        var instRejected = new ApprovalInstance
        {
            Id = instRejectedId,
            MenuCode = prMenu.Code,
            MenuTitle = prMenu.Title,
            EntityName = nameof(PurchaseRequest),
            EntityId = prRejectedId,
            DocumentNumber = prRejected.DocumentNumber,
            DocumentTitle = prRejected.Title,
            DocumentSummary = $"{prRejected.Department} • Vendor: {prRejected.VendorName} • IDR {prRejected.TotalAmount:N0}",
            RoutePath = prMenu.RoutePath,
            Status = ApprovalStatus.Rejected,
            CurrentStepOrder = 1,
            TotalSteps = 2,
            RequestedByUserId = staffUser.Id,
            RequestedByName = staffUser.FullName,
            RequestedAt = now.AddDays(-3),
            CompletedAt = now.AddDays(-3).AddHours(3),
            CompletedByName = adminUser.FullName,
            FinalRemarks = prRejected.StatusRemarks,
            Steps =
            [
                new ApprovalInstanceStep
                {
                    Id = Guid.NewGuid(), ApprovalInstanceId = instRejectedId, StepOrder = 1,
                    StepName = "Operational Admin Verification", ApproverRoleId = roles["ADMIN"].Id,
                    ApproverRoleCode = "ADMIN", ApproverRoleName = roles["ADMIN"].Name,
                    StepStatus = ApprovalStatus.Rejected, ActionByUserId = adminUser.Id,
                    ActionByName = adminUser.FullName, ActionAt = now.AddDays(-3).AddHours(3), Comments = prRejected.StatusRemarks
                },
                new ApprovalInstanceStep
                {
                    Id = Guid.NewGuid(), ApprovalInstanceId = instRejectedId, StepOrder = 2,
                    StepName = "Executive Final Approval", ApproverRoleId = roles["SUPER_ADMIN"].Id,
                    ApproverRoleCode = "SUPER_ADMIN", ApproverRoleName = roles["SUPER_ADMIN"].Name, StepStatus = ApprovalStatus.Pending
                }
            ],
            ActionLogs =
            [
                new ApprovalActionLog { Id = Guid.NewGuid(), ApprovalInstanceId = instRejectedId, StepOrder = 1, ActionType = "SUBMIT", FromStatus = ApprovalStatus.Draft, ToStatus = ApprovalStatus.Pending, ActorUserId = staffUser.Id, ActorName = staffUser.FullName, Comments = "Submitted for approval.", CreatedAt = now.AddDays(-3) },
                new ApprovalActionLog { Id = Guid.NewGuid(), ApprovalInstanceId = instRejectedId, StepOrder = 1, ActionType = "REJECT", FromStatus = ApprovalStatus.Pending, ToStatus = ApprovalStatus.Rejected, ActorUserId = adminUser.Id, ActorName = adminUser.FullName, Comments = prRejected.StatusRemarks, CreatedAt = now.AddDays(-3).AddHours(3) }
            ]
        };

        // 5. VOID (Final) sample
        var prVoidId = Guid.NewGuid();
        var instVoidId = Guid.NewGuid();
        var prVoid = new PurchaseRequest
        {
            Id = prVoidId,
            DocumentNumber = "PR-202611-0005",
            Title = "Legacy CRM Seat Licenses (25 Users)",
            Department = "Sales Operations",
            VendorName = "GlobalSoft Reseller",
            TotalAmount = 55000000m,
            Currency = "IDR",
            Notes = "Voided because company migrated to internal ERP CRM.",
            ApprovalStatus = ApprovalStatus.Void,
            CurrentStepOrder = 2,
            TotalSteps = 2,
            ApprovalInstanceId = instVoidId,
            SubmittedAt = now.AddDays(-5),
            SubmittedBy = staffUser.FullName,
            FinalizedAt = now.AddDays(-4),
            FinalizedBy = superAdmin.FullName,
            StatusRemarks = "Voided: vendor contract cancelled after internal migration.",
            CreatedBy = staffUser.Username,
            CreatedAt = now.AddDays(-5)
        };

        var instVoid = new ApprovalInstance
        {
            Id = instVoidId,
            MenuCode = prMenu.Code,
            MenuTitle = prMenu.Title,
            EntityName = nameof(PurchaseRequest),
            EntityId = prVoidId,
            DocumentNumber = prVoid.DocumentNumber,
            DocumentTitle = prVoid.Title,
            DocumentSummary = $"{prVoid.Department} • Vendor: {prVoid.VendorName} • IDR {prVoid.TotalAmount:N0}",
            RoutePath = prMenu.RoutePath,
            Status = ApprovalStatus.Void,
            CurrentStepOrder = 2,
            TotalSteps = 2,
            RequestedByUserId = staffUser.Id,
            RequestedByName = staffUser.FullName,
            RequestedAt = now.AddDays(-5),
            CompletedAt = now.AddDays(-4),
            CompletedByName = superAdmin.FullName,
            FinalRemarks = prVoid.StatusRemarks,
            Steps =
            [
                new ApprovalInstanceStep
                {
                    Id = Guid.NewGuid(), ApprovalInstanceId = instVoidId, StepOrder = 1,
                    StepName = "Operational Admin Verification", ApproverRoleId = roles["ADMIN"].Id,
                    ApproverRoleCode = "ADMIN", ApproverRoleName = roles["ADMIN"].Name,
                    StepStatus = ApprovalStatus.Approved, ActionByUserId = adminUser.Id,
                    ActionByName = adminUser.FullName, ActionAt = now.AddDays(-5).AddHours(2), Comments = "Verified."
                },
                new ApprovalInstanceStep
                {
                    Id = Guid.NewGuid(), ApprovalInstanceId = instVoidId, StepOrder = 2,
                    StepName = "Executive Final Approval", ApproverRoleId = roles["SUPER_ADMIN"].Id,
                    ApproverRoleCode = "SUPER_ADMIN", ApproverRoleName = roles["SUPER_ADMIN"].Name,
                    StepStatus = ApprovalStatus.Approved, ActionByUserId = superAdmin.Id,
                    ActionByName = superAdmin.FullName, ActionAt = now.AddDays(-5).AddHours(4), Comments = "Approved."
                }
            ],
            ActionLogs =
            [
                new ApprovalActionLog { Id = Guid.NewGuid(), ApprovalInstanceId = instVoidId, StepOrder = 1, ActionType = "SUBMIT", FromStatus = ApprovalStatus.Draft, ToStatus = ApprovalStatus.Pending, ActorUserId = staffUser.Id, ActorName = staffUser.FullName, Comments = "Submitted.", CreatedAt = now.AddDays(-5) },
                new ApprovalActionLog { Id = Guid.NewGuid(), ApprovalInstanceId = instVoidId, StepOrder = 2, ActionType = "APPROVE_FINAL", FromStatus = ApprovalStatus.Pending, ToStatus = ApprovalStatus.Approved, ActorUserId = superAdmin.Id, ActorName = superAdmin.FullName, Comments = "Approved.", CreatedAt = now.AddDays(-5).AddHours(4) },
                new ApprovalActionLog { Id = Guid.NewGuid(), ApprovalInstanceId = instVoidId, ActionType = "VOID", FromStatus = ApprovalStatus.Approved, ToStatus = ApprovalStatus.Void, ActorUserId = superAdmin.Id, ActorName = superAdmin.FullName, Comments = prVoid.StatusRemarks, CreatedAt = now.AddDays(-4) }
            ]
        };

        dbContext.PurchaseRequests.AddRange(prDraft, prPending, prApproved, prRejected, prVoid);
        dbContext.ApprovalInstances.AddRange(instPending, instApproved, instRejected, instVoid);
        await dbContext.SaveChangesAsync(ct);
        logger.LogInformation("Seeded 5 sample Purchase Requests demonstrating Draft, Pending, Approved, Rejected, and Void lifecycles.");
    }
}
