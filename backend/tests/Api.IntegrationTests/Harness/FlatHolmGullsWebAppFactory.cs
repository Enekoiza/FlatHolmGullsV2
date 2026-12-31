namespace Api.IntegrationTests.Harness;

using System.Globalization;
using Api.IntegrationTests.Fakes;
using Application.Abstractions;
using Infrastructure.Email;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Xunit;

/// <summary>
/// Boots the real API in-process against a dedicated test database, with every outbound
/// dependency (geocoding, email, photo storage, the clock) swapped for a fake.
/// </summary>
public sealed class FlatHolmGullsWebAppFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly DatabaseFixture database = new();

    /// <summary>The test database's connection string, for tests that must talk to MySQL directly.</summary>
    public string ConnectionString => this.database.ConnectionString;

    // AddInfrastructure now validates PhotoStorage:RootPath/EmbedStorage:RootPath are absolute
    // paths at startup (see StorageRootPath) — appsettings.json's placeholders would otherwise
    // fail every test host the moment it builds, even though ConfigureWebHost below replaces the
    // real FileSystem*Storage implementations with in-memory fakes that never touch this path.
    private readonly string storageRootPath =
        Path.Combine(Path.GetTempPath(), "flatholmgulls-tests-storage-" + Guid.NewGuid().ToString("N"));

    public FakeEmailSender EmailSender { get; } = new();

    public FakeEmailQueue EmailQueue { get; } = new();

    public InMemoryPhotoStorage PhotoStorage { get; } = new();

    public InMemoryEmbedStorage EmbedStorage { get; } = new();

    public FakeReverseGeocoder Geocoder { get; } = new();

    public FixedDateTimeProvider Clock { get; } = new();

    // A test-owned instance (registered below, overriding Infrastructure.DependencyInjection's
    // appsettings-bound one) so a test can lower a cap without an env var, and so it can be reset
    // to defaults between tests — see IntegrationTestBase.InitializeAsync.
    public ExportOptions ExportOptions { get; } = new();

    public const string AdminUserName = "integration-admin";
    public const string AdminPassword = "Integration-Test-P4ssword!";
    public const int LoginPermitLimit = 400;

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
        // but it must stay above every /auth/login call the rest of the suite makes from the
        // shared (unforwarded) partition in one run (about 200 at this point). It has been raised
        // from 20 to 50, then 200, then 400 as the suite grew. 400 leaves headroom roughly equal
        // to the suite's entire current login volume; the cost is linear and small, since
        // LoginRateLimitTests takes about 6 s at 200 and the extra ~200 failed PBKDF2 logins add
        // a few seconds. LoginRateLimitTests reads LoginPermitLimit, so the two cannot drift apart.
        Environment.SetEnvironmentVariable("RateLimiting__Login__PermitLimit", LoginPermitLimit.ToString(CultureInfo.InvariantCulture));
        Environment.SetEnvironmentVariable("RateLimiting__Login__WindowSeconds", "900");
        Environment.SetEnvironmentVariable("RateLimiting__Login__QueueLimit", "0");
        // GlobalLimiter applies to every request regardless of which named policy (if any) also
        // applies — without raising it here the same way PermitLimit is raised above, the full
        // suite's combined request volume across 200+ tests sharing one (unforwarded) IP
        // partition would trip it well before any individual test's own policy.
        // Every account test comes from one address, so this stays out of their way.
        Environment.SetEnvironmentVariable("RateLimiting__Account__PermitLimit", "100000");
        Environment.SetEnvironmentVariable("RateLimiting__Global__PermitLimit", "100000");
        Environment.SetEnvironmentVariable("RateLimiting__Global__WindowSeconds", "1");
        // HealthRateLimitTests relies on Health's own small default (30/60s, see RateLimiting.cs)
        // being small enough to reach without thousands of requests, so it's left unraised here.
        // Reference's window must be set explicitly to something bigger than 1s: RateLimiting.cs
        // falls back to the generic RateLimiting:WindowSeconds (set to "1" above) when
        // Reference:WindowSeconds isn't present, not to Reference's own 60s appsettings default —
        // a 1s window made ReferenceRateLimitTests flaky, since 50 sequential MediatR+MySQL
        // round-trips can cross a window boundary on a loaded runner and silently reset the
        // counter. Reference's own isolated (X-Forwarded-For) partition keeps this safe from the
        // rest of the suite even with the now-shared 60s window.
        Environment.SetEnvironmentVariable("RateLimiting__Reference__PermitLimit", "50");
        Environment.SetEnvironmentVariable("RateLimiting__Reference__WindowSeconds", "60");
        Environment.SetEnvironmentVariable("ForwardedHeaders__ForwardLimit", "2");
        // Deliberately small (but still above what SubmitSightingTests/BirdStatusTests upload)
        // so UploadLimitTests can trip the request-too-large path without sending megabytes of
        // test data.
        Environment.SetEnvironmentVariable("Upload__MaxFileCount", "3");
        Environment.SetEnvironmentVariable("Upload__MaxFileSizeBytes", "2000");
        // Room for ten full-size test photos, so the batch's combined limit can be exceeded
        // while every single photo stays within its own.
        Environment.SetEnvironmentVariable("Upload__MaxBatchSizeBytes", "20000");
        // appsettings.json ships a placeholder ("https://<spa-host>") that doesn't parse as a
        // real URI — fine as long as nothing validates it, but Program.cs now fails startup if
        // Cors:AllowedOrigins is empty or contains anything that isn't a well-formed absolute
        // URI, and this process runs as "Production" (no ASPNETCORE_ENVIRONMENT override), so it
        // never picks up appsettings.Development.json's real localhost origins either.
        Environment.SetEnvironmentVariable("Cors__AllowedOrigins__0", "https://tests.invalid");
        Environment.SetEnvironmentVariable("PhotoStorage__RootPath", Path.Combine(this.storageRootPath, "photos"));
        Environment.SetEnvironmentVariable("EmbedStorage__RootPath", Path.Combine(this.storageRootPath, "embeds"));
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

        // AddInfrastructure's startup validation (StorageRootPath.Require) actually creates and
        // write-probes this directory during host build, even though ConfigureWebHost below
        // swaps in the in-memory fakes before any request runs — so this isn't just defensive.
        // Best-effort: a transient AV/handle-lock failure on a recursive delete (common enough on
        // Windows CI runners) should not fail the whole suite over a temp directory nothing but
        // this factory itself ever touches.
        try
        {
            if (Directory.Exists(this.storageRootPath))
            {
                Directory.Delete(this.storageRootPath, recursive: true);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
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
            services.AddSingleton(this.ExportOptions);

            // TestServer requests have no real socket, so Connection.RemoteIpAddress starts
            // null/untrusted. Clearing KnownIPNetworks/KnownProxies (documented ASP.NET Core
            // "trust all" configuration) lets ForwardedHeadersTests exercise ForwardLimit the
            // same way production does behind Caddy, without needing a real proxy chain.
            services.Configure<ForwardedHeadersOptions>(options =>
            {
                options.KnownIPNetworks.Clear();
                options.KnownProxies.Clear();
            });

            // Nothing in the test suite writes to the real EmailQueue (tests replace IEmailQueue
            // with a fake — see EmailQueue above), so this does no work here; it only sat on the
            // critical path of every test run's teardown, where a race between its own StopAsync
            // and Dispose() (now fixed, but confirmed via a CI reproduction — see
            // EmailQueueProcessor.StopAsync) could fault the whole run despite every test passing.
            // Its own shutdown behaviour is already covered directly by EmailQueueProcessorTests,
            // which construct and stop it in isolation.
            var hostedService = services.SingleOrDefault(
                d => d.ServiceType == typeof(IHostedService) && d.ImplementationType == typeof(EmailQueueProcessor));
            if (hostedService is not null)
            {
                services.Remove(hostedService);
            }
        });
    }
}
