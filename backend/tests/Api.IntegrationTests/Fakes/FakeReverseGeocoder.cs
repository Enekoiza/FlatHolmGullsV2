namespace Api.IntegrationTests.Fakes;

using Application.Abstractions;

/// <summary>Replaces the real Google Geocoding client so tests never make outbound HTTP calls.</summary>
public sealed class FakeReverseGeocoder : IReverseGeocoder
{
    public const string PlaceName = "Test Place, Flat Holm";

    public Task<string?> GetPlaceNameAsync(decimal latitude, decimal longitude, CancellationToken cancellationToken) =>
        Task.FromResult<string?>(PlaceName);
}
