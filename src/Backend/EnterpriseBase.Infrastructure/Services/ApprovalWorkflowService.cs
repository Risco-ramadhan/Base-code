using EnterpriseBase.Application.Common.Interfaces;
using EnterpriseBase.Domain.Entities;
using EnterpriseBase.Domain.Exceptions;
using EnterpriseBase.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EnterpriseBase.Infrastructure.Services;

public sealed record ActorContext(
    Guid UserId,
    string DisplayName,
    HashSet<Guid> RoleIds,
    bool IsSuperAdmin);

/// <summary>
/// Generic Menu-Bound Multi-Level Approval Workflow Engine.
/// Any ApprovableEntity<Guid> calls SubmitAsync / ApproveAsync / RejectAsync / VoidAsync.
/// Rules:
/// - Draft -> Submit -> Pending (if Menu.RequiresApproval & steps exist) OR Approved (auto-approve)
/// - Pending (Step N) -> Approve -> Pending (Step N+1) OR Approved (final step)
/// - Pending -> Reject -> Rejected (FINAL, requires remarks)
/// - Approved -> Void -> Void (FINAL, requires reason)
/// </summary>
public sealed class ApprovalWorkflowService(
    AppDbContext dbContext,
    ICurrentUserService currentUser)
{
    public async Task<ActorContext> GetCurrentActorAsync(CancellationToken ct = default)
    {
        if (currentUser.UserId is null)
            throw new UnauthorizedException("Authentication is required for approval workflow actions.");

        var user = await dbContext.Users
            .AsNoTracking()
            .Include(u => u.UserRoles)
                .ThenInclude(ur => ur.Role)
            .FirstOrDefaultAsync(u => u.Id == currentUser.UserId.Value, ct)
            ?? throw new UnauthorizedException("Active user account not found.");

        var roleIds = user.UserRoles.Select(ur => ur.RoleId).ToHashSet();
        var isSuperAdmin = user.UserRoles.Any(ur =>
            ur.Role is not null && ur.Role.Code.Equals("SUPER_ADMIN", StringComparison.OrdinalIgnoreCase));

        return new ActorContext(user.Id, user.FullName, roleIds, isSuperAdmin);
    }

    public bool CanActorActOnStep(ActorContext actor, ApprovalInstanceStep? step)
    {
        if (step is null || step.StepStatus != ApprovalStatus.Pending)
            return false;

        if (actor.IsSuperAdmin)
            return true;

        if (step.ApproverUserId.HasValue && step.ApproverUserId.Value == actor.UserId)
            return true;

        if (step.ApproverRoleId.HasValue && actor.RoleIds.Contains(step.ApproverRoleId.Value))
            return true;

        return false;
    }

    public async Task<ApprovalInstance> SubmitAsync<TEntity>(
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

        var actor = await GetCurrentActorAsync(ct);
        var now = DateTime.UtcNow;

        var menu = await dbContext.Menus
            .Include(m => m.ApprovalSteps)
                .ThenInclude(s => s.ApproverRole)
            .Include(m => m.ApprovalSteps)
                .ThenInclude(s => s.ApproverUser)
            .FirstOrDefaultAsync(m => m.Code == menuCode, ct)
            ?? throw new NotFoundException($"Menu configuration '{menuCode}' not found.");

        var orderedSteps = menu.ApprovalSteps.OrderBy(s => s.StepOrder).ToList();
        var requiresApproval = menu.RequiresApproval && orderedSteps.Count > 0;

        var instance = new ApprovalInstance
        {
            Id = Guid.NewGuid(),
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
            RequestedAt = now
        };

        entity.ApprovalInstanceId = instance.Id;
        entity.SubmittedAt = now;
        entity.SubmittedBy = actor.DisplayName;

        if (!requiresApproval)
        {
            // Menu has approval disabled -> auto-approve cleanly
            instance.Status = ApprovalStatus.Approved;
            instance.CurrentStepOrder = 0;
            instance.TotalSteps = 0;
            instance.CompletedAt = now;
            instance.CompletedByName = actor.DisplayName;
            instance.FinalRemarks = string.IsNullOrWhiteSpace(remarks)
                ? "Auto-approved (approval workflow disabled on this menu)."
                : remarks.Trim();

            instance.ActionLogs.Add(new ApprovalActionLog
            {
                Id = Guid.NewGuid(),
                ApprovalInstanceId = instance.Id,
                ActionType = "AUTO_APPROVE",
                FromStatus = ApprovalStatus.Draft,
                ToStatus = ApprovalStatus.Approved,
                ActorUserId = actor.UserId,
                ActorName = actor.DisplayName,
                Comments = instance.FinalRemarks,
                CreatedAt = now
            });

            entity.ApprovalStatus = ApprovalStatus.Approved;
            entity.CurrentStepOrder = 0;
            entity.TotalSteps = 0;
            entity.FinalizedAt = now;
            entity.FinalizedBy = actor.DisplayName;
            entity.StatusRemarks = instance.FinalRemarks;
        }
        else
        {
            // Snapshot multi-level approval steps
            instance.Status = ApprovalStatus.Pending;
            instance.CurrentStepOrder = 1;
            instance.TotalSteps = orderedSteps.Count;

            int normalizedStep = 1;
            foreach (var cfgStep in orderedSteps)
            {
                instance.Steps.Add(new ApprovalInstanceStep
                {
                    Id = Guid.NewGuid(),
                    ApprovalInstanceId = instance.Id,
                    StepOrder = normalizedStep++,
                    StepName = cfgStep.StepName,
                    ApproverRoleId = cfgStep.ApproverRoleId,
                    ApproverRoleCode = cfgStep.ApproverRole?.Code,
                    ApproverRoleName = cfgStep.ApproverRole?.Name,
                    ApproverUserId = cfgStep.ApproverUserId,
                    ApproverUserName = cfgStep.ApproverUser?.FullName,
                    StepStatus = ApprovalStatus.Pending
                });
            }

            instance.ActionLogs.Add(new ApprovalActionLog
            {
                Id = Guid.NewGuid(),
                ApprovalInstanceId = instance.Id,
                StepOrder = 1,
                ActionType = "SUBMIT",
                FromStatus = ApprovalStatus.Draft,
                ToStatus = ApprovalStatus.Pending,
                ActorUserId = actor.UserId,
                ActorName = actor.DisplayName,
                Comments = string.IsNullOrWhiteSpace(remarks)
                    ? $"Submitted for {orderedSteps.Count}-level approval."
                    : remarks.Trim(),
                CreatedAt = now
            });

            entity.ApprovalStatus = ApprovalStatus.Pending;
            entity.CurrentStepOrder = 1;
            entity.TotalSteps = orderedSteps.Count;
            entity.StatusRemarks = remarks?.Trim();
        }

        dbContext.ApprovalInstances.Add(instance);
        return instance;
    }

    public async Task ApproveAsync(
        ApprovalInstance instance,
        ApprovableEntity<Guid>? entity,
        string? comments,
        CancellationToken ct = default)
    {
        if (instance.Status != ApprovalStatus.Pending)
            throw new ConflictException($"Document is not pending approval. Current status: {instance.Status}.");

        var actor = await GetCurrentActorAsync(ct);
        var currentStep = instance.Steps.FirstOrDefault(s => s.StepOrder == instance.CurrentStepOrder)
            ?? throw new ConflictException("Active approval step configuration is missing.");

        if (!CanActorActOnStep(actor, currentStep))
            throw new ForbiddenException($"You are not assigned as an approver for Step {currentStep.StepOrder} ({currentStep.StepName}).");

        var now = DateTime.UtcNow;
        currentStep.StepStatus = ApprovalStatus.Approved;
        currentStep.ActionByUserId = actor.UserId;
        currentStep.ActionByName = actor.DisplayName;
        currentStep.ActionAt = now;
        currentStep.Comments = comments?.Trim();

        var nextStep = instance.Steps
            .Where(s => s.StepOrder > currentStep.StepOrder)
            .OrderBy(s => s.StepOrder)
            .FirstOrDefault();

        if (nextStep is not null)
        {
            instance.CurrentStepOrder = nextStep.StepOrder;
            dbContext.ApprovalActionLogs.Add(new ApprovalActionLog
            {
                Id = Guid.NewGuid(),
                ApprovalInstanceId = instance.Id,
                StepOrder = currentStep.StepOrder,
                ActionType = "APPROVE_STEP",
                FromStatus = ApprovalStatus.Pending,
                ToStatus = ApprovalStatus.Pending,
                ActorUserId = actor.UserId,
                ActorName = actor.DisplayName,
                Comments = string.IsNullOrWhiteSpace(comments)
                    ? $"Approved Step {currentStep.StepOrder} ({currentStep.StepName}). Advanced to Step {nextStep.StepOrder}."
                    : comments.Trim(),
                CreatedAt = now
            });

            if (entity is not null)
            {
                entity.CurrentStepOrder = nextStep.StepOrder;
                entity.StatusRemarks = comments?.Trim();
            }
        }
        else
        {
            instance.Status = ApprovalStatus.Approved;
            instance.CompletedAt = now;
            instance.CompletedByName = actor.DisplayName;
            instance.FinalRemarks = string.IsNullOrWhiteSpace(comments)
                ? $"Final step ({currentStep.StepName}) approved."
                : comments.Trim();

            dbContext.ApprovalActionLogs.Add(new ApprovalActionLog
            {
                Id = Guid.NewGuid(),
                ApprovalInstanceId = instance.Id,
                StepOrder = currentStep.StepOrder,
                ActionType = "APPROVE_FINAL",
                FromStatus = ApprovalStatus.Pending,
                ToStatus = ApprovalStatus.Approved,
                ActorUserId = actor.UserId,
                ActorName = actor.DisplayName,
                Comments = instance.FinalRemarks,
                CreatedAt = now
            });

            if (entity is not null)
            {
                entity.ApprovalStatus = ApprovalStatus.Approved;
                entity.FinalizedAt = now;
                entity.FinalizedBy = actor.DisplayName;
                entity.StatusRemarks = instance.FinalRemarks;
            }
        }
    }

    public async Task RejectAsync(
        ApprovalInstance instance,
        ApprovableEntity<Guid>? entity,
        string comments,
        CancellationToken ct = default)
    {
        if (instance.Status != ApprovalStatus.Pending)
            throw new ConflictException($"Only 'Pending' documents can be rejected. Current status: {instance.Status}.");

        if (string.IsNullOrWhiteSpace(comments))
            throw new ValidationException("Rejection reason / remarks is mandatory.");

        var actor = await GetCurrentActorAsync(ct);
        var currentStep = instance.Steps.FirstOrDefault(s => s.StepOrder == instance.CurrentStepOrder)
            ?? throw new ConflictException("Active approval step configuration is missing.");

        if (!CanActorActOnStep(actor, currentStep))
            throw new ForbiddenException($"You are not assigned as an approver for Step {currentStep.StepOrder} ({currentStep.StepName}).");

        var now = DateTime.UtcNow;
        var trimmedComments = comments.Trim();

        currentStep.StepStatus = ApprovalStatus.Rejected;
        currentStep.ActionByUserId = actor.UserId;
        currentStep.ActionByName = actor.DisplayName;
        currentStep.ActionAt = now;
        currentStep.Comments = trimmedComments;

        // Rejected is FINAL (Terminal)
        instance.Status = ApprovalStatus.Rejected;
        instance.CompletedAt = now;
        instance.CompletedByName = actor.DisplayName;
        instance.FinalRemarks = trimmedComments;

        dbContext.ApprovalActionLogs.Add(new ApprovalActionLog
        {
            Id = Guid.NewGuid(),
            ApprovalInstanceId = instance.Id,
            StepOrder = currentStep.StepOrder,
            ActionType = "REJECT",
            FromStatus = ApprovalStatus.Pending,
            ToStatus = ApprovalStatus.Rejected,
            ActorUserId = actor.UserId,
            ActorName = actor.DisplayName,
            Comments = trimmedComments,
            CreatedAt = now
        });

        if (entity is not null)
        {
            entity.ApprovalStatus = ApprovalStatus.Rejected;
            entity.FinalizedAt = now;
            entity.FinalizedBy = actor.DisplayName;
            entity.StatusRemarks = trimmedComments;
        }
    }

    public async Task VoidAsync<TEntity>(
        TEntity entity,
        string reason,
        CancellationToken ct = default)
        where TEntity : ApprovableEntity<Guid>
    {
        if (entity.ApprovalStatus != ApprovalStatus.Approved)
            throw new ConflictException($"Only 'Approved' documents can be voided. Current status: {entity.ApprovalStatus}.");

        if (string.IsNullOrWhiteSpace(reason))
            throw new ValidationException("Void reason is mandatory.");

        var actor = await GetCurrentActorAsync(ct);
        var now = DateTime.UtcNow;
        var trimmedReason = reason.Trim();

        // Void is FINAL (Terminal)
        entity.ApprovalStatus = ApprovalStatus.Void;
        entity.FinalizedAt = now;
        entity.FinalizedBy = actor.DisplayName;
        entity.StatusRemarks = trimmedReason;

        if (entity.ApprovalInstanceId.HasValue)
        {
            var instance = await dbContext.ApprovalInstances
                .FirstOrDefaultAsync(i => i.Id == entity.ApprovalInstanceId.Value, ct);

            if (instance is not null)
            {
                instance.Status = ApprovalStatus.Void;
                instance.CompletedAt = now;
                instance.CompletedByName = actor.DisplayName;
                instance.FinalRemarks = trimmedReason;
                dbContext.ApprovalActionLogs.Add(new ApprovalActionLog
                {
                    Id = Guid.NewGuid(),
                    ApprovalInstanceId = instance.Id,
                    ActionType = "VOID",
                    FromStatus = ApprovalStatus.Approved,
                    ToStatus = ApprovalStatus.Void,
                    ActorUserId = actor.UserId,
                    ActorName = actor.DisplayName,
                    Comments = trimmedReason,
                    CreatedAt = now
                });
            }
        }
    }
}
