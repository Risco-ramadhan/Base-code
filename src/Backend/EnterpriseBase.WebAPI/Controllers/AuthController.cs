using EnterpriseBase.Application.Common.CQRS;
using EnterpriseBase.Application.Common.Interfaces;
using EnterpriseBase.Application.Common.Models;
using EnterpriseBase.Application.Common.Settings;
using EnterpriseBase.Application.Features.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace EnterpriseBase.WebAPI.Controllers;

[ApiController]
[Route("api/v1/auth")]
public sealed class AuthController(
    IDispatcher dispatcher,
    ICurrentUserService currentUser,
    IOptions<JwtSettings> jwtOptions) : ControllerBase
{
    public const string RefreshTokenCookieName = "eb_refresh_token";

    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<ActionResult<ApiResponse<AuthResponse>>> Login(
        [FromBody] LoginCommand command,
        CancellationToken cancellationToken)
    {
        var result = await dispatcher.SendAsync<LoginCommand, AuthResponse>(command, cancellationToken);
        SetRefreshTokenCookie(result.RefreshToken);
        return Ok(ApiResponse<AuthResponse>.Ok(result, "Authenticated successfully."));
    }

    [HttpPost("refresh")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<ActionResult<ApiResponse<AuthResponse>>> Refresh(
        [FromBody] RefreshTokenRequest? request,
        CancellationToken cancellationToken)
    {
        var token = Request.Cookies.TryGetValue(RefreshTokenCookieName, out var cookieToken) &&
                    !string.IsNullOrWhiteSpace(cookieToken)
            ? cookieToken
            : request?.RefreshToken;

        var result = await dispatcher.SendAsync<RefreshTokenCommand, AuthResponse>(
            new RefreshTokenCommand(token ?? string.Empty), cancellationToken);
        SetRefreshTokenCookie(result.RefreshToken);
        return Ok(ApiResponse<AuthResponse>.Ok(result, "Token refreshed."));
    }

    [HttpPost("logout")]
    [Authorize]
    public async Task<ActionResult<ApiResponse<bool>>> Logout(CancellationToken cancellationToken)
    {
        if (currentUser.UserId is null) return Unauthorized();
        var result = await dispatcher.SendAsync<LogoutCommand, bool>(new LogoutCommand(currentUser.UserId.Value), cancellationToken);
        Response.Cookies.Delete(RefreshTokenCookieName, BuildCookieOptions(expiresUtc: DateTimeOffset.UtcNow.AddDays(-1)));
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

    private void SetRefreshTokenCookie(string refreshToken)
    {
        var expires = DateTimeOffset.UtcNow.AddDays(jwtOptions.Value.RefreshTokenExpirationDays);
        Response.Cookies.Append(RefreshTokenCookieName, refreshToken, BuildCookieOptions(expires));
    }

    private CookieOptions BuildCookieOptions(DateTimeOffset expiresUtc) => new()
    {
        HttpOnly = true,
        Secure = Request.IsHttps,
        SameSite = SameSiteMode.Lax,
        Path = "/api/v1/auth",
        Expires = expiresUtc
    };

    public sealed record RefreshTokenRequest(string? RefreshToken = null);
}
