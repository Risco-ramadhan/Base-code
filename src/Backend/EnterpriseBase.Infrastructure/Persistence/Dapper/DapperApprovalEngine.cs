using System.Data;
using Dapper;
using EnterpriseBase.Application.Common.Interfaces;
using EnterpriseBase.Domain.Entities;
using EnterpriseBase.Domain.Exceptions;
using EnterpriseBase.Infrastructure.Services;

namespace EnterpriseBase.Infrastructure.Persistence.Dapper;

public sealed record MiApprovalTarget(
    string TableName,
    string MenuCode,
    Guid EntityId,
    string DocumentNumber,
    string DocumentTitle,
    string? DocumentSummary);

public sealed record BulkWorkflowItemResult(
    Guid Id,
    string? DocumentNumber,
    bool Success,
    string Message,
    ApprovalStatus? NewStatus);

public sealed record BulkWorkflowResult(
    int TotalRequested,
    int SucceededCount,
    int FailedCount,
    IReadOnlyList<BulkWorkflowItemResult> Results);

/// <summary>
/// 100% Dapper Centralized Approval Engine for all Product MI v2 tables.
/// Interoperates natively with AppMenus, MenuApprovalSteps, ApprovalInstances,
/// ApprovalInstanceSteps, ApprovalActionLogs, AppUsers, AppUserRoles, and AppRoles.
/// </summary>
public sealed class DapperApprovalEngine(
    ISqlConnectionFactory connectionFactory,
    IDapperUnitOfWork unitOfWork,
    ICurrentUserService currentUser)
{
    private static readonly HashSet<string> AllowedTables = new(StringComparer.OrdinalIgnoreCase)
    {
        // Sub 1: Core & Organisasi
        "MI_Companies",
        "MI_Departments",
        "MI_MasterValues",
        "MI_Currencies",
        "MI_CurrencyRates",
        "MI_Markets",
        "MI_MarketHolidays",
        "MI_SinvestFeeSetups",
        // Sub 2: Bank & Counterparty
        "MI_Holdings",
        "MI_Issuers",
        "MI_Banks",
        "MI_BankBranches",
        "MI_BankInterestSetups",
        "MI_Counterparts",
        "MI_CounterpartCommissions",
        "MI_Consignees",
        // Sub 3: Instruments & Market Data
        "MI_Sectors",
        "MI_SubSectors",
        "MI_Industries",
        "MI_SubIndustries",
        "MI_InstrumentTypes",
        "MI_Boards",
        "MI_Instruments",
        "MI_Universes",
        "MI_InstrumentSyariahs",
        "MI_BondRatings",
        "MI_Indices",
        "MI_InstrumentIndices",
        "MI_BenchmarkIndices",
        "MI_ClosePrices",
        "MI_InternalClosePrices",
        "MI_RangePrices",
        "MI_BondPrices",
        "MI_MarketAums",
        // Sub 4: Fund & Selling Agent
        "MI_Funds",
        "MI_FundFees",
        "MI_BackLoadSetups",
        "MI_FundIndices",
        "MI_FundIndexSetups",
        "MI_FundCashRefs",
        "MI_SwitchingFunds",
        "MI_CutOffDateAperdDscs",
        "MI_Agents",
        "MI_AgentFeeSetups",
        "MI_ParentAgentMovements",
        // Sub 5: Investor/KYC, Additional Org & AML/Risk
        "MI_Offices",
        "MI_Employees",
        "MI_Signatures",
        "MI_FundClientMasters",
        "MI_FundClientAperds",
        "MI_FundClientDocuments",
        "MI_RiskProfileScores",
        "MI_KycRiskProfileScores",
        "MI_FundRiskProfiles",
        "MI_RiskQuestionnaires",
        "MI_BlackListNames",
        "MI_HighRiskValues",
        "MI_HighRiskAlertPics"
    };

    public static bool IsManagedTable(string tableName) => AllowedTables.Contains(tableName);

    private static string ValidateTable(string tableName)
    {
        if (!AllowedTables.Contains(tableName))
            throw new ValidationException($"Unsupported workflow table '{tableName}'.");
        return tableName;
    }

    public async Task<ActorContext> GetCurrentActorAsync(
        IDbConnection conn,
        IDbTransaction? tx = null,
        CancellationToken ct = default)
    {
        if (currentUser.UserId is null)
            throw new UnauthorizedException("Authentication is required for approval workflow actions.");

        const string userSql = """
            SELECT TOP 1 Id, FullName
            FROM dbo.AppUsers
            WHERE Id = @UserId AND IsDeleted = 0;
            """;

        var user = await conn.QueryFirstOrDefaultAsync<(Guid Id, string FullName)>(
            new CommandDefinition(userSql, new { UserId = currentUser.UserId.Value }, tx, cancellationToken: ct));

        if (user.Id == Guid.Empty)
            throw new UnauthorizedException("Active user account not found.");

        const string roleSql = """
            SELECT r.Id, r.Code
            FROM dbo.AppUserRoles ur
            INNER JOIN dbo.AppRoles r ON r.Id = ur.RoleId
            WHERE ur.UserId = @UserId AND r.IsDeleted = 0;
            """;

        var roles = (await conn.QueryAsync<(Guid Id, string Code)>(
            new CommandDefinition(roleSql, new { UserId = user.Id }, tx, cancellationToken: ct))).ToList();

        var roleIds = roles.Select(r => r.Id).ToHashSet();
        var isSuperAdmin = roles.Any(r => r.Code.Equals("SUPER_ADMIN", StringComparison.OrdinalIgnoreCase));

        return new ActorContext(user.Id, user.FullName, roleIds, isSuperAdmin);
    }

    public static bool CanActorActOnStep(ActorContext actor, StepRow? step)
    {
        if (step is null || step.StepStatus != (int)ApprovalStatus.Pending)
            return false;

        if (actor.IsSuperAdmin)
            return true;

        if (step.ApproverUserId.HasValue && step.ApproverUserId.Value == actor.UserId)
            return true;

        if (step.ApproverRoleId.HasValue && actor.RoleIds.Contains(step.ApproverRoleId.Value))
            return true;

        return false;
    }

    public async Task<Dictionary<Guid, bool>> ComputeCanApproveMapAsync(
        IDbConnection conn,
        IDbTransaction? tx,
        ActorContext actor,
        IEnumerable<Guid> instanceIds,
        CancellationToken ct = default)
    {
        var ids = instanceIds.Distinct().ToArray();
        if (ids.Length == 0)
            return new Dictionary<Guid, bool>();

        const string sql = """
            SELECT
                i.Id AS ApprovalInstanceId,
                s.StepOrder,
                s.StepName,
                s.ApproverRoleId,
                s.ApproverUserId,
                s.StepStatus
            FROM dbo.ApprovalInstances i
            INNER JOIN dbo.ApprovalInstanceSteps s
                ON s.ApprovalInstanceId = i.Id AND s.StepOrder = i.CurrentStepOrder
            WHERE i.Id IN @Ids
              AND i.Status = @PendingStatus
              AND i.IsDeleted = 0;
            """;

        var rows = await conn.QueryAsync<StepRow>(
            new CommandDefinition(sql, new { Ids = ids, PendingStatus = (int)ApprovalStatus.Pending }, tx, cancellationToken: ct));

        var map = new Dictionary<Guid, bool>();
        foreach (var row in rows)
        {
            map[row.ApprovalInstanceId] = CanActorActOnStep(actor, row);
        }
        return map;
    }

    public async Task<Guid> SubmitAsync(
        IDbConnection conn,
        IDbTransaction tx,
        MiApprovalTarget target,
        string? remarks,
        CancellationToken ct = default)
    {
        var table = ValidateTable(target.TableName);
        var actor = await GetCurrentActorAsync(conn, tx, ct);
        var now = DateTime.UtcNow;

        var current = await conn.QueryFirstOrDefaultAsync<EntityStateRow>(
            new CommandDefinition(
                $"SELECT Id, DocumentNumber, ApprovalStatus, ApprovalInstanceId FROM dbo.{table} WHERE Id = @Id AND IsDeleted = 0;",
                new { Id = target.EntityId },
                tx,
                cancellationToken: ct))
            ?? throw new NotFoundException("Document not found.");

        if (current.ApprovalStatus != (int)ApprovalStatus.Draft)
            throw new ConflictException($"Only documents in 'Draft' status can be submitted. Current status: {(ApprovalStatus)current.ApprovalStatus}.");

        const string menuSql = """
            SELECT TOP 1 Id, Code, Title, RoutePath, RequiresApproval
            FROM dbo.AppMenus
            WHERE Code = @MenuCode AND IsDeleted = 0;
            """;

        var menu = await conn.QueryFirstOrDefaultAsync<MenuRow>(
            new CommandDefinition(menuSql, new { target.MenuCode }, tx, cancellationToken: ct))
            ?? throw new NotFoundException($"Menu configuration '{target.MenuCode}' not found.");

        const string stepsSql = """
            SELECT
                ms.StepOrder,
                ms.StepName,
                ms.ApproverRoleId,
                r.Code AS ApproverRoleCode,
                r.Name AS ApproverRoleName,
                ms.ApproverUserId,
                u.FullName AS ApproverUserName
            FROM dbo.MenuApprovalSteps ms
            LEFT JOIN dbo.AppRoles r ON r.Id = ms.ApproverRoleId
            LEFT JOIN dbo.AppUsers u ON u.Id = ms.ApproverUserId
            WHERE ms.MenuId = @MenuId
            ORDER BY ms.StepOrder ASC;
            """;

        var cfgSteps = (await conn.QueryAsync<MenuStepRow>(
            new CommandDefinition(stepsSql, new { MenuId = menu.Id }, tx, cancellationToken: ct))).ToList();

        var requiresApproval = menu.RequiresApproval && cfgSteps.Count > 0;
        var instanceId = Guid.NewGuid();
        var trimmedRemarks = string.IsNullOrWhiteSpace(remarks) ? null : remarks.Trim();

        if (!requiresApproval)
        {
            var finalRemarks = trimmedRemarks ?? "Auto-approved (approval workflow disabled on this menu).";
            await conn.ExecuteAsync(new CommandDefinition("""
                INSERT INTO dbo.ApprovalInstances
                    (Id, MenuCode, MenuTitle, EntityName, EntityId, DocumentNumber, DocumentTitle, DocumentSummary, RoutePath,
                     Status, CurrentStepOrder, TotalSteps, RequestedByUserId, RequestedByName, RequestedAt,
                     CompletedAt, CompletedByName, FinalRemarks, CreatedAt, CreatedBy, IsDeleted)
                VALUES
                    (@Id, @MenuCode, @MenuTitle, @EntityName, @EntityId, @DocumentNumber, @DocumentTitle, @DocumentSummary, @RoutePath,
                     @Status, 0, 0, @RequestedByUserId, @RequestedByName, @Now,
                     @Now, @RequestedByName, @FinalRemarks, @Now, @ActorUsername, 0);
                """,
                new
                {
                    Id = instanceId,
                    MenuCode = menu.Code,
                    MenuTitle = menu.Title,
                    EntityName = table,
                    target.EntityId,
                    target.DocumentNumber,
                    target.DocumentTitle,
                    target.DocumentSummary,
                    menu.RoutePath,
                    Status = (int)ApprovalStatus.Approved,
                    RequestedByUserId = actor.UserId,
                    RequestedByName = actor.DisplayName,
                    Now = now,
                    FinalRemarks = finalRemarks,
                    ActorUsername = currentUser.Username ?? actor.DisplayName
                },
                tx,
                cancellationToken: ct));

            await conn.ExecuteAsync(new CommandDefinition("""
                INSERT INTO dbo.ApprovalActionLogs
                    (Id, ApprovalInstanceId, StepOrder, ActionType, FromStatus, ToStatus, ActorUserId, ActorName, Comments, CreatedAt)
                VALUES
                    (@Id, @InstanceId, NULL, 'AUTO_APPROVE', @FromStatus, @ToStatus, @ActorUserId, @ActorName, @Comments, @Now);
                """,
                new
                {
                    Id = Guid.NewGuid(),
                    InstanceId = instanceId,
                    FromStatus = (int)ApprovalStatus.Draft,
                    ToStatus = (int)ApprovalStatus.Approved,
                    ActorUserId = actor.UserId,
                    ActorName = actor.DisplayName,
                    Comments = finalRemarks,
                    Now = now
                },
                tx,
                cancellationToken: ct));

            await conn.ExecuteAsync(new CommandDefinition($"""
                UPDATE dbo.{table}
                SET ApprovalStatus = @Status,
                    CurrentStepOrder = 0,
                    TotalSteps = 0,
                    ApprovalInstanceId = @InstanceId,
                    SubmittedAt = @Now,
                    SubmittedBy = @ActorName,
                    FinalizedAt = @Now,
                    FinalizedBy = @ActorName,
                    StatusRemarks = @FinalRemarks,
                    UpdatedAt = @Now,
                    UpdatedBy = @ActorUsername
                WHERE Id = @EntityId;
                """,
                new
                {
                    Status = (int)ApprovalStatus.Approved,
                    InstanceId = instanceId,
                    Now = now,
                    ActorName = actor.DisplayName,
                    FinalRemarks = finalRemarks,
                    ActorUsername = currentUser.Username ?? actor.DisplayName,
                    target.EntityId
                },
                tx,
                cancellationToken: ct));
        }
        else
        {
            var submitComment = trimmedRemarks ?? $"Submitted for {cfgSteps.Count}-level approval.";
            await conn.ExecuteAsync(new CommandDefinition("""
                INSERT INTO dbo.ApprovalInstances
                    (Id, MenuCode, MenuTitle, EntityName, EntityId, DocumentNumber, DocumentTitle, DocumentSummary, RoutePath,
                     Status, CurrentStepOrder, TotalSteps, RequestedByUserId, RequestedByName, RequestedAt,
                     CreatedAt, CreatedBy, IsDeleted)
                VALUES
                    (@Id, @MenuCode, @MenuTitle, @EntityName, @EntityId, @DocumentNumber, @DocumentTitle, @DocumentSummary, @RoutePath,
                     @Status, 1, @TotalSteps, @RequestedByUserId, @RequestedByName, @Now,
                     @Now, @ActorUsername, 0);
                """,
                new
                {
                    Id = instanceId,
                    MenuCode = menu.Code,
                    MenuTitle = menu.Title,
                    EntityName = table,
                    target.EntityId,
                    target.DocumentNumber,
                    target.DocumentTitle,
                    target.DocumentSummary,
                    menu.RoutePath,
                    Status = (int)ApprovalStatus.Pending,
                    TotalSteps = cfgSteps.Count,
                    RequestedByUserId = actor.UserId,
                    RequestedByName = actor.DisplayName,
                    Now = now,
                    ActorUsername = currentUser.Username ?? actor.DisplayName
                },
                tx,
                cancellationToken: ct));

            int order = 1;
            foreach (var cfg in cfgSteps)
            {
                await conn.ExecuteAsync(new CommandDefinition("""
                    INSERT INTO dbo.ApprovalInstanceSteps
                        (Id, ApprovalInstanceId, StepOrder, StepName, ApproverRoleId, ApproverRoleCode, ApproverRoleName,
                         ApproverUserId, ApproverUserName, StepStatus)
                    VALUES
                        (@Id, @InstanceId, @StepOrder, @StepName, @ApproverRoleId, @ApproverRoleCode, @ApproverRoleName,
                         @ApproverUserId, @ApproverUserName, @StepStatus);
                    """,
                    new
                    {
                        Id = Guid.NewGuid(),
                        InstanceId = instanceId,
                        StepOrder = order++,
                        cfg.StepName,
                        cfg.ApproverRoleId,
                        cfg.ApproverRoleCode,
                        cfg.ApproverRoleName,
                        cfg.ApproverUserId,
                        cfg.ApproverUserName,
                        StepStatus = (int)ApprovalStatus.Pending
                    },
                    tx,
                    cancellationToken: ct));
            }

            await conn.ExecuteAsync(new CommandDefinition("""
                INSERT INTO dbo.ApprovalActionLogs
                    (Id, ApprovalInstanceId, StepOrder, ActionType, FromStatus, ToStatus, ActorUserId, ActorName, Comments, CreatedAt)
                VALUES
                    (@Id, @InstanceId, 1, 'SUBMIT', @FromStatus, @ToStatus, @ActorUserId, @ActorName, @Comments, @Now);
                """,
                new
                {
                    Id = Guid.NewGuid(),
                    InstanceId = instanceId,
                    FromStatus = (int)ApprovalStatus.Draft,
                    ToStatus = (int)ApprovalStatus.Pending,
                    ActorUserId = actor.UserId,
                    ActorName = actor.DisplayName,
                    Comments = submitComment,
                    Now = now
                },
                tx,
                cancellationToken: ct));

            await conn.ExecuteAsync(new CommandDefinition($"""
                UPDATE dbo.{table}
                SET ApprovalStatus = @Status,
                    CurrentStepOrder = 1,
                    TotalSteps = @TotalSteps,
                    ApprovalInstanceId = @InstanceId,
                    SubmittedAt = @Now,
                    SubmittedBy = @ActorName,
                    StatusRemarks = @Remarks,
                    UpdatedAt = @Now,
                    UpdatedBy = @ActorUsername
                WHERE Id = @EntityId;
                """,
                new
                {
                    Status = (int)ApprovalStatus.Pending,
                    TotalSteps = cfgSteps.Count,
                    InstanceId = instanceId,
                    Now = now,
                    ActorName = actor.DisplayName,
                    Remarks = trimmedRemarks,
                    ActorUsername = currentUser.Username ?? actor.DisplayName,
                    target.EntityId
                },
                tx,
                cancellationToken: ct));
        }

        return instanceId;
    }

    public async Task<ApprovalStatus> ApproveAsync(
        IDbConnection conn,
        IDbTransaction tx,
        string tableName,
        Guid entityId,
        string? comments,
        CancellationToken ct = default)
    {
        var table = ValidateTable(tableName);
        var actor = await GetCurrentActorAsync(conn, tx, ct);
        var now = DateTime.UtcNow;

        var entity = await conn.QueryFirstOrDefaultAsync<EntityStateRow>(
            new CommandDefinition(
                $"SELECT Id, DocumentNumber, ApprovalStatus, ApprovalInstanceId FROM dbo.{table} WHERE Id = @Id AND IsDeleted = 0;",
                new { Id = entityId },
                tx,
                cancellationToken: ct))
            ?? throw new NotFoundException("Document not found.");

        if (entity.ApprovalStatus != (int)ApprovalStatus.Pending || !entity.ApprovalInstanceId.HasValue)
            throw new ConflictException($"Document is not pending approval. Current status: {(ApprovalStatus)entity.ApprovalStatus}.");

        var instanceId = entity.ApprovalInstanceId.Value;

        var instance = await conn.QueryFirstOrDefaultAsync<InstanceRow>(
            new CommandDefinition(
                "SELECT Id, Status, CurrentStepOrder, TotalSteps FROM dbo.ApprovalInstances WHERE Id = @Id AND IsDeleted = 0;",
                new { Id = instanceId },
                tx,
                cancellationToken: ct))
            ?? throw new NotFoundException("Approval instance not found.");

        if (instance.Status != (int)ApprovalStatus.Pending)
            throw new ConflictException($"Approval instance is not pending. Current status: {(ApprovalStatus)instance.Status}.");

        var steps = (await conn.QueryAsync<StepRow>(
            new CommandDefinition("""
                SELECT Id, ApprovalInstanceId, StepOrder, StepName, ApproverRoleId, ApproverUserId, StepStatus
                FROM dbo.ApprovalInstanceSteps
                WHERE ApprovalInstanceId = @InstanceId
                ORDER BY StepOrder ASC;
                """,
                new { InstanceId = instanceId },
                tx,
                cancellationToken: ct))).ToList();

        var currentStep = steps.FirstOrDefault(s => s.StepOrder == instance.CurrentStepOrder)
            ?? throw new ConflictException("Active approval step configuration is missing.");

        if (!CanActorActOnStep(actor, currentStep))
            throw new ForbiddenException($"You are not assigned as an approver for Step {currentStep.StepOrder} ({currentStep.StepName}).");

        var trimmedComments = string.IsNullOrWhiteSpace(comments) ? null : comments.Trim();

        await conn.ExecuteAsync(new CommandDefinition("""
            UPDATE dbo.ApprovalInstanceSteps
            SET StepStatus = @ApprovedStatus,
                ActionByUserId = @ActorUserId,
                ActionByName = @ActorName,
                ActionAt = @Now,
                Comments = @Comments
            WHERE Id = @StepId;
            """,
            new
            {
                ApprovedStatus = (int)ApprovalStatus.Approved,
                ActorUserId = actor.UserId,
                ActorName = actor.DisplayName,
                Now = now,
                Comments = trimmedComments,
                StepId = currentStep.Id
            },
            tx,
            cancellationToken: ct));

        var nextStep = steps.FirstOrDefault(s => s.StepOrder > currentStep.StepOrder);
        var actorUsername = currentUser.Username ?? actor.DisplayName;

        if (nextStep is not null)
        {
            var stepComment = trimmedComments ?? $"Approved Step {currentStep.StepOrder} ({currentStep.StepName}). Advanced to Step {nextStep.StepOrder}.";

            await conn.ExecuteAsync(new CommandDefinition("""
                UPDATE dbo.ApprovalInstances
                SET CurrentStepOrder = @NextStepOrder, UpdatedAt = @Now, UpdatedBy = @ActorUsername
                WHERE Id = @InstanceId;
                """,
                new { NextStepOrder = nextStep.StepOrder, Now = now, ActorUsername = actorUsername, InstanceId = instanceId },
                tx,
                cancellationToken: ct));

            await conn.ExecuteAsync(new CommandDefinition("""
                INSERT INTO dbo.ApprovalActionLogs
                    (Id, ApprovalInstanceId, StepOrder, ActionType, FromStatus, ToStatus, ActorUserId, ActorName, Comments, CreatedAt)
                VALUES
                    (@Id, @InstanceId, @StepOrder, 'APPROVE_STEP', @Pending, @Pending, @ActorUserId, @ActorName, @Comments, @Now);
                """,
                new
                {
                    Id = Guid.NewGuid(),
                    InstanceId = instanceId,
                    currentStep.StepOrder,
                    Pending = (int)ApprovalStatus.Pending,
                    ActorUserId = actor.UserId,
                    ActorName = actor.DisplayName,
                    Comments = stepComment,
                    Now = now
                },
                tx,
                cancellationToken: ct));

            await conn.ExecuteAsync(new CommandDefinition($"""
                UPDATE dbo.{table}
                SET CurrentStepOrder = @NextStepOrder,
                    StatusRemarks = @Remarks,
                    UpdatedAt = @Now,
                    UpdatedBy = @ActorUsername
                WHERE Id = @EntityId;
                """,
                new { NextStepOrder = nextStep.StepOrder, Remarks = trimmedComments, Now = now, ActorUsername = actorUsername, EntityId = entityId },
                tx,
                cancellationToken: ct));

            return ApprovalStatus.Pending;
        }
        else
        {
            var finalRemarks = trimmedComments ?? $"Final step ({currentStep.StepName}) approved.";

            await conn.ExecuteAsync(new CommandDefinition("""
                UPDATE dbo.ApprovalInstances
                SET Status = @ApprovedStatus,
                    CompletedAt = @Now,
                    CompletedByName = @ActorName,
                    FinalRemarks = @FinalRemarks,
                    UpdatedAt = @Now,
                    UpdatedBy = @ActorUsername
                WHERE Id = @InstanceId;
                """,
                new
                {
                    ApprovedStatus = (int)ApprovalStatus.Approved,
                    Now = now,
                    ActorName = actor.DisplayName,
                    FinalRemarks = finalRemarks,
                    ActorUsername = actorUsername,
                    InstanceId = instanceId
                },
                tx,
                cancellationToken: ct));

            await conn.ExecuteAsync(new CommandDefinition("""
                INSERT INTO dbo.ApprovalActionLogs
                    (Id, ApprovalInstanceId, StepOrder, ActionType, FromStatus, ToStatus, ActorUserId, ActorName, Comments, CreatedAt)
                VALUES
                    (@Id, @InstanceId, @StepOrder, 'APPROVE_FINAL', @Pending, @Approved, @ActorUserId, @ActorName, @Comments, @Now);
                """,
                new
                {
                    Id = Guid.NewGuid(),
                    InstanceId = instanceId,
                    currentStep.StepOrder,
                    Pending = (int)ApprovalStatus.Pending,
                    Approved = (int)ApprovalStatus.Approved,
                    ActorUserId = actor.UserId,
                    ActorName = actor.DisplayName,
                    Comments = finalRemarks,
                    Now = now
                },
                tx,
                cancellationToken: ct));

            await conn.ExecuteAsync(new CommandDefinition($"""
                UPDATE dbo.{table}
                SET ApprovalStatus = @ApprovedStatus,
                    FinalizedAt = @Now,
                    FinalizedBy = @ActorName,
                    StatusRemarks = @FinalRemarks,
                    UpdatedAt = @Now,
                    UpdatedBy = @ActorUsername
                WHERE Id = @EntityId;
                """,
                new
                {
                    ApprovedStatus = (int)ApprovalStatus.Approved,
                    Now = now,
                    ActorName = actor.DisplayName,
                    FinalRemarks = finalRemarks,
                    ActorUsername = actorUsername,
                    EntityId = entityId
                },
                tx,
                cancellationToken: ct));

            return ApprovalStatus.Approved;
        }
    }

    public async Task RejectAsync(
        IDbConnection conn,
        IDbTransaction tx,
        string tableName,
        Guid entityId,
        string comments,
        CancellationToken ct = default)
    {
        var table = ValidateTable(tableName);
        if (string.IsNullOrWhiteSpace(comments))
            throw new ValidationException("Rejection reason / remarks is mandatory.");

        var actor = await GetCurrentActorAsync(conn, tx, ct);
        var now = DateTime.UtcNow;
        var trimmedComments = comments.Trim();

        var entity = await conn.QueryFirstOrDefaultAsync<EntityStateRow>(
            new CommandDefinition(
                $"SELECT Id, DocumentNumber, ApprovalStatus, ApprovalInstanceId FROM dbo.{table} WHERE Id = @Id AND IsDeleted = 0;",
                new { Id = entityId },
                tx,
                cancellationToken: ct))
            ?? throw new NotFoundException("Document not found.");

        if (entity.ApprovalStatus != (int)ApprovalStatus.Pending || !entity.ApprovalInstanceId.HasValue)
            throw new ConflictException($"Only 'Pending' documents can be rejected. Current status: {(ApprovalStatus)entity.ApprovalStatus}.");

        var instanceId = entity.ApprovalInstanceId.Value;
        var instance = await conn.QueryFirstOrDefaultAsync<InstanceRow>(
            new CommandDefinition(
                "SELECT Id, Status, CurrentStepOrder, TotalSteps FROM dbo.ApprovalInstances WHERE Id = @Id AND IsDeleted = 0;",
                new { Id = instanceId },
                tx,
                cancellationToken: ct))
            ?? throw new NotFoundException("Approval instance not found.");

        var currentStep = await conn.QueryFirstOrDefaultAsync<StepRow>(
            new CommandDefinition("""
                SELECT Id, ApprovalInstanceId, StepOrder, StepName, ApproverRoleId, ApproverUserId, StepStatus
                FROM dbo.ApprovalInstanceSteps
                WHERE ApprovalInstanceId = @InstanceId AND StepOrder = @StepOrder;
                """,
                new { InstanceId = instanceId, StepOrder = instance.CurrentStepOrder },
                tx,
                cancellationToken: ct))
            ?? throw new ConflictException("Active approval step configuration is missing.");

        if (!CanActorActOnStep(actor, currentStep))
            throw new ForbiddenException($"You are not assigned as an approver for Step {currentStep.StepOrder} ({currentStep.StepName}).");

        var actorUsername = currentUser.Username ?? actor.DisplayName;

        await conn.ExecuteAsync(new CommandDefinition("""
            UPDATE dbo.ApprovalInstanceSteps
            SET StepStatus = @RejectedStatus,
                ActionByUserId = @ActorUserId,
                ActionByName = @ActorName,
                ActionAt = @Now,
                Comments = @Comments
            WHERE Id = @StepId;
            """,
            new
            {
                RejectedStatus = (int)ApprovalStatus.Rejected,
                ActorUserId = actor.UserId,
                ActorName = actor.DisplayName,
                Now = now,
                Comments = trimmedComments,
                StepId = currentStep.Id
            },
            tx,
            cancellationToken: ct));

        await conn.ExecuteAsync(new CommandDefinition("""
            UPDATE dbo.ApprovalInstances
            SET Status = @RejectedStatus,
                CompletedAt = @Now,
                CompletedByName = @ActorName,
                FinalRemarks = @Comments,
                UpdatedAt = @Now,
                UpdatedBy = @ActorUsername
            WHERE Id = @InstanceId;
            """,
            new
            {
                RejectedStatus = (int)ApprovalStatus.Rejected,
                Now = now,
                ActorName = actor.DisplayName,
                Comments = trimmedComments,
                ActorUsername = actorUsername,
                InstanceId = instanceId
            },
            tx,
            cancellationToken: ct));

        await conn.ExecuteAsync(new CommandDefinition("""
            INSERT INTO dbo.ApprovalActionLogs
                (Id, ApprovalInstanceId, StepOrder, ActionType, FromStatus, ToStatus, ActorUserId, ActorName, Comments, CreatedAt)
            VALUES
                (@Id, @InstanceId, @StepOrder, 'REJECT', @Pending, @Rejected, @ActorUserId, @ActorName, @Comments, @Now);
            """,
            new
            {
                Id = Guid.NewGuid(),
                InstanceId = instanceId,
                currentStep.StepOrder,
                Pending = (int)ApprovalStatus.Pending,
                Rejected = (int)ApprovalStatus.Rejected,
                ActorUserId = actor.UserId,
                ActorName = actor.DisplayName,
                Comments = trimmedComments,
                Now = now
            },
            tx,
            cancellationToken: ct));

        await conn.ExecuteAsync(new CommandDefinition($"""
            UPDATE dbo.{table}
            SET ApprovalStatus = @RejectedStatus,
                FinalizedAt = @Now,
                FinalizedBy = @ActorName,
                StatusRemarks = @Comments,
                UpdatedAt = @Now,
                UpdatedBy = @ActorUsername
            WHERE Id = @EntityId;
            """,
            new
            {
                RejectedStatus = (int)ApprovalStatus.Rejected,
                Now = now,
                ActorName = actor.DisplayName,
                Comments = trimmedComments,
                ActorUsername = actorUsername,
                EntityId = entityId
            },
            tx,
            cancellationToken: ct));
    }

    public async Task VoidAsync(
        IDbConnection conn,
        IDbTransaction tx,
        string tableName,
        Guid entityId,
        string reason,
        CancellationToken ct = default)
    {
        var table = ValidateTable(tableName);
        if (string.IsNullOrWhiteSpace(reason))
            throw new ValidationException("Void reason is mandatory.");

        var actor = await GetCurrentActorAsync(conn, tx, ct);
        var now = DateTime.UtcNow;
        var trimmedReason = reason.Trim();
        var actorUsername = currentUser.Username ?? actor.DisplayName;

        var entity = await conn.QueryFirstOrDefaultAsync<EntityStateRow>(
            new CommandDefinition(
                $"SELECT Id, DocumentNumber, ApprovalStatus, ApprovalInstanceId FROM dbo.{table} WHERE Id = @Id AND IsDeleted = 0;",
                new { Id = entityId },
                tx,
                cancellationToken: ct))
            ?? throw new NotFoundException("Document not found.");

        if (entity.ApprovalStatus != (int)ApprovalStatus.Approved)
            throw new ConflictException($"Only 'Approved' documents can be voided. Current status: {(ApprovalStatus)entity.ApprovalStatus}.");

        await conn.ExecuteAsync(new CommandDefinition($"""
            UPDATE dbo.{table}
            SET ApprovalStatus = @VoidStatus,
                FinalizedAt = @Now,
                FinalizedBy = @ActorName,
                StatusRemarks = @Reason,
                UpdatedAt = @Now,
                UpdatedBy = @ActorUsername
            WHERE Id = @EntityId;
            """,
            new
            {
                VoidStatus = (int)ApprovalStatus.Void,
                Now = now,
                ActorName = actor.DisplayName,
                Reason = trimmedReason,
                ActorUsername = actorUsername,
                EntityId = entityId
            },
            tx,
            cancellationToken: ct));

        if (entity.ApprovalInstanceId.HasValue)
        {
            await conn.ExecuteAsync(new CommandDefinition("""
                UPDATE dbo.ApprovalInstances
                SET Status = @VoidStatus,
                    CompletedAt = @Now,
                    CompletedByName = @ActorName,
                    FinalRemarks = @Reason,
                    UpdatedAt = @Now,
                    UpdatedBy = @ActorUsername
                WHERE Id = @InstanceId;
                """,
                new
                {
                    VoidStatus = (int)ApprovalStatus.Void,
                    Now = now,
                    ActorName = actor.DisplayName,
                    Reason = trimmedReason,
                    ActorUsername = actorUsername,
                    InstanceId = entity.ApprovalInstanceId.Value
                },
                tx,
                cancellationToken: ct));

            await conn.ExecuteAsync(new CommandDefinition("""
                INSERT INTO dbo.ApprovalActionLogs
                    (Id, ApprovalInstanceId, StepOrder, ActionType, FromStatus, ToStatus, ActorUserId, ActorName, Comments, CreatedAt)
                VALUES
                    (@Id, @InstanceId, NULL, 'VOID', @Approved, @Void, @ActorUserId, @ActorName, @Reason, @Now);
                """,
                new
                {
                    Id = Guid.NewGuid(),
                    InstanceId = entity.ApprovalInstanceId.Value,
                    Approved = (int)ApprovalStatus.Approved,
                    Void = (int)ApprovalStatus.Void,
                    ActorUserId = actor.UserId,
                    ActorName = actor.DisplayName,
                    Reason = trimmedReason,
                    Now = now
                },
                tx,
                cancellationToken: ct));
        }
    }

    /// <summary>
    /// Syncs a MI_* table row when an action is taken from the centralized Approval Center (/approvals).
    /// </summary>
    public async Task SyncFromApprovalCenterAsync(
        string entityName,
        Guid entityId,
        ApprovalStatus newStatus,
        int currentStepOrder,
        DateTime? completedAt,
        string? completedByName,
        string? finalRemarks,
        CancellationToken ct = default)
    {
        if (!AllowedTables.Contains(entityName))
            return;

        await using var conn = await connectionFactory.CreateOpenConnectionAsync(ct);
        var now = DateTime.UtcNow;
        var actorUsername = currentUser.Username ?? completedByName ?? "system";

        // Pre-approval guard for Authorized Signature default slots (Slot 1..4 unique among Approved)
        if (newStatus == ApprovalStatus.Approved &&
            entityName.Equals("MI_Signatures", StringComparison.OrdinalIgnoreCase))
        {
            var sig = await conn.QueryFirstOrDefaultAsync<(bool BitIsDefault1, bool BitIsDefault2, bool BitIsDefault3, bool BitIsDefault4)>(
                new CommandDefinition(
                    "SELECT BitIsDefault1, BitIsDefault2, BitIsDefault3, BitIsDefault4 FROM dbo.MI_Signatures WHERE Id = @EntityId AND IsDeleted = 0;",
                    new { EntityId = entityId },
                    cancellationToken: ct));
            await EnsureSignatureDefaultSlotsUniqueAsync(
                conn, null, entityId, sig.BitIsDefault1, sig.BitIsDefault2, sig.BitIsDefault3, sig.BitIsDefault4, ct);
        }

        await conn.ExecuteAsync(new CommandDefinition($"""
            UPDATE dbo.{entityName}
            SET ApprovalStatus = @Status,
                CurrentStepOrder = @CurrentStepOrder,
                FinalizedAt = CASE WHEN @Status IN (2, 3, 4) THEN COALESCE(@CompletedAt, @Now) ELSE FinalizedAt END,
                FinalizedBy = CASE WHEN @Status IN (2, 3, 4) THEN COALESCE(@CompletedByName, FinalizedBy) ELSE FinalizedBy END,
                StatusRemarks = COALESCE(@FinalRemarks, StatusRemarks),
                UpdatedAt = @Now,
                UpdatedBy = @ActorUsername
            WHERE Id = @EntityId AND IsDeleted = 0;
            """,
            new
            {
                Status = (int)newStatus,
                CurrentStepOrder = currentStepOrder,
                CompletedAt = completedAt,
                CompletedByName = completedByName,
                FinalRemarks = finalRemarks,
                Now = now,
                ActorUsername = actorUsername,
                EntityId = entityId
            },
            cancellationToken: ct));

        // Post-approval hook for Parent Agent Movement acted on from Approval Center
        if (newStatus == ApprovalStatus.Approved &&
            entityName.Equals("MI_ParentAgentMovements", StringComparison.OrdinalIgnoreCase))
        {
            await ApplyParentAgentMovementAsync(conn, null, entityId, actorUsername, ct);
        }
    }

    public static async Task EnsureSignatureDefaultSlotsUniqueAsync(
        IDbConnection conn,
        IDbTransaction? tx,
        Guid signatureId,
        bool isDefault1,
        bool isDefault2,
        bool isDefault3,
        bool isDefault4,
        CancellationToken ct = default)
    {
        if (!isDefault1 && !isDefault2 && !isDefault3 && !isDefault4)
            return;

        var conflicts = new List<string>();
        if (isDefault1)
        {
            var c = await conn.ExecuteScalarAsync<int>(new CommandDefinition(
                "SELECT COUNT(1) FROM dbo.MI_Signatures WHERE IsDeleted = 0 AND ApprovalStatus = 2 AND BitIsDefault1 = 1 AND Id <> @Id;",
                new { Id = signatureId }, tx, cancellationToken: ct));
            if (c > 0) conflicts.Add("Default Signature 1");
        }
        if (isDefault2)
        {
            var c = await conn.ExecuteScalarAsync<int>(new CommandDefinition(
                "SELECT COUNT(1) FROM dbo.MI_Signatures WHERE IsDeleted = 0 AND ApprovalStatus = 2 AND BitIsDefault2 = 1 AND Id <> @Id;",
                new { Id = signatureId }, tx, cancellationToken: ct));
            if (c > 0) conflicts.Add("Default Signature 2");
        }
        if (isDefault3)
        {
            var c = await conn.ExecuteScalarAsync<int>(new CommandDefinition(
                "SELECT COUNT(1) FROM dbo.MI_Signatures WHERE IsDeleted = 0 AND ApprovalStatus = 2 AND BitIsDefault3 = 1 AND Id <> @Id;",
                new { Id = signatureId }, tx, cancellationToken: ct));
            if (c > 0) conflicts.Add("Default Signature 3");
        }
        if (isDefault4)
        {
            var c = await conn.ExecuteScalarAsync<int>(new CommandDefinition(
                "SELECT COUNT(1) FROM dbo.MI_Signatures WHERE IsDeleted = 0 AND ApprovalStatus = 2 AND BitIsDefault4 = 1 AND Id <> @Id;",
                new { Id = signatureId }, tx, cancellationToken: ct));
            if (c > 0) conflicts.Add("Default Signature 4");
        }

        if (conflicts.Count > 0)
            throw new ConflictException($"{string.Join(", ", conflicts)} already assigned to another Approved Signature. Void the existing signature first.");
    }

    public static async Task ApplyParentAgentMovementAsync(
        IDbConnection conn,
        IDbTransaction? tx,
        Guid movementId,
        string actorUsername,
        CancellationToken ct = default)
    {
        var mov = await conn.QueryFirstOrDefaultAsync<(Guid AgentId, Guid NewParentAgentId, DateOnly MovementDate, bool IsApplied)>(
            new CommandDefinition("""
                SELECT AgentId, NewParentAgentId, MovementDate, IsApplied
                FROM dbo.MI_ParentAgentMovements
                WHERE Id = @Id AND IsDeleted = 0;
                """, new { Id = movementId }, tx, cancellationToken: ct));

        if (mov.AgentId == Guid.Empty || mov.IsApplied)
            return;

        await conn.ExecuteAsync(new CommandDefinition("""
            UPDATE dbo.MI_Agents
            SET ParentAgentId = @NewParentAgentId,
                ParentEffectiveDate = @MovementDate,
                UpdatedAt = SYSUTCDATETIME(),
                UpdatedBy = @User
            WHERE Id = @AgentId AND IsDeleted = 0;

            UPDATE dbo.MI_ParentAgentMovements
            SET IsApplied = 1,
                UpdatedAt = SYSUTCDATETIME(),
                UpdatedBy = @User
            WHERE Id = @MovementId;

            WITH AgentTree AS (
                SELECT Id, ParentAgentId, 0 AS CalcDepth
                FROM dbo.MI_Agents
                WHERE IsDeleted = 0 AND ParentAgentId IS NULL
                UNION ALL
                SELECT c.Id, c.ParentAgentId, p.CalcDepth + 1
                FROM dbo.MI_Agents c
                INNER JOIN AgentTree p ON c.ParentAgentId = p.Id
                WHERE c.IsDeleted = 0 AND p.CalcDepth < 20
            )
            UPDATE a
            SET a.Depth = t.CalcDepth
            FROM dbo.MI_Agents a
            INNER JOIN AgentTree t ON t.Id = a.Id;
            """,
            new
            {
                mov.NewParentAgentId,
                mov.MovementDate,
                mov.AgentId,
                MovementId = movementId,
                User = actorUsername
            },
            tx,
            cancellationToken: ct));
    }

    public async Task<BulkWorkflowResult> BulkActionAsync(
        string tableName,
        IReadOnlyList<Guid> ids,
        string action,
        string? remarks,
        Func<IDbConnection, IDbTransaction, Guid, CancellationToken, Task<MiApprovalTarget>>? submitTargetLoader = null,
        Func<IDbConnection, IDbTransaction, Guid, CancellationToken, Task>? beforeApproveGuard = null,
        CancellationToken ct = default)
    {
        var table = ValidateTable(tableName);
        if (ids.Count == 0)
            throw new ValidationException("At least one record must be selected.");

        var normalizedAction = action.Trim().ToUpperInvariant();
        if (normalizedAction is not ("SUBMIT" or "APPROVE" or "REJECT" or "VOID"))
            throw new ValidationException("Bulk action must be SUBMIT, APPROVE, REJECT, or VOID.");

        var results = new List<BulkWorkflowItemResult>(ids.Count);

        foreach (var id in ids.Distinct())
        {
            string? docNo = null;
            try
            {
                await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
                docNo = await scope.Connection.ExecuteScalarAsync<string?>(
                    new CommandDefinition($"SELECT DocumentNumber FROM dbo.{table} WHERE Id = @Id;", new { Id = id }, scope.Transaction, cancellationToken: ct));

                ApprovalStatus newStatus;
                if (normalizedAction == "SUBMIT")
                {
                    if (submitTargetLoader is null)
                        throw new InvalidOperationException("Submit target loader is required for bulk submit.");
                    var target = await submitTargetLoader(scope.Connection, scope.Transaction, id, ct);
                    await SubmitAsync(scope.Connection, scope.Transaction, target, remarks, ct);
                    var st = await scope.Connection.ExecuteScalarAsync<int>(
                        new CommandDefinition($"SELECT ApprovalStatus FROM dbo.{table} WHERE Id = @Id;", new { Id = id }, scope.Transaction, cancellationToken: ct));
                    newStatus = (ApprovalStatus)st;
                }
                else if (normalizedAction == "APPROVE")
                {
                    if (beforeApproveGuard is not null)
                        await beforeApproveGuard(scope.Connection, scope.Transaction, id, ct);
                    newStatus = await ApproveAsync(scope.Connection, scope.Transaction, table, id, remarks, ct);
                }
                else if (normalizedAction == "REJECT")
                {
                    await RejectAsync(scope.Connection, scope.Transaction, table, id, remarks ?? string.Empty, ct);
                    newStatus = ApprovalStatus.Rejected;
                }
                else
                {
                    await VoidAsync(scope.Connection, scope.Transaction, table, id, remarks ?? string.Empty, ct);
                    newStatus = ApprovalStatus.Void;
                }

                await scope.CommitAsync(ct);
                results.Add(new BulkWorkflowItemResult(id, docNo, true, $"Transitioned to {newStatus}.", newStatus));
            }
            catch (Exception ex) when (ex is DomainException or InvalidOperationException)
            {
                results.Add(new BulkWorkflowItemResult(id, docNo, false, ex.Message, null));
            }
        }

        var succeeded = results.Count(r => r.Success);
        return new BulkWorkflowResult(results.Count, succeeded, results.Count - succeeded, results);
    }

    private sealed class EntityStateRow
    {
        public Guid Id { get; set; }
        public string DocumentNumber { get; set; } = string.Empty;
        public int ApprovalStatus { get; set; }
        public Guid? ApprovalInstanceId { get; set; }
    }

    private sealed class MenuRow
    {
        public Guid Id { get; set; }
        public string Code { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string? RoutePath { get; set; }
        public bool RequiresApproval { get; set; }
    }

    private sealed class MenuStepRow
    {
        public int StepOrder { get; set; }
        public string StepName { get; set; } = string.Empty;
        public Guid? ApproverRoleId { get; set; }
        public string? ApproverRoleCode { get; set; }
        public string? ApproverRoleName { get; set; }
        public Guid? ApproverUserId { get; set; }
        public string? ApproverUserName { get; set; }
    }

    private sealed class InstanceRow
    {
        public Guid Id { get; set; }
        public int Status { get; set; }
        public int CurrentStepOrder { get; set; }
        public int TotalSteps { get; set; }
    }

    public sealed class StepRow
    {
        public Guid Id { get; set; }
        public Guid ApprovalInstanceId { get; set; }
        public int StepOrder { get; set; }
        public string StepName { get; set; } = string.Empty;
        public Guid? ApproverRoleId { get; set; }
        public Guid? ApproverUserId { get; set; }
        public int StepStatus { get; set; }
    }
}
