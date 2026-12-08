using System.Data;
using Dapper;
using EnterpriseBase.Application.Common.Settings;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Options;

namespace EnterpriseBase.Infrastructure.Persistence.Dapper;

public interface ISqlConnectionFactory
{
    string ConnectionString { get; }
    string Provider { get; }
    SqlConnection CreateConnection();
    Task<SqlConnection> CreateOpenConnectionAsync(CancellationToken ct = default);
}

public interface IDapperTransactionScope : IAsyncDisposable
{
    SqlConnection Connection { get; }
    SqlTransaction Transaction { get; }
    Task CommitAsync(CancellationToken ct = default);
    Task RollbackAsync(CancellationToken ct = default);
}

public interface IDapperUnitOfWork
{
    Task<IDapperTransactionScope> BeginTransactionAsync(
        IsolationLevel isolationLevel = IsolationLevel.ReadCommitted,
        CancellationToken ct = default);
}

public sealed class SqlDateOnlyTypeHandler : SqlMapper.TypeHandler<DateOnly>
{
    public override void SetValue(IDbDataParameter parameter, DateOnly value)
    {
        parameter.DbType = DbType.Date;
        parameter.Value = value.ToDateTime(TimeOnly.MinValue);
    }

    public override DateOnly Parse(object value) => value switch
    {
        DateTime dt => DateOnly.FromDateTime(dt),
        DateOnly d => d,
        string s => DateOnly.Parse(s),
        _ => DateOnly.FromDateTime(Convert.ToDateTime(value))
    };
}

public sealed class SqlConnectionFactory : ISqlConnectionFactory
{
    private static int _handlersRegistered;

    public string ConnectionString { get; }
    public string Provider { get; }

    public SqlConnectionFactory(IOptions<ClientConfigurationOptions> clientOptions)
    {
        EnsureTypeHandlers();
        ConnectionString = clientOptions.Value.Database.ConnectionString;
        Provider = clientOptions.Value.Database.Provider;
    }

    public SqlConnectionFactory(string connectionString, string provider = "SqlServer")
    {
        EnsureTypeHandlers();
        ConnectionString = connectionString;
        Provider = provider;
    }

    private static void EnsureTypeHandlers()
    {
        if (Interlocked.Exchange(ref _handlersRegistered, 1) == 0)
        {
            SqlMapper.AddTypeHandler(new SqlDateOnlyTypeHandler());
        }
    }

    public SqlConnection CreateConnection() => new(ConnectionString);

    public async Task<SqlConnection> CreateOpenConnectionAsync(CancellationToken ct = default)
    {
        var conn = new SqlConnection(ConnectionString);
        await conn.OpenAsync(ct);
        return conn;
    }
}

public sealed class DapperUnitOfWork(ISqlConnectionFactory connectionFactory) : IDapperUnitOfWork
{
    public async Task<IDapperTransactionScope> BeginTransactionAsync(
        IsolationLevel isolationLevel = IsolationLevel.ReadCommitted,
        CancellationToken ct = default)
    {
        var conn = await connectionFactory.CreateOpenConnectionAsync(ct);
        var tx = (SqlTransaction)await conn.BeginTransactionAsync(isolationLevel, ct);
        return new DapperTransactionScope(conn, tx);
    }

    private sealed class DapperTransactionScope(SqlConnection connection, SqlTransaction transaction)
        : IDapperTransactionScope
    {
        private bool _completed;

        public SqlConnection Connection => connection;
        public SqlTransaction Transaction => transaction;

        public async Task CommitAsync(CancellationToken ct = default)
        {
            if (_completed) return;
            await transaction.CommitAsync(ct);
            _completed = true;
        }

        public async Task RollbackAsync(CancellationToken ct = default)
        {
            if (_completed) return;
            await transaction.RollbackAsync(ct);
            _completed = true;
        }

        public async ValueTask DisposeAsync()
        {
            if (!_completed)
            {
                try { await transaction.RollbackAsync(); } catch { /* ignore on dispose */ }
            }

            await transaction.DisposeAsync();
            await connection.DisposeAsync();
        }
    }
}
