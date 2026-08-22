using System.Reflection;
using DbUp;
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

// The idempotent-index scripts use @-prefixed MySQL user variables (@exists, @sql) to build and
// PREPARE a conditional statement — MySqlConnector treats @name as a query parameter placeholder
// and throws "Parameter '@exists' must be defined" unless user variables are explicitly allowed.
connectionString = new MySqlConnectionStringBuilder(connectionString) { AllowUserVariables = true }.ConnectionString;

EnsureDatabase.For.MySqlDatabase(connectionString);

var upgrader = DeployChanges.To
    .MySqlDatabase(connectionString)
    .WithScriptsEmbeddedInAssembly(Assembly.GetExecutingAssembly())
    .LogToConsole()
    .Build();

var result = upgrader.PerformUpgrade();

if (!result.Successful)
{
    Console.ForegroundColor = ConsoleColor.Red;
    Console.Error.WriteLine(result.Error);
    Console.ResetColor();
    return -1;
}

Console.ForegroundColor = ConsoleColor.Green;
Console.WriteLine("Database upgrade successful.");
Console.ResetColor();
return 0;
