namespace Application.Features.Birds.Export;

using Domain.Entities;
using Shared.Formatting;

/// <summary>Shared by the single and the combined download, so both publish the same fields.</summary>
internal static class BirdExportModelFactory
{
    /// <param name="bird">The bird the document is about.</param>
    /// <param name="spotlogs">That bird's sightings, oldest first.</param>
    public static BirdExportModel Create(BirdBto bird, IEnumerable<Spotlog> spotlogs) => new(
        ColourRingCode.PublicDisplayRing(bird.ColourRingColour, bird.ColourRingCode, bird.PublicId),
        bird.Specie,
        bird.Sex,
        bird.Ts?.ToBritishDate(),
        bird.Age,
        bird.ColourRingColour,
        bird.ColourRingCode,
        bird.ColourRingPosition,
        bird.Alive,
        bird.PlaceName,
        bird.Latitude,
        bird.Longitude,
        spotlogs
            .Select(s => new BirdExportSighting(
                s.Ts.ToBritishDate(),
                s.PlaceName,
                s.Latitude,
                s.Longitude,
                s.Age,
                s.IsAlive))
            .ToList());
}
