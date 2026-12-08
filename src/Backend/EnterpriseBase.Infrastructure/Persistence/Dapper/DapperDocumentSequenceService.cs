using System.Data;
using Dapper;

namespace EnterpriseBase.Infrastructure.Persistence.Dapper;

public interface IDapperDocumentSequenceService
{
    Task<string> NextAsync(
        string sequenceKey,
        string prefix,
        IDbConnection connection,
        IDbTransaction? transaction = null,
        CancellationToken ct = default);
}

public sealed class DapperDocumentSequenceService : IDapperDocumentSequenceService
{
    public async Task<string> NextAsync(
        string sequenceKey,
        string prefix,
        IDbConnection connection,
        IDbTransaction? transaction = null,
        CancellationToken ct = default)
    {
        var period = DateTime.UtcNow.ToString("yyyyMM");
        var normalizedKey = $"{sequenceKey.ToUpperInvariant()}_{period}";

        const string sql = """
            SET NOCOUNT ON;
            IF NOT EXISTS (SELECT 1 FROM dbo.MI_DocumentSequences WITH (UPDLOCK, HOLDLOCK) WHERE SequenceKey = @SequenceKey)
            BEGIN
                INSERT INTO dbo.MI_DocumentSequences (SequenceKey, Prefix, Period, CurrentValue, UpdatedAt)
                VALUES (@SequenceKey, @Prefix, @Period, 1, SYSUTCDATETIME());
                SELECT CAST(1 AS INT);
            END
            ELSE
            BEGIN
                UPDATE dbo.MI_DocumentSequences
                SET CurrentValue = CurrentValue + 1,
                    UpdatedAt = SYSUTCDATETIME()
                OUTPUT INSERTED.CurrentValue
                WHERE SequenceKey = @SequenceKey;
            END
            """;

        var nextVal = await connection.ExecuteScalarAsync<int>(
            new CommandDefinition(
                sql,
                new { SequenceKey = normalizedKey, Prefix = prefix.ToUpperInvariant(), Period = period },
                transaction,
                cancellationToken: ct));

        return $"{prefix.ToUpperInvariant()}-{period}-{nextVal:D4}";
    }
}
