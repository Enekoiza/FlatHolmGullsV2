using System.Globalization;
using System.Security.Claims;
using System.Text;
using Api.Common;
using Api.Endpoints;
using Application;
using Application.Abstractions;
using Infrastructure;
using Infrastructure.Identity;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.IdentityModel.Tokens;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

var britishCulture = CultureInfo.GetCultureInfo("en-GB");
CultureInfo.DefaultThreadCurrentCulture = britishCulture;
CultureInfo.DefaultThreadCurrentUICulture = britishCulture;

builder.Host.UseSerilog((context, services, configuration) =>
{
    configuration
        .ReadFrom.Configuration(context.Configuration)
        .ReadFrom.Services(services)
        .Enrich.FromLogContext()
        .Enrich.WithProperty("Application", "flat-holm-gulls")
        .Enrich.WithProperty("Environment", context.HostingEnvironment.EnvironmentName);
});

var appliedStorageDefaults = DevelopmentStorageDefaults.Apply(
    builder.Configuration,
    builder.Environment.IsDevelopment(),
    builder.Environment.ContentRootPath);

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;

    // The most proxy hops to trust, read right-to-left from the header. Production is
    // Caddy -> Kestrel (see deploy/README.md), a single hop. The second only matters if another
    // local proxy is ever put in front of Caddy: each extra entry is read solely while the
    // previous hop is a trusted (loopback) proxy.
    options.ForwardLimit = builder.Configuration.GetValue("ForwardedHeaders:ForwardLimit", 2);
});

var jwtOptions = builder.Configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>() ?? new();

// HS256 needs a >=256-bit (32-byte) key. The old check only rejected an empty value, so a
// shorter-than-32-character key started the app cleanly (and /health reported healthy) but made
// every POST /auth/login throw IDX10653 from CreateToken — a 500 that locked out every admin with
// no diagnostic pointing at the actual cause. Checking the byte count (not character count)
// matters because a signing key containing multi-byte UTF-8 characters could pass a naive
// length check on characters alone while still encoding to fewer than 32 bytes.
if (string.IsNullOrWhiteSpace(jwtOptions.SigningKey) || Encoding.UTF8.GetByteCount(jwtOptions.SigningKey) < 32)
{
    throw new InvalidOperationException(
        "Missing or too short 'Jwt:SigningKey'. Set the Jwt__SigningKey environment variable to a 32+ character secret.");
}

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new()
        {
            ValidateIssuer = true,
            ValidIssuer = jwtOptions.Issuer,
            ValidateAudience = true,
            ValidAudience = jwtOptions.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtOptions.SigningKey)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromMinutes(1),
        };

        // A signature alone would keep a banned, deleted or re-passworded account signed in until
        // its token expired, so every authenticated request is checked against the account.
        options.Events = new JwtBearerEvents
        {
            OnTokenValidated = async context =>
            {
                var userId = context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
                var sessionKey = context.Principal?.FindFirstValue(AuthenticatedUser.SessionClaim);
                var accounts = context.HttpContext.RequestServices.GetRequiredService<IUserAccounts>();

                if (userId is null || sessionKey is null
                    || !await accounts.IsSessionValidAsync(userId, sessionKey, context.HttpContext.RequestAborted))
                {
                    context.Fail("The session is no longer valid.");
                }
            },
        };
    });
builder.Services.AddAuthorization(options =>
{
    // "RequireAuthorization()" alone only checks the caller has a valid token — it does not
    // check the token's role, so any authenticated user (present or future) would otherwise
    // get full /admin/* access. The seeded admin account is assigned this role at startup.
    options.AddPolicy(AdminSeeder.AdminRole, policy => policy.RequireRole(AdminSeeder.AdminRole));

    // The administrator is not a public account: it has no profile to show, change or delete.
    options.AddPolicy(AccountEndpoints.PublicUserPolicy, policy => policy
        .RequireAuthenticatedUser()
        .RequireAssertion(context => !context.User.IsInRole(AdminSeeder.AdminRole)));
});

const string corsPolicy = "spa";
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];

// A missing or malformed Cors:AllowedOrigins previously started the app cleanly and failed only
// once a real browser request hit it, as an opaque CORS error with no server-side log line
// pointing at the cause. appsettings.json ships a placeholder ("https://<spa-host>") specifically
// so a deployment that forgot to override it fails loudly here instead.
if (allowedOrigins.Length == 0 || allowedOrigins.Any(origin => !Uri.TryCreate(origin, UriKind.Absolute, out _)))
{
    throw new InvalidOperationException(
        "Missing or invalid 'Cors:AllowedOrigins'. Set the Cors__AllowedOrigins__0 (and __1, ...) " +
        "environment variables to one or more absolute origin URIs.");
}

builder.Services.AddCors(options => options.AddPolicy(corsPolicy, policy =>
    policy.WithOrigins(allowedOrigins).AllowAnyHeader().AllowAnyMethod()
        .WithExposedHeaders("Content-Disposition")));

builder.Services.AddRateLimiting(builder.Configuration);

var maxFileCount = builder.Configuration.GetValue("Upload:MaxFileCount", 5);
var maxFileSize = builder.Configuration.GetValue<long>("Upload:MaxFileSizeBytes", 5 * 1024 * 1024);
var maxMultipartBodySize = RequestLimits.MultipartBodyBytes(maxFileCount, maxFileSize);

builder.Services.Configure<FormOptions>(options =>
{
    options.MultipartBodyLengthLimit = maxMultipartBodySize;
});

builder.WebHost.ConfigureKestrel(options =>
{
    // The global limit now bounds ordinary JSON routes (the largest is a news item body,
    // ~400 KB) — the multipart upload routes need a much larger limit, which they get
    // per-endpoint via IRequestSizeLimitMetadata (see RequestLimits, AdminEndpoints,
    // NewsEndpoints, SightingEndpoints). EndpointRoutingMiddleware applies that metadata to
    // IHttpMaxRequestBodySizeFeature after routing but before the body is read, for any
    // endpoint including minimal APIs.
    options.Limits.MaxRequestBodySize = RequestLimits.MaxJsonBodyBytes;
});

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

// /statistics and /news (see StatisticsEndpoints, NewsEndpoints) opt in via .CacheOutput() —
// both are anonymous and identical for every caller, and the data behind each changes far less
// often than it's requested.
builder.Services.AddOutputCache();

var app = builder.Build();

foreach (var (key, path) in appliedStorageDefaults)
{
    app.Logger.LogInformation(
        "Development storage: {StorageKey} is not set to an absolute path; using {StorageRootPath}",
        key,
        path);
}

// The API only ever receives traffic from the Caddy reverse proxy on 127.0.0.1, which is
// trusted by default (ForwardedHeadersOptions defaults KnownProxies/KnownNetworks to
// loopback only) — an external client cannot spoof this header since its connection
// doesn't originate from loopback. Must run before rate limiting and request logging so
// both see the real client IP instead of the proxy's. Options (including ForwardLimit)
// come from the DI registration above.
app.UseForwardedHeaders();

try
{
    await app.Services.SeedAdminAsync();
}
catch (Exception exception)
{
    // Don't crash-loop the whole API just because the database isn't reachable yet at
    // startup (e.g. MySQL still starting after a reboot) — start anyway so /health can
    // report the outage instead of the process refusing to bind at all.
    app.Logger.LogError(exception, "Admin seeding failed; continuing startup without it.");
}

app.UseSerilogRequestLogging();
app.UseExceptionHandler();

app.UseCors(corsPolicy);
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.UseOutputCache();

app.MapHealthEndpoints();
app.MapAuthEndpoints();
app.MapAccountEndpoints();
app.MapReferenceEndpoints();
app.MapSightingEndpoints();
app.MapBirdEndpoints();
app.MapPhotoEndpoints();
app.MapEmbedEndpoints();
app.MapAdminEndpoints();
app.MapVisitorEndpoints();
app.MapSubscriptionEndpoints();
app.MapStatisticsEndpoints();
app.MapNewsEndpoints();

app.Run();

public partial class Program;
