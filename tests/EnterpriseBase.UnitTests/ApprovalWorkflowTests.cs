using Dapper;
using EnterpriseBase.Application.Common.Interfaces;
using EnterpriseBase.Application.Common.Settings;
using EnterpriseBase.Application.Features.Approvals;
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

public sealed class ApprovalWorkflowTests
{
    private static async Task<(SqliteConnection Conn, MutableCurrentUser User, ApprovalHandlers Handlers)> CreateHarnessAsync()
    {
        var conn = new SqliteConnection("Data Source=:memory:");
        await conn.OpenAsync();

        var clientConfig = new ClientConfigurationOptions
        {
            ClientId = "CL-WF",
            ClientCode = "MATERIO-HQ",
            ClientName = "Workflow Test Corp",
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
                Email = "admin@materio.local",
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
                [ClientModules.PurchaseRequests] = true
            }
        };

        var factory = new SqlConnectionFactory(conn);
        var uow = new DapperUnitOfWork(factory);
        var migrationRunner = new DatabaseMigrationRunner(factory, NullLogger<DatabaseMigrationRunner>.Instance);
        var currentUser = new MutableCurrentUser();
        var clientContext = new ClientContext(Options.Create(clientConfig));
        var auditService = new DapperAuditService(currentUser, clientContext);

        var recalcService = new AttendanceRecalculationService(new ShiftRosterEngine());
        var initializer = new DatabaseInitializer(
            uow, migrationRunner, Options.Create(clientConfig), new BcryptPasswordHasher(), recalcService, NullLogger<DatabaseInitializer>.Instance);
        await initializer.InitializeAsync();

        var workflow = new ApprovalWorkflowService(currentUser);
        var handlers = new ApprovalHandlers(factory, uow, auditService, workflow);

        return (conn, currentUser, handlers);
    }

    [Fact]
    public async Task MultiLevelApproval_Draft_Pending_Approved_And_Void_Lifecycle_ShouldEnforceAllRules()
    {
        var (conn, currentUser, handlers) = await CreateHarnessAsync();
        await using var _ = conn;

        var staff = await conn.QueryFirstAsync<AppUser>("SELECT * FROM AppUsers WHERE Username = 'budi.staff';");
        var admin = await conn.QueryFirstAsync<AppUser>("SELECT * FROM AppUsers WHERE Username = 'ops.admin';");
        var superAdmin = await conn.QueryFirstAsync<AppUser>("SELECT * FROM AppUsers WHERE Username = 'superadmin';");

        // 1. Staff creates Draft
        currentUser.SwitchTo(staff);
        var draft = await handlers.HandleAsync(new CreatePurchaseRequestCommand(
            "Server Rack Expansion", "Infrastructure", "PT Rackindo", 25000000m, "IDR", "Initial draft", false));
        Assert.Equal(ApprovalStatus.Draft, draft.ApprovalStatus);

        // Draft can be edited
        var updated = await handlers.HandleAsync(new UpdatePurchaseRequestCommand(
            draft.Id, "Server Rack Expansion Rev2", "Infrastructure", "PT Rackindo", 27500000m, "IDR", "Updated price"));
        Assert.Equal(27500000m, updated.TotalAmount);

        // 2. Staff submits Draft -> enters Pending Step 1 of 2
        var submitted = await handlers.HandleAsync(new SubmitPurchaseRequestCommand(draft.Id, "Ready for review"));
        Assert.Equal(ApprovalStatus.Pending, submitted.ApprovalStatus);
        Assert.Equal(1, submitted.CurrentStepOrder);
        Assert.Equal(2, submitted.TotalSteps);

        // Editing or deleting while Pending must fail
        await Assert.ThrowsAsync<ConflictException>(() =>
            handlers.HandleAsync(new UpdatePurchaseRequestCommand(draft.Id, "Tamper", "IT", "V", 100m, "IDR", null)));
        await Assert.ThrowsAsync<ConflictException>(() =>
            handlers.HandleAsync(new DeletePurchaseRequestCommand(draft.Id)));

        // Staff (not an approver for Step 1 ADMIN) cannot approve
        await Assert.ThrowsAsync<ForbiddenException>(() =>
            handlers.HandleAsync(new ApprovePurchaseRequestCommand(draft.Id, "Self approve attempt")));

        // 3. Tenant Admin approves Step 1 -> advances to Pending Step 2 of 2
        currentUser.SwitchTo(admin);
        var step1Approved = await handlers.HandleAsync(new ApprovePurchaseRequestCommand(draft.Id, "Step 1 verified"));
        Assert.Equal(ApprovalStatus.Pending, step1Approved.ApprovalStatus);
        Assert.Equal(2, step1Approved.CurrentStepOrder);

        // Admin cannot approve Step 2 (assigned to SUPER_ADMIN)
        await Assert.ThrowsAsync<ForbiddenException>(() =>
            handlers.HandleAsync(new ApprovePurchaseRequestCommand(draft.Id, "Trying step 2")));

        // 4. SuperAdmin approves Step 2 -> status becomes Approved
        currentUser.SwitchTo(superAdmin);
        var approved = await handlers.HandleAsync(new ApprovePurchaseRequestCommand(draft.Id, "Executive approved"));
        Assert.Equal(ApprovalStatus.Approved, approved.ApprovalStatus);
        Assert.NotNull(approved.FinalizedAt);

        // 5. Void requires mandatory reason; once Voided, status is Void (Final)
        await Assert.ThrowsAsync<ValidationException>(() =>
            handlers.HandleAsync(new VoidPurchaseRequestCommand(draft.Id, "   ")));

        var voided = await handlers.HandleAsync(new VoidPurchaseRequestCommand(draft.Id, "Cancelled due to vendor bankruptcy"));
        Assert.Equal(ApprovalStatus.Void, voided.ApprovalStatus);

        // Terminal Void document cannot be voided again or submitted
        await Assert.ThrowsAsync<ConflictException>(() =>
            handlers.HandleAsync(new VoidPurchaseRequestCommand(draft.Id, "Second void")));
        await Assert.ThrowsAsync<ConflictException>(() =>
            handlers.HandleAsync(new SubmitPurchaseRequestCommand(draft.Id, "Resubmit attempt")));
    }

    [Fact]
    public async Task Reject_ShouldRequireRemarks_AndLockDocumentAsFinal()
    {
        var (conn, currentUser, handlers) = await CreateHarnessAsync();
        await using var _ = conn;

        var staff = await conn.QueryFirstAsync<AppUser>("SELECT * FROM AppUsers WHERE Username = 'budi.staff';");
        var admin = await conn.QueryFirstAsync<AppUser>("SELECT * FROM AppUsers WHERE Username = 'ops.admin';");

        currentUser.SwitchTo(staff);
        var submitted = await handlers.HandleAsync(new CreatePurchaseRequestCommand(
            "Luxury Monitors", "Design", "Vendor X", 99000000m, "IDR", null, SubmitImmediately: true));
        Assert.Equal(ApprovalStatus.Pending, submitted.ApprovalStatus);

        currentUser.SwitchTo(admin);
        await Assert.ThrowsAsync<ValidationException>(() =>
            handlers.HandleAsync(new RejectPurchaseRequestCommand(submitted.Id, "")));

        var rejected = await handlers.HandleAsync(new RejectPurchaseRequestCommand(submitted.Id, "Over budget limit"));
        Assert.Equal(ApprovalStatus.Rejected, rejected.ApprovalStatus);
        Assert.Equal("Over budget limit", rejected.StatusRemarks);

        // Rejected is FINAL: cannot edit, submit, approve, or void
        await Assert.ThrowsAsync<ConflictException>(() =>
            handlers.HandleAsync(new UpdatePurchaseRequestCommand(submitted.Id, "Retry", "Design", "Vendor X", 10m, "IDR", null)));
        await Assert.ThrowsAsync<ConflictException>(() =>
            handlers.HandleAsync(new SubmitPurchaseRequestCommand(submitted.Id, "Resubmit")));
        await Assert.ThrowsAsync<ConflictException>(() =>
            handlers.HandleAsync(new VoidPurchaseRequestCommand(submitted.Id, "Void rejected")));
    }

    [Fact]
    public async Task DisablingMenuApprovalRule_ShouldAutoApproveOnSubmit()
    {
        var (conn, currentUser, handlers) = await CreateHarnessAsync();
        await using var _ = conn;

        var superAdmin = await conn.QueryFirstAsync<AppUser>("SELECT * FROM AppUsers WHERE Username = 'superadmin';");
        var staff = await conn.QueryFirstAsync<AppUser>("SELECT * FROM AppUsers WHERE Username = 'budi.staff';");
        var prMenuId = await conn.QueryFirstAsync<Guid>(
            "SELECT Id FROM AppMenus WHERE Code = @Code;", new { Code = ApprovalHandlers.PurchaseRequestMenuCode });

        // Disable approval rule on PURCHASE_REQUESTS menu
        currentUser.SwitchTo(superAdmin);
        var updatedRule = await handlers.HandleAsync(new SaveMenuApprovalRuleCommand(prMenuId, false, []));
        Assert.False(updatedRule.RequiresApproval);

        // Staff submits new PR -> immediately Approved!
        currentUser.SwitchTo(staff);
        var autoApproved = await handlers.HandleAsync(new CreatePurchaseRequestCommand(
            "Office Stationery", "GA", "Toko ATK", 500000m, "IDR", "Routine purchase", SubmitImmediately: true));
        Assert.Equal(ApprovalStatus.Approved, autoApproved.ApprovalStatus);
        Assert.Equal(0, autoApproved.TotalSteps);
    }

    private sealed class MutableCurrentUser : ICurrentUserService
    {
        public Guid? UserId { get; private set; }
        public string? Username { get; private set; }
        public string? Email { get; private set; }
        public string? IpAddress => "127.0.0.1";
        public bool IsAuthenticated => UserId.HasValue;
        public IReadOnlyCollection<string> Permissions => [];
        public bool HasPermission(string permissionCode) => true;

        public void SwitchTo(AppUser user)
        {
            UserId = user.Id;
            Username = user.Username;
            Email = user.Email;
        }
    }
}
