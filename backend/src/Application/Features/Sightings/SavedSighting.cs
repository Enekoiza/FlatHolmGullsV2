namespace Application.Features.Sightings;

using Domain.Entities;

/// <summary>A sighting newly saved by a batch, as the admin summary email describes it.</summary>
public sealed record SavedSighting(BirdBto Bird, Spotlog Spotlog, int PhotoCount, bool BecameDead);
