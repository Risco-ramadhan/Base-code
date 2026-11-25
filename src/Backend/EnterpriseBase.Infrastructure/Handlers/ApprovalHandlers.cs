using EnterpriseBase.Application.Common.CQRS;
using EnterpriseBase.Application.Common.Models;
using EnterpriseBase.Application.Features.Approvals;
using EnterpriseBase.Domain.Entities;
using EnterpriseBase.Domain.Entities.ProductMi;
using EnterpriseBase.Domain.Exceptions;
using EnterpriseBase.Infrastructure.Persistence;
using EnterpriseBase.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;

namespace EnterpriseBase.Infrastructure.Handlers;

public sealed class ApprovalHandlers(
    AppDbContext dbContext,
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
        var menu = await dbContext.Menus
            .AsNoTracking()
            .Include(m => m.ApprovalSteps)
                .ThenInclude(s => s.ApproverRole)
            .Include(m => m.ApprovalSteps)
                .ThenInclude(s => s.ApproverUser)
            .FirstOrDefaultAsync(m => m.Id == query.MenuId, ct)
            ?? throw new NotFoundException("Menu not found.");

        return MapMenuRule(menu);
    }

    public async Task<MenuApprovalRuleDto> HandleAsync(SaveMenuApprovalRuleCommand command, CancellationToken ct = default)
    {
        var menu = await dbContext.Menus
            .Include(m => m.ApprovalSteps)
            .FirstOrDefaultAsync(m => m.Id == command.MenuId, ct)
            ?? throw new NotFoundException("Menu not found.");

        if (command.RequiresApproval && command.Steps.Count == 0)
            throw new ValidationException("At least one approval step is required when RequiresApproval is enabled.");

        foreach (var step in command.Steps)
        {
            if (string.IsNullOrWhiteSpace(step.StepName))
                throw new ValidationException("Each approval step must have a Step Name.");
            if (!step.ApproverRoleId.HasValue && !step.ApproverUserId.HasValue)
                throw new ValidationException($"Step '{step.StepName}' must specify either an Approver Role or a Specific User.");
        }

        menu.RequiresApproval = command.RequiresApproval;

        // Replace steps cleanly
        if (menu.ApprovalSteps.Count > 0)
        {
            dbContext.MenuApprovalSteps.RemoveRange(menu.ApprovalSteps);
            await dbContext.SaveChangesAsync(ct);
        }

        int order = 1;
        foreach (var input in command.Steps.OrderBy(s => s.StepOrder))
        {
            dbContext.MenuApprovalSteps.Add(new MenuApprovalStep
            {
                Id = Guid.NewGuid(),
                MenuId = menu.Id,
                StepOrder = order++,
                StepName = input.StepName.Trim(),
                ApproverRoleId = input.ApproverRoleId,
                ApproverUserId = input.ApproverUserId,
                IsMandatory = input.IsMandatory
            });
        }

        await dbContext.SaveChangesAsync(ct);
        return await HandleAsync(new GetMenuApprovalRuleQuery(menu.Id), ct);
    }

    // =========================================================================
    // 2. Centralized Approval Inbox & Timeline
    // =========================================================================
    public async Task<PagedResponse<ApprovalInboxItemDto>> HandleAsync(GetApprovalInboxQuery query, CancellationToken ct = default)
    {
        var actor = await workflowService.GetCurrentActorAsync(ct);
        var page = query.Page < 1 ? 1 : query.Page;
        var pageSize = Math.Clamp(query.PageSize, 1, 100);

        var q = dbContext.ApprovalInstances
            .AsNoTracking()
            .Include(i => i.Steps)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(query.MenuCode))
            q = q.Where(i => i.MenuCode == query.MenuCode);

        if (query.Status.HasValue)
            q = q.Where(i => i.Status == query.Status.Value);

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLowerInvariant();
            q = q.Where(i =>
                i.DocumentNumber.ToLower().Contains(term) ||
                i.DocumentTitle.ToLower().Contains(term) ||
                i.MenuTitle.ToLower().Contains(term) ||
                i.RequestedByName.ToLower().Contains(term));
        }

        var mode = (query.Mode ?? "MyPending").Trim();
        if (mode.Equals("MySubmitted", StringComparison.OrdinalIgnoreCase))
        {
            q = q.Where(i => i.RequestedByUserId == actor.UserId);
        }
        else if (mode.Equals("MyPending", StringComparison.OrdinalIgnoreCase))
        {
            q = q.Where(i => i.Status == ApprovalStatus.Pending);
        }

        var allMatching = await q
            .OrderByDescending(i => i.RequestedAt)
            .ToListAsync(ct);

        IEnumerable<ApprovalInstance> filtered = allMatching;
        if (mode.Equals("MyPending", StringComparison.OrdinalIgnoreCase))
        {
            filtered = allMatching.Where(i =>
            {
                var currentStep = i.Steps.FirstOrDefault(s => s.StepOrder == i.CurrentStepOrder);
                return workflowService.CanActorActOnStep(actor, currentStep);
            });
        }

        var materialized = filtered.ToList();
        var pagedItems = materialized
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(i =>
            {
                var currentStep = i.Steps.FirstOrDefault(s => s.StepOrder == i.CurrentStepOrder);
                var approverLabel = currentStep is null
                    ? null
                    : !string.IsNullOrWhiteSpace(currentStep.ApproverUserName)
                        ? $"User: {currentStep.ApproverUserName}"
                        : $"Role: {currentStep.ApproverRoleName}";

                return new ApprovalInboxItemDto(
                    i.Id,
                    i.MenuCode,
                    i.MenuTitle,
                    i.EntityName,
                    i.EntityId,
                    i.DocumentNumber,
                    i.DocumentTitle,
                    i.DocumentSummary,
                    i.RoutePath,
                    i.Status,
                    i.CurrentStepOrder,
                    i.TotalSteps,
                    currentStep?.StepName,
                    approverLabel,
                    i.RequestedByName,
                    i.RequestedAt,
                    i.CompletedAt,
                    i.FinalRemarks,
                    i.Status == ApprovalStatus.Pending && workflowService.CanActorActOnStep(actor, currentStep));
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
        var actor = await workflowService.GetCurrentActorAsync(ct);
        var instance = await dbContext.ApprovalInstances
            .AsNoTracking()
            .Include(i => i.Steps)
            .Include(i => i.ActionLogs)
            .FirstOrDefaultAsync(i => i.Id == query.InstanceId, ct)
            ?? throw new NotFoundException("Approval instance not found.");

        return MapInstanceDetail(instance, actor);
    }

    public async Task<ApprovalInstanceDetailDto> HandleAsync(ActOnApprovalInstanceCommand command, CancellationToken ct = default)
    {
        var instance = await dbContext.ApprovalInstances
            .Include(i => i.Steps)
            .Include(i => i.ActionLogs)
            .FirstOrDefaultAsync(i => i.Id == command.InstanceId, ct)
            ?? throw new NotFoundException("Approval instance not found.");

        // Resolve underlying ApprovableEntity (extensible switch by EntityName)
        ApprovableEntity<Guid>? targetEntity = instance.EntityName switch
        {
            nameof(PurchaseRequest) => await dbContext.PurchaseRequests.FirstOrDefaultAsync(x => x.Id == instance.EntityId, ct),
            nameof(MiCurrency) => await dbContext.MiCurrencies.FirstOrDefaultAsync(x => x.Id == instance.EntityId, ct),
            nameof(MiCurrencyRate) => await dbContext.MiCurrencyRates.FirstOrDefaultAsync(x => x.Id == instance.EntityId, ct),
            nameof(MiMarketHoliday) => await dbContext.MiMarketHolidays.FirstOrDefaultAsync(x => x.Id == instance.EntityId, ct),
            nameof(MiBank) => await dbContext.MiBanks.FirstOrDefaultAsync(x => x.Id == instance.EntityId, ct),
            nameof(MiBankBranch) => await dbContext.MiBankBranches.FirstOrDefaultAsync(x => x.Id == instance.EntityId, ct),
            nameof(MiCounterpart) => await dbContext.MiCounterparts.FirstOrDefaultAsync(x => x.Id == instance.EntityId, ct),
            nameof(MiCounterpartCommission) => await dbContext.MiCounterpartCommissions.FirstOrDefaultAsync(x => x.Id == instance.EntityId, ct),
            nameof(MiHolding) => await dbContext.MiHoldings.FirstOrDefaultAsync(x => x.Id == instance.EntityId, ct),
            nameof(MiIssuer) => await dbContext.MiIssuers.FirstOrDefaultAsync(x => x.Id == instance.EntityId, ct),
            nameof(MiSector) => await dbContext.MiSectors.FirstOrDefaultAsync(x => x.Id == instance.EntityId, ct),
            nameof(MiSubSector) => await dbContext.MiSubSectors.FirstOrDefaultAsync(x => x.Id == instance.EntityId, ct),
            nameof(MiInstrumentUniverse) => await dbContext.MiInstrumentUniverses.FirstOrDefaultAsync(x => x.Id == instance.EntityId, ct),
            nameof(MiInstrument) => await dbContext.MiInstruments.FirstOrDefaultAsync(x => x.Id == instance.EntityId, ct),
            nameof(MiInstrumentSyariah) => await dbContext.MiInstrumentSyariahs.FirstOrDefaultAsync(x => x.Id == instance.EntityId, ct),
            nameof(MiBenchmarkIndex) => await dbContext.MiBenchmarkIndices.FirstOrDefaultAsync(x => x.Id == instance.EntityId, ct),
            nameof(MiClosePrice) => await dbContext.MiClosePrices.FirstOrDefaultAsync(x => x.Id == instance.EntityId, ct),
            nameof(MiInternalClosePrice) => await dbContext.MiInternalClosePrices.FirstOrDefaultAsync(x => x.Id == instance.EntityId, ct),
            nameof(MiAumMarket) => await dbContext.MiAumMarkets.FirstOrDefaultAsync(x => x.Id == instance.EntityId, ct),
            nameof(MiFund) => await dbContext.MiFunds.FirstOrDefaultAsync(x => x.Id == instance.EntityId, ct),
            nameof(MiFundCashAccount) => await dbContext.MiFundCashAccounts.FirstOrDefaultAsync(x => x.Id == instance.EntityId, ct),
            nameof(MiFundMultiShareClass) => await dbContext.MiFundMultiShareClasses.FirstOrDefaultAsync(x => x.Id == instance.EntityId, ct),
            nameof(MiAgent) => await dbContext.MiAgents.FirstOrDefaultAsync(x => x.Id == instance.EntityId, ct),
            nameof(MiAgentFeeRule) => await dbContext.MiAgentFeeRules.FirstOrDefaultAsync(x => x.Id == instance.EntityId, ct),
            nameof(MiBlacklistEntry) => await dbContext.MiBlacklistEntries.FirstOrDefaultAsync(x => x.Id == instance.EntityId, ct),
            nameof(MiRiskAppetiteTier) => await dbContext.MiRiskAppetiteTiers.FirstOrDefaultAsync(x => x.Id == instance.EntityId, ct),
            nameof(MiRiskQuestionnaire) => await dbContext.MiRiskQuestionnaires.FirstOrDefaultAsync(x => x.Id == instance.EntityId, ct),
            nameof(MiFundRiskProfileRule) => await dbContext.MiFundRiskProfileRules.FirstOrDefaultAsync(x => x.Id == instance.EntityId, ct),
            nameof(MiFundClient) => await dbContext.MiFundClients.FirstOrDefaultAsync(x => x.Id == instance.EntityId, ct),
            nameof(MiRegularInstructionProject) => await dbContext.MiRegularInstructionProjects.FirstOrDefaultAsync(x => x.Id == instance.EntityId, ct),
            nameof(MiRegularInstruction) => await dbContext.MiRegularInstructions.FirstOrDefaultAsync(x => x.Id == instance.EntityId, ct),
            nameof(MiUnitTransaction) => await dbContext.MiUnitTransactions.FirstOrDefaultAsync(x => x.Id == instance.EntityId, ct),
            nameof(MiDistributedIncome) => await dbContext.MiDistributedIncomes.FirstOrDefaultAsync(x => x.Id == instance.EntityId, ct),
            nameof(MiFundExposureLimit) => await dbContext.MiFundExposureLimits.FirstOrDefaultAsync(x => x.Id == instance.EntityId, ct),
            nameof(MiInvestmentOrder) => await dbContext.MiInvestmentOrders.FirstOrDefaultAsync(x => x.Id == instance.EntityId, ct),
            nameof(MiInvestmentExecution) => await dbContext.MiInvestmentExecutions.FirstOrDefaultAsync(x => x.Id == instance.EntityId, ct),
            nameof(MiInvestmentSettlement) => await dbContext.MiInvestmentSettlements.FirstOrDefaultAsync(x => x.Id == instance.EntityId, ct),
            nameof(MiCorporateAction) => await dbContext.MiCorporateActions.FirstOrDefaultAsync(x => x.Id == instance.EntityId, ct),
            nameof(MiExercise) => await dbContext.MiExercises.FirstOrDefaultAsync(x => x.Id == instance.EntityId, ct),
            nameof(MiAssetMovement) => await dbContext.MiAssetMovements.FirstOrDefaultAsync(x => x.Id == instance.EntityId, ct),
            nameof(MiCloseNav) => await dbContext.MiCloseNavs.FirstOrDefaultAsync(x => x.Id == instance.EntityId, ct),
            nameof(MiChartOfAccountMapping) => await dbContext.MiChartOfAccountMappings.FirstOrDefaultAsync(x => x.Id == instance.EntityId, ct),
            nameof(MiTbReconcileBatch) => await dbContext.MiTbReconcileBatches.FirstOrDefaultAsync(x => x.Id == instance.EntityId, ct),
            _ => null
        };

        var decision = command.Decision.Trim().ToUpperInvariant();
        if (decision == "APPROVE")
        {
            await workflowService.ApproveAsync(instance, targetEntity, command.Comments, ct);
        }
        else if (decision == "REJECT")
        {
            await workflowService.RejectAsync(instance, targetEntity, command.Comments ?? string.Empty, ct);
        }
        else
        {
            throw new ValidationException("Decision must be 'APPROVE' or 'REJECT'.");
        }

        await dbContext.SaveChangesAsync(ct);
        return await HandleAsync(new GetApprovalInstanceDetailQuery(instance.Id), ct);
    }

    // =========================================================================
    // 3. Sample Business Menu: Purchase Requests (Draft/Pending/Approved/Reject/Void)
    // =========================================================================
    public async Task<PurchaseRequestListResultDto> HandleAsync(GetPurchaseRequestsQuery query, CancellationToken ct = default)
    {
        var actor = await workflowService.GetCurrentActorAsync(ct);
        var page = query.Page < 1 ? 1 : query.Page;
        var pageSize = Math.Clamp(query.PageSize, 1, 100);

        var menu = await dbContext.Menus
            .AsNoTracking()
            .Include(m => m.ApprovalSteps)
            .FirstOrDefaultAsync(m => m.Code == PurchaseRequestMenuCode, ct);

        var countsRaw = await dbContext.PurchaseRequests
            .AsNoTracking()
            .GroupBy(p => p.ApprovalStatus)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync(ct);

        var counts = new PurchaseRequestSummaryCountsDto(
            countsRaw.FirstOrDefault(x => x.Status == ApprovalStatus.Draft)?.Count ?? 0,
            countsRaw.FirstOrDefault(x => x.Status == ApprovalStatus.Pending)?.Count ?? 0,
            countsRaw.FirstOrDefault(x => x.Status == ApprovalStatus.Approved)?.Count ?? 0,
            countsRaw.FirstOrDefault(x => x.Status == ApprovalStatus.Rejected)?.Count ?? 0,
            countsRaw.FirstOrDefault(x => x.Status == ApprovalStatus.Void)?.Count ?? 0);

        var q = dbContext.PurchaseRequests.AsNoTracking().AsQueryable();

        if (query.Status.HasValue)
            q = q.Where(p => p.ApprovalStatus == query.Status.Value);

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLowerInvariant();
            q = q.Where(p =>
                p.DocumentNumber.ToLower().Contains(term) ||
                p.Title.ToLower().Contains(term) ||
                p.Department.ToLower().Contains(term) ||
                p.VendorName.ToLower().Contains(term));
        }

        var totalCount = await q.CountAsync(ct);
        var items = await q
            .OrderByDescending(p => p.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        // Load active ApprovalInstances for Pending items to compute CanCurrentUserApprove accurately
        var pendingInstanceIds = items
            .Where(p => p.ApprovalStatus == ApprovalStatus.Pending && p.ApprovalInstanceId.HasValue)
            .Select(p => p.ApprovalInstanceId!.Value)
            .ToList();

        var instancesById = pendingInstanceIds.Count > 0
            ? await dbContext.ApprovalInstances
                .AsNoTracking()
                .Include(i => i.Steps)
                .Where(i => pendingInstanceIds.Contains(i.Id))
                .ToDictionaryAsync(i => i.Id, ct)
            : new Dictionary<Guid, ApprovalInstance>();

        var dtos = items.Select(p =>
        {
            var canApprove = false;
            if (p.ApprovalStatus == ApprovalStatus.Pending &&
                p.ApprovalInstanceId.HasValue &&
                instancesById.TryGetValue(p.ApprovalInstanceId.Value, out var inst))
            {
                var step = inst.Steps.FirstOrDefault(s => s.StepOrder == inst.CurrentStepOrder);
                canApprove = workflowService.CanActorActOnStep(actor, step);
            }
            return MapPurchaseRequest(p, canApprove);
        }).ToList();

        return new PurchaseRequestListResultDto(
            new PagedResponse<PurchaseRequestItemDto>
            {
                Items = dtos,
                Page = page,
                PageSize = pageSize,
                TotalCount = totalCount
            },
            counts,
            menu?.RequiresApproval ?? false,
            menu?.ApprovalSteps.Count ?? 0);
    }

    public async Task<PurchaseRequestItemDto> HandleAsync(CreatePurchaseRequestCommand command, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(command.Title) || string.IsNullOrWhiteSpace(command.Department) || string.IsNullOrWhiteSpace(command.VendorName))
            throw new ValidationException("Title, Department, and Vendor Name are required.");

        if (command.TotalAmount <= 0)
            throw new ValidationException("Total Amount must be greater than zero.");

        var count = await dbContext.PurchaseRequests.IgnoreQueryFilters().CountAsync(ct);
        var docNo = $"PR-{DateTime.UtcNow:yyyyMM}-{(count + 1):D4}";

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
            ApprovalStatus = ApprovalStatus.Draft
        };

        dbContext.PurchaseRequests.Add(pr);

        if (command.SubmitImmediately)
        {
            var summary = $"{pr.Department} • Vendor: {pr.VendorName} • {pr.Currency} {pr.TotalAmount:N0}";
            await workflowService.SubmitAsync(pr, PurchaseRequestMenuCode, pr.Title, summary, pr.Notes, ct);
        }

        await dbContext.SaveChangesAsync(ct);
        return await MapSingleWithActorAsync(pr, ct);
    }

    public async Task<PurchaseRequestItemDto> HandleAsync(UpdatePurchaseRequestCommand command, CancellationToken ct = default)
    {
        var pr = await dbContext.PurchaseRequests.FirstOrDefaultAsync(p => p.Id == command.Id, ct)
            ?? throw new NotFoundException("Purchase request not found.");

        if (!pr.IsEditable)
            throw new ConflictException($"Cannot edit document while in '{pr.ApprovalStatus}' status. Only 'Draft' documents can be edited.");

        if (command.TotalAmount <= 0)
            throw new ValidationException("Total Amount must be greater than zero.");

        pr.Title = command.Title.Trim();
        pr.Department = command.Department.Trim();
        pr.VendorName = command.VendorName.Trim();
        pr.TotalAmount = command.TotalAmount;
        pr.Currency = string.IsNullOrWhiteSpace(command.Currency) ? pr.Currency : command.Currency.Trim().ToUpperInvariant();
        pr.Notes = command.Notes?.Trim();

        await dbContext.SaveChangesAsync(ct);
        return await MapSingleWithActorAsync(pr, ct);
    }

    public async Task<bool> HandleAsync(DeletePurchaseRequestCommand command, CancellationToken ct = default)
    {
        var pr = await dbContext.PurchaseRequests.FirstOrDefaultAsync(p => p.Id == command.Id, ct)
            ?? throw new NotFoundException("Purchase request not found.");

        if (!pr.IsEditable)
            throw new ConflictException($"Only 'Draft' documents can be deleted. Current status: {pr.ApprovalStatus}. Use Void for Approved documents.");

        dbContext.PurchaseRequests.Remove(pr);
        await dbContext.SaveChangesAsync(ct);
        return true;
    }

    public async Task<PurchaseRequestItemDto> HandleAsync(SubmitPurchaseRequestCommand command, CancellationToken ct = default)
    {
        var pr = await dbContext.PurchaseRequests.FirstOrDefaultAsync(p => p.Id == command.Id, ct)
            ?? throw new NotFoundException("Purchase request not found.");

        var summary = $"{pr.Department} • Vendor: {pr.VendorName} • {pr.Currency} {pr.TotalAmount:N0}";
        await workflowService.SubmitAsync(pr, PurchaseRequestMenuCode, pr.Title, summary, command.Notes, ct);
        await dbContext.SaveChangesAsync(ct);
        return await MapSingleWithActorAsync(pr, ct);
    }

    public async Task<PurchaseRequestItemDto> HandleAsync(ApprovePurchaseRequestCommand command, CancellationToken ct = default)
    {
        var pr = await dbContext.PurchaseRequests.FirstOrDefaultAsync(p => p.Id == command.Id, ct)
            ?? throw new NotFoundException("Purchase request not found.");

        if (!pr.ApprovalInstanceId.HasValue)
            throw new ConflictException("Document does not have an active approval workflow instance.");

        var instance = await dbContext.ApprovalInstances
            .Include(i => i.Steps)
            .Include(i => i.ActionLogs)
            .FirstOrDefaultAsync(i => i.Id == pr.ApprovalInstanceId.Value, ct)
            ?? throw new NotFoundException("Approval instance not found.");

        await workflowService.ApproveAsync(instance, pr, command.Comments, ct);
        await dbContext.SaveChangesAsync(ct);
        return await MapSingleWithActorAsync(pr, ct);
    }

    public async Task<PurchaseRequestItemDto> HandleAsync(RejectPurchaseRequestCommand command, CancellationToken ct = default)
    {
        var pr = await dbContext.PurchaseRequests.FirstOrDefaultAsync(p => p.Id == command.Id, ct)
            ?? throw new NotFoundException("Purchase request not found.");

        if (!pr.ApprovalInstanceId.HasValue)
            throw new ConflictException("Document does not have an active approval workflow instance.");

        var instance = await dbContext.ApprovalInstances
            .Include(i => i.Steps)
            .Include(i => i.ActionLogs)
            .FirstOrDefaultAsync(i => i.Id == pr.ApprovalInstanceId.Value, ct)
            ?? throw new NotFoundException("Approval instance not found.");

        await workflowService.RejectAsync(instance, pr, command.Comments, ct);
        await dbContext.SaveChangesAsync(ct);
        return await MapSingleWithActorAsync(pr, ct);
    }

    public async Task<PurchaseRequestItemDto> HandleAsync(VoidPurchaseRequestCommand command, CancellationToken ct = default)
    {
        var pr = await dbContext.PurchaseRequests.FirstOrDefaultAsync(p => p.Id == command.Id, ct)
            ?? throw new NotFoundException("Purchase request not found.");

        await workflowService.VoidAsync(pr, command.Reason, ct);
        await dbContext.SaveChangesAsync(ct);
        return await MapSingleWithActorAsync(pr, ct);
    }

    // =========================================================================
    // Mapping Helpers
    // =========================================================================
    private async Task<PurchaseRequestItemDto> MapSingleWithActorAsync(PurchaseRequest pr, CancellationToken ct)
    {
        var canApprove = false;
        if (pr.ApprovalStatus == ApprovalStatus.Pending && pr.ApprovalInstanceId.HasValue)
        {
            var actor = await workflowService.GetCurrentActorAsync(ct);
            var instance = await dbContext.ApprovalInstances
                .AsNoTracking()
                .Include(i => i.Steps)
                .FirstOrDefaultAsync(i => i.Id == pr.ApprovalInstanceId.Value, ct);
            var step = instance?.Steps.FirstOrDefault(s => s.StepOrder == instance.CurrentStepOrder);
            canApprove = workflowService.CanActorActOnStep(actor, step);
        }

        return MapPurchaseRequest(pr, canApprove);
    }

    private static PurchaseRequestItemDto MapPurchaseRequest(PurchaseRequest p, bool canApprove) => new(
        p.Id,
        p.DocumentNumber,
        p.Title,
        p.Department,
        p.VendorName,
        p.TotalAmount,
        p.Currency,
        p.Notes,
        p.ApprovalStatus,
        p.CurrentStepOrder,
        p.TotalSteps,
        p.ApprovalInstanceId,
        p.SubmittedAt,
        p.SubmittedBy,
        p.FinalizedAt,
        p.FinalizedBy,
        p.StatusRemarks,
        p.CreatedAt,
        p.CreatedBy,
        canApprove);

    private static MenuApprovalRuleDto MapMenuRule(AppMenu menu) => new(
        menu.Id,
        menu.Code,
        menu.Title,
        menu.RequiresApproval,
        menu.ApprovalSteps
            .OrderBy(s => s.StepOrder)
            .Select(s => new MenuApprovalStepDto(
                s.Id,
                s.StepOrder,
                s.StepName,
                s.ApproverRoleId,
                s.ApproverRole?.Code,
                s.ApproverRole?.Name,
                s.ApproverUserId,
                s.ApproverUser?.FullName,
                s.IsMandatory))
            .ToList());

    private ApprovalInstanceDetailDto MapInstanceDetail(ApprovalInstance i, ActorContext actor)
    {
        var currentStep = i.Steps.FirstOrDefault(s => s.StepOrder == i.CurrentStepOrder);
        return new ApprovalInstanceDetailDto(
            i.Id,
            i.MenuCode,
            i.MenuTitle,
            i.EntityName,
            i.EntityId,
            i.DocumentNumber,
            i.DocumentTitle,
            i.DocumentSummary,
            i.Status,
            i.CurrentStepOrder,
            i.TotalSteps,
            i.RequestedByName,
            i.RequestedAt,
            i.CompletedAt,
            i.CompletedByName,
            i.FinalRemarks,
            i.Status == ApprovalStatus.Pending && workflowService.CanActorActOnStep(actor, currentStep),
            i.Steps.OrderBy(s => s.StepOrder).Select(s => new ApprovalInstanceStepDto(
                s.Id,
                s.StepOrder,
                s.StepName,
                s.ApproverRoleName,
                s.ApproverUserName,
                s.StepStatus,
                s.ActionByName,
                s.ActionAt,
                s.Comments)).ToList(),
            i.ActionLogs.OrderBy(l => l.CreatedAt).Select(l => new ApprovalActionLogDto(
                l.Id,
                l.StepOrder,
                l.ActionType,
                l.FromStatus,
                l.ToStatus,
                l.ActorName,
                l.Comments,
                l.CreatedAt)).ToList());
    }
}
