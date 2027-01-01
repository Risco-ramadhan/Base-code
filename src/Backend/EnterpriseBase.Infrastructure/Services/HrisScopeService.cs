using System.Data;
using System.Globalization;
using System.Text.Json;
using Dapper;
using EnterpriseBase.Application.Common.Interfaces;
using EnterpriseBase.Domain.Constants;
using EnterpriseBase.Domain.Entities;
using EnterpriseBase.Domain.Exceptions;

namespace EnterpriseBase.Infrastructure.Services;

public sealed record HrisDataScopeContext(
    Guid UserId,
    string EffectiveScope,
    bool IsSuperAdmin,
    bool CanViewSensitive,
    Guid? EmployeeId,
    Guid? LegalEntityId,
    string? OrgUnitHierarchyPath);

/// <summary>
/// Resolves HRIS Row-Level Data Scope (All, LegalEntity, OrgUnitSubtree, DirectReports, SelfOnly),
/// masks sensitive PII without ViewSensitive permission, and validates typed Custom Field JSON.
/// </summary>
public sealed class HrisScopeService(ICurrentUserService currentUser)
{
    public bool HasPermission(string permissionCode) => currentUser.HasPermission(permissionCode);
    private static readonly Dictionary<string, int> ScopePrecedence = new(StringComparer.OrdinalIgnoreCase)
    {
        [RoleDataScopes.SelfOnly] = 1,
        [RoleDataScopes.DirectReports] = 2,
        [RoleDataScopes.OrgUnitSubtree] = 3,
        [RoleDataScopes.LegalEntity] = 4,
        [RoleDataScopes.All] = 5
    };

    public async Task<HrisDataScopeContext> ResolveScopeAsync(
        IDbConnection conn,
        IDbTransaction? tx = null,
        CancellationToken ct = default)
    {
        if (currentUser.UserId is null)
            throw new UnauthorizedException("Authentication is required.");

        var userId = currentUser.UserId.Value;

        var roles = (await conn.QueryAsync<(string Code, string? DataScope)>(new CommandDefinition("""
            SELECT r.Code, r.DataScope
            FROM AppUserRoles ur
            INNER JOIN AppRoles r ON r.Id = ur.RoleId
            WHERE ur.UserId = @UserId AND r.IsDeleted = 0;
            """,
            new { UserId = userId }, tx, cancellationToken: ct))).ToList();

        var isSuperAdmin = roles.Any(r => r.Code.Equals("SUPER_ADMIN", StringComparison.OrdinalIgnoreCase));

        var effectiveScope = isSuperAdmin
            ? RoleDataScopes.All
            : roles
                .Select(r => string.IsNullOrWhiteSpace(r.DataScope) ? RoleDataScopes.SelfOnly : r.DataScope)
                .OrderByDescending(s => ScopePrecedence.GetValueOrDefault(s, 1))
                .FirstOrDefault() ?? RoleDataScopes.SelfOnly;

        var canViewSensitive = isSuperAdmin || currentUser.HasPermission(Permissions.Hris.EmployeesViewSensitive);

        var empContext = await conn.QueryFirstOrDefaultAsync<(Guid EmployeeId, Guid? LegalEntityId, string? HierarchyPath)>(
            new CommandDefinition("""
                SELECT e.Id AS EmployeeId, a.LegalEntityId, o.HierarchyPath
                FROM HrisEmployees e
                LEFT JOIN HrisEmployeeAssignments a
                    ON a.EmployeeId = e.Id AND a.EffectiveTo IS NULL AND a.IsDeleted = 0
                LEFT JOIN HrisOrgUnits o
                    ON o.Id = a.OrgUnitId AND o.IsDeleted = 0
                WHERE e.UserId = @UserId AND e.IsDeleted = 0;
                """,
                new { UserId = userId }, tx, cancellationToken: ct));

        return new HrisDataScopeContext(
            userId,
            effectiveScope,
            isSuperAdmin,
            canViewSensitive,
            empContext.EmployeeId == Guid.Empty ? null : empContext.EmployeeId,
            empContext.LegalEntityId,
            empContext.HierarchyPath);
    }

    public bool CanAccessEmployee(
        HrisDataScopeContext scope,
        Guid targetEmployeeId,
        Guid? targetLegalEntityId,
        string? targetHierarchyPath,
        Guid? targetDirectManagerId,
        Guid? targetMatrixManagerId)
    {
        if (scope.IsSuperAdmin || scope.EffectiveScope.Equals(RoleDataScopes.All, StringComparison.OrdinalIgnoreCase))
            return true;

        if (scope.EmployeeId.HasValue && scope.EmployeeId.Value == targetEmployeeId)
            return true;

        if (scope.EffectiveScope.Equals(RoleDataScopes.LegalEntity, StringComparison.OrdinalIgnoreCase))
            return scope.LegalEntityId.HasValue && scope.LegalEntityId == targetLegalEntityId;

        if (scope.EffectiveScope.Equals(RoleDataScopes.OrgUnitSubtree, StringComparison.OrdinalIgnoreCase))
        {
            if (string.IsNullOrWhiteSpace(scope.OrgUnitHierarchyPath) || string.IsNullOrWhiteSpace(targetHierarchyPath))
                return false;
            return targetHierarchyPath.StartsWith(scope.OrgUnitHierarchyPath, StringComparison.OrdinalIgnoreCase);
        }

        if (scope.EffectiveScope.Equals(RoleDataScopes.DirectReports, StringComparison.OrdinalIgnoreCase))
        {
            if (!scope.EmployeeId.HasValue)
                return false;
            return targetDirectManagerId == scope.EmployeeId.Value || targetMatrixManagerId == scope.EmployeeId.Value;
        }

        return false; // SelfOnly already checked above
    }

    public static string? MaskSensitive(string? value, bool canViewSensitive)
    {
        if (string.IsNullOrWhiteSpace(value) || canViewSensitive)
            return value;

        var trimmed = value.Trim();
        if (trimmed.Length <= 4)
            return new string('•', trimmed.Length);

        var visibleTail = trimmed[^4..];
        var visibleHead = trimmed.Length >= 8 ? trimmed[..2] : string.Empty;
        var maskLen = Math.Max(4, trimmed.Length - visibleHead.Length - visibleTail.Length);
        return $"{visibleHead}{new string('•', maskLen)}{visibleTail}";
    }

    public async Task<string?> ValidateAndSerializeCustomAttributesAsync(
        IDbConnection conn,
        IDbTransaction? tx,
        string entityType,
        Dictionary<string, object?>? attributes,
        CancellationToken ct = default)
    {
        var defs = (await conn.QueryAsync<HrisCustomFieldDefinition>(new CommandDefinition("""
            SELECT * FROM HrisCustomFieldDefinitions
            WHERE EntityType = @EntityType AND IsActive = 1 AND IsDeleted = 0
            ORDER BY SortOrder ASC, Label ASC;
            """,
            new { EntityType = entityType }, tx, cancellationToken: ct))).ToList();

        var input = attributes is null
            ? new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase)
            : new Dictionary<string, object?>(attributes, StringComparer.OrdinalIgnoreCase);

        var errors = new Dictionary<string, string[]>();
        var cleaned = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);

        foreach (var def in defs)
        {
            input.TryGetValue(def.FieldKey, out var rawVal);
            var normalized = UnwrapJsonValue(rawVal);

            var isEmpty = normalized is null || (normalized is string s && string.IsNullOrWhiteSpace(s));
            if (isEmpty)
            {
                if (def.IsRequired)
                    errors[def.FieldKey] = [$"{def.Label} is required."];
                continue;
            }

            switch (def.DataType.ToLowerInvariant())
            {
                case "number":
                    if (normalized is decimal or double or float or int or long)
                    {
                        cleaned[def.FieldKey] = Convert.ToDecimal(normalized, CultureInfo.InvariantCulture);
                    }
                    else if (decimal.TryParse(normalized!.ToString(), NumberStyles.Any, CultureInfo.InvariantCulture, out var dec))
                    {
                        cleaned[def.FieldKey] = dec;
                    }
                    else
                    {
                        errors[def.FieldKey] = [$"{def.Label} must be a valid number."];
                    }
                    break;

                case "boolean":
                    if (normalized is bool b)
                    {
                        cleaned[def.FieldKey] = b;
                    }
                    else if (bool.TryParse(normalized!.ToString(), out var parsedBool))
                    {
                        cleaned[def.FieldKey] = parsedBool;
                    }
                    else
                    {
                        errors[def.FieldKey] = [$"{def.Label} must be true or false."];
                    }
                    break;

                case "date":
                    if (DateOnly.TryParse(normalized!.ToString(), CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
                    {
                        cleaned[def.FieldKey] = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                    }
                    else
                    {
                        errors[def.FieldKey] = [$"{def.Label} must be a valid date (yyyy-MM-dd)."];
                    }
                    break;

                case "select":
                    var strVal = normalized!.ToString()!.Trim();
                    var options = ParseOptions(def.OptionsJson);
                    if (options.Count > 0 && !options.Contains(strVal, StringComparer.OrdinalIgnoreCase))
                    {
                        errors[def.FieldKey] = [$"{def.Label} must be one of: {string.Join(", ", options)}."];
                    }
                    else
                    {
                        cleaned[def.FieldKey] = strVal;
                    }
                    break;

                default: // Text
                    cleaned[def.FieldKey] = normalized!.ToString()!.Trim();
                    break;
            }
        }

        if (errors.Count > 0)
            throw new ValidationException("Custom field validation failed.", errors);

        return cleaned.Count == 0 ? null : JsonSerializer.Serialize(cleaned);
    }

    public static Dictionary<string, object?> ParseCustomAttributes(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return new Dictionary<string, object?>();

        try
        {
            var raw = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(json);
            if (raw is null) return new Dictionary<string, object?>();
            return raw.ToDictionary(kv => kv.Key, kv => UnwrapJsonValue(kv.Value));
        }
        catch
        {
            return new Dictionary<string, object?>();
        }
    }

    public static IReadOnlyList<string> ParseOptions(string? optionsJson)
    {
        if (string.IsNullOrWhiteSpace(optionsJson))
            return [];
        try
        {
            return JsonSerializer.Deserialize<List<string>>(optionsJson) ?? [];
        }
        catch
        {
            return [];
        }
    }

    private static object? UnwrapJsonValue(object? val)
    {
        if (val is not JsonElement el)
            return val;

        return el.ValueKind switch
        {
            JsonValueKind.String => el.GetString(),
            JsonValueKind.Number => el.TryGetDecimal(out var d) ? d : el.GetDouble(),
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            JsonValueKind.Null or JsonValueKind.Undefined => null,
            _ => el.ToString()
        };
    }
}
