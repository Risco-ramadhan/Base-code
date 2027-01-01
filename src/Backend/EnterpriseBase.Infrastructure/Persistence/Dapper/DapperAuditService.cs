using System.Data;
using System.Text.Json;
using Dapper;
using EnterpriseBase.Application.Common.Interfaces;
using EnterpriseBase.Domain.Constants;

namespace EnterpriseBase.Infrastructure.Persistence.Dapper;

public interface IDapperAuditService
{
    string CurrentActor { get; }

    Task WriteCreateAsync(
        IDbConnection conn,
        IDbTransaction? tx,
        string entityName,
        object entityId,
        object newState,
        CancellationToken ct = default);

    Task WriteUpdateAsync(
        IDbConnection conn,
        IDbTransaction? tx,
        string entityName,
        object entityId,
        object oldState,
        object newState,
        CancellationToken ct = default);

    Task WriteSoftDeleteAsync(
        IDbConnection conn,
        IDbTransaction? tx,
        string entityName,
        object entityId,
        object oldState,
        CancellationToken ct = default);

    Task WriteEventAsync(
        IDbConnection conn,
        IDbTransaction? tx,
        string action,
        string entityName,
        object entityId,
        string? actorName,
        Dictionary<string, object?>? details = null,
        CancellationToken ct = default);
}

/// <summary>
/// Explicit Dapper Audit Trail service replacing EF Core's AuditableEntityInterceptor.
/// Respects ClientModules.AuditTrail and strips sensitive fields before serializing JSON diffs.
/// </summary>
public sealed class DapperAuditService(
    ICurrentUserService currentUser,
    IClientContext clientContext) : IDapperAuditService
{
    private static readonly HashSet<string> SensitiveProperties = new(StringComparer.OrdinalIgnoreCase)
    {
        "PasswordHash",
        "RefreshToken",
        "RefreshTokenExpiryTime"
    };

    public string CurrentActor => currentUser.Username ?? "SYSTEM";

    public Task WriteCreateAsync(
        IDbConnection conn,
        IDbTransaction? tx,
        string entityName,
        object entityId,
        object newState,
        CancellationToken ct = default)
    {
        if (!clientContext.IsModuleEnabled(ClientModules.AuditTrail))
            return Task.CompletedTask;

        var newDict = ExtractProperties(newState);
        return InsertLogAsync(conn, tx, "CREATE", entityName, entityId, null, newDict, null, ct);
    }

    public Task WriteUpdateAsync(
        IDbConnection conn,
        IDbTransaction? tx,
        string entityName,
        object entityId,
        object oldState,
        object newState,
        CancellationToken ct = default)
    {
        if (!clientContext.IsModuleEnabled(ClientModules.AuditTrail))
            return Task.CompletedTask;

        var oldMap = ExtractProperties(oldState);
        var newMap = ExtractProperties(newState);

        var oldDiff = new Dictionary<string, object?>();
        var newDiff = new Dictionary<string, object?>();
        var affected = new List<string>();

        foreach (var key in newMap.Keys.Union(oldMap.Keys))
        {
            oldMap.TryGetValue(key, out var oldVal);
            newMap.TryGetValue(key, out var newVal);
            if (!Equals(oldVal?.ToString(), newVal?.ToString()) && !Equals(oldVal, newVal))
            {
                affected.Add(key);
                oldDiff[key] = oldVal;
                newDiff[key] = newVal;
            }
        }

        if (affected.Count == 0)
            return Task.CompletedTask;

        return InsertLogAsync(conn, tx, "UPDATE", entityName, entityId, oldDiff, newDiff, affected, ct);
    }

    public Task WriteSoftDeleteAsync(
        IDbConnection conn,
        IDbTransaction? tx,
        string entityName,
        object entityId,
        object oldState,
        CancellationToken ct = default)
    {
        if (!clientContext.IsModuleEnabled(ClientModules.AuditTrail))
            return Task.CompletedTask;

        var oldMap = ExtractProperties(oldState);
        var newDiff = new Dictionary<string, object?> { ["IsDeleted"] = true };
        return InsertLogAsync(conn, tx, "SOFT_DELETE", entityName, entityId, oldMap, newDiff, ["IsDeleted"], ct);
    }

    public Task WriteEventAsync(
        IDbConnection conn,
        IDbTransaction? tx,
        string action,
        string entityName,
        object entityId,
        string? actorName,
        Dictionary<string, object?>? details = null,
        CancellationToken ct = default)
    {
        if (!clientContext.IsModuleEnabled(ClientModules.AuditTrail))
            return Task.CompletedTask;

        var safeDetails = details is null ? null : ExtractProperties(details);
        return InsertLogAsync(conn, tx, action, entityName, entityId, null, safeDetails, null, ct, actorName);
    }

    private async Task InsertLogAsync(
        IDbConnection conn,
        IDbTransaction? tx,
        string action,
        string entityName,
        object entityId,
        Dictionary<string, object?>? oldValues,
        Dictionary<string, object?>? newValues,
        List<string>? affectedColumns,
        CancellationToken ct,
        string? actorOverride = null)
    {
        const string sql = """
            INSERT INTO AuditLogs
                (Id, ClientCode, UserId, UserName, Action, EntityName, EntityId,
                 OldValues, NewValues, AffectedColumns, IpAddress, CreatedAt)
            VALUES
                (@Id, @ClientCode, @UserId, @UserName, @Action, @EntityName, @EntityId,
                 @OldValues, @NewValues, @AffectedColumns, @IpAddress, @CreatedAt);
            """;

        await conn.ExecuteAsync(new CommandDefinition(
            sql,
            new
            {
                Id = Guid.NewGuid(),
                ClientCode = clientContext.ClientCode,
                currentUser.UserId,
                UserName = string.IsNullOrWhiteSpace(actorOverride) ? CurrentActor : actorOverride,
                Action = action,
                EntityName = entityName,
                EntityId = entityId.ToString() ?? string.Empty,
                OldValues = oldValues is { Count: > 0 } ? JsonSerializer.Serialize(oldValues) : null,
                NewValues = newValues is { Count: > 0 } ? JsonSerializer.Serialize(newValues) : null,
                AffectedColumns = affectedColumns is { Count: > 0 } ? string.Join(", ", affectedColumns) : null,
                currentUser.IpAddress,
                CreatedAt = DateTime.UtcNow
            },
            tx,
            cancellationToken: ct));
    }

    private static Dictionary<string, object?> ExtractProperties(object source)
    {
        if (source is IDictionary<string, object?> dict)
        {
            return dict
                .Where(kv => !SensitiveProperties.Contains(kv.Key))
                .ToDictionary(kv => kv.Key, kv => kv.Value);
        }

        var result = new Dictionary<string, object?>();
        foreach (var prop in source.GetType().GetProperties())
        {
            if (SensitiveProperties.Contains(prop.Name))
                continue;
            if (!prop.CanRead)
                continue;

            var type = prop.PropertyType;
            var underlying = Nullable.GetUnderlyingType(type) ?? type;
            if (underlying.IsPrimitive || underlying.IsEnum || underlying == typeof(string) ||
                underlying == typeof(Guid) || underlying == typeof(decimal) ||
                underlying == typeof(DateTime) || underlying == typeof(DateTimeOffset) ||
                underlying == typeof(DateOnly))
            {
                result[prop.Name] = prop.GetValue(source);
            }
        }
        return result;
    }
}
