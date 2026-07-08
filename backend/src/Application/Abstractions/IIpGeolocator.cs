namespace Application.Abstractions;

public interface IIpGeolocator
{
    Task<IpGeolocation?> LocateAsync(string? ip, CancellationToken cancellationToken);
}

public sealed record IpGeolocation(string? Country, string? City);
