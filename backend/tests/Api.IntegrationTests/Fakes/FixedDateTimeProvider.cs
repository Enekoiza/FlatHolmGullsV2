namespace Api.IntegrationTests.Fakes;

using Application.Abstractions;

/// <summary>
/// A controllable clock so tests can pin "now" instead of racing the real one. Defaults to the
/// real time — JWTs are minted using this same clock (see <c>JwtTokenGenerator</c>), so a token
/// issued while the clock is parked in the past would already be expired by the time the real
/// JWT-bearer middleware validates it against actual wall-clock time.
/// </summary>
public sealed class FixedDateTimeProvider : IDateTimeProvider
{
    public DateTime UtcNow { get; set; } = DateTime.UtcNow;
}
