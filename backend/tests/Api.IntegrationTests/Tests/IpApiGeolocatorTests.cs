namespace Api.IntegrationTests.Tests;

using System.Net;
using System.Net.Http.Json;
using Infrastructure.Geocoding;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;
using Xunit;

/// <summary>
/// A transient failure (timeout, non-2xx, cancelled request) must not be cached as "no
/// location" — otherwise a single bad call blinds every visit from that IP for 24 hours even
/// though the service recovers on the very next request.
/// </summary>
public sealed class IpApiGeolocatorTests
{
    [Fact]
    public async Task A_failed_lookup_is_not_cached_and_the_next_call_reaches_the_network_again()
    {
        var handler = new SequencedHandler(
            _ => throw new HttpRequestException("simulated transport failure"),
            _ => new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new { status = "success", country = "United Kingdom", city = "Cardiff" }),
            });

        var httpClient = new HttpClient(handler) { BaseAddress = new Uri("http://ip-api.test/") };
        var geolocator = new IpApiGeolocator(httpClient, new MemoryCache(new MemoryCacheOptions()), NullLogger<IpApiGeolocator>.Instance);

        var first = await geolocator.LocateAsync("8.8.8.8", CancellationToken.None);
        first.ShouldBeNull();

        var second = await geolocator.LocateAsync("8.8.8.8", CancellationToken.None);

        second.ShouldNotBeNull();
        second!.City.ShouldBe("Cardiff");
        handler.CallCount.ShouldBe(2);
    }

    private sealed class SequencedHandler(params Func<HttpRequestMessage, HttpResponseMessage>[] responses) : HttpMessageHandler
    {
        public int CallCount { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var index = this.CallCount;
            this.CallCount++;
            var response = responses[index](request);
            return Task.FromResult(response);
        }
    }
}
