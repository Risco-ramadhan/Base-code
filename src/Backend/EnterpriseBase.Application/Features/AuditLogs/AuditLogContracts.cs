using EnterpriseBase.Application.Common.CQRS;
using EnterpriseBase.Application.Common.Models;

namespace EnterpriseBase.Application.Features.AuditLogs;

public sealed record GetAuditLogsQuery(
    int Page = 1,
    int PageSize = 15,
    string? Search = null,
    string? Action = null,
    string? EntityName = null) : IQuery<PagedResponse<AuditLogItemDto>>;

public sealed record AuditLogItemDto(
    Guid Id,
    string ClientCode,
    Guid? UserId,
    string? UserName,
    string Action,
    string EntityName,
    string EntityId,
    string? OldValues,
    string? NewValues,
    string? AffectedColumns,
    string? IpAddress,
    DateTime CreatedAt);
