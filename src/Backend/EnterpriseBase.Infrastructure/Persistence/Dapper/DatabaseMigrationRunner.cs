using System.Reflection;
using Dapper;
using DbUp;
using DbUp.Engine.Output;
using Microsoft.Extensions.Logging;

namespace EnterpriseBase.Infrastructure.Persistence.Dapper;

/// <summary>
/// Executes embedded SQL schema migrations via DbUp (SQL Server) or built-in journaled SQL runner (SQLite).
/// </summary>
public sealed class DatabaseMigrationRunner(
    ISqlConnectionFactory connectionFactory,
    ILogger<DatabaseMigrationRunner> logger)
{
    public async Task RunMigrationsAsync(CancellationToken ct = default)
    {
        if (connectionFactory.Dialect == SqlDialect.SqlServer)
        {
            RunSqlServerDbUp();
        }
        else
        {
            await RunSqliteMigrationsAsync(ct);
        }
    }

    private void RunSqlServerDbUp()
    {
        var connStr = connectionFactory.ConnectionString;
        EnsureDatabase.For.SqlDatabase(connStr);

        var upgrader = DeployChanges.To
            .SqlDatabase(connStr)
            .WithScriptsEmbeddedInAssembly(
                Assembly.GetExecutingAssembly(),
                s => s.Contains(".Persistence.Dapper.Migrations.SqlServer.", StringComparison.OrdinalIgnoreCase) &&
                     s.EndsWith(".sql", StringComparison.OrdinalIgnoreCase))
            .WithTransactionPerScript()
            .LogTo(new UpgradeLogger(logger))
            .Build();

        var result = upgrader.PerformUpgrade();
        if (!result.Successful)
        {
            throw new InvalidOperationException($"DbUp SQL Server migration failed: {result.Error.Message}", result.Error);
        }

        var count = result.Scripts.Count();
        logger.LogInformation("DbUp SQL Server migrations completed ({Count} script(s) applied).", count);
    }

    private async Task RunSqliteMigrationsAsync(CancellationToken ct)
    {
        var assembly = Assembly.GetExecutingAssembly();
        var scripts = assembly.GetManifestResourceNames()
            .Where(s => s.Contains(".Persistence.Dapper.Migrations.Sqlite.", StringComparison.OrdinalIgnoreCase) &&
                        s.EndsWith(".sql", StringComparison.OrdinalIgnoreCase))
            .OrderBy(s => s, StringComparer.OrdinalIgnoreCase)
            .ToList();

        await using var lease = await connectionFactory.OpenConnectionAsync(ct);
        var conn = lease.Connection;

        await conn.ExecuteAsync(new CommandDefinition("""
            CREATE TABLE IF NOT EXISTS __SchemaVersions (
                ScriptName TEXT NOT NULL PRIMARY KEY,
                AppliedAt TEXT NOT NULL
            );
            """, cancellationToken: ct));

        var applied = (await conn.QueryAsync<string>(
            new CommandDefinition("SELECT ScriptName FROM __SchemaVersions;", cancellationToken: ct)))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        int appliedCount = 0;
        foreach (var resourceName in scripts)
        {
            if (applied.Contains(resourceName))
                continue;

            using var stream = assembly.GetManifestResourceStream(resourceName)
                ?? throw new InvalidOperationException($"Embedded migration resource '{resourceName}' not found.");
            using var reader = new StreamReader(stream);
            var sql = await reader.ReadToEndAsync(ct);

            await using var tx = await conn.BeginTransactionAsync(ct);
            await conn.ExecuteAsync(new CommandDefinition(sql, transaction: tx, cancellationToken: ct));
            await conn.ExecuteAsync(new CommandDefinition(
                "INSERT INTO __SchemaVersions (ScriptName, AppliedAt) VALUES (@ScriptName, @AppliedAt);",
                new { ScriptName = resourceName, AppliedAt = DateTime.UtcNow },
                tx,
                cancellationToken: ct));
            await tx.CommitAsync(ct);
            appliedCount++;
        }

        logger.LogInformation("SQLite schema migrations completed ({Count} script(s) applied).", appliedCount);
    }

    private sealed class UpgradeLogger(ILogger logger) : IUpgradeLog
    {
        public void LogTrace(string format, params object[] args) => logger.LogTrace(format, args);
        public void LogDebug(string format, params object[] args) => logger.LogDebug(format, args);
        public void LogInformation(string format, params object[] args) => logger.LogInformation(format, args);
        public void LogWarning(string format, params object[] args) => logger.LogWarning(format, args);
        public void LogError(string format, params object[] args) => logger.LogError(format, args);
        public void LogError(Exception ex, string format, params object[] args) => logger.LogError(ex, format, args);
    }
}
