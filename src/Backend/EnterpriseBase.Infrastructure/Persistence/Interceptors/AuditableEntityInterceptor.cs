using System.Text.Json;
using EnterpriseBase.Application.Common.Interfaces;
using EnterpriseBase.Domain.Common;
using EnterpriseBase.Domain.Constants;
using EnterpriseBase.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace EnterpriseBase.Infrastructure.Persistence.Interceptors;

public sealed class AuditableEntityInterceptor(
    ICurrentUserService currentUser,
    IClientContext clientContext) : SaveChangesInterceptor
{
    private static readonly HashSet<string> SensitiveProperties = new(StringComparer.OrdinalIgnoreCase)
    {
        "PasswordHash",
        "RefreshToken",
        "RefreshTokenExpiryTime"
    };

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        if (eventData.Context is not null)
        {
            ApplyAuditMetadataAndLogs(eventData.Context);
        }

        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    public override InterceptionResult<int> SavingChanges(
        DbContextEventData eventData,
        InterceptionResult<int> result)
    {
        if (eventData.Context is not null)
        {
            ApplyAuditMetadataAndLogs(eventData.Context);
        }

        return base.SavingChanges(eventData, result);
    }

    private void ApplyAuditMetadataAndLogs(DbContext context)
    {
        var now = DateTime.UtcNow;
        var actor = currentUser.Username ?? "SYSTEM";
        var auditEnabled = clientContext.IsModuleEnabled(ClientModules.AuditTrail);
        var auditLogs = new List<AuditLog>();

        foreach (var entry in context.ChangeTracker.Entries().ToList())
        {
            if (entry.Entity is AuditLog || entry.State is EntityState.Detached or EntityState.Unchanged)
                continue;

            if (entry.Entity is AuditableEntity<Guid> auditable)
            {
                if (entry.State == EntityState.Added)
                {
                    if (auditable.Id == Guid.Empty) auditable.Id = Guid.NewGuid();
                    auditable.CreatedAt = now;
                    auditable.CreatedBy ??= actor;
                }
                else if (entry.State == EntityState.Modified)
                {
                    auditable.UpdatedAt = now;
                    auditable.UpdatedBy = actor;
                }
                else if (entry.State == EntityState.Deleted)
                {
                    entry.State = EntityState.Modified;
                    auditable.IsDeleted = true;
                    auditable.DeletedAt = now;
                    auditable.DeletedBy = actor;
                }
            }

            if (!auditEnabled)
                continue;

            // Avoid excessive audit noise for pure join tables during initial seeding when unauthenticated
            if (!currentUser.IsAuthenticated && entry.Entity is UserRole or RolePermission or RoleMenu)
                continue;

            var entityName = entry.Entity.GetType().Name;
            var primaryKey = string.Join(",", entry.Properties
                .Where(p => p.Metadata.IsPrimaryKey())
                .Select(p => $"{p.CurrentValue}"));

            var oldValues = new Dictionary<string, object?>();
            var newValues = new Dictionary<string, object?>();
            var affectedColumns = new List<string>();

            var action = entry.State switch
            {
                EntityState.Added => "CREATE",
                EntityState.Deleted => "DELETE",
                EntityState.Modified when entry.Entity is ISoftDelete { IsDeleted: true } &&
                                          entry.Property(nameof(ISoftDelete.IsDeleted)).IsModified => "SOFT_DELETE",
                EntityState.Modified => "UPDATE",
                _ => "UNKNOWN"
            };

            foreach (var prop in entry.Properties)
            {
                var propName = prop.Metadata.Name;
                if (SensitiveProperties.Contains(propName))
                    continue;

                switch (entry.State)
                {
                    case EntityState.Added:
                        newValues[propName] = prop.CurrentValue;
                        break;
                    case EntityState.Deleted:
                        oldValues[propName] = prop.OriginalValue;
                        break;
                    case EntityState.Modified:
                        if (prop.IsModified && !Equals(prop.OriginalValue, prop.CurrentValue))
                        {
                            affectedColumns.Add(propName);
                            oldValues[propName] = prop.OriginalValue;
                            newValues[propName] = prop.CurrentValue;
                        }
                        break;
                }
            }

            if (entry.State == EntityState.Modified && affectedColumns.Count == 0)
                continue;

            auditLogs.Add(new AuditLog
            {
                Id = Guid.NewGuid(),
                ClientCode = clientContext.ClientCode,
                UserId = currentUser.UserId,
                UserName = actor,
                Action = action,
                EntityName = entityName,
                EntityId = primaryKey,
                OldValues = oldValues.Count > 0 ? JsonSerializer.Serialize(oldValues) : null,
                NewValues = newValues.Count > 0 ? JsonSerializer.Serialize(newValues) : null,
                AffectedColumns = affectedColumns.Count > 0 ? string.Join(", ", affectedColumns) : null,
                IpAddress = currentUser.IpAddress,
                CreatedAt = now
            });
        }

        if (auditLogs.Count > 0)
        {
            context.Set<AuditLog>().AddRange(auditLogs);
        }
    }
}
