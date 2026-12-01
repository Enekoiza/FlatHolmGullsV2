namespace Api.IntegrationTests.Tests;

using Api.Endpoints;
using Api.IntegrationTests.Harness;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

// The admin gallery loads up to 100 thumbnails per page, so the admin photo routes must not draw on
// the per-IP PhotosPolicy budget shared with the public /photos/* routes. Asserting the endpoint
// metadata directly, as UploadLimitMetadataTests does, because the rate limiter's window is not
// practical to exhaust in a transport-level test.
//
// Deliberately does not derive from IntegrationTestBase: only the endpoint metadata is read, which is
// fixed at host start-up, so the per-test database reset buys nothing here.
[Collection(IntegrationCollection.Name)]
public sealed class AdminPhotoRateLimitMetadataTests
{
    private readonly FlatHolmGullsWebAppFactory factory;

    public AdminPhotoRateLimitMetadataTests(FlatHolmGullsWebAppFactory factory)
    {
        this.factory = factory;
    }

    [Theory]
    [InlineData("AdminPhotoFile")]
    [InlineData("AdminPhotoThumbnail")]
    public void Admin_photo_routes_do_not_share_the_public_photos_rate_limit(string name)
    {
        var endpoint = this.FindEndpoint(name);
        endpoint.ShouldNotBeNull($"No endpoint named '{name}' was found.");

        endpoint.Metadata.GetOrderedMetadata<EnableRateLimitingAttribute>()
            .ShouldNotContain(a => a.PolicyName == RateLimiting.PhotosPolicy);
    }

    [Theory]
    [InlineData("GetPhoto")]
    [InlineData("GetPhotoThumbnail")]
    public void Public_photo_routes_keep_the_photos_rate_limit(string name)
    {
        var endpoint = this.FindEndpoint(name);
        endpoint.ShouldNotBeNull($"No endpoint named '{name}' was found.");

        var rateLimiting = endpoint.Metadata.GetMetadata<EnableRateLimitingAttribute>();
        rateLimiting.ShouldNotBeNull($"'{name}' has no rate-limiting policy.");
        rateLimiting.PolicyName.ShouldBe(RateLimiting.PhotosPolicy);
    }

    private Endpoint? FindEndpoint(string name) =>
        this.factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .SingleOrDefault(e => e.Metadata.GetMetadata<IEndpointNameMetadata>()?.EndpointName == name);
}
