using EnterpriseBase.Application.Common.Interfaces;
using EnterpriseBase.Application.Common.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Options;

namespace EnterpriseBase.WebAPI.Security;

public sealed class HasPermissionAttribute(string permission) : AuthorizeAttribute(PolicyPrefix + permission)
{
    public const string PolicyPrefix = "PERM:";
}

public sealed record PermissionRequirement(string Permission) : IAuthorizationRequirement;

public sealed class PermissionAuthorizationHandler : AuthorizationHandler<PermissionRequirement>
{
    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        PermissionRequirement requirement)
    {
        if (context.User.Identity?.IsAuthenticated != true)
            return Task.CompletedTask;

        var isSuperAdmin = context.User.IsInRole("Super Administrator") ||
                           context.User.IsInRole("SUPER_ADMIN");

        if (isSuperAdmin || context.User.Claims.Any(c =>
                c.Type == "permission" &&
                c.Value.Equals(requirement.Permission, StringComparison.OrdinalIgnoreCase)))
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }
}

public sealed class PermissionPolicyProvider(IOptions<AuthorizationOptions> options)
    : DefaultAuthorizationPolicyProvider(options)
{
    public override async Task<AuthorizationPolicy?> GetPolicyAsync(string policyName)
    {
        if (policyName.StartsWith(HasPermissionAttribute.PolicyPrefix, StringComparison.OrdinalIgnoreCase))
        {
            var permission = policyName[HasPermissionAttribute.PolicyPrefix.Length..];
            var policy = new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .AddRequirements(new PermissionRequirement(permission))
                .Build();
            return policy;
        }

        return await base.GetPolicyAsync(policyName);
    }
}

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class RequiresClientModuleAttribute(string moduleName) : Attribute, IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var clientContext = context.HttpContext.RequestServices.GetRequiredService<IClientContext>();
        if (!clientContext.IsModuleEnabled(moduleName))
        {
            context.Result = new ObjectResult(ApiResponse<object>.Fail(
                $"Module '{moduleName}' is disabled for client '{clientContext.ClientCode}'.",
                "MODULE_DISABLED"))
            {
                StatusCode = StatusCodes.Status403Forbidden
            };
            return;
        }

        await next();
    }
}

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class RequiresClientCodeAttribute(params string[] allowedClientCodes) : Attribute, IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var clientContext = context.HttpContext.RequestServices.GetRequiredService<IClientContext>();
        if (!allowedClientCodes.Contains(clientContext.ClientCode, StringComparer.OrdinalIgnoreCase))
        {
            context.Result = new ObjectResult(ApiResponse<object>.Fail(
                $"Endpoint is not enabled for client '{clientContext.ClientCode}'.",
                "CLIENT_ENDPOINT_UNAVAILABLE"))
            {
                StatusCode = StatusCodes.Status404NotFound
            };
            return;
        }

        await next();
    }
}
