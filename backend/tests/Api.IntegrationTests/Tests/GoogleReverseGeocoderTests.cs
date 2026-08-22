namespace Api.IntegrationTests.Tests;

using System.Net;
using Infrastructure.Geocoding;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Shouldly;
using Xunit;

/// <summary>
/// Covers the null-vs-empty-string distinction GetPlaceNameAsync returns: null means "ask again
/// later" (a transient failure), empty string means "Google gave a definitive answer: nothing
/// nameable here" (LookupBirdQueryHandler's caller stores a permanent sentinel for that and never
/// re-asks). Collapsing both into null was the bug — a coordinate Google can never name got
/// re-geocoded (a billed call) on every single future request for that bird's page.
/// </summary>
public sealed class GoogleReverseGeocoderTests
{
    private static GoogleReverseGeocoder CreateGeocoder(string responseJson, HttpStatusCode statusCode = HttpStatusCode.OK)
    {
        var handler = new StubHandler(responseJson, statusCode);
        var httpClient = new HttpClient(handler) { BaseAddress = new Uri("https://maps.googleapis.com/") };
        var options = Options.Create(new GoogleGeocodingOptions { ApiKey = "test-key" });
        return new GoogleReverseGeocoder(httpClient, options, NullLogger<GoogleReverseGeocoder>.Instance);
    }

    [Fact]
    public async Task ZERO_RESULTS_returns_an_empty_string_not_null()
    {
        var geocoder = CreateGeocoder("""{"status":"ZERO_RESULTS","results":[]}""");

        var placeName = await geocoder.GetPlaceNameAsync(0, 0, CancellationToken.None);

        placeName.ShouldBe(string.Empty);
    }

    [Fact]
    public async Task A_successful_response_with_no_usable_result_returns_an_empty_string_not_null()
    {
        var geocoder = CreateGeocoder("""{"status":"OK","results":[]}""");

        var placeName = await geocoder.GetPlaceNameAsync(0, 0, CancellationToken.None);

        placeName.ShouldBe(string.Empty);
    }

    [Fact]
    public async Task OVER_QUERY_LIMIT_returns_null_so_a_future_request_retries()
    {
        var geocoder = CreateGeocoder("""{"status":"OVER_QUERY_LIMIT","results":[]}""");

        var placeName = await geocoder.GetPlaceNameAsync(0, 0, CancellationToken.None);

        placeName.ShouldBeNull();
    }

    [Fact]
    public async Task A_status_OK_response_with_a_malformed_results_field_returns_null_not_a_sentinel()
    {
        // A schema anomaly (an API change, a truncated body) — not Google's actual answer about
        // this coordinate — must stay retryable, not get permanently cached as "no place here".
        var geocoder = CreateGeocoder("""{"status":"OK","results":"not-an-array"}""");

        var placeName = await geocoder.GetPlaceNameAsync(0, 0, CancellationToken.None);

        placeName.ShouldBeNull();
    }

    [Fact]
    public async Task A_real_transport_failure_returns_null()
    {
        var geocoder = CreateGeocoder("not json", HttpStatusCode.InternalServerError);

        var placeName = await geocoder.GetPlaceNameAsync(0, 0, CancellationToken.None);

        placeName.ShouldBeNull();
    }

    [Fact]
    public async Task An_ok_response_with_a_formatted_address_returns_it()
    {
        var geocoder = CreateGeocoder(
            """{"status":"OK","results":[{"formatted_address":"Flat Holm, Wales","types":[]}]}""");

        var placeName = await geocoder.GetPlaceNameAsync(51.38m, -3.13m, CancellationToken.None);

        placeName.ShouldBe("Flat Holm, Wales");
    }

    private sealed class StubHandler(string responseJson, HttpStatusCode statusCode) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(statusCode) { Content = new StringContent(responseJson) });
    }
}
