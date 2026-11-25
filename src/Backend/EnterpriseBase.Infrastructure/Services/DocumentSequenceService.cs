using EnterpriseBase.Domain.Entities.ProductMi;
using EnterpriseBase.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EnterpriseBase.Infrastructure.Services;

/// <summary>
/// Concurrency-safe document number generator replacing fragile MAX(PK)+1 queries.
/// </summary>
public sealed class DocumentSequenceService(AppDbContext dbContext)
{
    public async Task<string> NextAsync(string moduleCode, string prefix, DateTime? utcNow = null, CancellationToken ct = default)
    {
        var periodKey = (utcNow ?? DateTime.UtcNow).ToString("yyyyMM");

        for (var attempt = 0; attempt < 5; attempt++)
        {
            var seq = await dbContext.DocumentSequences
                .FirstOrDefaultAsync(x => x.ModuleCode == moduleCode && x.PeriodKey == periodKey, ct);

            if (seq is null)
            {
                seq = new DocumentSequence
                {
                    Id = Guid.NewGuid(),
                    ModuleCode = moduleCode,
                    Prefix = prefix,
                    PeriodKey = periodKey,
                    LastNumber = 1
                };
                dbContext.DocumentSequences.Add(seq);
            }
            else
            {
                seq.LastNumber += 1;
            }

            try
            {
                await dbContext.SaveChangesAsync(ct);
                return $"{prefix}-{periodKey}-{seq.LastNumber:D4}";
            }
            catch (DbUpdateConcurrencyException) when (attempt < 4)
            {
                dbContext.Entry(seq).State = EntityState.Detached;
            }
            catch (DbUpdateException) when (attempt < 4)
            {
                dbContext.Entry(seq).State = EntityState.Detached;
            }
        }

        // Fallback unique timestamped code if extreme contention persists
        return $"{prefix}-{periodKey}-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}";
    }
}
