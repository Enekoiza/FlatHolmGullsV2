namespace Api.IntegrationTests.Harness;

using Domain.Entities;
using Microsoft.AspNetCore.Identity;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Api.Endpoints;
using Application.Abstractions;
using Application.Features.Auth.Login;
using Infrastructure.Persistence;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

[Collection(IntegrationCollection.Name)]
public abstract class IntegrationTestBase : IAsyncLifetime
{
    protected readonly FlatHolmGullsWebAppFactory Factory;

    protected IntegrationTestBase(FlatHolmGullsWebAppFactory factory)
    {
        this.Factory = factory;
    }

    /// <summary>Runs before every test method — xunit creates a fresh instance of the test class each time.</summary>
    public async ValueTask InitializeAsync()
    {
        await this.Factory.ResetAsync();

        // The factory (and its fakes) is shared across every test in the collection, so state
        // one test leaves behind — a moved clock, captured emails — must not leak into the next.
        // The baseline is real time, not an arbitrary fixed date: JWTs are minted using this
        // same clock, and a token born in the past would already be expired by the time the
        // real JWT-bearer middleware checks it against actual wall-clock time. Truncated to
        // whole seconds because `datetime` columns (e.g. spotlog.SubmissionTs) have no
        // fractional-second precision — an untruncated value would round-trip through MySQL
        // as slightly smaller than what a test compares it against, breaking boundary checks.
        var now = DateTime.UtcNow;
        this.Factory.Clock.UtcNow = new DateTime(now.Ticks - (now.Ticks % TimeSpan.TicksPerSecond), DateTimeKind.Utc);
        this.Factory.EmailSender.Sent.Clear();
        this.Factory.EmailQueue.Enqueued.Clear();
        this.Factory.EmailQueue.BeforeEnqueue = null;
        this.Factory.PhotoStorage.Reset();
        this.Factory.EmbedStorage.Reset();
        this.Factory.Geocoder.Reset();
        // Copied from a fresh instance rather than hardcoded, so a changed default in
        // ExportOptions doesn't leave this reset silently asserting against a stale one.
        var exportDefaults = new ExportOptions();
        this.Factory.ExportOptions.MaxCsvRows = exportDefaults.MaxCsvRows;
        this.Factory.ExportOptions.MaxXlsxRows = exportDefaults.MaxXlsxRows;
        this.Factory.ExportOptions.MaxBirdsCsvRows = exportDefaults.MaxBirdsCsvRows;
        this.Factory.ExportOptions.MaxBirdsXlsxRows = exportDefaults.MaxBirdsXlsxRows;

        // /statistics and /news both opt into a 10-minute output cache (see StatisticsEndpoints,
        // NewsEndpoints) — without evicting them, one test's response would leak into the next
        // test's assertions on data this reset just wiped out.
        using var scope = this.Factory.Services.CreateScope();
        var outputCache = scope.ServiceProvider.GetRequiredService<IOutputCacheStore>();
        await outputCache.EvictByTagAsync(StatisticsEndpoints.StatisticsOutputCacheTag, CancellationToken.None);
        await outputCache.EvictByTagAsync(NewsEndpoints.NewsOutputCacheTag, CancellationToken.None);
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    protected HttpClient CreateClient() => this.Factory.CreateClient();

    protected async Task<HttpClient> CreateAuthenticatedClientAsync()
    {
        var client = this.CreateClient();
        var login = await client.PostAsJsonAsync(
            "/auth/login",
            new LoginRequest(FlatHolmGullsWebAppFactory.AdminUserName, FlatHolmGullsWebAppFactory.AdminPassword));
        login.EnsureSuccessStatusCode();

        var response = await login.Content.ReadFromJsonAsync<LoginResponse>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", response!.AccessToken);
        return client;
    }

    public const string UserPassword = "a long user passphrase";

    /// <summary>Creates a confirmed, ordinary account without going through the email flow.</summary>
    protected async Task<string> CreateUserAsync(
        string email = "ann@example.test", string firstName = "Ann", string surname = "Observer")
    {
        using var scope = this.Factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
        var user = new IdentityUser { UserName = email, Email = email, EmailConfirmed = true };
        var created = await userManager.CreateAsync(user, UserPassword);
        Assert.True(created.Succeeded, string.Join("; ", created.Errors.Select(e => e.Description)));

        var dbContext = scope.ServiceProvider.GetRequiredService<FlatHolmGullsDbContext>();
        dbContext.UserProfiles.Add(new UserProfile
        {
            UserId = user.Id,
            FirstName = firstName,
            Surname = surname,
            RegisteredTs = this.Factory.Clock.UtcNow,
        });
        await dbContext.SaveChangesAsync();
        return user.Id;
    }

    /// <summary>A client signed in as an existing account.</summary>
    protected async Task<HttpClient> SignInAsync(string email, string password = UserPassword)
    {
        var client = this.CreateClient();
        var login = await client.PostAsJsonAsync("/auth/login", new LoginRequest(email, password));
        login.EnsureSuccessStatusCode();
        var response = await login.Content.ReadFromJsonAsync<LoginResponse>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", response!.AccessToken);
        return client;
    }

    protected async Task<HttpClient> CreateUserClientAsync(
        string email = "ann@example.test", string firstName = "Ann", string surname = "Observer")
    {
        await this.CreateUserAsync(email, firstName, surname);
        return await this.SignInAsync(email);
    }

    /// <summary>Runs <paramref name="action"/> against a fresh scoped <see cref="FlatHolmGullsDbContext"/> and saves.</summary>
    protected async Task SeedAsync(Func<FlatHolmGullsDbContext, Task> action)
    {
        using var scope = this.Factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<FlatHolmGullsDbContext>();
        await action(dbContext);
        await dbContext.SaveChangesAsync();
    }
}
