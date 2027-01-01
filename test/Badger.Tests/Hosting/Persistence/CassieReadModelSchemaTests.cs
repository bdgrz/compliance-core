using Badger.Execution.Persistence;
using Badger.Tests.Testing;
using Cntryl.Cassie;
using Cntryl.Cassie.Commands;
using Cntryl.Cassie.Connection;
using Microsoft.Extensions.Configuration;

namespace Badger.Tests.Hosting.Persistence;

[Collection("Cassie test server")]
[Trait("Category", "CassieIntegration")]
public sealed class CassieReadModelSchemaTests
{
    [Fact]
    public async Task ShouldDiscardDatabaseGivenStandardReadModelTableRemoved()
    {
        // Arrange
        var poolName = Guid.NewGuid().ToString("N");
        var broken = await CassieRepositoryTestDatabase.OpenAsync(poolName: poolName, ct: TestContext.Current.CancellationToken);
        var previousConnection = broken.ConnectionString;
        var previousDatabase = new CassieConnectionStringBuilder(previousConnection).Database;
        await CassieRepositoryTestDatabase.WithSchemaSetupAsync(async () =>
        {
            await using var connection = await broken.DataSource.OpenConnectionAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = "DROP TABLE workforce_people";
            _ = await command.ExecuteNonQueryAsync();
        }, TestContext.Current.CancellationToken);

        // Act
        await broken.DisposeAsync();
        await using var current = await CassieRepositoryTestDatabase.OpenAsync(poolName: poolName, ct: TestContext.Current.CancellationToken);
        await using var read = await current.DataSource.OpenConnectionAsync(cancellationToken: TestContext.Current.CancellationToken);
        await using var query = read.CreateCommand();
        query.CommandText = "SELECT table_name FROM information_schema.tables WHERE table_name = 'workforce_people'";
        var table = await query.ExecuteScalarAsync(cancellationToken: TestContext.Current.CancellationToken);
        var discardedDatabase = await FindDatabaseAsync(current, previousDatabase);

        // Assert
        Assert.NotEqual(previousConnection, current.ConnectionString);
        Assert.Equal("workforce_people", table);
        Assert.Null(discardedDatabase);
    }

    [Fact]
    public async Task ShouldDropDatabaseGivenLeaseSetupFails()
    {
        // Arrange
        var poolName = Guid.NewGuid().ToString("N");
        var initial = await CassieRepositoryTestDatabase.OpenAsync(poolName: poolName, ct: TestContext.Current.CancellationToken);
        var database = new CassieConnectionStringBuilder(initial.ConnectionString).Database;
        await initial.DisposeAsync();
        await using var observer = await CassieRepositoryTestDatabase.OpenAsync(ct: TestContext.Current.CancellationToken);

        // Act
        var error = await Record.ExceptionAsync(async () =>
        {
            await using var failed = await CassieRepositoryTestDatabase.OpenAsync(["SELECT value FROM missing_lease_setup_table"], poolName, TestContext.Current.CancellationToken);
        });
        var discardedDatabase = await FindDatabaseAsync(observer, database);

        // Assert
        var failure = Assert.IsType<CassieException>(error);
        Assert.Contains("missing_lease_setup_table", failure.Message, StringComparison.Ordinal);
        Assert.Null(discardedDatabase);
    }

    [Fact]
    public async Task ShouldReclaimDatabaseAndReportResetFailureGivenDisposedDataSource()
    {
        // Arrange
        var administratorConnectionString = Environment.GetEnvironmentVariable("COMPLIANCE_CASSIE_TEST_CONNECTION_STRING")
            ?? "Host=127.0.0.1;Port=55432;Database=postgres;Username=root;Password=compliance-cassie-test;SSL Mode=Disable;Timeout=15";
        await using var administrator = new CassieDataSource(administratorConnectionString);
        CassieRepositoryTestDatabase? lease = null;
        Exception? resetFailure = null;
        object? discardedDatabase = null;

        try
        {
            lease = await CassieRepositoryTestDatabase.OpenAsync(poolName: Guid.NewGuid().ToString("N"), ct: TestContext.Current.CancellationToken);
            var database = new CassieConnectionStringBuilder(lease.ConnectionString).Database;
            await lease.DataSource.DisposeAsync();

            // Act
            resetFailure = await Record.ExceptionAsync(async () => await lease.DisposeAsync());
            discardedDatabase = await FindDatabaseAsync(administrator, database);
        }
        finally
        {
            if (lease is not null)
            {
                var database = new CassieConnectionStringBuilder(lease.ConnectionString).Database;
                try
                {
                    // If setup failed before the act, discard the lease instead of pooling it.
                    await lease.DataSource.DisposeAsync();
                    try
                    {
                        await lease.DisposeAsync();
                    }
                    catch (ObjectDisposedException)
                    {
                        // The intentionally disposed source makes this reset failure expected.
                    }
                }
                finally
                {
                    if (await FindDatabaseAsync(administrator, database) is not null)
                        await DeleteTestDatabaseAsync(administrator, lease.ConnectionString, database);
                }
            }
        }

        // Assert
        Assert.IsType<ObjectDisposedException>(resetFailure);
        Assert.Null(discardedDatabase);
    }

    [Fact]
    public async Task ShouldPreserveResetFailureGivenDatabaseCleanupAlsoFails()
    {
        // Arrange
        var administratorConnectionString = Environment.GetEnvironmentVariable("COMPLIANCE_CASSIE_TEST_CONNECTION_STRING")
            ?? "Host=127.0.0.1;Port=55432;Database=postgres;Username=root;Password=compliance-cassie-test;SSL Mode=Disable;Timeout=15";
        await using var administrator = new CassieDataSource(administratorConnectionString);
        var lease = await CassieRepositoryTestDatabase.OpenAsync(poolName: Guid.NewGuid().ToString("N"), ct: TestContext.Current.CancellationToken);
        var database = new CassieConnectionStringBuilder(lease.ConnectionString).Database;
        Exception? failure;

        try
        {
            await DeleteTestDatabaseAsync(administrator, lease.ConnectionString, database);
            await lease.DataSource.DisposeAsync();

            // Act
            failure = await Record.ExceptionAsync(async () => await lease.DisposeAsync());
        }
        finally
        {
            await lease.DataSource.DisposeAsync();
            try
            {
                await lease.DisposeAsync();
            }
            catch (ObjectDisposedException)
            {
                // If setup failed early, discard the deliberately unusable lease.
            }
            if (await FindDatabaseAsync(administrator, database) is not null)
                await DeleteTestDatabaseAsync(administrator, lease.ConnectionString, database);
        }

        // Assert
        var resetFailure = Assert.IsType<ObjectDisposedException>(failure);
        Assert.IsAssignableFrom<Exception>(resetFailure.Data["Compliance.CassieTestCleanupException"]);
    }

    [Fact]
    public async Task ShouldDropDatabaseGivenTableCleanupFailsAfterResetFailure()
    {
        // Arrange
        var administratorConnectionString = Environment.GetEnvironmentVariable("COMPLIANCE_CASSIE_TEST_CONNECTION_STRING")
            ?? "Host=127.0.0.1;Port=55432;Database=postgres;Username=root;Password=compliance-cassie-test;SSL Mode=Disable;Timeout=15";
        await using var administrator = new CassieDataSource(administratorConnectionString);
        var lease = await CassieRepositoryTestDatabase.OpenAsync(poolName: Guid.NewGuid().ToString("N"), ct: TestContext.Current.CancellationToken);
        var database = new CassieConnectionStringBuilder(lease.ConnectionString).Database;
        var tableFailure = new IOException("Injected table cleanup failure.");
        Exception? failure;
        object? remaining;

        try
        {
            await CassieRepositoryTestDatabase.WithSchemaSetupAsync(() => DeleteTestTablesAsync(lease.ConnectionString), TestContext.Current.CancellationToken);
            lease.RemoveDiscardedTablesAsync = _ => Task.FromException(tableFailure);
            await lease.DataSource.DisposeAsync();

            // Act
            failure = await Record.ExceptionAsync(async () => await lease.DisposeAsync());
            remaining = await FindDatabaseAsync(administrator, database);
        }
        finally
        {
            await lease.DataSource.DisposeAsync();
            try
            {
                await lease.DisposeAsync();
            }
            catch (ObjectDisposedException)
            {
                // Discard a lease if setup failed before its reset was attempted.
            }
            if (await FindDatabaseAsync(administrator, database) is not null)
                await DeleteTestDatabaseAsync(administrator, lease.ConnectionString, database);
        }

        // Assert
        var resetFailure = Assert.IsType<ObjectDisposedException>(failure);
        Assert.Same(tableFailure, resetFailure.Data["Compliance.CassieTestCleanupException"]);
        Assert.Null(remaining);
    }

    [Fact]
    public async Task ShouldResetReadRowsAndCheckpointGivenDatabaseLeaseReused()
    {
        // Arrange
        var poolName = Guid.NewGuid().ToString("N");
        var previous = await CassieRepositoryTestDatabase.OpenAsync(poolName: poolName, ct: TestContext.Current.CancellationToken);
        var connectionString = previous.ConnectionString;
        await using (var connection = await previous.DataSource.OpenConnectionAsync(cancellationToken: TestContext.Current.CancellationToken))
        await using (var command = connection.CreateCommand())
        {
            command.CommandText = "INSERT INTO workforce_people (row_key, projection_key, model_id, row_json, sort_key, correlated_user_id) VALUES ('old', 'old', 'old', '{}', 'old', '')";
            _ = await command.ExecuteNonQueryAsync(cancellationToken: TestContext.Current.CancellationToken);
            command.CommandText = "INSERT INTO portia_projection_checkpoints (identity, cursor, revision) VALUES ('old', 'committed', 1)";
            _ = await command.ExecuteNonQueryAsync(cancellationToken: TestContext.Current.CancellationToken);
        }

        // Act
        await previous.DisposeAsync();
        await using var current = await CassieRepositoryTestDatabase.OpenAsync(poolName: poolName, ct: TestContext.Current.CancellationToken);
        await using var read = await current.DataSource.OpenConnectionAsync(cancellationToken: TestContext.Current.CancellationToken);
        await using var query = read.CreateCommand();
        query.CommandText = "SELECT row_key FROM workforce_people WHERE row_key = 'old'";
        var row = await query.ExecuteScalarAsync(cancellationToken: TestContext.Current.CancellationToken);
        query.CommandText = "SELECT cursor FROM portia_projection_checkpoints WHERE identity = 'old'";
        var checkpoint = await query.ExecuteScalarAsync(cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(connectionString, current.ConnectionString);
        Assert.Null(row);
        Assert.Null(checkpoint);
    }

    [Fact]
    public async Task ShouldCreateRequiredReadModelTablesGivenApplicationSchemaStartup()
    {
        // Arrange
        await using var database = await CassieRepositoryTestDatabase.OpenAsync(ct: TestContext.Current.CancellationToken);
        string[] required = ["workforce_people", "workforce_work_relationships", "workforce_service_identities",
            "workforce_source_observations", "workforce_relationship_snapshots", "workforce_observations",
            "workforce_observation_resolutions", "methodology_template_catalog", "methodology_template_versions",
            "work_corrective_actions", "work_corrective_action_revisions", "work_finding_closures",
            "access_teams", "access_team_members", "access_roles", "access_role_permissions",
            "access_role_teams", "access_team_roles", "access_permission_states", "access_permission_grants",
            "program_directory", "program_revisions", "client_service_directory", "client_service_revisions",
            "boundary_current_identities", "boundary_version_identities", "boundary_decision_identities",
            "scope_snapshots", "population_snapshots"];
        await using var connection = await database.DataSource.OpenConnectionAsync(cancellationToken: TestContext.Current.CancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT table_name FROM information_schema.tables WHERE table_schema = 'public' AND table_type = 'BASE TABLE'";

        // Act
        var actual = new HashSet<string>(StringComparer.Ordinal);
        await using (var reader = await command.ExecuteReaderAsync(cancellationToken: TestContext.Current.CancellationToken))
        {
            while (await reader.ReadAsync(TestContext.Current.CancellationToken))
                actual.Add(reader.GetString(0));
        }

        // Assert
        Assert.All(required, name => Assert.Contains(name, actual));
    }

    [Fact]
    public async Task ShouldPreserveReadModelDataGivenRepeatedSchemaStartup()
    {
        // Arrange
        await using var database = await CassieRepositoryTestDatabase.OpenAsync(
            ["CREATE TABLE schema_startup_probe (id TEXT PRIMARY KEY, value TEXT NOT NULL)"], ct: TestContext.Current.CancellationToken);
        await using var connection = await database.DataSource.OpenConnectionAsync(cancellationToken: TestContext.Current.CancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "INSERT INTO schema_startup_probe (id, value) VALUES ('kept', 'original')";
        _ = await command.ExecuteNonQueryAsync(cancellationToken: TestContext.Current.CancellationToken);

        // Act
        await CassieRepositoryTestDatabase.WithSchemaSetupAsync(async () =>
        {
            await CassieReadModelSchema.InitializeAsync(database.DataSource);
            await CassieReadModelSchema.InitializeAsync(database.DataSource);
        }, TestContext.Current.CancellationToken);
        command.CommandText = "SELECT value FROM schema_startup_probe WHERE id = 'kept'";
        var value = await command.ExecuteScalarAsync(cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal("original", value);
    }

    [Fact]
    public async Task ShouldIsolateTablesGivenSeparateNativeTestDatabases()
    {
        // Arrange
        const string table = "CREATE TABLE isolated_probe (id TEXT PRIMARY KEY, value TEXT NOT NULL)";
        await using var first = await CassieRepositoryTestDatabase.OpenAsync([table], ct: TestContext.Current.CancellationToken);
        await using var second = await CassieRepositoryTestDatabase.OpenAsync([table], ct: TestContext.Current.CancellationToken);
        await using var firstConnection = await first.DataSource.OpenConnectionAsync(cancellationToken: TestContext.Current.CancellationToken);
        await using var secondConnection = await second.DataSource.OpenConnectionAsync(cancellationToken: TestContext.Current.CancellationToken);
        await using var write = firstConnection.CreateCommand();
        await using var read = secondConnection.CreateCommand();
        write.CommandText = "INSERT INTO isolated_probe (id, value) VALUES ('same', 'first')";
        read.CommandText = "SELECT value FROM isolated_probe WHERE id = 'same'";

        // Act
        _ = await write.ExecuteNonQueryAsync(cancellationToken: TestContext.Current.CancellationToken);
        var value = await read.ExecuteScalarAsync(cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        Assert.NotEqual(first.ConnectionString, second.ConnectionString);
        Assert.Null(value);
    }

    [Fact]
    public async Task ShouldPreserveOtherDatabaseTablesGivenTestDatabaseDisposal()
    {
        // Arrange
        const string table = "CREATE TABLE disposal_probe (id TEXT PRIMARY KEY, value TEXT NOT NULL)";
        await using var retained = await CassieRepositoryTestDatabase.OpenAsync([table], ct: TestContext.Current.CancellationToken);
        await using var connection = await retained.DataSource.OpenConnectionAsync(cancellationToken: TestContext.Current.CancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "INSERT INTO disposal_probe (id, value) VALUES ('kept', 'retained')";
        _ = await command.ExecuteNonQueryAsync(cancellationToken: TestContext.Current.CancellationToken);

        // Act
        var discarded = await CassieRepositoryTestDatabase.OpenAsync([table], ct: TestContext.Current.CancellationToken);
        await discarded.DisposeAsync();
        command.CommandText = "SELECT value FROM disposal_probe WHERE id = 'kept'";
        var value = await command.ExecuteScalarAsync(cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal("retained", value);
    }

    [Fact]
    public void ShouldPreferExplicitConnectionGivenAmbientCassieConfiguration()
    {
        // Arrange
        const string configured = "Host=explicit;Database=compliance;Username=reader";
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { ["Cassie:ConnectionString"] = configured }).Build();

        // Act
        var connectionString = CassieReadModelSettings.ConnectionString(configuration);

        // Assert
        Assert.Equal(configured, connectionString);
    }

    static Task<object?> FindDatabaseAsync(CassieRepositoryTestDatabase observer, string name) =>
        FindDatabaseAsync(observer.DataSource, name);

    static async Task<object?> FindDatabaseAsync(CassieDataSource observer, string name)
    {
        await using var connection = await observer.OpenConnectionAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT datname FROM pg_catalog.pg_database WHERE datname = @name";
        _ = command.Parameters.Add(new CassieParameter { ParameterName = "name", Value = name });
        return await command.ExecuteScalarAsync();
    }

    static Task DeleteTestDatabaseAsync(CassieDataSource observer, string connectionString, string name) =>
        CassieRepositoryTestDatabase.WithSchemaSetupAsync(async () =>
        {
            await DeleteTestTablesAsync(connectionString);

            await using var administrator = await observer.OpenConnectionAsync();
            await using var drop = administrator.CreateCommand();
            drop.CommandText = "DROP DATABASE " + Quote(name);
            _ = await drop.ExecuteNonQueryAsync();
        });

    static async Task DeleteTestTablesAsync(string connectionString)
    {
        await using var source = new CassieDataSource(connectionString);
        await using var connection = await source.OpenConnectionAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT table_schema, table_name FROM information_schema.tables WHERE table_type = 'BASE TABLE'";
        var tables = new List<(string Schema, string Name)>();
        await using (var reader = await command.ExecuteReaderAsync())
            while (await reader.ReadAsync())
                tables.Add((reader.GetString(0), reader.GetString(1)));
        foreach (var table in tables)
        {
            command.CommandText = "DROP TABLE " + Quote(table.Schema) + "." + Quote(table.Name);
            _ = await command.ExecuteNonQueryAsync();
        }
    }

    static string Quote(string value) => "\"" + value.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
}
