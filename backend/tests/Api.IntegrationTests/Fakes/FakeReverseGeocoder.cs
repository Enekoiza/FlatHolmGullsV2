namespace Api.IntegrationTests.Fakes;

using Application.Abstractions;

/// <summary>Replaces the real Google Geocoding client so tests never make outbound HTTP calls.</summary>
public sealed class FakeReverseGeocoder : IReverseGeocoder
{
    public const string PlaceName = "Test Place, Flat Holm";

    public int CallCount { get; private set; }

    public Task<string?> GetPlaceNameAsync(decimal latitude, decimal longitude, CancellationToken cancellationToken)
    {
        this.CallCount++;
        return Task.FromResult<string?>(PlaceName);
    }

    public void Reset() => this.CallCount = 0;
}
