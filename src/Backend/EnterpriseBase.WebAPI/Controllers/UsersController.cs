using EnterpriseBase.Application.Common.CQRS;
using EnterpriseBase.Application.Common.Models;
using EnterpriseBase.Application.Features.Users;
using EnterpriseBase.Domain.Constants;
using EnterpriseBase.WebAPI.Security;
using Microsoft.AspNetCore.Mvc;

namespace EnterpriseBase.WebAPI.Controllers;

[ApiController]
[Route("api/v1/users")]
[RequiresClientModule(ClientModules.UserManagement)]
public sealed class UsersController(IDispatcher dispatcher) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.Users.View)]
    public async Task<ActionResult<ApiResponse<PagedResponse<UserListItemDto>>>> GetUsers(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        [FromQuery] string? search = null,
        [FromQuery] Guid? roleId = null,
        [FromQuery] bool? isActive = null,
        CancellationToken cancellationToken = default)
    {
        var result = await dispatcher.QueryAsync<GetUsersQuery, PagedResponse<UserListItemDto>>(
            new GetUsersQuery(page, pageSize, search, roleId, isActive), cancellationToken);
        return Ok(ApiResponse<PagedResponse<UserListItemDto>>.Ok(result));
    }

    [HttpGet("{id:guid}")]
    [HasPermission(Permissions.Users.View)]
    public async Task<ActionResult<ApiResponse<UserListItemDto>>> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await dispatcher.QueryAsync<GetUserByIdQuery, UserListItemDto>(new GetUserByIdQuery(id), cancellationToken);
        return Ok(ApiResponse<UserListItemDto>.Ok(result));
    }

    [HttpPost]
    [HasPermission(Permissions.Users.Create)]
    public async Task<ActionResult<ApiResponse<UserListItemDto>>> Create(
        [FromBody] CreateUserCommand command,
        CancellationToken cancellationToken)
    {
        var result = await dispatcher.SendAsync<CreateUserCommand, UserListItemDto>(command, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, ApiResponse<UserListItemDto>.Ok(result, "User created successfully."));
    }

    [HttpPut("{id:guid}")]
    [HasPermission(Permissions.Users.Edit)]
    public async Task<ActionResult<ApiResponse<UserListItemDto>>> Update(
        Guid id,
        [FromBody] UpdateUserRequest request,
        CancellationToken cancellationToken)
    {
        var command = new UpdateUserCommand(
            id,
            request.Email,
            request.FullName,
            request.JobTitle,
            request.PhoneNumber,
            request.IsActive,
            request.NewPassword,
            request.RoleIds);
        var result = await dispatcher.SendAsync<UpdateUserCommand, UserListItemDto>(command, cancellationToken);
        return Ok(ApiResponse<UserListItemDto>.Ok(result, "User updated successfully."));
    }

    [HttpPatch("{id:guid}/status")]
    [HasPermission(Permissions.Users.Edit)]
    public async Task<ActionResult<ApiResponse<UserListItemDto>>> ToggleStatus(
        Guid id,
        [FromBody] ToggleStatusRequest request,
        CancellationToken cancellationToken)
    {
        var result = await dispatcher.SendAsync<ToggleUserStatusCommand, UserListItemDto>(
            new ToggleUserStatusCommand(id, request.IsActive), cancellationToken);
        return Ok(ApiResponse<UserListItemDto>.Ok(result, "User status updated."));
    }

    [HttpDelete("{id:guid}")]
    [HasPermission(Permissions.Users.Delete)]
    public async Task<ActionResult<ApiResponse<bool>>> Delete(Guid id, CancellationToken cancellationToken)
    {
        var result = await dispatcher.SendAsync<DeleteUserCommand, bool>(new DeleteUserCommand(id), cancellationToken);
        return Ok(ApiResponse<bool>.Ok(result, "User deleted successfully."));
    }

    public sealed record UpdateUserRequest(
        string Email,
        string FullName,
        string? JobTitle,
        string? PhoneNumber,
        bool IsActive,
        string? NewPassword,
        IReadOnlyList<Guid> RoleIds);

    public sealed record ToggleStatusRequest(bool IsActive);
}
