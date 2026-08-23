using MySqlConnector;

var connectionString =
    Environment.GetEnvironmentVariable("ConnectionStrings__FlatHolmGulls")
    ?? (args.Length > 0 ? args[0] : null);

if (string.IsNullOrWhiteSpace(connectionString))
{
    Console.Error.WriteLine(
        "Missing connection string. Set the 'ConnectionStrings__FlatHolmGulls' environment variable " +
        "or pass it as the first argument.");
    return -1;
}

var builder = new MySqlConnectionStringBuilder(connectionString);
if (!string.Equals(builder.Database, "flatholmgulls_test", StringComparison.OrdinalIgnoreCase))
{
    Console.Error.WriteLine(
        $"Refusing to seed database '{builder.Database}' — this tool only seeds 'flatholmgulls_test'.");
    return -1;
}

var sqlPath = Path.Combine(AppContext.BaseDirectory, "seed.sql");
if (!File.Exists(sqlPath))
{
    sqlPath = Path.Combine(Directory.GetCurrentDirectory(), "seed.sql");
}

var sql = File.ReadAllText(sqlPath);

await using var connection = new MySqlConnection(builder.ConnectionString);
await connection.OpenAsync();

await using var command = connection.CreateCommand();
command.CommandText = sql;
await command.ExecuteNonQueryAsync();

Console.WriteLine("Demo data seeded into flatholmgulls_test.");
return 0;
