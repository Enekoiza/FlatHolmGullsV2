namespace Shared.Formatting;

using System.Security.Cryptography;

/// <summary>
/// Generates the opaque public identifier used wherever a bird must be resolvable without ever
/// revealing its metal ring — 16 lowercase hex characters (64 bits), cryptographically random so
/// it's unguessable, matching the same shape 0023_birdbto_public_id.sql's backfill produces
/// (SUBSTRING(SHA2(UUID(), 256), 1, 16)) so old and newly-created birds are indistinguishable.
/// </summary>
public static class PublicId
{
    public static string Generate() => Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(8));
}
