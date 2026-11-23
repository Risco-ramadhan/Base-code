using EnterpriseBase.Application.Common.CQRS;
using EnterpriseBase.Application.Common.Interfaces;
using EnterpriseBase.Application.Common.Models;
using EnterpriseBase.Application.Features.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EnterpriseBase.WebAPI.Controllers;

[ApiController]
[Route("api/v1/auth")]
public sealed class AuthController(IDispatcher dispatcher, ICurrentUserService currentUser) : ControllerBase
{
    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<AuthResponse>>> Login(
        [FromBody] LoginCommand command,
        CancellationToken cancellationToken)
    {
        var result = await dispatcher.SendAsync<LoginCommand, AuthResponse>(command, cancellationToken);
        return Ok(ApiResponse<AuthResponse>.Ok(result, "Authenticated successfully."));
    }

    [HttpPost("refresh")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<AuthResponse>>> Refresh(
        [FromBody] RefreshTokenCommand command,
        CancellationToken cancellationToken)
    {
        var result = await dispatcher.SendAsync<RefreshTokenCommand, AuthResponse>(command, cancellationToken);
        return Ok(ApiResponse<AuthResponse>.Ok(result, "Token refreshed."));
    }

    [HttpPost("logout")]
    [Authorize]
    public async Task<ActionResult<ApiResponse<bool>>> Logout(CancellationToken cancellationToken)
    {
        if (currentUser.UserId is null) return Unauthorized();
        var result = await dispatcher.SendAsync<LogoutCommand, bool>(new LogoutCommand(currentUser.UserId.Value), cancellationToken);
        return Ok(ApiResponse<bool>.Ok(result, "Logged out successfully."));
    }

    [HttpGet("me")]
    [Authorize]
    public async Task<ActionResult<ApiResponse<CurrentUserSessionDto>>> Me(CancellationToken cancellationToken)
    {
        if (currentUser.UserId is null) return Unauthorized();
        var result = await dispatcher.QueryAsync<GetCurrentUserQuery, CurrentUserSessionDto>(
            new GetCurrentUserQuery(currentUser.UserId.Value), cancellationToken);
        return Ok(ApiResponse<CurrentUserSessionDto>.Ok(result));
    }
}
