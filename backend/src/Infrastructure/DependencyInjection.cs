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

public static class DependencyInjection
{
    public const string ConnectionStringName = "FlatHolmGulls";

    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<JwtOptions>(configuration.GetSection(JwtOptions.SectionName));
        services.Configure<AdminSeedOptions>(configuration.GetSection(AdminSeedOptions.SectionName));
        services.Configure<PhotoStorageOptions>(configuration.GetSection(PhotoStorageOptions.SectionName));
        services.Configure<EmbedStorageOptions>(configuration.GetSection(EmbedStorageOptions.SectionName));

        // Fail at startup rather than lazily on the first request that touches storage (both
        // options types are consumed by AddScoped services, so their own constructors only run
        // per-request) — see StorageRootPath for why a relative or placeholder path is unsafe.
        // probeWritable: true here (and only here) — this runs once at startup, unlike the
        // re-validation each storage service's own constructor does per request.
        StorageRootPath.Require(
            PhotoStorageOptions.SectionName,
            configuration.GetSection(PhotoStorageOptions.SectionName)[nameof(PhotoStorageOptions.RootPath)],
            probeWritable: true);
        StorageRootPath.Require(
            EmbedStorageOptions.SectionName,
            configuration.GetSection(EmbedStorageOptions.SectionName)[nameof(EmbedStorageOptions.RootPath)],
            probeWritable: true);

        var uploadOptions = new PhotoUploadOptions();
        configuration.GetSection(PhotoUploadOptions.SectionName).Bind(uploadOptions);
        services.AddSingleton(uploadOptions);

        var appOptions = new AppOptions();
        configuration.GetSection(AppOptions.SectionName).Bind(appOptions);
        services.AddSingleton(appOptions);

        var exportOptions = new ExportOptions();
        configuration.GetSection(ExportOptions.SectionName).Bind(exportOptions);
        services.AddSingleton(exportOptions);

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
                // The email is the user name, so this takes every character an unquoted ASCII address can have.
                options.User.AllowedUserNameCharacters =
                    "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789-._@+!#$%&'*/=?^`{|}~";

                // Applied to public accounts only; see IdentityService.
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);

                // Length over composition rules, following NIST SP 800-63B.
                options.Password.RequiredLength = 12;
                options.Password.RequireDigit = false;
                options.Password.RequireLowercase = false;
                options.Password.RequireUppercase = false;
                options.Password.RequireNonAlphanumeric = false;
                options.Password.RequiredUniqueChars = 1;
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
            // Deliberately http, not https: ip-api.com's free tier (this is it — no API key,
            // 45 req/min) doesn't support TLS at all; https://ip-api.com/... fails outright.
            // Encrypted access is a paid "Pro" plan on a different host (pro.ip-api.com). The
            // visitor's IP address is exposed in transit to this one third-party host either
            // way, which is the actual privacy tradeoff of using this service — not something
            // switching schemes here would fix.
            client.BaseAddress = new Uri("http://ip-api.com/");
            client.Timeout = TimeSpan.FromSeconds(5);
        });

        services.AddMemoryCache();
        services.AddSingleton<IDateTimeProvider, SystemDateTimeProvider>();
        services.AddScoped<IIdentityService, IdentityService>();
        services.AddScoped<IUserAccounts, UserAccounts>();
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
