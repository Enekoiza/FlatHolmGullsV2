namespace Shared.Errors;

public static class ErrorCodes
{
    public const string ColourRingNotFound = "colour_ring_not_found";

    public const string SpeciesMismatch = "species_mismatch";

    public const string BirdMarkedDead = "bird_marked_dead";

    public const string IdempotencyKeyReused = "idempotency_key_reused";

    public const string SubmissionDeleted = "submission_deleted";

    public const string BirdNotFound = "bird_not_found";

    public const string ObserverNotFound = "observer_not_found";

    public const string ValidationFailed = "validation_failed";

    public const string InvalidCredentials = "invalid_credentials";

    public const string RequestTooLarge = "request_too_large";

    public const string MalformedRequest = "malformed_request";

    public const string BadRequest = "bad_request";

    public const string ImportFailed = "import_failed";

    public const string RecipientAlreadyExists = "recipient_already_exists";

    public const string RecipientNotFound = "recipient_not_found";

    public const string SpotlogNotFound = "spotlog_not_found";

    public const string PhotoNotFound = "photo_not_found";

    public const string PhotoFileNotDeleted = "photo_file_not_deleted";

    public const string PreferenceTokenNotFound = "preference_token_not_found";

    public const string NewsNotFound = "news_not_found";

    public const string ExportTooLarge = "export_too_large";

    public const string RateLimited = "rate_limited";

    public const string Unexpected = "unexpected_error";

    public const string InvalidToken = "invalid_token";

    public const string AccountBanned = "account_banned";

    public const string SessionExpired = "session_expired";

    public const string AccountNotFound = "account_not_found";

    public const string WrongPassword = "wrong_password";

    public const string ObserverHasAccount = "observer_has_account";
}
