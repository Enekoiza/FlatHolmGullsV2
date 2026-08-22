namespace Infrastructure;

using Application.Abstractions;
using Infrastructure.Audit;
using Infrastructure.Documents;
using Infrastructure.Email;
using Infrastructure.Geocoding;
using Infrastructure.Html;
using Infrastructure.Identity;
using Infrastructure.Import;
using Infrastructure.Persistence;
using Infrastructure.Storage;
using Infrastructure.Time;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MySqlConnector;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Memory;

public static class DependencyInjection
{
    public const string ConnectionStringName = "FlatHolmGulls";

    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        // Backstop behind FileSystemPhotoStorage's own pixel-count check (which rejects an
        // oversized image before this would ever be hit): caps the single largest contiguous
        // buffer any ImageSharp decode in this process may allocate, so a decode that somehow
        // gets past the pixel-count guard still can't run the small production VPS out of memory.
        Configuration.Default.MemoryAllocator = MemoryAllocator.Create(new MemoryAllocatorOptions
        {
            AllocationLimitMegabytes = 512,
        });

        services.Configure<JwtOptions>(configuration.GetSection(JwtOptions.SectionName));
        services.Configure<AdminSeedOptions>(configuration.GetSection(AdminSeedOptions.SectionName));
        services.Configure<PhotoStorageOptions>(configuration.GetSection(PhotoStorageOptions.SectionName));
        services.Configure<EmbedStorageOptions>(configuration.GetSection(EmbedStorageOptions.SectionName));

        var uploadOptions = new PhotoUploadOptions();
        configuration.GetSection(PhotoUploadOptions.SectionName).Bind(uploadOptions);
        services.AddSingleton(uploadOptions);

        var appOptions = new AppOptions();
        configuration.GetSection(AppOptions.SectionName).Bind(appOptions);
        services.AddSingleton(appOptions);

        var configuredConnectionString = configuration.GetConnectionString(ConnectionStringName)
            ?? throw new InvalidOperationException(
                $"Missing connection string 'ConnectionStrings:{ConnectionStringName}'.");

        // The production database is a pre-existing MySQL instance that predates this app and
        // contains legacy "0000-00-00" datetimes (birdbto.Ts, spotlog.Ts/SubmissionTs) that
        // MySQL allows but .NET's DateTime cannot represent. Without this, MySqlConnector throws
        // InvalidCastException the moment such a row is read, turning an otherwise-successful
        // query into an unhandled 500 for every bird that has one. Forcing it here — rather than
        // relying on every deployment's connection string to include it — means local dev, CI,
        // and production all get the same safe behaviour regardless of api.env.
        var connectionStringBuilder = new MySqlConnectionStringBuilder(configuredConnectionString)
        {
            ConvertZeroDateTime = true,
        };
        var connectionString = connectionStringBuilder.ConnectionString;

        var serverVersion = new MySqlServerVersion(new Version(8, 0, 0));

        // AddDbContextFactory (not AddDbContext) so DatabaseAuditLogger can create its own
        // independent DbContext instance per write (see its constructor comment) — it can't
        // safely reuse the ambient scoped one. The scoped FlatHolmGullsDbContext everything
        // else injects is created from the same factory below, so both share one registration.
        services.AddDbContextFactory<FlatHolmGullsDbContext>(options =>
            options.UseMySql(connectionString, serverVersion, mySql => mySql.EnableRetryOnFailure()));

        services.AddScoped(sp => sp.GetRequiredService<IDbContextFactory<FlatHolmGullsDbContext>>().CreateDbContext());
        services.AddScoped<IApplicationDbContext>(sp => sp.GetRequiredService<FlatHolmGullsDbContext>());
        services.AddSingleton<IApplicationDbContextFactory, ApplicationDbContextFactory>();

        services.AddIdentityCore<IdentityUser>(options =>
            {
                options.User.RequireUniqueEmail = false;
            })
            .AddRoles<IdentityRole>()
            .AddEntityFrameworkStores<FlatHolmGullsDbContext>();

        services.Configure<GoogleGeocodingOptions>(options => options.ApiKey = configuration["GoogleGeoLocApiKey"]);
        services.AddHttpClient<IReverseGeocoder, GoogleReverseGeocoder>(client =>
        {
            client.BaseAddress = new Uri("https://maps.googleapis.com/");
            client.Timeout = TimeSpan.FromSeconds(8);
        })
            // The request URI carries the API key as a query parameter. HttpClientFactory's
            // default logging handlers log the full request URI at Information — without this,
            // the key lands in every log sink (console, rolling files, remote) on every geocode call.
            .RemoveAllLoggers();

        services.AddHttpClient<IIpGeolocator, IpApiGeolocator>(client =>
        {
            client.BaseAddress = new Uri("http://ip-api.com/");
            client.Timeout = TimeSpan.FromSeconds(5);
        });

        services.AddMemoryCache();
        services.AddSingleton<IDateTimeProvider, SystemDateTimeProvider>();
        services.AddScoped<IIdentityService, IdentityService>();
        services.AddScoped<IJwtTokenGenerator, JwtTokenGenerator>();
        services.AddScoped<IPhotoStorage, FileSystemPhotoStorage>();
        services.AddScoped<IEmbedStorage, FileSystemEmbedStorage>();
        services.AddScoped<IAuditLogger, DatabaseAuditLogger>();
        services.AddSingleton<ISpreadsheetReader, SpreadsheetReader>();
        services.AddSingleton<ISpreadsheetWriter, SpreadsheetWriter>();
        services.AddSingleton<IBirdPdfGenerator, BirdPdfGenerator>();
        services.AddSingleton<IHtmlSanitizer, GanssHtmlSanitizer>();

        services.Configure<ResendOptions>(configuration.GetSection(ResendOptions.SectionName));
        services.AddSingleton<EmailQueue>();
        services.AddSingleton<IEmailQueue>(sp => sp.GetRequiredService<EmailQueue>());
        services.AddHttpClient<IEmailSender, ResendEmailSender>(client =>
        {
            client.BaseAddress = new Uri("https://api.resend.com/");
            client.Timeout = TimeSpan.FromSeconds(10);
        });
        services.AddHostedService<EmailQueueProcessor>();

        return services;
    }
}
