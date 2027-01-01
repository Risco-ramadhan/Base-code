using System.Data;
using System.Data.Common;
using System.Globalization;
using Dapper;
using EnterpriseBase.Application.Common.Settings;
using Microsoft.Data.SqlClient;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Options;

namespace EnterpriseBase.Infrastructure.Persistence.Dapper;

public enum SqlDialect
{
    SqlServer,
    Sqlite
}

public static class DapperTypeHandlers
{
    private static int _registered;

    public static void EnsureRegistered()
    {
        if (Interlocked.Exchange(ref _registered, 1) == 1)
            return;

        SqlMapper.AddTypeHandler(new DialectGuidTypeHandler());
        SqlMapper.AddTypeHandler(new DialectDateTimeTypeHandler());
        SqlMapper.AddTypeHandler(new DialectDateOnlyTypeHandler());
        SqlMapper.AddTypeHandler(new DialectDecimalTypeHandler());
    }

    private sealed class DialectGuidTypeHandler : SqlMapper.TypeHandler<Guid>
    {
        public override void SetValue(IDbDataParameter parameter, Guid value)
        {
            if (parameter is SqliteParameter)
            {
                parameter.DbType = DbType.String;
                parameter.Value = value.ToString("D").ToLowerInvariant();
            }
            else
            {
                parameter.DbType = DbType.Guid;
                parameter.Value = value;
            }
        }

        public override Guid Parse(object value) => value switch
        {
            Guid g => g,
            string s => Guid.Parse(s),
            byte[] bytes => new Guid(bytes),
            _ => Guid.Parse(Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty)
        };
    }

    private sealed class DialectDateTimeTypeHandler : SqlMapper.TypeHandler<DateTime>
    {
        public override void SetValue(IDbDataParameter parameter, DateTime value)
        {
            var utc = value.Kind == DateTimeKind.Unspecified
                ? DateTime.SpecifyKind(value, DateTimeKind.Utc)
                : value.ToUniversalTime();

            if (parameter is SqliteParameter)
            {
                parameter.DbType = DbType.String;
                parameter.Value = utc.ToString("O", CultureInfo.InvariantCulture);
            }
            else
            {
                parameter.Value = utc;
            }
        }

        public override DateTime Parse(object value) => value switch
        {
            DateTime dt => dt.Kind == DateTimeKind.Unspecified ? DateTime.SpecifyKind(dt, DateTimeKind.Utc) : dt.ToUniversalTime(),
            DateTimeOffset dto => dto.UtcDateTime,
            string s => DateTime.Parse(s, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal),
            _ => Convert.ToDateTime(value, CultureInfo.InvariantCulture)
        };
    }

    private sealed class DialectDateOnlyTypeHandler : SqlMapper.TypeHandler<DateOnly>
    {
        public override void SetValue(IDbDataParameter parameter, DateOnly value)
        {
            if (parameter is SqliteParameter)
            {
                parameter.DbType = DbType.String;
                parameter.Value = value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            }
            else
            {
                parameter.Value = value.ToDateTime(TimeOnly.MinValue);
            }
        }

        public override DateOnly Parse(object value) => value switch
        {
            DateOnly d => d,
            DateTime dt => DateOnly.FromDateTime(dt),
            string s => DateOnly.Parse(s, CultureInfo.InvariantCulture),
            _ => DateOnly.FromDateTime(Convert.ToDateTime(value, CultureInfo.InvariantCulture))
        };
    }

    private sealed class DialectDecimalTypeHandler : SqlMapper.TypeHandler<decimal>
    {
        public override void SetValue(IDbDataParameter parameter, decimal value)
        {
            if (parameter is SqliteParameter)
            {
                parameter.DbType = DbType.String;
                parameter.Value = value.ToString(CultureInfo.InvariantCulture);
            }
            else
            {
                parameter.DbType = DbType.Decimal;
                parameter.Value = value;
            }
        }

        public override decimal Parse(object value) => value switch
        {
            decimal dec => dec,
            double d => Convert.ToDecimal(d, CultureInfo.InvariantCulture),
            float f => Convert.ToDecimal(f, CultureInfo.InvariantCulture),
            long l => l,
            int i => i,
            string s => decimal.Parse(s, NumberStyles.Any, CultureInfo.InvariantCulture),
            _ => Convert.ToDecimal(value, CultureInfo.InvariantCulture)
        };
    }
}

public interface IDapperConnectionLease : IAsyncDisposable
{
    DbConnection Connection { get; }
    SqlDialect Dialect { get; }
}

internal sealed class DapperConnectionLease(DbConnection connection, SqlDialect dialect, bool ownsConnection) : IDapperConnectionLease
{
    public DbConnection Connection => connection;
    public SqlDialect Dialect => dialect;

    public async ValueTask DisposeAsync()
    {
        if (ownsConnection)
        {
            await connection.DisposeAsync();
        }
    }
}

public interface ISqlConnectionFactory
{
    SqlDialect Dialect { get; }
    string ConnectionString { get; }
    Task<IDapperConnectionLease> OpenConnectionAsync(CancellationToken ct = default);
}

public sealed class SqlConnectionFactory : ISqlConnectionFactory, IAsyncDisposable
{
    private readonly SqlDialect _dialect;
    private readonly string _connectionString;
    private readonly SqliteConnection? _sharedMemoryConnection;
    private readonly bool _ownsSharedConnection;

    public SqlConnectionFactory(IOptions<ClientConfigurationOptions> clientOptions)
        : this(clientOptions.Value.Database.Provider, clientOptions.Value.Database.ConnectionString)
    {
    }

    public SqlConnectionFactory(string provider, string connectionString)
    {
        DapperTypeHandlers.EnsureRegistered();
        _connectionString = connectionString;

        if (provider.Equals("SqlServer", StringComparison.OrdinalIgnoreCase))
        {
            _dialect = SqlDialect.SqlServer;
        }
        else if (provider.Equals("Sqlite", StringComparison.OrdinalIgnoreCase))
        {
            _dialect = SqlDialect.Sqlite;
            if (connectionString.Contains(":memory:", StringComparison.OrdinalIgnoreCase))
            {
                _sharedMemoryConnection = new SqliteConnection(connectionString);
                _sharedMemoryConnection.Open();
                _ownsSharedConnection = true;
            }
            else
            {
                EnsureSqliteDirectory(connectionString);
            }
        }
        else
        {
            throw new InvalidOperationException($"Unsupported database provider '{provider}'. Supported: SqlServer, Sqlite.");
        }
    }

    /// <summary>
    /// Allows unit tests to supply an existing open in-memory SQLite connection.
    /// </summary>
    public SqlConnectionFactory(SqliteConnection existingConnection)
    {
        DapperTypeHandlers.EnsureRegistered();
        _dialect = SqlDialect.Sqlite;
        _connectionString = existingConnection.ConnectionString;
        _sharedMemoryConnection = existingConnection;
        _ownsSharedConnection = false;
    }

    public SqlDialect Dialect => _dialect;
    public string ConnectionString => _connectionString;

    public async Task<IDapperConnectionLease> OpenConnectionAsync(CancellationToken ct = default)
    {
        if (_sharedMemoryConnection is not null)
        {
            if (_sharedMemoryConnection.State != ConnectionState.Open)
            {
                await _sharedMemoryConnection.OpenAsync(ct);
            }

            return new DapperConnectionLease(_sharedMemoryConnection, _dialect, ownsConnection: false);
        }

        DbConnection conn = _dialect == SqlDialect.SqlServer
            ? new SqlConnection(_connectionString)
            : new SqliteConnection(_connectionString);

        await conn.OpenAsync(ct);

        if (_dialect == SqlDialect.Sqlite)
        {
            await conn.ExecuteAsync("PRAGMA foreign_keys = ON;");
        }

        return new DapperConnectionLease(conn, _dialect, ownsConnection: true);
    }

    public async ValueTask DisposeAsync()
    {
        if (_ownsSharedConnection && _sharedMemoryConnection is not null)
        {
            await _sharedMemoryConnection.DisposeAsync();
        }
    }

    private static void EnsureSqliteDirectory(string connectionString)
    {
        var builder = new SqliteConnectionStringBuilder(connectionString);
        var path = builder.DataSource;
        if (string.IsNullOrWhiteSpace(path) || path.Equals(":memory:", StringComparison.OrdinalIgnoreCase))
            return;

        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrWhiteSpace(dir))
        {
            Directory.CreateDirectory(dir);
        }
    }
}

public interface IDapperTransactionScope : IAsyncDisposable
{
    DbConnection Connection { get; }
    DbTransaction Transaction { get; }
    SqlDialect Dialect { get; }
    Task CommitAsync(CancellationToken ct = default);
}

public interface IDapperUnitOfWork
{
    Task<IDapperTransactionScope> BeginTransactionAsync(
        IsolationLevel isolationLevel = IsolationLevel.ReadCommitted,
        CancellationToken ct = default);
}

public sealed class DapperUnitOfWork(ISqlConnectionFactory connectionFactory) : IDapperUnitOfWork
{
    public async Task<IDapperTransactionScope> BeginTransactionAsync(
        IsolationLevel isolationLevel = IsolationLevel.ReadCommitted,
        CancellationToken ct = default)
    {
        var lease = await connectionFactory.OpenConnectionAsync(ct);
        var tx = await lease.Connection.BeginTransactionAsync(isolationLevel, ct);
        return new Scope(lease, tx);
    }

    private sealed class Scope(IDapperConnectionLease lease, DbTransaction tx) : IDapperTransactionScope
    {
        private bool _committed;
        public DbConnection Connection => lease.Connection;
        public DbTransaction Transaction => tx;
        public SqlDialect Dialect => lease.Dialect;

        public async Task CommitAsync(CancellationToken ct = default)
        {
            await tx.CommitAsync(ct);
            _committed = true;
        }

        public async ValueTask DisposeAsync()
        {
            if (!_committed)
            {
                try { await tx.RollbackAsync(); } catch { /* ignore */ }
            }
            await tx.DisposeAsync();
            await lease.DisposeAsync();
        }
    }
}

public static class SqlDialectHelper
{
    public static string Paginate(this SqlDialect dialect, string orderByClause) =>
        dialect == SqlDialect.SqlServer
            ? $"{orderByClause} OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY"
            : $"{orderByClause} LIMIT @PageSize OFFSET @Offset";

    public static string LimitTop(this SqlDialect dialect, int count, string sqlAfterSelect) =>
        dialect == SqlDialect.SqlServer
            ? $"SELECT TOP ({count}) {sqlAfterSelect}"
            : $"SELECT {sqlAfterSelect} LIMIT {count}";
}
