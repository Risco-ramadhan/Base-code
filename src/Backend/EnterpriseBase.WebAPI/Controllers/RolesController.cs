using EnterpriseBase.Application.Common.CQRS;
using EnterpriseBase.Application.Common.Models;
using EnterpriseBase.Application.Features.Roles;
using EnterpriseBase.Domain.Constants;
using EnterpriseBase.WebAPI.Security;
using Microsoft.AspNetCore.Mvc;

namespace EnterpriseBase.WebAPI.Controllers;

[ApiController]
[Route("api/v1/roles")]
[RequiresClientModule(ClientModules.RolePermissionManagement)]
public sealed class RolesController(IDispatcher dispatcher) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.Roles.View)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<RoleSummaryDto>>>> GetRoles(
        [FromQuery] string? search = null,
        CancellationToken cancellationToken = default)
    {
        var result = await dispatcher.QueryAsync<GetRolesQuery, IReadOnlyList<RoleSummaryDto>>(
            new GetRolesQuery(search), cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<RoleSummaryDto>>.Ok(result));
    }

    [HttpGet("{id:guid}")]
    [HasPermission(Permissions.Roles.View)]
    public async Task<ActionResult<ApiResponse<RoleDetailDto>>> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await dispatcher.QueryAsync<GetRoleDetailQuery, RoleDetailDto>(new GetRoleDetailQuery(id), cancellationToken);
        return Ok(ApiResponse<RoleDetailDto>.Ok(result));
    }

    [HttpGet("permissions-catalog")]
    [HasPermission(Permissions.Roles.View)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<PermissionGroupDto>>>> GetPermissionsCatalog(CancellationToken cancellationToken)
    {
        var result = await dispatcher.QueryAsync<GetPermissionCatalogQuery, IReadOnlyList<PermissionGroupDto>>(
            new GetPermissionCatalogQuery(), cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<PermissionGroupDto>>.Ok(result));
    }

    [HttpPost]
    [HasPermission(Permissions.Roles.Create)]
    public async Task<ActionResult<ApiResponse<RoleDetailDto>>> Create(
        [FromBody] CreateRoleCommand command,
        CancellationToken cancellationToken)
    {
        var result = await dispatcher.SendAsync<CreateRoleCommand, RoleDetailDto>(command, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, ApiResponse<RoleDetailDto>.Ok(result, "Role created successfully."));
    }

    [HttpPut("{id:guid}")]
    [HasPermission(Permissions.Roles.Edit)]
    public async Task<ActionResult<ApiResponse<RoleDetailDto>>> Update(
        Guid id,
        [FromBody] UpdateRoleRequest request,
        CancellationToken cancellationToken)
    {
        var result = await dispatcher.SendAsync<UpdateRoleCommand, RoleDetailDto>(
            new UpdateRoleCommand(id, request.Name, request.Description, request.AccentColor, request.IsDefault, request.DataScope),
            cancellationToken);
        return Ok(ApiResponse<RoleDetailDto>.Ok(result, "Role updated successfully."));
    }

    [HttpPut("{id:guid}/access")]
    [HasPermission(Permissions.Roles.ManagePermissions)]
    public async Task<ActionResult<ApiResponse<RoleDetailDto>>> UpdateAccess(
        Guid id,
        [FromBody] UpdateRoleAccessRequest request,
        CancellationToken cancellationToken)
    {
        var result = await dispatcher.SendAsync<UpdateRoleAccessCommand, RoleDetailDto>(
            new UpdateRoleAccessCommand(id, request.PermissionIds, request.MenuIds),
            cancellationToken);
        return Ok(ApiResponse<RoleDetailDto>.Ok(result, "Role permissions & menu access updated."));
    }

    [HttpDelete("{id:guid}")]
    [HasPermission(Permissions.Roles.Delete)]
    public async Task<ActionResult<ApiResponse<bool>>> Delete(Guid id, CancellationToken cancellationToken)
    {
        var result = await dispatcher.SendAsync<DeleteRoleCommand, bool>(new DeleteRoleCommand(id), cancellationToken);
        return Ok(ApiResponse<bool>.Ok(result, "Role deleted successfully."));
    }

    public sealed record UpdateRoleRequest(string Name, string? Description, string? AccentColor, bool IsDefault, string DataScope = "All");
    public sealed record UpdateRoleAccessRequest(IReadOnlyList<Guid> PermissionIds, IReadOnlyList<Guid> MenuIds);
}
