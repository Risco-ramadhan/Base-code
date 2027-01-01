using EnterpriseBase.Domain.Common;

namespace EnterpriseBase.Domain.Entities;

public enum ApprovalStatus
{
    Draft = 0,
    Pending = 1,
    Approved = 2,
    Rejected = 3,
    Void = 4
}

/// <summary>
/// Standard base class for any business entity / menu document that participates
/// in the Menu-Bound Multi-Level Approval Workflow Engine.
/// Lifecycle: Draft -> Pending (Step 1..N) -> Approved -> Void (Final)
///            Draft -> Pending -> Rejected (Final)
///            Draft -> Approved (when menu RequiresApproval = false)
/// </summary>
public abstract class ApprovableEntity<TId> : AuditableEntity<TId>
{
    public string DocumentNumber { get; set; } = string.Empty;
    public ApprovalStatus ApprovalStatus { get; set; } = ApprovalStatus.Draft;
    public int CurrentStepOrder { get; set; }
    public int TotalSteps { get; set; }
    public Guid? ApprovalInstanceId { get; set; }
    public DateTime? SubmittedAt { get; set; }
    public string? SubmittedBy { get; set; }
    public DateTime? FinalizedAt { get; set; }
    public string? FinalizedBy { get; set; }
    public string? StatusRemarks { get; set; }

    public bool IsEditable => ApprovalStatus == ApprovalStatus.Draft;
    public bool IsTerminal => ApprovalStatus is ApprovalStatus.Rejected or ApprovalStatus.Void;
}

/// <summary>
/// Configurable multi-level approval step bound directly to an AppMenu.
/// </summary>
public class MenuApprovalStep : BaseEntity<Guid>
{
    public Guid MenuId { get; set; }
    public AppMenu Menu { get; set; } = null!;

    public int StepOrder { get; set; }
    public string StepName { get; set; } = string.Empty;
    public string ApproverType { get; set; } = "Role"; // Role | User | DirectManager | ManagerLevel | OrgUnitHead
    public int? ApproverLevel { get; set; }
    public string? ApproverOrgUnitTypeCode { get; set; }
    public Guid? ApproverRoleId { get; set; }
    public AppRole? ApproverRole { get; set; }
    public Guid? ApproverUserId { get; set; }
    public AppUser? ApproverUser { get; set; }
    public bool IsMandatory { get; set; } = true;
}

/// <summary>
/// Runtime workflow header created when a document is submitted for approval.
/// </summary>
public class ApprovalInstance : AuditableEntity<Guid>
{
    public string MenuCode { get; set; } = string.Empty;
    public string MenuTitle { get; set; } = string.Empty;
    public string EntityName { get; set; } = string.Empty;
    public Guid EntityId { get; set; }
    public string DocumentNumber { get; set; } = string.Empty;
    public string DocumentTitle { get; set; } = string.Empty;
    public string? DocumentSummary { get; set; }
    public string? RoutePath { get; set; }

    public ApprovalStatus Status { get; set; } = ApprovalStatus.Pending;
    public int CurrentStepOrder { get; set; }
    public int TotalSteps { get; set; }

    public Guid RequestedByUserId { get; set; }
    public string RequestedByName { get; set; } = string.Empty;
    public DateTime RequestedAt { get; set; } = DateTime.UtcNow;

    public DateTime? CompletedAt { get; set; }
    public string? CompletedByName { get; set; }
    public string? FinalRemarks { get; set; }

    public ICollection<ApprovalInstanceStep> Steps { get; set; } = [];
    public ICollection<ApprovalActionLog> ActionLogs { get; set; } = [];
}

/// <summary>
/// Immutable snapshot of a menu approval step at the moment a document was submitted.
/// </summary>
public class ApprovalInstanceStep : BaseEntity<Guid>
{
    public Guid ApprovalInstanceId { get; set; }
    public ApprovalInstance ApprovalInstance { get; set; } = null!;

    public int StepOrder { get; set; }
    public string StepName { get; set; } = string.Empty;

    public Guid? ApproverRoleId { get; set; }
    public string? ApproverRoleCode { get; set; }
    public string? ApproverRoleName { get; set; }

    public Guid? ApproverUserId { get; set; }
    public string? ApproverUserName { get; set; }

    public ApprovalStatus StepStatus { get; set; } = ApprovalStatus.Pending;
    public Guid? ActionByUserId { get; set; }
    public string? ActionByName { get; set; }
    public DateTime? ActionAt { get; set; }
    public string? Comments { get; set; }
}

/// <summary>
/// Chronological timeline event for SUBMIT, APPROVE_STEP, APPROVE_FINAL, REJECT, and VOID.
/// </summary>
public class ApprovalActionLog : BaseEntity<Guid>
{
    public Guid ApprovalInstanceId { get; set; }
    public ApprovalInstance ApprovalInstance { get; set; } = null!;

    public int? StepOrder { get; set; }
    public string ActionType { get; set; } = string.Empty; // SUBMIT, AUTO_APPROVE, APPROVE_STEP, APPROVE_FINAL, REJECT, VOID
    public ApprovalStatus FromStatus { get; set; }
    public ApprovalStatus ToStatus { get; set; }
    public Guid? ActorUserId { get; set; }
    public string ActorName { get; set; } = string.Empty;
    public string? Comments { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// Sample transactional menu entity demonstrating ApprovableEntity<Guid>
/// bound to MenuCode = "PURCHASE_REQUESTS".
/// </summary>
public class PurchaseRequest : ApprovableEntity<Guid>
{
    public string Title { get; set; } = string.Empty;
    public string Department { get; set; } = string.Empty;
    public string VendorName { get; set; } = string.Empty;
    public decimal TotalAmount { get; set; }
    public string Currency { get; set; } = "IDR";
    public string? Notes { get; set; }
}
