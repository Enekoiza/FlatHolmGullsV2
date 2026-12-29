namespace Api.Endpoints;

public sealed record ChangePasswordRequest(string? CurrentPassword, string? NewPassword, bool KeepSignedIn = false);
