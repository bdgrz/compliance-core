using System.Collections.Concurrent;
using System.Runtime.ExceptionServices;
using Badger.Execution.Persistence;
using Cntryl.Cassie.Connection;
using Cntryl.Portia;

namespace Badger.Tests.Testing;

/// <summary>Exclusive native database leases; Portia retains all projection transaction behavior.</summary>
sealed class CassieRepositoryTestDatabase : IAsyncDisposable
{
    static readonly ConcurrentDictionary<(string ConnectionString, string Name), ConcurrentStack<AvailableDatabase>> Pools = new();
    static readonly SemaphoreSlim SchemaSetup = new(1, 1);
    readonly ConcurrentStack<AvailableDatabase> _pool;
    readonly AvailableDatabase _available;
    bool _disposed;

    CassieRepositoryTestDatabase(AvailableDatabase available, ConcurrentStack<AvailableDatabase> pool)
    {
        _available = available;
        _pool = pool;
        ConnectionString = available.ConnectionString;
        DataSource = new CassieDataSource(ConnectionString);
        Database = new CassieProjectionDatabase(DataSource);
    }

    public string ConnectionString { get; }
    public CassieDataSource DataSource { get; }
    public CassieProjectionDatabase Database { get; }
    internal Func<CassieDataSource, Task> RemoveDiscardedTablesAsync { get; set; } = DropTablesAsync;

    public static async Task WithSchemaSetupAsync(Func<Task> setup, CancellationToken ct = default)
    {
        await SchemaSetup.WaitAsync(ct);
        try
        {
            await setup();
        }
        finally
        {
            SchemaSetup.Release();
        }
    }

    public static async ValueTask<CassieRepositoryTestDatabase> OpenAsync(
        IEnumerable<string>? additionalStatements = null, string? poolName = null, CancellationToken ct = default)
    {
        await SchemaSetup.WaitAsync(ct);
        try
        {
            return await OpenCoreAsync(additionalStatements, poolName, ct);
        }
        finally
        {
            SchemaSetup.Release();
        }
    }

    public static ValueTask<CassieRepositoryTestDatabase> OpenAsync(
        IEnumerable<string>? additionalStatements, CancellationToken ct) =>
        OpenAsync(additionalStatements, poolName: null, ct);

    static async ValueTask<CassieRepositoryTestDatabase> OpenCoreAsync(
        IEnumerable<string>? additionalStatements, string? poolName, CancellationToken ct)
    {
        var configured = Environment.GetEnvironmentVariable("COMPLIANCE_CASSIE_TEST_CONNECTION_STRING")
            ?? "Host=127.0.0.1;Port=55432;Database=postgres;Username=root;Password=compliance-cassie-test;SSL Mode=Disable;Timeout=15";
        var pool = Pools.GetOrAdd((configured, poolName ?? "default"), static _ => new ConcurrentStack<AvailableDatabase>());
        if (!pool.TryPop(out var available))
        {
            await using var administrator = new CassieDataSource(configured);
            await using var connection = await administrator.OpenConnectionAsync(ct);
            await using var command = connection.CreateCommand();
            var databaseName = "compliance_test_" + Guid.NewGuid().ToString("N");
            command.CommandText = $"CREATE DATABASE {databaseName}";
            _ = await command.ExecuteNonQueryAsync(ct);
            var builder = new CassieConnectionStringBuilder(configured) { Database = databaseName };
            available = new AvailableDatabase(builder.ConnectionString, configured, databaseName);
        }
        var database = new CassieRepositoryTestDatabase(available, pool);
        try
        {
            await database.Database.InitializeAsync(ct);
            if (available.StandardTables is null)
            {
                await CassieReadModelSchema.InitializeAsync(database.DataSource, ct);
                available.StandardTables = (await database.ReadTablesAsync(ct))
                    .Select(static table => Qualified(table.Schema, table.Table)).ToHashSet(StringComparer.Ordinal);
            }
            var additional = additionalStatements?.Where(static statement =>
                !CassieReadModelSchema.Statements.Contains(statement, StringComparer.Ordinal)).ToArray() ?? [];
            if (additional.Length > 0)
            {
                await using var application = await database.DataSource.OpenConnectionAsync(ct);
                await using var schema = application.CreateCommand();
                foreach (var statement in additional)
                {
                    schema.CommandText = statement;
                    _ = await schema.ExecuteNonQueryAsync(ct);
                }
            }
            return database;
        }
        catch (Exception original)
        {
            try
            {
                await database.DisposeCoreAsync(reuse: false);
            }
            catch (Exception cleanup)
            {
                original.Data["Compliance.CassieTestCleanupException"] = cleanup;
            }
            throw;
        }
    }

    public async ValueTask DisposeAsync()
    {
        await SchemaSetup.WaitAsync();
        try
        {
            await DisposeCoreAsync(reuse: true);
        }
        finally
        {
            SchemaSetup.Release();
        }
    }

    async ValueTask DisposeCoreAsync(bool reuse)
    {
        if (_disposed)
            return;
        _disposed = true;
        Exception? failure = null;
        var cleanupFailures = new List<Exception>();

        try
        {
            reuse = await ResetTablesAsync(reuse);
        }
        catch (Exception error)
        {
            failure = error;
            reuse = false;
        }

        try
        {
            Database.Dispose();
        }
        catch (Exception error)
        {
            RecordFailure(error);
        }
        try
        {
            await DataSource.DisposeAsync();
        }
        catch (Exception error)
        {
            RecordFailure(error);
        }

        if (failure is not null)
            reuse = false;
        if (reuse)
        {
            _pool.Push(_available);
            return;
        }

        try
        {
            // Reset can fail because the lease source was disposed; reclaim through an independent source.
            await using var cleanup = new CassieDataSource(_available.ConnectionString);
            await RemoveDiscardedTablesAsync(cleanup);
        }
        catch (Exception error)
        {
            RecordFailure(error);
        }

        try
        {
            await using var administrator = new CassieDataSource(_available.AdministratorConnectionString);
            await using var connection = await administrator.OpenConnectionAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = "DROP DATABASE " + Quote(_available.DatabaseName);
            _ = await command.ExecuteNonQueryAsync();
        }
        catch (Exception error)
        {
            RecordFailure(error);
        }

        if (failure is not null)
        {
            if (cleanupFailures.Count > 0)
                failure.Data["Compliance.CassieTestCleanupException"] = cleanupFailures.Count == 1
                    ? cleanupFailures[0] : new AggregateException(cleanupFailures);
            ExceptionDispatchInfo.Capture(failure).Throw();
        }

        void RecordFailure(Exception error)
        {
            if (failure is null)
                failure = error;
            else
                cleanupFailures.Add(error);
        }
    }

    static async Task DropTablesAsync(CassieDataSource source)
    {
        var tables = await ReadTablesAsync(source);
        await using var connection = await source.OpenConnectionAsync();
        await using var command = connection.CreateCommand();
        foreach (var (schema, table) in tables)
        {
            command.CommandText = "DROP TABLE " + Qualified(schema, table);
            _ = await command.ExecuteNonQueryAsync();
        }
    }

    async Task<bool> ResetTablesAsync(bool reuse)
    {
        if (!reuse)
            return false;
        var tables = await ReadTablesAsync();
        if (_available.StandardTables?.IsSubsetOf(
                tables.Select(static table => Qualified(table.Schema, table.Table))) != true)
            return false;
        await using var connection = await DataSource.OpenConnectionAsync();
        await using var command = connection.CreateCommand();
        foreach (var (schema, table) in tables)
        {
            var qualified = Qualified(schema, table);
            var keepSchema = _available.StandardTables.Contains(qualified);
            command.CommandText = (keepSchema ? "DELETE FROM " : "DROP TABLE ") + qualified;
            _ = await command.ExecuteNonQueryAsync();
        }
        return true;
    }

    Task<IReadOnlyList<(string Schema, string Table)>> ReadTablesAsync(CancellationToken ct = default) =>
        ReadTablesAsync(DataSource, ct);

    static async Task<IReadOnlyList<(string Schema, string Table)>> ReadTablesAsync(CassieDataSource source,
        CancellationToken ct = default)
    {
        await using var connection = await source.OpenConnectionAsync(ct);
        await using var command = connection.CreateCommand();
        // Cassie's table discovery is scoped to this connection's database.
        command.CommandText = "SELECT table_schema, table_name FROM information_schema.tables WHERE table_type = 'BASE TABLE'";
        var tables = new List<(string Schema, string Table)>();
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            tables.Add((reader.GetString(0), reader.GetString(1)));
        return tables;
    }

    static string Qualified(string schema, string table) => Quote(schema) + "." + Quote(table);
    static string Quote(string identifier) => "\"" + identifier.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";

    sealed class AvailableDatabase(string connectionString, string administratorConnectionString, string databaseName)
    {
        public string ConnectionString { get; } = connectionString;
        public string AdministratorConnectionString { get; } = administratorConnectionString;
        public string DatabaseName { get; } = databaseName;
        public HashSet<string>? StandardTables { get; set; }
    }
}
