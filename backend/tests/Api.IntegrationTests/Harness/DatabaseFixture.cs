namespace Api.IntegrationTests.Harness;

using System.Reflection;
using DbUp;
using MySqlConnector;
using Respawn;
using Xunit;

/// <summary>
/// Owns the lifecycle of the test database: validates it is safe to touch, applies every
/// DbUp migration once per test run, and resets all mutable data between tests.
/// </summary>
public sealed class DatabaseFixture : IAsyncLifetime
{
    private Respawner respawner = null!;

    public string ConnectionString { get; } = ResolveConnectionString();

    public async ValueTask InitializeAsync()
    {
        GuardAgainstNonTestDatabase(this.ConnectionString);

        // The idempotent-index scripts use @-prefixed MySQL user variables (@exists, @sql) —
        // MySqlConnector treats @name as a query parameter placeholder unless user variables are
        // explicitly allowed, so without this every migration run throws
        // "Parameter '@exists' must be defined".
        var migrationConnectionString =
            new MySqlConnectionStringBuilder(this.ConnectionString) { AllowUserVariables = true }.ConnectionString;

        // Unlike DbMigrator's own Program.cs, this deliberately skips EnsureDatabase: creating
        // a database needs broader privileges than a schema-scoped test user should be granted.
        // The database must already exist — CI provisions it via the mysql service container's
        // MYSQL_DATABASE setting; locally the user creates it once up front.
        var upgrader = DeployChanges.To
            .MySqlDatabase(migrationConnectionString)
            .WithScriptsEmbeddedInAssembly(typeof(DbMigrator.MigrationScripts).Assembly)
            .LogToNowhere()
            .Build();

        var result = upgrader.PerformUpgrade();
        if (!result.Successful)
        {
            throw new InvalidOperationException(
                $"Failed to migrate the test database '{this.ConnectionString}'.", result.Error);
        }

        await using var connection = new MySqlConnection(this.ConnectionString);
        await connection.OpenAsync();

        this.respawner = await Respawner.CreateAsync(connection, new RespawnerOptions
        {
            DbAdapter = DbAdapter.MySql,
            TablesToIgnore =
            [
                // DbUp's own journal — never truncate, or every migration re-runs.
                "SchemaVersions",
                // The seeded integration-test admin lives here; recreating it per test would
                // race with AdminSeeder's "already exists" check across parallel test classes.
                "aspnetusers",
                "aspnetroles",
                "aspnetuserroles",
            ],
        });
    }

    public async Task ResetAsync()
    {
        await using var connection = new MySqlConnection(this.ConnectionString);
        await connection.OpenAsync();
        await this.respawner.ResetAsync(connection);

        // Identity tables survive the reset so the seeded administrator does; accounts a test
        // registered must not.
        await using var deleteAccounts = connection.CreateCommand();
        deleteAccounts.CommandText =
            "DELETE FROM `aspnetusers` WHERE `Id` NOT IN (SELECT `UserId` FROM `aspnetuserroles`)";
        await deleteAccounts.ExecuteNonQueryAsync();
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private static string ResolveConnectionString()
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__FlatHolmGullsTest");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "Missing 'ConnectionStrings__FlatHolmGullsTest' environment variable. " +
                "Set it to a MySQL connection string pointing at a database named 'flatholmgulls_test' " +
                "on localhost before running the integration tests.");
        }

        return connectionString;
    }

    /// <summary>
    /// Respawn truncates every table it's told to manage — pointed at the wrong database this
    /// would wipe real data. Only ever allow a local database explicitly named for testing.
    /// </summary>
    private static void GuardAgainstNonTestDatabase(string connectionString)
    {
        var builder = new MySqlConnectionStringBuilder(connectionString);

        var isLocalHost = builder.Server is "localhost" or "127.0.0.1" or "::1";
        var isTestDatabase = string.Equals(builder.Database, "flatholmgulls_test", StringComparison.OrdinalIgnoreCase);

        if (!isLocalHost || !isTestDatabase)
        {
            throw new InvalidOperationException(
                $"Refusing to run integration tests against '{builder.Server}/{builder.Database}'. " +
                "The test connection string must point at database 'flatholmgulls_test' on localhost.");
        }
    }
}
