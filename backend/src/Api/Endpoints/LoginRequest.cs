namespace Api.Endpoints;

public sealed record LoginRequest(string EmailOrUsername, string Password, bool KeepSignedIn = false);
