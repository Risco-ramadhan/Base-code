using EnterpriseBase.Application.Common.CQRS;
using EnterpriseBase.Application.Common.Models;
using EnterpriseBase.Application.Features.AuditLogs;
using EnterpriseBase.Application.Features.Menus;
using EnterpriseBase.Application.Features.SystemInfo;
using EnterpriseBase.Domain.Constants;
using EnterpriseBase.WebAPI.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EnterpriseBase.WebAPI.Controllers;

[ApiController]
[Route("api/v1/menus")]
[RequiresClientModule(ClientModules.MenuManagement)]
public sealed class MenusController(IDispatcher dispatcher) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.Menus.View)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<MenuManageDto>>>> GetMenus(CancellationToken cancellationToken)
    {
        var result = await dispatcher.QueryAsync<GetAllMenusQuery, IReadOnlyList<MenuManageDto>>(
            new GetAllMenusQuery(), cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<MenuManageDto>>.Ok(result));
    }

    [HttpPost]
    [HasPermission(Permissions.Menus.Create)]
    public async Task<ActionResult<ApiResponse<MenuManageDto>>> Create(
        [FromBody] CreateMenuCommand command,
        CancellationToken cancellationToken)
    {
        var result = await dispatcher.SendAsync<CreateMenuCommand, MenuManageDto>(command, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, ApiResponse<MenuManageDto>.Ok(result, "Menu created successfully."));
    }

    [HttpPut("{id:guid}")]
    [HasPermission(Permissions.Menus.Edit)]
    public async Task<ActionResult<ApiResponse<MenuManageDto>>> Update(
        Guid id,
        [FromBody] UpdateMenuRequest request,
        CancellationToken cancellationToken)
    {
        var cmd = new UpdateMenuCommand(
            id,
            request.ParentId,
            request.Title,
            request.SectionTitle,
            request.Icon,
            request.RoutePath,
            request.PermissionCode,
            request.RequiredModule,
            request.BadgeText,
            request.BadgeColor,
            request.SortOrder,
            request.IsVisible);

        var result = await dispatcher.SendAsync<UpdateMenuCommand, MenuManageDto>(cmd, cancellationToken);
        return Ok(ApiResponse<MenuManageDto>.Ok(result, "Menu updated successfully."));
    }

    [HttpDelete("{id:guid}")]
    [HasPermission(Permissions.Menus.Delete)]
    public async Task<ActionResult<ApiResponse<bool>>> Delete(Guid id, CancellationToken cancellationToken)
    {
        var result = await dispatcher.SendAsync<DeleteMenuCommand, bool>(new DeleteMenuCommand(id), cancellationToken);
        return Ok(ApiResponse<bool>.Ok(result, "Menu deleted successfully."));
    }

    public sealed record UpdateMenuRequest(
        Guid? ParentId,
        string Title,
        string? SectionTitle,
        string? Icon,
        string? RoutePath,
        string? PermissionCode,
        string? RequiredModule,
        string? BadgeText,
        string? BadgeColor,
        int SortOrder,
        bool IsVisible);
}

[ApiController]
[Route("api/v1/audit-logs")]
[RequiresClientModule(ClientModules.AuditTrail)]
public sealed class AuditLogsController(IDispatcher dispatcher) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.AuditLogs.View)]
    public async Task<ActionResult<ApiResponse<PagedResponse<AuditLogItemDto>>>> GetAuditLogs(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 15,
        [FromQuery] string? search = null,
        [FromQuery] string? actionType = null,
        [FromQuery] string? entityName = null,
        CancellationToken cancellationToken = default)
    {
        var result = await dispatcher.QueryAsync<GetAuditLogsQuery, PagedResponse<AuditLogItemDto>>(
            new GetAuditLogsQuery(page, pageSize, search, actionType, entityName), cancellationToken);
        return Ok(ApiResponse<PagedResponse<AuditLogItemDto>>.Ok(result));
    }
}

[ApiController]
[Route("api/v1/system")]
public sealed class SystemController(IDispatcher dispatcher) : ControllerBase
{
    [HttpGet("client-info")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<PublicClientInfoDto>>> GetClientInfo(CancellationToken cancellationToken)
    {
        var result = await dispatcher.QueryAsync<GetPublicClientInfoQuery, PublicClientInfoDto>(
            new GetPublicClientInfoQuery(), cancellationToken);
        return Ok(ApiResponse<PublicClientInfoDto>.Ok(result));
    }

    [HttpGet("server-details")]
    [HasPermission(Permissions.ClientConfig.View)]
    public async Task<ActionResult<ApiResponse<PublicClientInfoDto>>> GetServerDetails(CancellationToken cancellationToken)
    {
        var result = await dispatcher.QueryAsync<GetServerDetailsQuery, PublicClientInfoDto>(
            new GetServerDetailsQuery(), cancellationToken);
        return Ok(ApiResponse<PublicClientInfoDto>.Ok(result));
    }

    [HttpGet("dashboard-stats")]
    [HasPermission(Permissions.Dashboard.View)]
    public async Task<ActionResult<ApiResponse<DashboardStatsDto>>> GetDashboardStats(CancellationToken cancellationToken)
    {
        var result = await dispatcher.QueryAsync<GetDashboardStatsQuery, DashboardStatsDto>(
            new GetDashboardStatsQuery(), cancellationToken);
        return Ok(ApiResponse<DashboardStatsDto>.Ok(result));
    }
}
