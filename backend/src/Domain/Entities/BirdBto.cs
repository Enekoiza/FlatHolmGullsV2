namespace Domain.Entities;

public sealed class BirdBto
{
    public required string MetalRing { get; set; }

    public string? Sex { get; set; }

    public string? Specie { get; set; }

    public bool Alive { get; set; }

    public string? Age { get; set; }

    public string? ColourRingCode { get; set; }

    public string? ColourRingColour { get; set; }

    public string? ColourRingPosition { get; set; }

    public decimal? Longitude { get; set; }

    public decimal? Latitude { get; set; }

    public string? GridRef { get; set; }

    public string? PlaceName { get; set; }

    public DateTime? Ts { get; set; }

    /// <summary>
    /// An opaque, unguessable public identifier — used to resolve this bird publicly wherever
    /// the metal ring must never be shown (its own record page, when it has no colour ring code
    /// to route on instead; the public document-download endpoint, for every bird regardless of
    /// colour ring). Never generated from or otherwise derived from the metal ring.
    /// </summary>
    public required string PublicId { get; set; }

    /// <summary>
    /// When true, <see cref="Alive"/> was set directly by an admin and must never be overwritten
    /// by <see cref="Application.Common.SpotlogAliveReconciler"/>'s spotlog-derived recalculation.
    /// </summary>
    public bool AliveManualOverride { get; set; }

    public DateTime? AliveOverrideSetUtc { get; set; }
}
