using EnterpriseBase.Application.Common.CQRS;
using EnterpriseBase.Application.Common.Models;
using EnterpriseBase.Domain.Entities;

namespace EnterpriseBase.Application.Features.Approvals;

// ---------------------------------------------------------------------------
// 1. Menu-Bound Multi-Level Approval Rule Configuration
// ---------------------------------------------------------------------------
public sealed record GetMenuApprovalRuleQuery(Guid MenuId) : IQuery<MenuApprovalRuleDto>;

public sealed record SaveMenuApprovalRuleCommand(
    Guid MenuId,
    bool RequiresApproval,
    IReadOnlyList<MenuApprovalStepInputDto> Steps) : ICommand<MenuApprovalRuleDto>;

public sealed record MenuApprovalStepInputDto(
    int StepOrder,
    string StepName,
    Guid? ApproverRoleId,
    Guid? ApproverUserId,
    bool IsMandatory = true,
    string ApproverType = "Role",
    int? ApproverLevel = null,
    string? ApproverOrgUnitTypeCode = null);

public sealed record MenuApprovalStepDto(
    Guid Id,
    int StepOrder,
    string StepName,
    Guid? ApproverRoleId,
    string? ApproverRoleCode,
    string? ApproverRoleName,
    Guid? ApproverUserId,
    string? ApproverUserName,
    bool IsMandatory,
    string ApproverType = "Role",
    int? ApproverLevel = null,
    string? ApproverOrgUnitTypeCode = null);

public sealed record MenuApprovalRuleDto(
    Guid MenuId,
    string MenuCode,
    string MenuTitle,
    bool RequiresApproval,
    IReadOnlyList<MenuApprovalStepDto> Steps);

// ---------------------------------------------------------------------------
// 2. Centralized Approval Inbox & Workflow Timeline
// ---------------------------------------------------------------------------
public sealed record GetApprovalInboxQuery(
    string Mode = "MyPending", // MyPending | MySubmitted | AllHistory
    string? MenuCode = null,
    ApprovalStatus? Status = null,
    string? Search = null,
    int Page = 1,
    int PageSize = 15) : IQuery<PagedResponse<ApprovalInboxItemDto>>;

public sealed record GetApprovalInstanceDetailQuery(Guid InstanceId) : IQuery<ApprovalInstanceDetailDto>;

public sealed record ActOnApprovalInstanceCommand(
    Guid InstanceId,
    string Decision, // APPROVE | REJECT
    string? Comments) : ICommand<ApprovalInstanceDetailDto>;

public sealed record ApprovalInboxItemDto(
    Guid InstanceId,
    string MenuCode,
    string MenuTitle,
    string EntityName,
    Guid EntityId,
    string DocumentNumber,
    string DocumentTitle,
    string? DocumentSummary,
    string? RoutePath,
    ApprovalStatus Status,
    int CurrentStepOrder,
    int TotalSteps,
    string? CurrentStepName,
    string? CurrentApproverLabel,
    string RequestedByName,
    DateTime RequestedAt,
    DateTime? CompletedAt,
    string? FinalRemarks,
    bool CanCurrentUserAct);

public sealed record ApprovalInstanceStepDto(
    Guid Id,
    int StepOrder,
    string StepName,
    string? ApproverRoleName,
    string? ApproverUserName,
    ApprovalStatus StepStatus,
    string? ActionByName,
    DateTime? ActionAt,
    string? Comments);

public sealed record ApprovalActionLogDto(
    Guid Id,
    int? StepOrder,
    string ActionType,
    ApprovalStatus FromStatus,
    ApprovalStatus ToStatus,
    string ActorName,
    string? Comments,
    DateTime CreatedAt);

public sealed record ApprovalInstanceDetailDto(
    Guid InstanceId,
    string MenuCode,
    string MenuTitle,
    string EntityName,
    Guid EntityId,
    string DocumentNumber,
    string DocumentTitle,
    string? DocumentSummary,
    ApprovalStatus Status,
    int CurrentStepOrder,
    int TotalSteps,
    string RequestedByName,
    DateTime RequestedAt,
    DateTime? CompletedAt,
    string? CompletedByName,
    string? FinalRemarks,
    bool CanCurrentUserAct,
    IReadOnlyList<ApprovalInstanceStepDto> Steps,
    IReadOnlyList<ApprovalActionLogDto> Logs);

// ---------------------------------------------------------------------------
// 3. Sample Approvable Business Menu: Purchase Requests (MenuCode: PURCHASE_REQUESTS)
// ---------------------------------------------------------------------------
public sealed record GetPurchaseRequestsQuery(
    ApprovalStatus? Status = null,
    string? Search = null,
    int Page = 1,
    int PageSize = 15) : IQuery<PurchaseRequestListResultDto>;

public sealed record CreatePurchaseRequestCommand(
    string Title,
    string Department,
    string VendorName,
    decimal TotalAmount,
    string Currency,
    string? Notes,
    bool SubmitImmediately = false) : ICommand<PurchaseRequestItemDto>;

public sealed record UpdatePurchaseRequestCommand(
    Guid Id,
    string Title,
    string Department,
    string VendorName,
    decimal TotalAmount,
    string Currency,
    string? Notes) : ICommand<PurchaseRequestItemDto>;

public sealed record DeletePurchaseRequestCommand(Guid Id) : ICommand<bool>;
public sealed record SubmitPurchaseRequestCommand(Guid Id, string? Notes) : ICommand<PurchaseRequestItemDto>;
public sealed record ApprovePurchaseRequestCommand(Guid Id, string? Comments) : ICommand<PurchaseRequestItemDto>;
public sealed record RejectPurchaseRequestCommand(Guid Id, string Comments) : ICommand<PurchaseRequestItemDto>;
public sealed record VoidPurchaseRequestCommand(Guid Id, string Reason) : ICommand<PurchaseRequestItemDto>;

public sealed record PurchaseRequestSummaryCountsDto(
    int Draft,
    int Pending,
    int Approved,
    int Rejected,
    int Void);

public sealed record PurchaseRequestListResultDto(
    PagedResponse<PurchaseRequestItemDto> PageData,
    PurchaseRequestSummaryCountsDto Counts,
    bool MenuRequiresApproval,
    int MenuApprovalStepsCount);

public sealed record PurchaseRequestItemDto(
    Guid Id,
    string DocumentNumber,
    string Title,
    string Department,
    string VendorName,
    decimal TotalAmount,
    string Currency,
    string? Notes,
    ApprovalStatus ApprovalStatus,
    int CurrentStepOrder,
    int TotalSteps,
    Guid? ApprovalInstanceId,
    DateTime? SubmittedAt,
    string? SubmittedBy,
    DateTime? FinalizedAt,
    string? FinalizedBy,
    string? StatusRemarks,
    DateTime CreatedAt,
    string? CreatedBy,
    bool CanCurrentUserApprove);
