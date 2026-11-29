namespace Application.Features.Admin.Birds;

using Domain.Entities;
using Shared.Formatting;

public sealed record AdminBirdDto(
    string MetalRing,
    string? ColourRingCode,
    string? ColourRingColour,
    string? Sex,
    string? Specie,
    bool Alive,
    string? Age,
    string? ColourRingPosition,
    decimal? Latitude,
    decimal? Longitude,
    string? GridRef,
    string? PlaceName,
    DateTime? RingedDateUtc,
    string? RingedDateDisplay,
    bool AliveManualOverride,
    DateTime? AliveOverrideSetUtc)
{
    internal static AdminBirdDto From(BirdBto bird) => new(
        bird.MetalRing,
        bird.ColourRingCode,
        bird.ColourRingColour,
        bird.Sex,
        bird.Specie,
        bird.Alive,
        bird.Age,
        bird.ColourRingPosition,
        bird.Latitude,
        bird.Longitude,
        bird.GridRef,
        bird.PlaceName,
        bird.Ts,
        bird.Ts?.ToBritishDate(),
        bird.AliveManualOverride,
        bird.AliveOverrideSetUtc);
}
