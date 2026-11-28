namespace Api.IntegrationTests.Fakes;

using Application.Abstractions;

/// <summary>Replaces the real Google Geocoding client so tests never make outbound HTTP calls.</summary>
public sealed class FakeReverseGeocoder : IReverseGeocoder
{
    public const string PlaceName = "Test Place, Flat Holm";

    public int CallCount { get; private set; }

    /// <summary>Runs during the lookup, so a test can change data while a submission is in progress.</summary>
    public Func<Task>? BeforeReturn { get; set; }

    public async Task<string?> GetPlaceNameAsync(decimal latitude, decimal longitude, CancellationToken cancellationToken)
    {
        this.CallCount++;

        if (this.BeforeReturn is not null)
        {
            await this.BeforeReturn();
        }

        return PlaceName;
    }

    public void Reset()
    {
        this.CallCount = 0;
        this.BeforeReturn = null;
    }
}
