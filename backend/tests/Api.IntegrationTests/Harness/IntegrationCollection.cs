namespace Api.IntegrationTests.Harness;

using Xunit;

/// <summary>
/// All integration tests share one database and one host, so they must run serially —
/// parallel tests would step on each other's Respawn resets.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class IntegrationCollection : ICollectionFixture<FlatHolmGullsWebAppFactory>
{
    public const string Name = "Integration";
}
