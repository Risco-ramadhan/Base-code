using System.Data;
using Dapper;
using EnterpriseBase.Application.Common.CQRS;
using EnterpriseBase.Application.Common.Models;
using EnterpriseBase.Application.Features.Approvals;
using EnterpriseBase.Domain.Constants;
using EnterpriseBase.Domain.Entities;
using EnterpriseBase.Domain.Exceptions;
using EnterpriseBase.Infrastructure.Persistence.Dapper;
using EnterpriseBase.Infrastructure.Services;

namespace EnterpriseBase.Infrastructure.Handlers;

public sealed class ApprovalHandlers(
    ISqlConnectionFactory connectionFactory,
    IDapperUnitOfWork unitOfWork,
    IDapperAuditService auditService,
    ApprovalWorkflowService workflowService) :
    IQueryHandler<GetMenuApprovalRuleQuery, MenuApprovalRuleDto>,
    ICommandHandler<SaveMenuApprovalRuleCommand, MenuApprovalRuleDto>,
    IQueryHandler<GetApprovalInboxQuery, PagedResponse<ApprovalInboxItemDto>>,
    IQueryHandler<GetApprovalInstanceDetailQuery, ApprovalInstanceDetailDto>,
    ICommandHandler<ActOnApprovalInstanceCommand, ApprovalInstanceDetailDto>,
    IQueryHandler<GetPurchaseRequestsQuery, PurchaseRequestListResultDto>,
    ICommandHandler<CreatePurchaseRequestCommand, PurchaseRequestItemDto>,
    ICommandHandler<UpdatePurchaseRequestCommand, PurchaseRequestItemDto>,
    ICommandHandler<DeletePurchaseRequestCommand, bool>,
    ICommandHandler<SubmitPurchaseRequestCommand, PurchaseRequestItemDto>,
    ICommandHandler<ApprovePurchaseRequestCommand, PurchaseRequestItemDto>,
    ICommandHandler<RejectPurchaseRequestCommand, PurchaseRequestItemDto>,
    ICommandHandler<VoidPurchaseRequestCommand, PurchaseRequestItemDto>
{
    public const string PurchaseRequestMenuCode = "PURCHASE_REQUESTS";

    // =========================================================================
    // 1. Menu-Bound Approval Rule Config
    // =========================================================================
    public async Task<MenuApprovalRuleDto> HandleAsync(GetMenuApprovalRuleQuery query, CancellationToken ct = default)
    {
        await using var lease = await connectionFactory.OpenConnectionAsync(ct);
        return await LoadMenuRuleAsync(lease.Connection, null, query.MenuId, ct);
    }

    public async Task<MenuApprovalRuleDto> HandleAsync(SaveMenuApprovalRuleCommand command, CancellationToken ct = default)
    {
        if (command.RequiresApproval && command.Steps.Count == 0)
            throw new ValidationException("At least one approval step is required when RequiresApproval is enabled.");

        foreach (var step in command.Steps)
        {
            if (string.IsNullOrWhiteSpace(step.StepName))
                throw new ValidationException("Each approval step must have a Step Name.");

            var type = NormalizeApproverType(step.ApproverType, step.ApproverRoleId, step.ApproverUserId);
            if (type == ApprovalApproverTypes.Role && !step.ApproverRoleId.HasValue)
                throw new ValidationException($"Step '{step.StepName}' must select an Approver Role.");
            if (type == ApprovalApproverTypes.User && !step.ApproverUserId.HasValue)
                throw new ValidationException($"Step '{step.StepName}' must select a Specific User.");
            if (type == ApprovalApproverTypes.ManagerLevel && (step.ApproverLevel is null or < 1 or > 6))
                throw new ValidationException($"Step '{step.StepName}' ManagerLevel must be between 1 and 6.");
        }

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);

        var menu = await scope.Connection.QueryFirstOrDefaultAsync<AppMenu>(new CommandDefinition(
            "SELECT * FROM AppMenus WHERE Id = @Id AND IsDeleted = 0;",
            new { Id = command.MenuId }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Menu not found.");

        await scope.Connection.ExecuteAsync(new CommandDefinition(
            "UPDATE AppMenus SET RequiresApproval = @RequiresApproval, UpdatedAt = @Now, UpdatedBy = @Actor WHERE Id = @Id;",
            new { command.RequiresApproval, Now = DateTime.UtcNow, Actor = auditService.CurrentActor, menu.Id },
            scope.Transaction, cancellationToken: ct));

        await scope.Connection.ExecuteAsync(new CommandDefinition(
            "DELETE FROM MenuApprovalSteps WHERE MenuId = @MenuId;",
            new { MenuId = menu.Id }, scope.Transaction, cancellationToken: ct));

        int order = 1;
        foreach (var input in command.Steps.OrderBy(s => s.StepOrder))
        {
            var type = NormalizeApproverType(input.ApproverType, input.ApproverRoleId, input.ApproverUserId);
            await scope.Connection.ExecuteAsync(new CommandDefinition("""
                INSERT INTO MenuApprovalSteps
                    (Id, MenuId, StepOrder, StepName, ApproverType, ApproverLevel, ApproverOrgUnitTypeCode,
                     ApproverRoleId, ApproverUserId, IsMandatory)
                VALUES
                    (@Id, @MenuId, @StepOrder, @StepName, @ApproverType, @ApproverLevel, @ApproverOrgUnitTypeCode,
                     @ApproverRoleId, @ApproverUserId, @IsMandatory);
                """,
                new
                {
                    Id = Guid.NewGuid(),
                    MenuId = menu.Id,
                    StepOrder = order++,
                    StepName = input.StepName.Trim(),
                    ApproverType = type,
                    ApproverLevel = type == ApprovalApproverTypes.ManagerLevel ? (input.ApproverLevel ?? 2) : (int?)null,
                    ApproverOrgUnitTypeCode = type == ApprovalApproverTypes.OrgUnitHead ? input.ApproverOrgUnitTypeCode?.Trim().ToUpperInvariant() : null,
                    input.ApproverRoleId,
                    input.ApproverUserId,
                    input.IsMandatory
                }, scope.Transaction, cancellationToken: ct));
        }

        await auditService.WriteUpdateAsync(scope.Connection, scope.Transaction, nameof(AppMenu), menu.Id,
            new { menu.RequiresApproval },
            new { command.RequiresApproval },
            ct);

        var ruleDto = await LoadMenuRuleAsync(scope.Connection, scope.Transaction, menu.Id, ct);
        await scope.CommitAsync(ct);
        return ruleDto;
    }

    // =========================================================================
    // 2. Centralized Approval Inbox & Timeline
    // =========================================================================
    public async Task<PagedResponse<ApprovalInboxItemDto>> HandleAsync(GetApprovalInboxQuery query, CancellationToken ct = default)
    {
        await using var lease = await connectionFactory.OpenConnectionAsync(ct);
        var actor = await workflowService.GetCurrentActorAsync(lease.Connection, null, ct);

        var page = query.Page < 1 ? 1 : query.Page;
        var pageSize = Math.Clamp(query.PageSize, 1, 100);
        var mode = (query.Mode ?? "MyPending").Trim();

        var where = "i.IsDeleted = 0";
        var param = new DynamicParameters();

        if (!string.IsNullOrWhiteSpace(query.MenuCode))
        {
            where += " AND i.MenuCode = @MenuCode";
            param.Add("MenuCode", query.MenuCode.Trim());
        }

        if (query.Status.HasValue)
        {
            where += " AND i.Status = @Status";
            param.Add("Status", (int)query.Status.Value);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            where += " AND (LOWER(i.DocumentNumber) LIKE @Term OR LOWER(i.DocumentTitle) LIKE @Term OR LOWER(i.MenuTitle) LIKE @Term OR LOWER(i.RequestedByName) LIKE @Term)";
            param.Add("Term", $"%{query.Search.Trim().ToLowerInvariant()}%");
        }

        if (mode.Equals("MySubmitted", StringComparison.OrdinalIgnoreCase))
        {
            where += " AND i.RequestedByUserId = @UserId";
            param.Add("UserId", actor.UserId);
        }
        else if (mode.Equals("MyPending", StringComparison.OrdinalIgnoreCase))
        {
            where += " AND i.Status = @PendingStatus";
            param.Add("PendingStatus", (int)ApprovalStatus.Pending);
        }

        var instances = (await lease.Connection.QueryAsync<ApprovalInstance>(new CommandDefinition(
            $"SELECT i.* FROM ApprovalInstances i WHERE {where} ORDER BY i.RequestedAt DESC;",
            param, cancellationToken: ct))).ToList();

        var instanceIds = instances.Select(i => i.Id).ToArray();
        var stepsByInstance = instanceIds.Length > 0
            ? (await lease.Connection.QueryAsync<ApprovalInstanceStep>(new CommandDefinition(
                "SELECT * FROM ApprovalInstanceSteps WHERE ApprovalInstanceId IN @Ids;",
                new { Ids = instanceIds }, cancellationToken: ct)))
                .GroupBy(s => s.ApprovalInstanceId)
                .ToDictionary(g => g.Key, g => g.ToList())
            : new Dictionary<Guid, List<ApprovalInstanceStep>>();

        IEnumerable<ApprovalInstance> filtered = instances;
        if (mode.Equals("MyPending", StringComparison.OrdinalIgnoreCase))
        {
            filtered = instances.Where(i =>
            {
                var step = stepsByInstance.GetValueOrDefault(i.Id)?.FirstOrDefault(s => s.StepOrder == i.CurrentStepOrder);
                return workflowService.CanActorActOnStep(actor, step, i.MenuCode);
            });
        }

        var materialized = filtered.ToList();
        var pagedItems = materialized
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(i =>
            {
                var currentStep = stepsByInstance.GetValueOrDefault(i.Id)?.FirstOrDefault(s => s.StepOrder == i.CurrentStepOrder);
                var approverLabel = currentStep is null
                    ? null
                    : !string.IsNullOrWhiteSpace(currentStep.ApproverUserName)
                        ? $"User: {currentStep.ApproverUserName}"
                        : $"Role: {currentStep.ApproverRoleName}";

                return new ApprovalInboxItemDto(
                    i.Id, i.MenuCode, i.MenuTitle, i.EntityName, i.EntityId,
                    i.DocumentNumber, i.DocumentTitle, i.DocumentSummary, i.RoutePath,
                    i.Status, i.CurrentStepOrder, i.TotalSteps, currentStep?.StepName, approverLabel,
                    i.RequestedByName, i.RequestedAt, i.CompletedAt, i.FinalRemarks,
                    i.Status == ApprovalStatus.Pending && workflowService.CanActorActOnStep(actor, currentStep, i.MenuCode));
            })
            .ToList();

        return new PagedResponse<ApprovalInboxItemDto>
        {
            Items = pagedItems,
            Page = page,
            PageSize = pageSize,
            TotalCount = materialized.Count
        };
    }

    public async Task<ApprovalInstanceDetailDto> HandleAsync(GetApprovalInstanceDetailQuery query, CancellationToken ct = default)
    {
        await using var lease = await connectionFactory.OpenConnectionAsync(ct);
        var actor = await workflowService.GetCurrentActorAsync(lease.Connection, null, ct);
        return await LoadInstanceDetailAsync(lease.Connection, null, query.InstanceId, actor, ct);
    }

    public async Task<ApprovalInstanceDetailDto> HandleAsync(ActOnApprovalInstanceCommand command, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);

        var inst = await scope.Connection.QueryFirstOrDefaultAsync<ApprovalInstance>(new CommandDefinition(
            "SELECT * FROM ApprovalInstances WHERE Id = @Id AND IsDeleted = 0;",
            new { Id = command.InstanceId }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Approval instance not found.");

        PurchaseRequest? prEntity = inst.EntityName == nameof(PurchaseRequest)
            ? await scope.Connection.QueryFirstOrDefaultAsync<PurchaseRequest>(new CommandDefinition(
                "SELECT * FROM PurchaseRequests WHERE Id = @Id AND IsDeleted = 0;",
                new { Id = inst.EntityId }, scope.Transaction, cancellationToken: ct))
            : null;

        var oldStatus = prEntity?.ApprovalStatus;
        var decision = command.Decision.Trim().ToUpperInvariant();

        if (decision == "APPROVE")
        {
            await workflowService.ApproveAsync(scope.Connection, scope.Transaction, inst.Id, prEntity, command.Comments, ct);
        }
        else if (decision == "REJECT")
        {
            await workflowService.RejectAsync(scope.Connection, scope.Transaction, inst.Id, prEntity, command.Comments ?? string.Empty, ct);
        }
        else
        {
            throw new ValidationException("Decision must be 'APPROVE' or 'REJECT'.");
        }

        if (prEntity is not null)
        {
            await SyncPurchaseRequestWorkflowColumnsAsync(scope.Connection, scope.Transaction, prEntity, ct);
            if (oldStatus.HasValue)
            {
                await auditService.WriteUpdateAsync(scope.Connection, scope.Transaction, nameof(PurchaseRequest), prEntity.Id,
                    new { ApprovalStatus = oldStatus.Value },
                    new { prEntity.ApprovalStatus, prEntity.CurrentStepOrder, prEntity.StatusRemarks }, ct);
            }
        }

        var actor = await workflowService.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var detail = await LoadInstanceDetailAsync(scope.Connection, scope.Transaction, inst.Id, actor, ct);
        await scope.CommitAsync(ct);
        return detail;
    }

    // =========================================================================
    // 3. Purchase Requests (Draft / Pending / Approved / Rejected / Void)
    // =========================================================================
    public async Task<PurchaseRequestListResultDto> HandleAsync(GetPurchaseRequestsQuery query, CancellationToken ct = default)
    {
        await using var lease = await connectionFactory.OpenConnectionAsync(ct);
        var conn = lease.Connection;

        var actor = await workflowService.GetCurrentActorAsync(conn, null, ct);
        var page = query.Page < 1 ? 1 : query.Page;
        var pageSize = Math.Clamp(query.PageSize, 1, 100);
        var offset = (page - 1) * pageSize;

        var menuMeta = await conn.QueryFirstOrDefaultAsync<(bool RequiresApproval, int StepCount)>(new CommandDefinition("""
            SELECT m.RequiresApproval,
                   (SELECT COUNT(1) FROM MenuApprovalSteps ms WHERE ms.MenuId = m.Id) AS StepCount
            FROM AppMenus m
            WHERE m.Code = @Code AND m.IsDeleted = 0;
            """,
            new { Code = PurchaseRequestMenuCode }, cancellationToken: ct));

        var countsRows = (await conn.QueryAsync<(int Status, int Cnt)>(new CommandDefinition("""
            SELECT ApprovalStatus AS Status, COUNT(1) AS Cnt
            FROM PurchaseRequests
            WHERE IsDeleted = 0
            GROUP BY ApprovalStatus;
            """, cancellationToken: ct))).ToDictionary(x => (ApprovalStatus)x.Status, x => x.Cnt);

        var counts = new PurchaseRequestSummaryCountsDto(
            countsRows.GetValueOrDefault(ApprovalStatus.Draft),
            countsRows.GetValueOrDefault(ApprovalStatus.Pending),
            countsRows.GetValueOrDefault(ApprovalStatus.Approved),
            countsRows.GetValueOrDefault(ApprovalStatus.Rejected),
            countsRows.GetValueOrDefault(ApprovalStatus.Void));

        var where = "IsDeleted = 0";
        var param = new DynamicParameters();

        if (query.Status.HasValue)
        {
            where += " AND ApprovalStatus = @Status";
            param.Add("Status", (int)query.Status.Value);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            where += " AND (LOWER(DocumentNumber) LIKE @Term OR LOWER(Title) LIKE @Term OR LOWER(Department) LIKE @Term OR LOWER(VendorName) LIKE @Term)";
            param.Add("Term", $"%{query.Search.Trim().ToLowerInvariant()}%");
        }

        param.Add("Offset", offset);
        param.Add("PageSize", pageSize);

        var totalCount = await conn.ExecuteScalarAsync<int>(new CommandDefinition(
            $"SELECT COUNT(1) FROM PurchaseRequests WHERE {where};", param, cancellationToken: ct));

        var items = (await conn.QueryAsync<PurchaseRequest>(new CommandDefinition(
            $"SELECT * FROM PurchaseRequests WHERE {where} {lease.Dialect.Paginate("ORDER BY CreatedAt DESC")};",
            param, cancellationToken: ct))).ToList();

        var pendingIds = items
            .Where(p => p.ApprovalStatus == ApprovalStatus.Pending && p.ApprovalInstanceId.HasValue)
            .Select(p => p.ApprovalInstanceId!.Value);
        var canApproveMap = await workflowService.ComputeCanApproveMapAsync(conn, null, actor, pendingIds, ct);

        var dtos = items.Select(p => MapPurchaseRequest(
            p,
            p.ApprovalStatus == ApprovalStatus.Pending &&
            p.ApprovalInstanceId.HasValue &&
            canApproveMap.GetValueOrDefault(p.ApprovalInstanceId.Value))).ToList();

        return new PurchaseRequestListResultDto(
            new PagedResponse<PurchaseRequestItemDto>
            {
                Items = dtos,
                Page = page,
                PageSize = pageSize,
                TotalCount = totalCount
            },
            counts,
            menuMeta.RequiresApproval,
            menuMeta.StepCount);
    }

    public async Task<PurchaseRequestItemDto> HandleAsync(CreatePurchaseRequestCommand command, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(command.Title) || string.IsNullOrWhiteSpace(command.Department) || string.IsNullOrWhiteSpace(command.VendorName))
            throw new ValidationException("Title, Department, and Vendor Name are required.");

        if (command.TotalAmount <= 0)
            throw new ValidationException("Total Amount must be greater than zero.");

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);

        var count = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM PurchaseRequests;", transaction: scope.Transaction, cancellationToken: ct));
        var docNo = $"PR-{DateTime.UtcNow:yyyyMM}-{(count + 1):D4}";
        var now = DateTime.UtcNow;

        var pr = new PurchaseRequest
        {
            Id = Guid.NewGuid(),
            DocumentNumber = docNo,
            Title = command.Title.Trim(),
            Department = command.Department.Trim(),
            VendorName = command.VendorName.Trim(),
            TotalAmount = command.TotalAmount,
            Currency = string.IsNullOrWhiteSpace(command.Currency) ? "IDR" : command.Currency.Trim().ToUpperInvariant(),
            Notes = command.Notes?.Trim(),
            ApprovalStatus = ApprovalStatus.Draft,
            CreatedAt = now,
            CreatedBy = auditService.CurrentActor
        };

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO PurchaseRequests
                (Id, DocumentNumber, Title, Department, VendorName, TotalAmount, Currency, Notes,
                 ApprovalStatus, CurrentStepOrder, TotalSteps, CreatedAt, CreatedBy, IsDeleted)
            VALUES
                (@Id, @DocumentNumber, @Title, @Department, @VendorName, @TotalAmount, @Currency, @Notes,
                 @ApprovalStatus, 0, 0, @CreatedAt, @CreatedBy, 0);
            """, pr, scope.Transaction, cancellationToken: ct));

        if (command.SubmitImmediately)
        {
            var summary = $"{pr.Department} • Vendor: {pr.VendorName} • {pr.Currency} {pr.TotalAmount:N0}";
            await workflowService.SubmitAsync(scope.Connection, scope.Transaction, pr, PurchaseRequestMenuCode, pr.Title, summary, pr.Notes, ct);
            await SyncPurchaseRequestWorkflowColumnsAsync(scope.Connection, scope.Transaction, pr, ct);
        }

        await auditService.WriteCreateAsync(scope.Connection, scope.Transaction, nameof(PurchaseRequest), pr.Id, pr, ct);
        var dto = await MapSingleWithActorAsync(scope.Connection, scope.Transaction, pr, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<PurchaseRequestItemDto> HandleAsync(UpdatePurchaseRequestCommand command, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);

        var oldPr = await scope.Connection.QueryFirstOrDefaultAsync<PurchaseRequest>(new CommandDefinition(
            "SELECT * FROM PurchaseRequests WHERE Id = @Id AND IsDeleted = 0;",
            new { command.Id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Purchase request not found.");

        if (!oldPr.IsEditable)
            throw new ConflictException($"Cannot edit document while in '{oldPr.ApprovalStatus}' status. Only 'Draft' documents can be edited.");

        if (command.TotalAmount <= 0)
            throw new ValidationException("Total Amount must be greater than zero.");

        var updatedPr = new PurchaseRequest
        {
            Id = oldPr.Id,
            DocumentNumber = oldPr.DocumentNumber,
            Title = command.Title.Trim(),
            Department = command.Department.Trim(),
            VendorName = command.VendorName.Trim(),
            TotalAmount = command.TotalAmount,
            Currency = string.IsNullOrWhiteSpace(command.Currency) ? oldPr.Currency : command.Currency.Trim().ToUpperInvariant(),
            Notes = command.Notes?.Trim(),
            ApprovalStatus = oldPr.ApprovalStatus,
            CurrentStepOrder = oldPr.CurrentStepOrder,
            TotalSteps = oldPr.TotalSteps,
            ApprovalInstanceId = oldPr.ApprovalInstanceId,
            SubmittedAt = oldPr.SubmittedAt,
            SubmittedBy = oldPr.SubmittedBy,
            FinalizedAt = oldPr.FinalizedAt,
            FinalizedBy = oldPr.FinalizedBy,
            StatusRemarks = oldPr.StatusRemarks,
            CreatedAt = oldPr.CreatedAt,
            CreatedBy = oldPr.CreatedBy,
            UpdatedAt = DateTime.UtcNow,
            UpdatedBy = auditService.CurrentActor
        };

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            UPDATE PurchaseRequests
            SET Title = @Title, Department = @Department, VendorName = @VendorName,
                TotalAmount = @TotalAmount, Currency = @Currency, Notes = @Notes,
                UpdatedAt = @UpdatedAt, UpdatedBy = @UpdatedBy
            WHERE Id = @Id;
            """, updatedPr, scope.Transaction, cancellationToken: ct));

        await auditService.WriteUpdateAsync(scope.Connection, scope.Transaction, nameof(PurchaseRequest), oldPr.Id, oldPr, updatedPr, ct);
        var dto = await MapSingleWithActorAsync(scope.Connection, scope.Transaction, updatedPr, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<bool> HandleAsync(DeletePurchaseRequestCommand command, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);

        var pr = await scope.Connection.QueryFirstOrDefaultAsync<PurchaseRequest>(new CommandDefinition(
            "SELECT * FROM PurchaseRequests WHERE Id = @Id AND IsDeleted = 0;",
            new { command.Id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Purchase request not found.");

        if (!pr.IsEditable)
            throw new ConflictException($"Only 'Draft' documents can be deleted. Current status: {pr.ApprovalStatus}. Use Void for Approved documents.");

        await scope.Connection.ExecuteAsync(new CommandDefinition(
            "UPDATE PurchaseRequests SET IsDeleted = 1, DeletedAt = @Now, DeletedBy = @Actor WHERE Id = @Id;",
            new { Now = DateTime.UtcNow, Actor = auditService.CurrentActor, pr.Id },
            scope.Transaction, cancellationToken: ct));

        await auditService.WriteSoftDeleteAsync(scope.Connection, scope.Transaction, nameof(PurchaseRequest), pr.Id, pr, ct);
        await scope.CommitAsync(ct);
        return true;
    }

    public async Task<PurchaseRequestItemDto> HandleAsync(SubmitPurchaseRequestCommand command, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);

        var pr = await scope.Connection.QueryFirstOrDefaultAsync<PurchaseRequest>(new CommandDefinition(
            "SELECT * FROM PurchaseRequests WHERE Id = @Id AND IsDeleted = 0;",
            new { command.Id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Purchase request not found.");

        var oldStatus = pr.ApprovalStatus;
        var summary = $"{pr.Department} • Vendor: {pr.VendorName} • {pr.Currency} {pr.TotalAmount:N0}";
        await workflowService.SubmitAsync(scope.Connection, scope.Transaction, pr, PurchaseRequestMenuCode, pr.Title, summary, command.Notes, ct);
        await SyncPurchaseRequestWorkflowColumnsAsync(scope.Connection, scope.Transaction, pr, ct);

        await auditService.WriteUpdateAsync(scope.Connection, scope.Transaction, nameof(PurchaseRequest), pr.Id,
            new { ApprovalStatus = oldStatus },
            new { pr.ApprovalStatus, pr.CurrentStepOrder, pr.ApprovalInstanceId }, ct);

        var dto = await MapSingleWithActorAsync(scope.Connection, scope.Transaction, pr, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<PurchaseRequestItemDto> HandleAsync(ApprovePurchaseRequestCommand command, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);

        var pr = await scope.Connection.QueryFirstOrDefaultAsync<PurchaseRequest>(new CommandDefinition(
            "SELECT * FROM PurchaseRequests WHERE Id = @Id AND IsDeleted = 0;",
            new { command.Id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Purchase request not found.");

        if (!pr.ApprovalInstanceId.HasValue)
            throw new ConflictException("Document does not have an active approval workflow instance.");

        var oldStatus = pr.ApprovalStatus;
        await workflowService.ApproveAsync(scope.Connection, scope.Transaction, pr.ApprovalInstanceId.Value, pr, command.Comments, ct);
        await SyncPurchaseRequestWorkflowColumnsAsync(scope.Connection, scope.Transaction, pr, ct);

        await auditService.WriteUpdateAsync(scope.Connection, scope.Transaction, nameof(PurchaseRequest), pr.Id,
            new { ApprovalStatus = oldStatus },
            new { pr.ApprovalStatus, pr.CurrentStepOrder, pr.StatusRemarks }, ct);

        var dto = await MapSingleWithActorAsync(scope.Connection, scope.Transaction, pr, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<PurchaseRequestItemDto> HandleAsync(RejectPurchaseRequestCommand command, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);

        var pr = await scope.Connection.QueryFirstOrDefaultAsync<PurchaseRequest>(new CommandDefinition(
            "SELECT * FROM PurchaseRequests WHERE Id = @Id AND IsDeleted = 0;",
            new { command.Id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Purchase request not found.");

        if (!pr.ApprovalInstanceId.HasValue)
            throw new ConflictException("Document does not have an active approval workflow instance.");

        var oldStatus = pr.ApprovalStatus;
        await workflowService.RejectAsync(scope.Connection, scope.Transaction, pr.ApprovalInstanceId.Value, pr, command.Comments, ct);
        await SyncPurchaseRequestWorkflowColumnsAsync(scope.Connection, scope.Transaction, pr, ct);

        await auditService.WriteUpdateAsync(scope.Connection, scope.Transaction, nameof(PurchaseRequest), pr.Id,
            new { ApprovalStatus = oldStatus },
            new { pr.ApprovalStatus, pr.StatusRemarks }, ct);

        var dto = await MapSingleWithActorAsync(scope.Connection, scope.Transaction, pr, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<PurchaseRequestItemDto> HandleAsync(VoidPurchaseRequestCommand command, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);

        var pr = await scope.Connection.QueryFirstOrDefaultAsync<PurchaseRequest>(new CommandDefinition(
            "SELECT * FROM PurchaseRequests WHERE Id = @Id AND IsDeleted = 0;",
            new { command.Id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Purchase request not found.");

        var oldStatus = pr.ApprovalStatus;
        await workflowService.VoidAsync(scope.Connection, scope.Transaction, pr, command.Reason, ct);
        await SyncPurchaseRequestWorkflowColumnsAsync(scope.Connection, scope.Transaction, pr, ct);

        await auditService.WriteUpdateAsync(scope.Connection, scope.Transaction, nameof(PurchaseRequest), pr.Id,
            new { ApprovalStatus = oldStatus },
            new { pr.ApprovalStatus, pr.StatusRemarks }, ct);

        var dto = await MapSingleWithActorAsync(scope.Connection, scope.Transaction, pr, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    // =========================================================================
    // Helpers
    // =========================================================================
    private Task SyncPurchaseRequestWorkflowColumnsAsync(IDbConnection conn, IDbTransaction tx, PurchaseRequest pr, CancellationToken ct) =>
        conn.ExecuteAsync(new CommandDefinition("""
            UPDATE PurchaseRequests
            SET ApprovalStatus = @ApprovalStatus,
                CurrentStepOrder = @CurrentStepOrder,
                TotalSteps = @TotalSteps,
                ApprovalInstanceId = @ApprovalInstanceId,
                SubmittedAt = @SubmittedAt,
                SubmittedBy = @SubmittedBy,
                FinalizedAt = @FinalizedAt,
                FinalizedBy = @FinalizedBy,
                StatusRemarks = @StatusRemarks,
                UpdatedAt = @Now,
                UpdatedBy = @Actor
            WHERE Id = @Id;
            """,
            new
            {
                ApprovalStatus = (int)pr.ApprovalStatus,
                pr.CurrentStepOrder,
                pr.TotalSteps,
                pr.ApprovalInstanceId,
                pr.SubmittedAt,
                pr.SubmittedBy,
                pr.FinalizedAt,
                pr.FinalizedBy,
                pr.StatusRemarks,
                Now = DateTime.UtcNow,
                Actor = auditService.CurrentActor,
                pr.Id
            }, tx, cancellationToken: ct));

    private async Task<PurchaseRequestItemDto> MapSingleWithActorAsync(IDbConnection conn, IDbTransaction? tx, PurchaseRequest pr, CancellationToken ct)
    {
        var canApprove = false;
        if (pr.ApprovalStatus == ApprovalStatus.Pending && pr.ApprovalInstanceId.HasValue)
        {
            var actor = await workflowService.GetCurrentActorAsync(conn, tx, ct);
            var map = await workflowService.ComputeCanApproveMapAsync(conn, tx, actor, [pr.ApprovalInstanceId.Value], ct);
            canApprove = map.GetValueOrDefault(pr.ApprovalInstanceId.Value);
        }

        return MapPurchaseRequest(pr, canApprove);
    }

    private static PurchaseRequestItemDto MapPurchaseRequest(PurchaseRequest p, bool canApprove) => new(
        p.Id, p.DocumentNumber, p.Title, p.Department, p.VendorName, p.TotalAmount, p.Currency, p.Notes,
        p.ApprovalStatus, p.CurrentStepOrder, p.TotalSteps, p.ApprovalInstanceId,
        p.SubmittedAt, p.SubmittedBy, p.FinalizedAt, p.FinalizedBy, p.StatusRemarks,
        p.CreatedAt, p.CreatedBy, canApprove);

    private static async Task<MenuApprovalRuleDto> LoadMenuRuleAsync(IDbConnection conn, IDbTransaction? tx, Guid menuId, CancellationToken ct)
    {
        var menu = await conn.QueryFirstOrDefaultAsync<AppMenu>(new CommandDefinition(
            "SELECT * FROM AppMenus WHERE Id = @Id AND IsDeleted = 0;",
            new { Id = menuId }, tx, cancellationToken: ct))
            ?? throw new NotFoundException("Menu not found.");

        var steps = (await conn.QueryAsync<MenuApprovalStepRow>(new CommandDefinition("""
            SELECT ms.Id, ms.StepOrder, ms.StepName, ms.ApproverType, ms.ApproverLevel, ms.ApproverOrgUnitTypeCode,
                   ms.ApproverRoleId, r.Code AS ApproverRoleCode, r.Name AS ApproverRoleName,
                   ms.ApproverUserId, u.FullName AS ApproverUserName, ms.IsMandatory
            FROM MenuApprovalSteps ms
            LEFT JOIN AppRoles r ON r.Id = ms.ApproverRoleId
            LEFT JOIN AppUsers u ON u.Id = ms.ApproverUserId
            WHERE ms.MenuId = @MenuId
            ORDER BY ms.StepOrder ASC;
            """,
            new { MenuId = menu.Id }, tx, cancellationToken: ct)))
            .Select(s => new MenuApprovalStepDto(
                s.Id, s.StepOrder, s.StepName, s.ApproverRoleId,
                s.ApproverRoleCode, s.ApproverRoleName, s.ApproverUserId, s.ApproverUserName, s.IsMandatory,
                string.IsNullOrWhiteSpace(s.ApproverType)
                    ? (s.ApproverUserId.HasValue && !s.ApproverRoleId.HasValue ? ApprovalApproverTypes.User : ApprovalApproverTypes.Role)
                    : s.ApproverType,
                s.ApproverLevel,
                s.ApproverOrgUnitTypeCode))
            .ToList();

        return new MenuApprovalRuleDto(menu.Id, menu.Code, menu.Title, menu.RequiresApproval, steps);
    }

    private static string NormalizeApproverType(string? rawType, Guid? roleId, Guid? userId)
    {
        if (string.IsNullOrWhiteSpace(rawType))
            return userId.HasValue && !roleId.HasValue ? ApprovalApproverTypes.User : ApprovalApproverTypes.Role;

        var match = ApprovalApproverTypes.Valid.FirstOrDefault(v => v.Equals(rawType.Trim(), StringComparison.OrdinalIgnoreCase));
        return match ?? throw new ValidationException($"Invalid ApproverType '{rawType}'.");
    }

    private sealed class MenuApprovalStepRow
    {
        public Guid Id { get; init; }
        public int StepOrder { get; init; }
        public string StepName { get; init; } = string.Empty;
        public string? ApproverType { get; init; }
        public int? ApproverLevel { get; init; }
        public string? ApproverOrgUnitTypeCode { get; init; }
        public Guid? ApproverRoleId { get; init; }
        public string? ApproverRoleCode { get; init; }
        public string? ApproverRoleName { get; init; }
        public Guid? ApproverUserId { get; init; }
        public string? ApproverUserName { get; init; }
        public bool IsMandatory { get; init; }
    }

    private async Task<ApprovalInstanceDetailDto> LoadInstanceDetailAsync(
        IDbConnection conn, IDbTransaction? tx, Guid instanceId, ActorContext actor, CancellationToken ct)
    {
        var i = await conn.QueryFirstOrDefaultAsync<ApprovalInstance>(new CommandDefinition(
            "SELECT * FROM ApprovalInstances WHERE Id = @Id AND IsDeleted = 0;",
            new { Id = instanceId }, tx, cancellationToken: ct))
            ?? throw new NotFoundException("Approval instance not found.");

        var steps = (await conn.QueryAsync<ApprovalInstanceStep>(new CommandDefinition(
            "SELECT * FROM ApprovalInstanceSteps WHERE ApprovalInstanceId = @Id ORDER BY StepOrder ASC;",
            new { Id = instanceId }, tx, cancellationToken: ct))).ToList();

        var logs = (await conn.QueryAsync<ApprovalActionLog>(new CommandDefinition(
            "SELECT * FROM ApprovalActionLogs WHERE ApprovalInstanceId = @Id ORDER BY CreatedAt ASC;",
            new { Id = instanceId }, tx, cancellationToken: ct))).ToList();

        var currentStep = steps.FirstOrDefault(s => s.StepOrder == i.CurrentStepOrder);
        return new ApprovalInstanceDetailDto(
            i.Id, i.MenuCode, i.MenuTitle, i.EntityName, i.EntityId,
            i.DocumentNumber, i.DocumentTitle, i.DocumentSummary,
            i.Status, i.CurrentStepOrder, i.TotalSteps,
            i.RequestedByName, i.RequestedAt, i.CompletedAt, i.CompletedByName, i.FinalRemarks,
            i.Status == ApprovalStatus.Pending && workflowService.CanActorActOnStep(actor, currentStep, i.MenuCode),
            steps.Select(s => new ApprovalInstanceStepDto(
                s.Id, s.StepOrder, s.StepName, s.ApproverRoleName, s.ApproverUserName,
                s.StepStatus, s.ActionByName, s.ActionAt, s.Comments)).ToList(),
            logs.Select(l => new ApprovalActionLogDto(
                l.Id, l.StepOrder, l.ActionType, l.FromStatus, l.ToStatus,
                l.ActorName, l.Comments, l.CreatedAt)).ToList());
    }
}
