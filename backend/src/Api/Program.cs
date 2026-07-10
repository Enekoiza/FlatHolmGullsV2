using System.Globalization;
using System.Text;
using Api.Common;
using Api.Endpoints;
using Application;
using Eniflare.Serilog;
using Infrastructure;
using Infrastructure.Identity;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.IdentityModel.Tokens;
using Serilog;
using Serilog.Filters;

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

    var eniflareUrl = context.Configuration["Eniflare:Url"];
    var eniflareApiKey = context.Configuration["Eniflare:ApiKey"];
    if (!string.IsNullOrWhiteSpace(eniflareUrl) && !string.IsNullOrWhiteSpace(eniflareApiKey))
    {
        configuration.WriteTo.Logger(eniflare => eniflare
            .Filter.ByExcluding(Matching.FromSource("Serilog.AspNetCore.RequestLoggingMiddleware"))
            .WriteTo.Eniflare(eniflareUrl, eniflareApiKey));
    }
});

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

var jwtOptions = builder.Configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>() ?? new();
if (string.IsNullOrWhiteSpace(jwtOptions.SigningKey))
{
    throw new InvalidOperationException(
        "Missing 'Jwt:SigningKey'. Set the Jwt__SigningKey environment variable to a 32+ character secret.");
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
    });
builder.Services.AddAuthorization();

const string corsPolicy = "spa";
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
builder.Services.AddCors(options => options.AddPolicy(corsPolicy, policy =>
    policy.WithOrigins(allowedOrigins).AllowAnyHeader().AllowAnyMethod()
        .WithExposedHeaders("Content-Disposition")));

builder.Services.AddSightingsRateLimiter(builder.Configuration);

builder.Services.Configure<FormOptions>(options =>
{
    var maxFileCount = builder.Configuration.GetValue("Upload:MaxFileCount", 5);
    var maxFileSize = builder.Configuration.GetValue<long>("Upload:MaxFileSizeBytes", 5 * 1024 * 1024);
    options.MultipartBodyLengthLimit = (maxFileCount + 1) * maxFileSize;
});

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

var app = builder.Build();

await app.Services.SeedAdminAsync();

app.UseSerilogRequestLogging();
app.UseExceptionHandler();

app.UseCors(corsPolicy);
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapHealthEndpoints();
app.MapAuthEndpoints();
app.MapReferenceEndpoints();
app.MapSightingEndpoints();
app.MapBirdEndpoints();
app.MapPhotoEndpoints();
app.MapAdminEndpoints();
app.MapVisitorEndpoints();

app.Run();

public partial class Program;
