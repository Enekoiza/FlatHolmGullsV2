namespace Application.Abstractions;

public interface IReverseGeocoder
{
    Task<string?> GetPlaceNameAsync(decimal latitude, decimal longitude, CancellationToken cancellationToken);
}
