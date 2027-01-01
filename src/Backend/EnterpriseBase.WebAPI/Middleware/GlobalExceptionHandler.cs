using System.Diagnostics;
using EnterpriseBase.Application.Common.Models;
using EnterpriseBase.Domain.Exceptions;
using Microsoft.AspNetCore.Diagnostics;

namespace EnterpriseBase.WebAPI.Middleware;

public sealed class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var traceId = Activity.Current?.Id ?? httpContext.TraceIdentifier;

        if (exception is DomainException domainEx)
        {
            logger.LogWarning("Domain exception [{ErrorCode}] TraceId={TraceId}: {Message}", domainEx.ErrorCode, traceId, domainEx.Message);
            httpContext.Response.StatusCode = domainEx.StatusCode;

            var errors = domainEx is ValidationException valEx && valEx.Errors.Count > 0 ? valEx.Errors : null;
            await httpContext.Response.WriteAsJsonAsync(
                ApiResponse<object>.Fail(domainEx.Message, domainEx.ErrorCode, errors, traceId),
                cancellationToken);
            return true;
        }

        logger.LogError(exception, "Unhandled server exception. TraceId={TraceId}", traceId);
        httpContext.Response.StatusCode = StatusCodes.Status500InternalServerError;
        await httpContext.Response.WriteAsJsonAsync(
            ApiResponse<object>.Fail("An unexpected internal server error occurred.", "INTERNAL_ERROR", traceId: traceId),
            cancellationToken);

        return true;
    }
}
