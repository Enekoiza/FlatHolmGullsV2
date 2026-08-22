namespace Api.IntegrationTests.Support;

using Domain.Entities;
using Shared.Formatting;

public static class SeedData
{
    public static BirdBto Bird(
        string metalRing = "GJ1234",
        string colourRingCode = "J64",
        string colourRingColour = "F",
        string? specie = "Herring Gull",
        bool alive = true,
        DateTime? ts = null) => new()
    {
        MetalRing = metalRing,
        PublicId = PublicId.Generate(),
        ColourRingCode = colourRingCode,
        ColourRingColour = colourRingColour,
        Specie = specie,
        Alive = alive,
        Sex = "Unknown",
        Ts = ts ?? new DateTime(2020, 6, 1, 0, 0, 0, DateTimeKind.Utc),
    };

    public static Spotlog Sighting(
        string metalRing,
        DateTime? ts = null,
        DateTime? submissionTs = null,
        bool isAlive = true,
        string? email = null) => new()
    {
        MetalRing = metalRing,
        Ts = ts ?? new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
        SubmissionTs = submissionTs ?? ts ?? new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
        Latitude = 51.38m,
        Longitude = -3.13m,
        IsAlive = isAlive,
        Email = email,
        PlaceName = "Flat Holm",
    };
}
