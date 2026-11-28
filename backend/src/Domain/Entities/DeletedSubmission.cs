namespace Domain.Entities;

/// <summary>
/// The idempotency key of a sighting an administrator deleted, kept so that a late retry cannot
/// create it again.
/// </summary>
public sealed class DeletedSubmission
{
    public Guid SubmissionId { get; set; }

    public DateTime DeletedTs { get; set; }
}
