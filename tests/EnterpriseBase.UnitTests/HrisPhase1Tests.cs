using Dapper;
using EnterpriseBase.Application.Common.Interfaces;
using EnterpriseBase.Application.Common.Settings;
using EnterpriseBase.Application.Features.Approvals;
using EnterpriseBase.Application.Features.Hris;
using EnterpriseBase.Domain.Constants;
using EnterpriseBase.Domain.Entities;
using EnterpriseBase.Domain.Exceptions;
using EnterpriseBase.Infrastructure.Handlers;
using EnterpriseBase.Infrastructure.Persistence;
using EnterpriseBase.Infrastructure.Persistence.Dapper;
using EnterpriseBase.Infrastructure.Services;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace EnterpriseBase.UnitTests;

public sealed class HrisPhase1Tests
{
    private static async Task<(
        SqliteConnection Connection,
        SqlConnectionFactory Factory,
        DapperUnitOfWork Uow,
        DapperAuditService Audit,
        FakeCurrentUser CurrentUser,
        HrisScopeService ScopeService,
        HrisOrganizationHandlers OrgHandlers,
        HrisEmployeeHandlers EmpHandlers,
        ApprovalHandlers ApprovalHandlers)> CreateHarnessAsync()
    {
        var conn = new SqliteConnection("Data Source=:memory:");
        await conn.OpenAsync();

        var factory = new SqlConnectionFactory(conn);
        var uow = new DapperUnitOfWork(factory);
        var migrationRunner = new DatabaseMigrationRunner(factory, NullLogger<DatabaseMigrationRunner>.Instance);

        var config = new ClientConfigurationOptions
        {
            ClientId = "CL-HRIS",
            ClientCode = "HRIS-TEST",
            ClientName = "PT HRIS Fleksibel",
            Edition = "Enterprise",
            Database = new ClientDatabaseOptions
            {
                Provider = "Sqlite",
                ConnectionString = "Data Source=:memory:",
                AutoMigrateOnStartup = true,
                AutoSeedOnStartup = true
            },
            InitialSuperAdmin = new InitialSuperAdminOptions
            {
                Username = "superadmin",
                FullName = "Super Administrator",
                Email = "admin@hris.local",
                Password = "AdminPassword123!"
            },
            Modules = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase)
            {
                [ClientModules.UserManagement] = true,
                [ClientModules.RolePermissionManagement] = true,
                [ClientModules.MenuManagement] = true,
                [ClientModules.AuditTrail] = true,
                [ClientModules.SystemSettings] = true,
                [ClientModules.ApprovalWorkflow] = true,
                [ClientModules.PurchaseRequests] = true,
                [ClientModules.HrisCore] = true
            }
        };

        var clientContext = new ClientContext(Options.Create(config));
        var currentUser = new FakeCurrentUser();
        var audit = new DapperAuditService(currentUser, clientContext);
        var hasher = new BcryptPasswordHasher();

        var recalcService = new AttendanceRecalculationService(new ShiftRosterEngine());
        var initializer = new DatabaseInitializer(
            uow, migrationRunner, Options.Create(config), hasher, recalcService, NullLogger<DatabaseInitializer>.Instance);

        await initializer.InitializeAsync();
        await initializer.InitializeAsync(); // Idempotency check

        var scopeService = new HrisScopeService(currentUser);
        var workflowService = new ApprovalWorkflowService(currentUser);
        var orgHandlers = new HrisOrganizationHandlers(factory, uow, audit);
        var empHandlers = new HrisEmployeeHandlers(factory, uow, audit, scopeService);
        var approvalHandlers = new ApprovalHandlers(factory, uow, audit, workflowService);

        return (conn, factory, uow, audit, currentUser, scopeService, orgHandlers, empHandlers, approvalHandlers);
    }

    [Fact]
    public async Task EffectiveDatedMutation_ShouldClosePreviousAssignment_AndPreventInvalidOverlap()
    {
        var (conn, _, _, _, currentUser, _, orgHandlers, empHandlers, _) = await CreateHarnessAsync();
        await using var _ = conn;

        var superId = await conn.ExecuteScalarAsync<Guid>("SELECT Id FROM AppUsers WHERE Username = 'superadmin';");
        currentUser.Set(superId, "superadmin", [Permissions.Hris.EmployeesView, Permissions.Hris.EmployeesManageAssignments, Permissions.Hris.EmployeesViewSensitive]);

        var list = await empHandlers.HandleAsync(new GetEmployeesQuery());
        Assert.Equal(3, list.Counts.Total);
        Assert.Equal(RoleDataScopes.All, list.EffectiveDataScope);

        var budi = list.PageData.Items.First(e => e.EmployeeNumber == "EMP-0003");
        var detailBefore = await empHandlers.HandleAsync(new GetEmployeeDetailQuery(budi.Id));
        var cur = detailBefore.CurrentAssignment!;

        var positions = await orgHandlers.HandleAsync(new GetJobPositionsQuery());
        var mgrPos = positions.First(p => p.Code == "MGR-OPS");

        // Backdated / equal effective date must fail
        await Assert.ThrowsAsync<ValidationException>(() => empHandlers.HandleAsync(new RecordEmployeeAssignmentCommand(
            budi.Id, cur.EffectiveFrom, "Promotion", cur.LegalEntityId, cur.OrgUnitId, cur.WorkLocationId,
            mgrPos.Id, cur.JobGradeId, cur.DirectManagerEmployeeId, null, "Invalid date")));

        // Valid promotion closes previous assignment on EffectiveFrom - 1 day
        var promoDate = new DateOnly(2026, 7, 1);
        var created = await empHandlers.HandleAsync(new RecordEmployeeAssignmentCommand(
            budi.Id, promoDate, "Promotion", cur.LegalEntityId, cur.OrgUnitId, cur.WorkLocationId,
            mgrPos.Id, cur.JobGradeId, cur.DirectManagerEmployeeId, null, "Annual review promotion"));

        Assert.True(created.IsCurrent);
        Assert.Equal("Promotion", created.ChangeReason);

        var detailAfter = await empHandlers.HandleAsync(new GetEmployeeDetailQuery(budi.Id));
        Assert.Equal(2, detailAfter.Assignments.Count);
        var oldAssign = detailAfter.Assignments.Single(a => a.Id == cur.Id);
        Assert.Equal(new DateOnly(2026, 6, 30), oldAssign.EffectiveTo);
    }

    [Fact]
    public async Task CustomFields_ShouldValidateRequiredAndTypedSelectOptions()
    {
        var (conn, _, _, _, currentUser, _, orgHandlers, empHandlers, _) = await CreateHarnessAsync();
        await using var _ = conn;

        var superId = await conn.ExecuteScalarAsync<Guid>("SELECT Id FROM AppUsers WHERE Username = 'superadmin';");
        currentUser.Set(superId, "superadmin", [Permissions.Hris.CustomFieldsManage, Permissions.Hris.EmployeesEdit, Permissions.Hris.EmployeesViewSensitive]);

        await orgHandlers.HandleAsync(new CreateCustomFieldDefinitionCommand(
            "Employee", "plant_shift_group", "Shift Group", "Operations", "Select",
            ["Shift A", "Shift B", "Shift C"], IsRequired: true, IsVisibleInList: true, SortOrder: 40));

        var budiId = await conn.ExecuteScalarAsync<Guid>("SELECT Id FROM HrisEmployees WHERE EmployeeNumber = 'EMP-0003';");
        var budi = await empHandlers.HandleAsync(new GetEmployeeDetailQuery(budiId));

        // Missing required custom field fails validation
        await Assert.ThrowsAsync<ValidationException>(() => empHandlers.HandleAsync(new UpdateEmployeeCommand(
            budi.Id, budi.AttendanceDevicePin, budi.UserId, budi.FullName, budi.PreferredName, budi.Email, budi.Phone,
            budi.Gender, budi.DateOfBirth, budi.NationalId, budi.TaxId, budi.PtkpStatus,
            budi.BankName, budi.BankAccountNumber, budi.BankAccountHolder, budi.JoinDate, budi.ResignDate,
            budi.EmploymentStatus, budi.EmploymentType,
            new Dictionary<string, object?> { ["uniform_size"] = "L" })));

        // Invalid select option fails validation
        await Assert.ThrowsAsync<ValidationException>(() => empHandlers.HandleAsync(new UpdateEmployeeCommand(
            budi.Id, budi.AttendanceDevicePin, budi.UserId, budi.FullName, budi.PreferredName, budi.Email, budi.Phone,
            budi.Gender, budi.DateOfBirth, budi.NationalId, budi.TaxId, budi.PtkpStatus,
            budi.BankName, budi.BankAccountNumber, budi.BankAccountHolder, budi.JoinDate, budi.ResignDate,
            budi.EmploymentStatus, budi.EmploymentType,
            new Dictionary<string, object?> { ["plant_shift_group"] = "Shift Z" })));

        // Valid custom field succeeds
        var updated = await empHandlers.HandleAsync(new UpdateEmployeeCommand(
            budi.Id, budi.AttendanceDevicePin, budi.UserId, budi.FullName, budi.PreferredName, budi.Email, budi.Phone,
            budi.Gender, budi.DateOfBirth, budi.NationalId, budi.TaxId, budi.PtkpStatus,
            budi.BankName, budi.BankAccountNumber, budi.BankAccountHolder, budi.JoinDate, budi.ResignDate,
            budi.EmploymentStatus, budi.EmploymentType,
            new Dictionary<string, object?> { ["plant_shift_group"] = "Shift B", ["k3_certified"] = true }));

        Assert.Equal("Shift B", updated.CustomAttributes["plant_shift_group"]);
        Assert.Equal(true, updated.CustomAttributes["k3_certified"]);
    }

    [Fact]
    public async Task RowLevelScope_AndSensitiveMasking_ShouldRestrictSelfOnlyAndUnprivilegedUsers()
    {
        var (conn, _, _, _, currentUser, _, _, empHandlers, _) = await CreateHarnessAsync();
        await using var _ = conn;

        var staffUserId = await conn.ExecuteScalarAsync<Guid>("SELECT Id FROM AppUsers WHERE Username = 'budi.staff';");
        var adminUserId = await conn.ExecuteScalarAsync<Guid>("SELECT Id FROM AppUsers WHERE Username = 'ops.admin';");
        var execEmpId = await conn.ExecuteScalarAsync<Guid>("SELECT Id FROM HrisEmployees WHERE EmployeeNumber = 'EMP-0001';");

        // Staff has SelfOnly DataScope -> sees only himself in directory, forbidden from viewing EMP-0001
        currentUser.Set(staffUserId, "budi.staff", [Permissions.Hris.EmployeesView]);
        var staffList = await empHandlers.HandleAsync(new GetEmployeesQuery());
        Assert.Equal(RoleDataScopes.SelfOnly, staffList.EffectiveDataScope);
        Assert.Single(staffList.PageData.Items);
        Assert.Equal("EMP-0003", staffList.PageData.Items[0].EmployeeNumber);
        await Assert.ThrowsAsync<ForbiddenException>(() => empHandlers.HandleAsync(new GetEmployeeDetailQuery(execEmpId)));

        // Admin (DataScope = All, without ViewSensitive) sees EMP-0001 with masked KTP/NPWP/BankAccount
        currentUser.Set(adminUserId, "ops.admin", [Permissions.Hris.EmployeesView]);
        var maskedDetail = await empHandlers.HandleAsync(new GetEmployeeDetailQuery(execEmpId));
        Assert.True(maskedDetail.SensitiveDataMasked);
        Assert.Contains("•", maskedDetail.NationalId!);
        Assert.Contains("•", maskedDetail.BankAccountNumber!);
    }

    [Fact]
    public async Task DynamicApprovalResolver_DirectManager_ManagerLevel2_AndDelegation_ShouldWorkEndToEnd()
    {
        var (conn, _, _, _, currentUser, _, orgHandlers, _, approvalHandlers) = await CreateHarnessAsync();
        await using var _ = conn;

        var superId = await conn.ExecuteScalarAsync<Guid>("SELECT Id FROM AppUsers WHERE Username = 'superadmin';");
        var nadiaId = await conn.ExecuteScalarAsync<Guid>("SELECT Id FROM AppUsers WHERE Username = 'ops.admin';");
        var budiId = await conn.ExecuteScalarAsync<Guid>("SELECT Id FROM AppUsers WHERE Username = 'budi.staff';");
        var prMenuId = await conn.ExecuteScalarAsync<Guid>("SELECT Id FROM AppMenus WHERE Code = 'PURCHASE_REQUESTS';");

        // Create a 4th user who acts as Nadia's out-of-office delegate
        var delegateUserId = Guid.NewGuid();
        var staffRoleId = await conn.ExecuteScalarAsync<Guid>("SELECT Id FROM AppRoles WHERE Code = 'STAFF';");
        await conn.ExecuteAsync("""
            INSERT INTO AppUsers (Id, Username, Email, PasswordHash, FullName, IsActive, IsSystemUser, CreatedAt, CreatedBy, IsDeleted)
            VALUES (@Id, 'rino.delegate', 'rino@hris.local', 'hash', 'Rino Delegate', 1, 0, @Now, 'TEST', 0);
            INSERT INTO AppUserRoles (UserId, RoleId) VALUES (@Id, @RoleId);
            """, new { Id = delegateUserId, Now = DateTime.UtcNow, RoleId = staffRoleId });

        // 1. Configure PURCHASE_REQUESTS to use DirectManager (Step 1) -> ManagerLevel +2 (Step 2)
        currentUser.Set(superId, "superadmin", [Permissions.Menus.ManageApprovalRules, Permissions.Hris.DelegationsManage]);
        await approvalHandlers.HandleAsync(new SaveMenuApprovalRuleCommand(
            prMenuId,
            RequiresApproval: true,
            [
                new MenuApprovalStepInputDto(1, "Direct Manager Approval", null, null, true, ApprovalApproverTypes.DirectManager),
                new MenuApprovalStepInputDto(2, "Skip-Level Executive Approval", null, null, true, ApprovalApproverTypes.ManagerLevel, ApproverLevel: 2)
            ]));

        // 2. Delegate Nadia's approvals to Rino for today
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        await orgHandlers.HandleAsync(new CreateApprovalDelegationCommand(
            nadiaId, delegateUserId, today.AddDays(-1), today.AddDays(3), "PURCHASE_REQUESTS", "Annual leave"));

        // 3. Budi submits a new Purchase Request -> Step 1 resolves to Nadia, Step 2 resolves to SuperAdmin
        currentUser.Set(budiId, "budi.staff", [Permissions.PurchaseRequests.Create, Permissions.PurchaseRequests.Submit]);
        var pr = await approvalHandlers.HandleAsync(new CreatePurchaseRequestCommand(
            "Dynamic Hierarchy Test PR", "Engineering", "PT Test Vendor", 12000000m, "IDR", null, SubmitImmediately: true));

        Assert.Equal(ApprovalStatus.Pending, pr.ApprovalStatus);
        Assert.Equal(2, pr.TotalSteps);

        var detail = await approvalHandlers.HandleAsync(new GetApprovalInstanceDetailQuery(pr.ApprovalInstanceId!.Value));
        Assert.Equal("Nadia Kusuma", detail.Steps[0].ApproverUserName);
        Assert.Equal("Super Administrator", detail.Steps[1].ApproverUserName);

        // 4. Rino (Delegate for Nadia) sees it in MyPending inbox and approves Step 1 on Nadia's behalf
        currentUser.Set(delegateUserId, "rino.delegate", [Permissions.Approvals.ViewInbox, Permissions.Approvals.Act]);
        var inbox = await approvalHandlers.HandleAsync(new GetApprovalInboxQuery(Mode: "MyPending"));
        Assert.Contains(inbox.Items, x => x.InstanceId == pr.ApprovalInstanceId!.Value && x.CanCurrentUserAct);

        var afterStep1 = await approvalHandlers.HandleAsync(new ActOnApprovalInstanceCommand(
            pr.ApprovalInstanceId!.Value, "APPROVE", "Approved as delegate"));
        Assert.Equal(ApprovalStatus.Pending, afterStep1.Status);
        Assert.Equal(2, afterStep1.CurrentStepOrder);
        Assert.Contains("delegate for Nadia Kusuma", afterStep1.Steps[0].ActionByName!);

        // 5. SuperAdmin approves Step 2 -> Approved (Final)
        currentUser.Set(superId, "superadmin", [Permissions.Approvals.Act]);
        var afterStep2 = await approvalHandlers.HandleAsync(new ActOnApprovalInstanceCommand(
            pr.ApprovalInstanceId!.Value, "APPROVE", "Executive OK"));
        Assert.Equal(ApprovalStatus.Approved, afterStep2.Status);
    }

    private sealed class FakeCurrentUser : ICurrentUserService
    {
        private HashSet<string> _perms = new(StringComparer.OrdinalIgnoreCase);

        public Guid? UserId { get; private set; }
        public string? Username { get; private set; }
        public string? Email => $"{Username}@hris.local";
        public string? IpAddress => "127.0.0.1";
        public bool IsAuthenticated => UserId.HasValue;
        public IReadOnlyCollection<string> Permissions => _perms;
        public bool HasPermission(string permissionCode) => _perms.Contains(permissionCode);

        public void Set(Guid userId, string username, IEnumerable<string> permissions)
        {
            UserId = userId;
            Username = username;
            _perms = new HashSet<string>(permissions, StringComparer.OrdinalIgnoreCase);
        }
    }
}
