namespace Domain.Entities;

public sealed class Spotlog
{
    public int SpotId { get; set; }

    public DateTime Ts { get; set; }

    // spotlog is a pre-existing table (see backend/README.md "Prerequisites") whose real schema
    // allows NULL here on legacy rows, despite 0001_schema.sql's NOT NULL never having actually
    // applied to it — see 0015_spotlog_submissionts_nullable.sql.
    public DateTime? SubmissionTs { get; set; }

    public decimal Longitude { get; set; }

    public decimal Latitude { get; set; }

    public string? Email { get; set; }

    public string? GridRef { get; set; }

    public string? PlaceName { get; set; }

    public string? Age { get; set; }

    public string? MetalRing { get; set; }

    public string? Notes { get; set; }

    public bool IsAlive { get; set; }

    /// <summary>
    /// Client-generated identifier that makes a retried submission idempotent. Null for legacy
    /// rows and for submissions made without one.
    /// </summary>
    public Guid? SubmissionId { get; set; }

    /// <summary>
    /// Versioned digest (<c>v&lt;n&gt;:&lt;hex&gt;</c>) of the details originally submitted with
    /// <see cref="SubmissionId"/>, used to tell a retry from a reused key. Set only when
    /// SubmissionId is set, and null on rows created before
    /// 0025_spotlog_submission_fingerprint.sql. Admin paths must never update it.
    /// </summary>
    public string? SubmissionFingerprint { get; set; }

    /// <summary>The account that sent the sighting; null when it was sent without signing in.</summary>
    public string? UserId { get; set; }
}
