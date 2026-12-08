using DbUp;
using Microsoft.Extensions.Logging;

namespace EnterpriseBase.Infrastructure.Persistence.Dapper;

public sealed class DbUpMigrationRunner(
    ISqlConnectionFactory connectionFactory,
    ILogger<DbUpMigrationRunner> logger)
{
    public void RunMigrations()
    {
        if (!connectionFactory.Provider.Equals("SqlServer", StringComparison.OrdinalIgnoreCase))
        {
            logger.LogInformation("Skipping SQL Server DbUp migrations for provider [{Provider}].", connectionFactory.Provider);
            return;
        }

        logger.LogInformation("Running DbUp SQL migrations for Product MI v2 tables...");

        EnsureDatabase.For.SqlDatabase(connectionFactory.ConnectionString);

        var upgrader = DeployChanges.To
            .SqlDatabase(connectionFactory.ConnectionString)
            .WithScriptsEmbeddedInAssembly(
                typeof(DbUpMigrationRunner).Assembly,
                scriptName => scriptName.Contains(".Persistence.Dapper.Migrations.", StringComparison.OrdinalIgnoreCase))
            .WithTransaction()
            .LogToConsole()
            .Build();

        var result = upgrader.PerformUpgrade();
        if (!result.Successful)
        {
            logger.LogError(result.Error, "DbUp SQL migration failed.");
            throw new InvalidOperationException($"DbUp SQL migration failed: {result.Error?.Message}", result.Error);
        }

        logger.LogInformation("DbUp SQL migrations completed successfully ({Count} scripts applied).",
            result.Scripts.Count());
    }
}
