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

    // A test-owned instance (registered below, overriding Infrastructure.DependencyInjection's
    // appsettings-bound one) so a test can lower a cap without an env var, and so it can be reset
    // to defaults between tests — see IntegrationTestBase.InitializeAsync.
    public ExportOptions ExportOptions { get; } = new();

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
        // GlobalLimiter applies to every request regardless of which named policy (if any) also
        // applies — without raising it here the same way PermitLimit is raised above, the full
        // suite's combined request volume across 200+ tests sharing one (unforwarded) IP
        // partition would trip it well before any individual test's own policy.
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
        // appsettings.json ships a placeholder ("https://<spa-host>") that doesn't parse as a
        // real URI — fine as long as nothing validates it, but Program.cs now fails startup if
        // Cors:AllowedOrigins is empty or contains anything that isn't a well-formed absolute
        // URI, and this process runs as "Production" (no ASPNETCORE_ENVIRONMENT override), so it
        // never picks up appsettings.Development.json's real localhost origins either.
        Environment.SetEnvironmentVariable("Cors__AllowedOrigins__0", "https://tests.invalid");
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
        try
        {
            await base.DisposeAsync();
        }
        catch (Exception exception)
        {
            // WebApplicationFactory.DisposeAsync awaits Host.StopAsync with no try/catch of its
            // own — if any hosted service's StopAsync throws, that surfaces here as an
            // AggregateException, which xUnit then reports only by type ("threw in Dispose"),
            // with no message or stack trace. This has been intermittently failing CI (all tests
            // passing, the run still exiting non-zero) with no way to tell which resource is
            // actually throwing.
            //
            // Written to a file, not Console.Error: `dotnet test` (the VSTest pipeline CI uses)
            // does not forward the test host's console output to its own output at all — verified
            // by the total absence of this app's own Serilog console lines (which appear
            // abundantly running the same suite directly via the xunit console runner) anywhere
            // in a CI log, passing or failing. A file survives regardless, and the CI workflow
            // step below prints it (only if it exists) after the test step, whether that step
            // passed or failed.
            var path = Path.Combine(AppContext.BaseDirectory, "teardown-failure.log");
            await File.WriteAllTextAsync(path, FormatExceptionTree(exception, 0));
            throw;
        }
    }

    private static string FormatExceptionTree(Exception exception, int depth)
    {
        var indent = new string(' ', depth * 2);
        var text = $"{indent}{exception.GetType().FullName}: {exception.Message}\n{indent}{exception.StackTrace}\n";

        if (exception is AggregateException aggregate)
        {
            foreach (var inner in aggregate.InnerExceptions)
            {
                text += FormatExceptionTree(inner, depth + 1);
            }
        }
        else if (exception.InnerException is not null)
        {
            text += FormatExceptionTree(exception.InnerException, depth + 1);
        }

        return text;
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
        });
    }
}
