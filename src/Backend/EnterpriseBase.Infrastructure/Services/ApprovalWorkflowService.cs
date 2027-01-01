using System.Data;
using Dapper;
using EnterpriseBase.Application.Common.Interfaces;
using EnterpriseBase.Domain.Constants;
using EnterpriseBase.Domain.Entities;
using EnterpriseBase.Domain.Exceptions;

namespace EnterpriseBase.Infrastructure.Services;

public sealed record ActiveDelegationRecord(Guid DelegatorUserId, string? MenuCode);

public sealed record ActorContext(
    Guid UserId,
    string DisplayName,
    HashSet<Guid> RoleIds,
    bool IsSuperAdmin,
    IReadOnlyList<ActiveDelegationRecord> ActiveDelegations)
{
    public bool IsDelegatedFor(Guid approverUserId, string? menuCode) =>
        ActiveDelegations.Any(d =>
            d.DelegatorUserId == approverUserId &&
            (string.IsNullOrWhiteSpace(d.MenuCode) ||
             string.IsNullOrWhiteSpace(menuCode) ||
             d.MenuCode.Equals(menuCode, StringComparison.OrdinalIgnoreCase)));
}

/// <summary>
/// Generic Menu-Bound Multi-Level Approval Workflow Engine backed by Dapper Raw SQL.
/// Supports static Role/User approvers, dynamic HRIS hierarchy approvers
/// (DirectManager, ManagerLevel, OrgUnitHead), and out-of-office delegations.
/// </summary>
public sealed class ApprovalWorkflowService(ICurrentUserService currentUser)
{
    public async Task<ActorContext> GetCurrentActorAsync(
        IDbConnection conn,
        IDbTransaction? tx = null,
        CancellationToken ct = default)
    {
        if (currentUser.UserId is null)
            throw new UnauthorizedException("Authentication is required for approval workflow actions.");

        var user = await conn.QueryFirstOrDefaultAsync<(Guid Id, string FullName)>(new CommandDefinition(
            "SELECT Id, FullName FROM AppUsers WHERE Id = @UserId AND IsDeleted = 0;",
            new { UserId = currentUser.UserId.Value }, tx, cancellationToken: ct));

        if (user.Id == Guid.Empty)
            throw new UnauthorizedException("Active user account not found.");

        var roles = (await conn.QueryAsync<(Guid RoleId, string Code)>(new CommandDefinition("""
            SELECT r.Id AS RoleId, r.Code
            FROM AppUserRoles ur
            INNER JOIN AppRoles r ON r.Id = ur.RoleId
            WHERE ur.UserId = @UserId AND r.IsDeleted = 0;
            """,
            new { UserId = user.Id }, tx, cancellationToken: ct))).ToList();

        var roleIds = roles.Select(r => r.RoleId).ToHashSet();
        var isSuperAdmin = roles.Any(r => r.Code.Equals("SUPER_ADMIN", StringComparison.OrdinalIgnoreCase));

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var delegations = (await conn.QueryAsync<ActiveDelegationRecord>(new CommandDefinition("""
            SELECT DelegatorUserId, MenuCode
            FROM HrisApprovalDelegations
            WHERE DelegateUserId = @UserId
              AND IsActive = 1
              AND IsDeleted = 0
              AND StartDate <= @Today
              AND EndDate >= @Today;
            """,
            new { UserId = user.Id, Today = today }, tx, cancellationToken: ct))).ToList();

        return new ActorContext(user.Id, user.FullName, roleIds, isSuperAdmin, delegations);
    }

    public bool CanActorActOnStep(ActorContext actor, ApprovalInstanceStep? step, string? menuCode = null)
    {
        if (step is null || step.StepStatus != ApprovalStatus.Pending)
            return false;

        if (actor.IsSuperAdmin)
            return true;

        if (step.ApproverUserId.HasValue)
        {
            if (step.ApproverUserId.Value == actor.UserId)
                return true;

            if (actor.IsDelegatedFor(step.ApproverUserId.Value, menuCode))
                return true;
        }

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

        var rows = await conn.QueryAsync<StepWithMenuRow>(new CommandDefinition("""
            SELECT s.Id, s.ApprovalInstanceId, s.StepOrder, s.StepName,
                   s.ApproverRoleId, s.ApproverRoleCode, s.ApproverRoleName,
                   s.ApproverUserId, s.ApproverUserName, s.StepStatus,
                   i.MenuCode
            FROM ApprovalInstances i
            INNER JOIN ApprovalInstanceSteps s
                ON s.ApprovalInstanceId = i.Id AND s.StepOrder = i.CurrentStepOrder
            WHERE i.Id IN @Ids
              AND i.Status = @PendingStatus
              AND i.IsDeleted = 0;
            """,
            new { Ids = ids, PendingStatus = (int)ApprovalStatus.Pending }, tx, cancellationToken: ct));

        var map = new Dictionary<Guid, bool>();
        foreach (var row in rows)
        {
            var step = new ApprovalInstanceStep
            {
                Id = row.Id,
                ApprovalInstanceId = row.ApprovalInstanceId,
                StepOrder = row.StepOrder,
                StepName = row.StepName,
                ApproverRoleId = row.ApproverRoleId,
                ApproverRoleCode = row.ApproverRoleCode,
                ApproverRoleName = row.ApproverRoleName,
                ApproverUserId = row.ApproverUserId,
                ApproverUserName = row.ApproverUserName,
                StepStatus = row.StepStatus
            };
            map[row.ApprovalInstanceId] = CanActorActOnStep(actor, step, row.MenuCode);
        }
        return map;
    }

    public async Task<ApprovalInstance> SubmitAsync<TEntity>(
        IDbConnection conn,
        IDbTransaction tx,
        TEntity entity,
        string menuCode,
        string documentTitle,
        string? documentSummary,
        string? remarks,
        CancellationToken ct = default)
        where TEntity : ApprovableEntity<Guid>
    {
        if (entity.ApprovalStatus != ApprovalStatus.Draft)
            throw new ConflictException($"Only documents in 'Draft' status can be submitted. Current status: {entity.ApprovalStatus}.");

        var actor = await GetCurrentActorAsync(conn, tx, ct);
        var now = DateTime.UtcNow;

        var menu = await conn.QueryFirstOrDefaultAsync<AppMenu>(new CommandDefinition(
            "SELECT * FROM AppMenus WHERE Code = @MenuCode AND IsDeleted = 0;",
            new { MenuCode = menuCode }, tx, cancellationToken: ct))
            ?? throw new NotFoundException($"Menu configuration '{menuCode}' not found.");

        var cfgSteps = (await conn.QueryAsync<ConfiguredStepRow>(
            new CommandDefinition("""
                SELECT ms.StepOrder, ms.StepName, ms.ApproverType, ms.ApproverLevel, ms.ApproverOrgUnitTypeCode,
                       ms.ApproverRoleId, r.Code AS RoleCode, r.Name AS RoleName,
                       ms.ApproverUserId, u.FullName AS UserFullName
                FROM MenuApprovalSteps ms
                LEFT JOIN AppRoles r ON r.Id = ms.ApproverRoleId
                LEFT JOIN AppUsers u ON u.Id = ms.ApproverUserId
                WHERE ms.MenuId = @MenuId
                ORDER BY ms.StepOrder ASC;
                """,
                new { MenuId = menu.Id }, tx, cancellationToken: ct))).ToList();

        var requiresApproval = menu.RequiresApproval && cfgSteps.Count > 0;
        var instanceId = Guid.NewGuid();
        var trimmedRemarks = string.IsNullOrWhiteSpace(remarks) ? null : remarks.Trim();

        var instance = new ApprovalInstance
        {
            Id = instanceId,
            MenuCode = menu.Code,
            MenuTitle = menu.Title,
            EntityName = typeof(TEntity).Name,
            EntityId = entity.Id,
            DocumentNumber = entity.DocumentNumber,
            DocumentTitle = documentTitle,
            DocumentSummary = documentSummary,
            RoutePath = menu.RoutePath,
            RequestedByUserId = actor.UserId,
            RequestedByName = actor.DisplayName,
            RequestedAt = now,
            CreatedAt = now,
            CreatedBy = currentUser.Username ?? actor.DisplayName
        };

        entity.ApprovalInstanceId = instance.Id;
        entity.SubmittedAt = now;
        entity.SubmittedBy = actor.DisplayName;

        if (!requiresApproval)
        {
            var finalRemarks = trimmedRemarks ?? "Auto-approved (approval workflow disabled on this menu).";
            instance.Status = ApprovalStatus.Approved;
            instance.CurrentStepOrder = 0;
            instance.TotalSteps = 0;
            instance.CompletedAt = now;
            instance.CompletedByName = actor.DisplayName;
            instance.FinalRemarks = finalRemarks;

            entity.ApprovalStatus = ApprovalStatus.Approved;
            entity.CurrentStepOrder = 0;
            entity.TotalSteps = 0;
            entity.FinalizedAt = now;
            entity.FinalizedBy = actor.DisplayName;
            entity.StatusRemarks = finalRemarks;

            await InsertInstanceSqlAsync(conn, tx, instance, ct);
            await InsertActionLogSqlAsync(conn, tx, new ApprovalActionLog
            {
                Id = Guid.NewGuid(),
                ApprovalInstanceId = instance.Id,
                ActionType = "AUTO_APPROVE",
                FromStatus = ApprovalStatus.Draft,
                ToStatus = ApprovalStatus.Approved,
                ActorUserId = actor.UserId,
                ActorName = actor.DisplayName,
                Comments = finalRemarks,
                CreatedAt = now
            }, ct);
        }
        else
        {
            instance.Status = ApprovalStatus.Pending;
            instance.CurrentStepOrder = 1;
            instance.TotalSteps = cfgSteps.Count;

            entity.ApprovalStatus = ApprovalStatus.Pending;
            entity.CurrentStepOrder = 1;
            entity.TotalSteps = cfgSteps.Count;
            entity.StatusRemarks = trimmedRemarks;

            await InsertInstanceSqlAsync(conn, tx, instance, ct);

            int order = 1;
            foreach (var s in cfgSteps)
            {
                var resolved = await ResolveStepApproverAsync(conn, tx, actor.UserId, s, ct);
                var step = new ApprovalInstanceStep
                {
                    Id = Guid.NewGuid(),
                    ApprovalInstanceId = instance.Id,
                    StepOrder = order++,
                    StepName = s.StepName,
                    ApproverRoleId = resolved.RoleId,
                    ApproverRoleCode = resolved.RoleCode,
                    ApproverRoleName = resolved.RoleName,
                    ApproverUserId = resolved.UserId,
                    ApproverUserName = resolved.UserFullName,
                    StepStatus = ApprovalStatus.Pending
                };
                instance.Steps.Add(step);

                await conn.ExecuteAsync(new CommandDefinition("""
                    INSERT INTO ApprovalInstanceSteps
                        (Id, ApprovalInstanceId, StepOrder, StepName, ApproverRoleId, ApproverRoleCode, ApproverRoleName,
                         ApproverUserId, ApproverUserName, StepStatus)
                    VALUES
                        (@Id, @ApprovalInstanceId, @StepOrder, @StepName, @ApproverRoleId, @ApproverRoleCode, @ApproverRoleName,
                         @ApproverUserId, @ApproverUserName, @StepStatus);
                    """, step, tx, cancellationToken: ct));
            }

            await InsertActionLogSqlAsync(conn, tx, new ApprovalActionLog
            {
                Id = Guid.NewGuid(),
                ApprovalInstanceId = instance.Id,
                StepOrder = 1,
                ActionType = "SUBMIT",
                FromStatus = ApprovalStatus.Draft,
                ToStatus = ApprovalStatus.Pending,
                ActorUserId = actor.UserId,
                ActorName = actor.DisplayName,
                Comments = trimmedRemarks ?? $"Submitted for {cfgSteps.Count}-level approval.",
                CreatedAt = now
            }, ct);
        }

        return instance;
    }

    public async Task<ApprovalInstance> ApproveAsync(
        IDbConnection conn,
        IDbTransaction tx,
        Guid instanceId,
        ApprovableEntity<Guid>? entity,
        string? comments,
        CancellationToken ct = default)
    {
        var instance = await LoadInstanceWithStepsAsync(conn, tx, instanceId, ct);

        if (instance.Status != ApprovalStatus.Pending)
            throw new ConflictException($"Document is not pending approval. Current status: {instance.Status}.");

        var actor = await GetCurrentActorAsync(conn, tx, ct);
        var currentStep = instance.Steps.FirstOrDefault(s => s.StepOrder == instance.CurrentStepOrder)
            ?? throw new ConflictException("Active approval step configuration is missing.");

        if (!CanActorActOnStep(actor, currentStep, instance.MenuCode))
            throw new ForbiddenException($"You are not assigned as an approver for Step {currentStep.StepOrder} ({currentStep.StepName}).");

        var now = DateTime.UtcNow;
        var trimmedComments = string.IsNullOrWhiteSpace(comments) ? null : comments.Trim();
        var effectiveActorName = FormatActorName(actor, currentStep, instance.MenuCode);

        currentStep.StepStatus = ApprovalStatus.Approved;
        currentStep.ActionByUserId = actor.UserId;
        currentStep.ActionByName = effectiveActorName;
        currentStep.ActionAt = now;
        currentStep.Comments = trimmedComments;

        await conn.ExecuteAsync(new CommandDefinition("""
            UPDATE ApprovalInstanceSteps
            SET StepStatus = @StepStatus, ActionByUserId = @ActionByUserId, ActionByName = @ActionByName,
                ActionAt = @ActionAt, Comments = @Comments
            WHERE Id = @Id;
            """, currentStep, tx, cancellationToken: ct));

        var nextStep = instance.Steps
            .Where(s => s.StepOrder > currentStep.StepOrder)
            .OrderBy(s => s.StepOrder)
            .FirstOrDefault();

        if (nextStep is not null)
        {
            instance.CurrentStepOrder = nextStep.StepOrder;
            await conn.ExecuteAsync(new CommandDefinition(
                "UPDATE ApprovalInstances SET CurrentStepOrder = @Step, UpdatedAt = @Now, UpdatedBy = @Actor WHERE Id = @Id;",
                new { Step = nextStep.StepOrder, Now = now, Actor = currentUser.Username ?? actor.DisplayName, instance.Id },
                tx, cancellationToken: ct));

            await InsertActionLogSqlAsync(conn, tx, new ApprovalActionLog
            {
                Id = Guid.NewGuid(),
                ApprovalInstanceId = instance.Id,
                StepOrder = currentStep.StepOrder,
                ActionType = "APPROVE_STEP",
                FromStatus = ApprovalStatus.Pending,
                ToStatus = ApprovalStatus.Pending,
                ActorUserId = actor.UserId,
                ActorName = effectiveActorName,
                Comments = trimmedComments ?? $"Approved Step {currentStep.StepOrder} ({currentStep.StepName}). Advanced to Step {nextStep.StepOrder}.",
                CreatedAt = now
            }, ct);

            if (entity is not null)
            {
                entity.CurrentStepOrder = nextStep.StepOrder;
                entity.StatusRemarks = trimmedComments;
            }
        }
        else
        {
            var finalRemarks = trimmedComments ?? $"Final step ({currentStep.StepName}) approved.";
            instance.Status = ApprovalStatus.Approved;
            instance.CompletedAt = now;
            instance.CompletedByName = effectiveActorName;
            instance.FinalRemarks = finalRemarks;

            await conn.ExecuteAsync(new CommandDefinition("""
                UPDATE ApprovalInstances
                SET Status = @Status, CompletedAt = @Now, CompletedByName = @CompletedByName,
                    FinalRemarks = @FinalRemarks, UpdatedAt = @Now, UpdatedBy = @Actor
                WHERE Id = @Id;
                """,
                new
                {
                    Status = (int)ApprovalStatus.Approved,
                    Now = now,
                    CompletedByName = effectiveActorName,
                    FinalRemarks = finalRemarks,
                    Actor = currentUser.Username ?? actor.DisplayName,
                    instance.Id
                }, tx, cancellationToken: ct));

            await InsertActionLogSqlAsync(conn, tx, new ApprovalActionLog
            {
                Id = Guid.NewGuid(),
                ApprovalInstanceId = instance.Id,
                StepOrder = currentStep.StepOrder,
                ActionType = "APPROVE_FINAL",
                FromStatus = ApprovalStatus.Pending,
                ToStatus = ApprovalStatus.Approved,
                ActorUserId = actor.UserId,
                ActorName = effectiveActorName,
                Comments = finalRemarks,
                CreatedAt = now
            }, ct);

            if (entity is not null)
            {
                entity.ApprovalStatus = ApprovalStatus.Approved;
                entity.FinalizedAt = now;
                entity.FinalizedBy = effectiveActorName;
                entity.StatusRemarks = finalRemarks;
            }
        }

        return instance;
    }

    public async Task<ApprovalInstance> RejectAsync(
        IDbConnection conn,
        IDbTransaction tx,
        Guid instanceId,
        ApprovableEntity<Guid>? entity,
        string comments,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(comments))
            throw new ValidationException("Rejection reason / remarks is mandatory.");

        var instance = await LoadInstanceWithStepsAsync(conn, tx, instanceId, ct);

        if (instance.Status != ApprovalStatus.Pending)
            throw new ConflictException($"Only 'Pending' documents can be rejected. Current status: {instance.Status}.");

        var actor = await GetCurrentActorAsync(conn, tx, ct);
        var currentStep = instance.Steps.FirstOrDefault(s => s.StepOrder == instance.CurrentStepOrder)
            ?? throw new ConflictException("Active approval step configuration is missing.");

        if (!CanActorActOnStep(actor, currentStep, instance.MenuCode))
            throw new ForbiddenException($"You are not assigned as an approver for Step {currentStep.StepOrder} ({currentStep.StepName}).");

        var now = DateTime.UtcNow;
        var trimmedComments = comments.Trim();
        var effectiveActorName = FormatActorName(actor, currentStep, instance.MenuCode);

        currentStep.StepStatus = ApprovalStatus.Rejected;
        currentStep.ActionByUserId = actor.UserId;
        currentStep.ActionByName = effectiveActorName;
        currentStep.ActionAt = now;
        currentStep.Comments = trimmedComments;

        await conn.ExecuteAsync(new CommandDefinition("""
            UPDATE ApprovalInstanceSteps
            SET StepStatus = @StepStatus, ActionByUserId = @ActionByUserId, ActionByName = @ActionByName,
                ActionAt = @ActionAt, Comments = @Comments
            WHERE Id = @Id;
            """, currentStep, tx, cancellationToken: ct));

        instance.Status = ApprovalStatus.Rejected;
        instance.CompletedAt = now;
        instance.CompletedByName = effectiveActorName;
        instance.FinalRemarks = trimmedComments;

        await conn.ExecuteAsync(new CommandDefinition("""
            UPDATE ApprovalInstances
            SET Status = @Status, CompletedAt = @Now, CompletedByName = @CompletedByName,
                FinalRemarks = @FinalRemarks, UpdatedAt = @Now, UpdatedBy = @Actor
            WHERE Id = @Id;
            """,
            new
            {
                Status = (int)ApprovalStatus.Rejected,
                Now = now,
                CompletedByName = effectiveActorName,
                FinalRemarks = trimmedComments,
                Actor = currentUser.Username ?? actor.DisplayName,
                instance.Id
            }, tx, cancellationToken: ct));

        await InsertActionLogSqlAsync(conn, tx, new ApprovalActionLog
        {
            Id = Guid.NewGuid(),
            ApprovalInstanceId = instance.Id,
            StepOrder = currentStep.StepOrder,
            ActionType = "REJECT",
            FromStatus = ApprovalStatus.Pending,
            ToStatus = ApprovalStatus.Rejected,
            ActorUserId = actor.UserId,
            ActorName = effectiveActorName,
            Comments = trimmedComments,
            CreatedAt = now
        }, ct);

        if (entity is not null)
        {
            entity.ApprovalStatus = ApprovalStatus.Rejected;
            entity.FinalizedAt = now;
            entity.FinalizedBy = effectiveActorName;
            entity.StatusRemarks = trimmedComments;
        }

        return instance;
    }

    public async Task VoidAsync<TEntity>(
        IDbConnection conn,
        IDbTransaction tx,
        TEntity entity,
        string reason,
        CancellationToken ct = default)
        where TEntity : ApprovableEntity<Guid>
    {
        if (entity.ApprovalStatus != ApprovalStatus.Approved)
            throw new ConflictException($"Only 'Approved' documents can be voided. Current status: {entity.ApprovalStatus}.");

        if (string.IsNullOrWhiteSpace(reason))
            throw new ValidationException("Void reason is mandatory.");

        var actor = await GetCurrentActorAsync(conn, tx, ct);
        var now = DateTime.UtcNow;
        var trimmedReason = reason.Trim();

        entity.ApprovalStatus = ApprovalStatus.Void;
        entity.FinalizedAt = now;
        entity.FinalizedBy = actor.DisplayName;
        entity.StatusRemarks = trimmedReason;

        if (entity.ApprovalInstanceId.HasValue)
        {
            await conn.ExecuteAsync(new CommandDefinition("""
                UPDATE ApprovalInstances
                SET Status = @Status, CompletedAt = @Now, CompletedByName = @CompletedByName,
                    FinalRemarks = @FinalRemarks, UpdatedAt = @Now, UpdatedBy = @Actor
                WHERE Id = @Id AND IsDeleted = 0;
                """,
                new
                {
                    Status = (int)ApprovalStatus.Void,
                    Now = now,
                    CompletedByName = actor.DisplayName,
                    FinalRemarks = trimmedReason,
                    Actor = currentUser.Username ?? actor.DisplayName,
                    Id = entity.ApprovalInstanceId.Value
                }, tx, cancellationToken: ct));

            await InsertActionLogSqlAsync(conn, tx, new ApprovalActionLog
            {
                Id = Guid.NewGuid(),
                ApprovalInstanceId = entity.ApprovalInstanceId.Value,
                ActionType = "VOID",
                FromStatus = ApprovalStatus.Approved,
                ToStatus = ApprovalStatus.Void,
                ActorUserId = actor.UserId,
                ActorName = actor.DisplayName,
                Comments = trimmedReason,
                CreatedAt = now
            }, ct);
        }
    }

    private static string FormatActorName(ActorContext actor, ApprovalInstanceStep step, string menuCode)
    {
        if (!actor.IsSuperAdmin &&
            step.ApproverUserId.HasValue &&
            step.ApproverUserId.Value != actor.UserId &&
            actor.IsDelegatedFor(step.ApproverUserId.Value, menuCode))
        {
            var delegatorLabel = string.IsNullOrWhiteSpace(step.ApproverUserName) ? "delegator" : step.ApproverUserName;
            return $"{actor.DisplayName} (delegate for {delegatorLabel})";
        }
        return actor.DisplayName;
    }

    private static async Task<(Guid? RoleId, string? RoleCode, string? RoleName, Guid? UserId, string? UserFullName)>
        ResolveStepApproverAsync(
            IDbConnection conn,
            IDbTransaction tx,
            Guid requesterUserId,
            ConfiguredStepRow step,
            CancellationToken ct)
    {
        var approverType = string.IsNullOrWhiteSpace(step.ApproverType)
            ? (step.ApproverUserId.HasValue && !step.ApproverRoleId.HasValue ? ApprovalApproverTypes.User : ApprovalApproverTypes.Role)
            : step.ApproverType;

        if (approverType.Equals(ApprovalApproverTypes.DirectManager, StringComparison.OrdinalIgnoreCase) ||
            approverType.Equals(ApprovalApproverTypes.ManagerLevel, StringComparison.OrdinalIgnoreCase))
        {
            var hops = approverType.Equals(ApprovalApproverTypes.DirectManager, StringComparison.OrdinalIgnoreCase)
                ? 1
                : Math.Clamp(step.ApproverLevel ?? 1, 1, 6);

            var currentEmpId = await conn.QueryFirstOrDefaultAsync<Guid?>(new CommandDefinition(
                "SELECT Id FROM HrisEmployees WHERE UserId = @UserId AND IsDeleted = 0;",
                new { UserId = requesterUserId }, tx, cancellationToken: ct));

            Guid? targetEmpId = currentEmpId;
            var visited = new HashSet<Guid>();
            for (int i = 0; i < hops && targetEmpId.HasValue; i++)
            {
                if (!visited.Add(targetEmpId.Value))
                {
                    targetEmpId = null;
                    break;
                }

                targetEmpId = await conn.QueryFirstOrDefaultAsync<Guid?>(new CommandDefinition("""
                    SELECT DirectManagerEmployeeId
                    FROM HrisEmployeeAssignments
                    WHERE EmployeeId = @EmpId AND EffectiveTo IS NULL AND IsDeleted = 0;
                    """,
                    new { EmpId = targetEmpId.Value }, tx, cancellationToken: ct));
            }

            if (targetEmpId.HasValue)
            {
                var mgrUser = await conn.QueryFirstOrDefaultAsync<(Guid? UserId, string FullName)>(new CommandDefinition("""
                    SELECT e.UserId, COALESCE(u.FullName, e.FullName) AS FullName
                    FROM HrisEmployees e
                    LEFT JOIN AppUsers u ON u.Id = e.UserId AND u.IsDeleted = 0
                    WHERE e.Id = @EmpId AND e.IsDeleted = 0;
                    """,
                    new { EmpId = targetEmpId.Value }, tx, cancellationToken: ct));

                if (mgrUser.UserId.HasValue)
                    return (null, null, null, mgrUser.UserId, mgrUser.FullName);
            }

            // Fallback to configured role if requester has no linked manager user
            if (step.ApproverRoleId.HasValue)
                return (step.ApproverRoleId, step.RoleCode, step.RoleName, null, null);

            throw new ValidationException(
                $"Cannot resolve '{approverType}' (level {hops}) for Step '{step.StepName}'. Ensure the requester has an employee record with an assigned manager linked to a user account, or configure a fallback role.");
        }

        if (approverType.Equals(ApprovalApproverTypes.OrgUnitHead, StringComparison.OrdinalIgnoreCase))
        {
            var orgUnitId = await conn.QueryFirstOrDefaultAsync<Guid?>(new CommandDefinition("""
                SELECT a.OrgUnitId
                FROM HrisEmployees e
                INNER JOIN HrisEmployeeAssignments a ON a.EmployeeId = e.Id AND a.EffectiveTo IS NULL AND a.IsDeleted = 0
                WHERE e.UserId = @UserId AND e.IsDeleted = 0;
                """,
                new { UserId = requesterUserId }, tx, cancellationToken: ct));

            var visited = new HashSet<Guid>();
            while (orgUnitId.HasValue && visited.Add(orgUnitId.Value))
            {
                var unit = await conn.QueryFirstOrDefaultAsync<(Guid Id, Guid? ParentId, Guid? HeadEmployeeId, string TypeCode)>(
                    new CommandDefinition("""
                        SELECT o.Id, o.ParentId, o.HeadEmployeeId, t.Code AS TypeCode
                        FROM HrisOrgUnits o
                        INNER JOIN HrisOrgUnitTypes t ON t.Id = o.OrgUnitTypeId
                        WHERE o.Id = @Id AND o.IsDeleted = 0;
                        """,
                        new { Id = orgUnitId.Value }, tx, cancellationToken: ct));

                if (unit.Id == Guid.Empty)
                    break;

                var typeMatches = string.IsNullOrWhiteSpace(step.ApproverOrgUnitTypeCode) ||
                                  unit.TypeCode.Equals(step.ApproverOrgUnitTypeCode, StringComparison.OrdinalIgnoreCase);

                if (typeMatches && unit.HeadEmployeeId.HasValue)
                {
                    var headUser = await conn.QueryFirstOrDefaultAsync<(Guid? UserId, string FullName)>(new CommandDefinition("""
                        SELECT e.UserId, COALESCE(u.FullName, e.FullName) AS FullName
                        FROM HrisEmployees e
                        LEFT JOIN AppUsers u ON u.Id = e.UserId AND u.IsDeleted = 0
                        WHERE e.Id = @EmpId AND e.IsDeleted = 0;
                        """,
                        new { EmpId = unit.HeadEmployeeId.Value }, tx, cancellationToken: ct));

                    if (headUser.UserId.HasValue)
                        return (null, null, null, headUser.UserId, headUser.FullName);
                }

                orgUnitId = unit.ParentId;
            }

            if (step.ApproverRoleId.HasValue)
                return (step.ApproverRoleId, step.RoleCode, step.RoleName, null, null);

            throw new ValidationException(
                $"Cannot resolve OrgUnitHead ({step.ApproverOrgUnitTypeCode ?? "Any"}) for Step '{step.StepName}'. Assign a Head Employee with a user account on the organization unit or configure a fallback role.");
        }

        // Static Role or User
        return (step.ApproverRoleId, step.RoleCode, step.RoleName, step.ApproverUserId, step.UserFullName);
    }

    private static async Task<ApprovalInstance> LoadInstanceWithStepsAsync(
        IDbConnection conn, IDbTransaction? tx, Guid instanceId, CancellationToken ct)
    {
        var instance = await conn.QueryFirstOrDefaultAsync<ApprovalInstance>(new CommandDefinition(
            "SELECT * FROM ApprovalInstances WHERE Id = @Id AND IsDeleted = 0;",
            new { Id = instanceId }, tx, cancellationToken: ct))
            ?? throw new NotFoundException("Approval instance not found.");

        var steps = (await conn.QueryAsync<ApprovalInstanceStep>(new CommandDefinition(
            "SELECT * FROM ApprovalInstanceSteps WHERE ApprovalInstanceId = @Id ORDER BY StepOrder ASC;",
            new { Id = instanceId }, tx, cancellationToken: ct))).ToList();

        instance.Steps = steps;
        return instance;
    }

    private static Task InsertInstanceSqlAsync(IDbConnection conn, IDbTransaction tx, ApprovalInstance instance, CancellationToken ct) =>
        conn.ExecuteAsync(new CommandDefinition("""
            INSERT INTO ApprovalInstances
                (Id, MenuCode, MenuTitle, EntityName, EntityId, DocumentNumber, DocumentTitle, DocumentSummary, RoutePath,
                 Status, CurrentStepOrder, TotalSteps, RequestedByUserId, RequestedByName, RequestedAt,
                 CompletedAt, CompletedByName, FinalRemarks, CreatedAt, CreatedBy, IsDeleted)
            VALUES
                (@Id, @MenuCode, @MenuTitle, @EntityName, @EntityId, @DocumentNumber, @DocumentTitle, @DocumentSummary, @RoutePath,
                 @Status, @CurrentStepOrder, @TotalSteps, @RequestedByUserId, @RequestedByName, @RequestedAt,
                 @CompletedAt, @CompletedByName, @FinalRemarks, @CreatedAt, @CreatedBy, 0);
            """, instance, tx, cancellationToken: ct));

    private static Task InsertActionLogSqlAsync(IDbConnection conn, IDbTransaction tx, ApprovalActionLog log, CancellationToken ct) =>
        conn.ExecuteAsync(new CommandDefinition("""
            INSERT INTO ApprovalActionLogs
                (Id, ApprovalInstanceId, StepOrder, ActionType, FromStatus, ToStatus, ActorUserId, ActorName, Comments, CreatedAt)
            VALUES
                (@Id, @ApprovalInstanceId, @StepOrder, @ActionType, @FromStatus, @ToStatus, @ActorUserId, @ActorName, @Comments, @CreatedAt);
            """, log, tx, cancellationToken: ct));

    private sealed class ConfiguredStepRow
    {
        public int StepOrder { get; init; }
        public string StepName { get; init; } = string.Empty;
        public string? ApproverType { get; init; }
        public int? ApproverLevel { get; init; }
        public string? ApproverOrgUnitTypeCode { get; init; }
        public Guid? ApproverRoleId { get; init; }
        public string? RoleCode { get; init; }
        public string? RoleName { get; init; }
        public Guid? ApproverUserId { get; init; }
        public string? UserFullName { get; init; }
    }

    private sealed class StepWithMenuRow
    {
        public Guid Id { get; init; }
        public Guid ApprovalInstanceId { get; init; }
        public int StepOrder { get; init; }
        public string StepName { get; init; } = string.Empty;
        public Guid? ApproverRoleId { get; init; }
        public string? ApproverRoleCode { get; init; }
        public string? ApproverRoleName { get; init; }
        public Guid? ApproverUserId { get; init; }
        public string? ApproverUserName { get; init; }
        public ApprovalStatus StepStatus { get; init; }
        public string MenuCode { get; init; } = string.Empty;
    }
}
