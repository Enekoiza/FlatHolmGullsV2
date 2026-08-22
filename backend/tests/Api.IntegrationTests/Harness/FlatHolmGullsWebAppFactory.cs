namespace Api.IntegrationTests.Harness;

using Api.IntegrationTests.Fakes;
using Application.Abstractions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

/// <summary>
/// Boots the real API in-process against a dedicated test database, with every outbound
/// dependency (geocoding, email, photo storage, the clock) swapped for a fake.
/// </summary>
public sealed class FlatHolmGullsWebAppFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly DatabaseFixture database = new();

    public FakeEmailSender EmailSender { get; } = new();

    public FakeEmailQueue EmailQueue { get; } = new();

    public InMemoryPhotoStorage PhotoStorage { get; } = new();

    public InMemoryEmbedStorage EmbedStorage { get; } = new();

    public FakeReverseGeocoder Geocoder { get; } = new();

    public FixedDateTimeProvider Clock { get; } = new();

    public const string AdminUserName = "integration-admin";
    public const string AdminPassword = "Integration-Test-P4ssword!";

    public FlatHolmGullsWebAppFactory()
    {
        // Program.cs reads these eagerly as plain values while assembling services — a
        // connection string is captured into a closure, JwtOptions/rate-limit thresholds are
        // read into local variables — all *before* WebApplicationFactory gets a chance to run
        // ConfigureAppConfiguration. By the time that callback would apply, it's too late.
        // Setting process-scoped env vars here, before the host is built, is the only override
        // point that actually lands — and it only affects this test process, never the
        // machine-wide values.
        Environment.SetEnvironmentVariable("ConnectionStrings__FlatHolmGulls", this.database.ConnectionString);
        Environment.SetEnvironmentVariable("Jwt__SigningKey", "integration-tests-signing-key-not-a-real-secret-32chars");
        Environment.SetEnvironmentVariable("Jwt__Issuer", "FlatHolmGullsTests");
        Environment.SetEnvironmentVariable("Jwt__Audience", "FlatHolmGullsTests");
        Environment.SetEnvironmentVariable("Jwt__ExpiryMinutes", "60");
        Environment.SetEnvironmentVariable("Admin__UserName", AdminUserName);
        Environment.SetEnvironmentVariable("Admin__Password", AdminPassword);
        Environment.SetEnvironmentVariable("Admin__Email", "integration-admin@example.test");
        Environment.SetEnvironmentVariable("RateLimiting__PermitLimit", "100000");
        Environment.SetEnvironmentVariable("RateLimiting__WindowSeconds", "1");
        Environment.SetEnvironmentVariable("RateLimiting__QueueLimit", "0");
        // Deliberately low so LoginRateLimitTests can trip the 429 without thousands of requests,
        // but comfortably above the legitimate /auth/login calls the rest of the suite makes
        // from the shared (unforwarded) partition within the same test run — that count grows
        // as the suite grows, so this needs generous headroom rather than tracking the exact
        // total (it crept up to the old limit of 20, then 50, as the suite grew; 200 removes
        // this class of flakiness rather than deferring it again).
        Environment.SetEnvironmentVariable("RateLimiting__Login__PermitLimit", "200");
        Environment.SetEnvironmentVariable("RateLimiting__Login__WindowSeconds", "900");
        Environment.SetEnvironmentVariable("RateLimiting__Login__QueueLimit", "0");
        // The seeded admin user is excluded from Respawn's per-test reset (see DatabaseFixture),
        // so Identity's own lockout state on it persists across the whole test run —
        // LoginRateLimitTests alone sends 200 wrong-password attempts against it. Left at
        // Identity's own default in production, but raised here so that test (and any other
        // legitimately-failed-login test) can never lock the one shared admin account out for
        // the rest of the suite.
        Environment.SetEnvironmentVariable("Identity__Lockout__MaxFailedAccessAttempts", "10000");
        Environment.SetEnvironmentVariable("ForwardedHeaders__ForwardLimit", "2");
        // Deliberately small (but still above what SubmitSightingTests/BirdStatusTests upload)
        // so UploadLimitTests can trip the request-too-large path without sending megabytes of
        // test data.
        Environment.SetEnvironmentVariable("Upload__MaxFileCount", "3");
        Environment.SetEnvironmentVariable("Upload__MaxFileSizeBytes", "2000");
        Environment.SetEnvironmentVariable("Eniflare__Url", string.Empty);
        Environment.SetEnvironmentVariable("Eniflare__ApiKey", string.Empty);
        Environment.SetEnvironmentVariable("GoogleGeoLocApiKey", string.Empty);
        Environment.SetEnvironmentVariable("Resend__ApiKey", string.Empty);
    }

    public async ValueTask InitializeAsync()
    {
        await this.database.InitializeAsync();

        // Force the host to build now (rather than lazily on the first HTTP request) so
        // AdminSeeder has run and the seeded admin user exists before any test uses it.
        _ = this.Services;
    }

    public Task ResetAsync() => this.database.ResetAsync();

    public override async ValueTask DisposeAsync()
    {
        await this.database.DisposeAsync();
        await base.DisposeAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureServices(services =>
        {
            services.AddSingleton<IReverseGeocoder>(this.Geocoder);
            services.AddSingleton<IIpGeolocator, FakeIpGeolocator>();
            services.AddSingleton<IEmailSender>(this.EmailSender);
            services.AddSingleton<IEmailQueue>(this.EmailQueue);
            services.AddSingleton<IPhotoStorage>(this.PhotoStorage);
            services.AddSingleton<IEmbedStorage>(this.EmbedStorage);
            services.AddSingleton<IDateTimeProvider>(this.Clock);

            // TestServer requests have no real socket, so Connection.RemoteIpAddress starts
            // null/untrusted. Clearing KnownIPNetworks/KnownProxies (documented ASP.NET Core
            // "trust all" configuration) lets ForwardedHeadersTests exercise ForwardLimit the
            // same way production does behind Caddy, without needing a real proxy chain.
            services.Configure<ForwardedHeadersOptions>(options =>
            {
                options.KnownIPNetworks.Clear();
                options.KnownProxies.Clear();
            });
        });
    }
}
