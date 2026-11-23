namespace EnterpriseBase.Domain.Exceptions;

public abstract class DomainException(string message, int statusCode, string errorCode) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
    public string ErrorCode { get; } = errorCode;
}

public sealed class NotFoundException(string message) : DomainException(message, 404, "NOT_FOUND");
public sealed class ConflictException(string message) : DomainException(message, 409, "CONFLICT");
public sealed class ForbiddenException(string message) : DomainException(message, 403, "FORBIDDEN");
public sealed class UnauthorizedException(string message) : DomainException(message, 401, "UNAUTHORIZED");
public sealed class ValidationException(string message, Dictionary<string, string[]>? errors = null)
    : DomainException(message, 400, "VALIDATION_ERROR")
{
    public Dictionary<string, string[]> Errors { get; } = errors ?? [];
}
