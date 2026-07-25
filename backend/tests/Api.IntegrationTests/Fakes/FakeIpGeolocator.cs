namespace Api.IntegrationTests.Fakes;

using Application.Abstractions;

/// <summary>Replaces the real ip-api.com client so tests never make outbound HTTP calls.</summary>
public sealed class FakeIpGeolocator : IIpGeolocator
{
    public Task<IpGeolocation?> LocateAsync(string? ip, CancellationToken cancellationToken) =>
        Task.FromResult<IpGeolocation?>(new IpGeolocation("Testland", "Test City"));
}
