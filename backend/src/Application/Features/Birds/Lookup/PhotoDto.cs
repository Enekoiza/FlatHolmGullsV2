namespace Application.Features.Birds.Lookup;

using Domain.Entities;

public sealed record PhotoDto(int Id, string PhotoName, string Url, int? SpotId)
{
    internal static PhotoDto From(Photo photo) =>
        new(photo.Id, photo.PhotoName, $"/photos/{Uri.EscapeDataString(photo.PhotoName)}", photo.SpotId);
}
